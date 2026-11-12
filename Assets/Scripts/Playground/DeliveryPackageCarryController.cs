using System;
using UnityEngine;
using UnityEngine.Serialization;

[DisallowMultipleComponent]
public sealed class DeliveryPackageCarryController : MonoBehaviour
{
    [Header("Held Package Visual")]
    [SerializeField] private Transform heldPackageRoot;
    [SerializeField] private GameObject heldPackageVisualRoot;
    [SerializeField] private GameObject heldPackageVisualPrefab;
    [SerializeField] private Vector3 fallbackHeldRootLocalPosition = new Vector3(0.32f, -0.28f, 0.65f);
    [SerializeField] private Vector3 fallbackHeldRootLocalEuler = new Vector3(7f, -12f, -5f);
    [SerializeField] private Vector3 fallbackHeldRootLocalScale = Vector3.one;
    [FormerlySerializedAs("resetSpawnedVisualLocalTransform")]
    [SerializeField] private bool resetSpawnedVisualLocalPositionRotation = true;
    [SerializeField] private bool overrideSpawnedVisualLocalScale;
    [SerializeField] private Vector3 spawnedVisualLocalScale = Vector3.one;
    [SerializeField] private bool forceSpawnedVisualRenderersEnabled = true;
    [SerializeField] private bool disableSpawnedVisualInteractables = true;
    [SerializeField] private bool disableSpawnedVisualColliders = true;

    private DeliveryRequestDefinitionSO currentRequest;
    private DeliveryItemDefinitionSO currentItem;
    private GameObject spawnedHeldVisual;
    private bool isCarrying;

    public bool IsCarrying => isCarrying;
    public DeliveryRequestDefinitionSO CurrentRequest => currentRequest;
    public DeliveryItemDefinitionSO CurrentItem => currentItem;

    public event Action<bool> CarryingChanged;

    private void Awake()
    {
        ResolveHeldPackageRoot();
        SetHeldVisualVisible(false);
    }

    private void OnDisable()
    {
        ClearCarry();
    }

    private void OnDestroy()
    {
        ClearSpawnedVisual();
    }

    public bool TryBeginCarry(DeliveryRequestDefinitionSO request, DeliveryItemDefinitionSO item)
    {
        if (isCarrying)
            return false;

        if (item == null)
            return false;

        ResolveHeldPackageRoot();
        ClearSpawnedVisual();

        currentRequest = request;
        currentItem = item;
        isCarrying = true;

        if (heldPackageVisualPrefab != null && heldPackageRoot != null)
        {
            spawnedHeldVisual = Instantiate(heldPackageVisualPrefab, heldPackageRoot, false);
            PrepareSpawnedHeldVisual(spawnedHeldVisual);
        }
        else
        {
            SetHeldVisualVisible(true);
        }

        CarryingChanged?.Invoke(true);
        return true;
    }

    public bool TryCompleteUnpack(out DeliveryRequestDefinitionSO unpackedRequest, out DeliveryItemDefinitionSO unpackedItem)
    {
        unpackedRequest = currentRequest;
        unpackedItem = currentItem;

        if (!isCarrying)
            return false;

        ClearCarry();
        return true;
    }

    public void ClearCarry()
    {
        bool wasCarrying = isCarrying;

        currentRequest = null;
        currentItem = null;
        isCarrying = false;
        ClearSpawnedVisual();
        SetHeldVisualVisible(false);

        if (wasCarrying)
            CarryingChanged?.Invoke(false);
    }

    private void ResolveHeldPackageRoot()
    {
        if (heldPackageRoot != null)
            return;

        Camera mainCamera = Camera.main;
        if (mainCamera == null)
            return;

        GameObject root = new GameObject("HeldPackageRoot");
        heldPackageRoot = root.transform;
        heldPackageRoot.SetParent(mainCamera.transform, false);
        heldPackageRoot.localPosition = fallbackHeldRootLocalPosition;
        heldPackageRoot.localRotation = Quaternion.Euler(fallbackHeldRootLocalEuler);
        heldPackageRoot.localScale = fallbackHeldRootLocalScale;
    }

    private void SetHeldVisualVisible(bool visible)
    {
        if (heldPackageVisualRoot != null)
        {
            SetActive(heldPackageVisualRoot, visible);
            return;
        }

        if (heldPackageRoot == null || spawnedHeldVisual != null)
            return;

        for (int i = 0; i < heldPackageRoot.childCount; i++)
            SetActive(heldPackageRoot.GetChild(i).gameObject, visible);
    }

    private void ClearSpawnedVisual()
    {
        if (spawnedHeldVisual == null)
            return;

        Destroy(spawnedHeldVisual);
        spawnedHeldVisual = null;
    }

    private void PrepareSpawnedHeldVisual(GameObject visual)
    {
        if (visual == null)
            return;

        visual.SetActive(true);

        Transform visualTransform = visual.transform;

        if (resetSpawnedVisualLocalPositionRotation)
        {
            visualTransform.localPosition = Vector3.zero;
            visualTransform.localRotation = Quaternion.identity;
        }

        if (overrideSpawnedVisualLocalScale)
            visualTransform.localScale = spawnedVisualLocalScale;

        if (disableSpawnedVisualInteractables)
            SetBehavioursEnabled<RoomInteractable>(visual, false);

        if (disableSpawnedVisualColliders)
            SetCollidersEnabled(visual, false);

        if (forceSpawnedVisualRenderersEnabled)
            SetRenderersEnabled(visual, true);
    }

    private static void SetBehavioursEnabled<T>(GameObject root, bool enabled) where T : Behaviour
    {
        if (root == null)
            return;

        T[] behaviours = root.GetComponentsInChildren<T>(true);
        for (int i = 0; i < behaviours.Length; i++)
            behaviours[i].enabled = enabled;
    }

    private static void SetRenderersEnabled(GameObject root, bool enabled)
    {
        if (root == null)
            return;

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
            renderers[i].enabled = enabled;
    }

    private static void SetCollidersEnabled(GameObject root, bool enabled)
    {
        if (root == null)
            return;

        Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
            colliders[i].enabled = enabled;
    }

    private static void SetActive(GameObject target, bool active)
    {
        if (target != null && target.activeSelf != active)
            target.SetActive(active);
    }
}
