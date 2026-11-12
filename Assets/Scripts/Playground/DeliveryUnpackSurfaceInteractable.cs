using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

[DisallowMultipleComponent]
public sealed class DeliveryUnpackSurfaceInteractable : RoomInteractable
{
    [Header("Carry State")]
    [SerializeField] private DeliveryPackageCarryController carryController;
    [SerializeField] private bool unpackOnlyOnce = true;

    [Header("Reveal Roots")]
    [SerializeField] private bool hideRevealRootsOnAwake = true;
    [SerializeField] private GameObject[] revealRoots;
    [SerializeField] private List<DeliveryUnpackRevealEntry> revealEntries = new List<DeliveryUnpackRevealEntry>();

    [Header("Prompt")]
    [SerializeField] private string unpackPrompt = "\uD0DD\uBC30 \uD480\uAE30";

    [Header("Events")]
    [SerializeField] private string unpackSoundEventId = "delivery_package_unpack";
    [SerializeField] private UnityEvent unpacked = new UnityEvent();

    private bool hasUnpacked;
    private DeliveryRequestDefinitionSO lastUnpackedRequest;
    private DeliveryItemDefinitionSO lastUnpackedItem;

    public override string PromptText => unpackPrompt;
    public event Action<DeliveryRequestDefinitionSO, DeliveryItemDefinitionSO> Unpacked;
    public bool HasUnpacked => hasUnpacked;
    public DeliveryRequestDefinitionSO LastUnpackedRequest => lastUnpackedRequest;
    public DeliveryItemDefinitionSO LastUnpackedItem => lastUnpackedItem;

    private void Awake()
    {
        ResolveCarryController();

        if (hideRevealRootsOnAwake)
            HideAllRevealRoots();
    }

    public override bool CanInteract(RoomInteractionController interactor)
    {
        ResolveCarryController();

        return base.CanInteract(interactor)
            && (!unpackOnlyOnce || !hasUnpacked)
            && carryController != null
            && carryController.IsCarrying
            && TryResolveRevealPlan(carryController.CurrentRequest, carryController.CurrentItem, out _, out _);
    }

    public override bool ShouldShowPrompt(RoomInteractionController interactor)
    {
        return CanInteract(interactor);
    }

    public override bool ShouldShowHoverFeedback(RoomInteractionController interactor)
    {
        return CanInteract(interactor);
    }

    public override void Interact(RoomInteractionController interactor)
    {
        if (!CanInteract(interactor))
            return;

        DeliveryRequestDefinitionSO request = carryController.CurrentRequest;
        DeliveryItemDefinitionSO item = carryController.CurrentItem;

        if (!TryResolveRevealPlan(request, item, out DeliveryUnpackRevealEntry entry, out GameObject[] roots))
            return;

        if (!carryController.TryCompleteUnpack(out request, out item))
            return;

        SoundEventRouter.Raise(unpackSoundEventId, transform);
        SetRootsActive(roots, true);
        entry?.InvokeRevealed();
        hasUnpacked = true;
        lastUnpackedRequest = request;
        lastUnpackedItem = item;
        unpacked.Invoke();
        Unpacked?.Invoke(request, item);
    }

    private bool TryResolveRevealPlan(
        DeliveryRequestDefinitionSO request,
        DeliveryItemDefinitionSO item,
        out DeliveryUnpackRevealEntry resolvedEntry,
        out GameObject[] resolvedRoots)
    {
        resolvedEntry = null;
        resolvedRoots = null;

        DeliveryUnpackRevealEntry fallbackEntry = null;
        if (revealEntries != null)
        {
            for (int i = 0; i < revealEntries.Count; i++)
            {
                DeliveryUnpackRevealEntry entry = revealEntries[i];
                if (entry == null || !entry.HasAnyRevealRoot)
                    continue;

                if (entry.HasCriteria && entry.Matches(request, item))
                {
                    resolvedEntry = entry;
                    resolvedRoots = entry.RevealRoots;
                    return true;
                }

                if (!entry.HasCriteria && fallbackEntry == null)
                    fallbackEntry = entry;
            }
        }

        if (fallbackEntry != null)
        {
            resolvedEntry = fallbackEntry;
            resolvedRoots = fallbackEntry.RevealRoots;
            return true;
        }

        if (HasAnyRoot(revealRoots))
        {
            resolvedRoots = revealRoots;
            return true;
        }

        return false;
    }

    private void ResolveCarryController()
    {
        if (carryController == null)
            carryController = FindFirstObjectByType<DeliveryPackageCarryController>(FindObjectsInactive.Include);
    }

    private void HideAllRevealRoots()
    {
        SetRootsActive(revealRoots, false);

        if (revealEntries == null)
            return;

        for (int i = 0; i < revealEntries.Count; i++)
            SetRootsActive(revealEntries[i]?.RevealRoots, false);
    }

    private static bool HasAnyRoot(GameObject[] roots)
    {
        if (roots == null)
            return false;

        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] != null)
                return true;
        }

        return false;
    }

    private static void SetRootsActive(GameObject[] roots, bool active)
    {
        if (roots == null)
            return;

        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] != null && roots[i].activeSelf != active)
                roots[i].SetActive(active);
        }
    }
}

[Serializable]
public sealed class DeliveryUnpackRevealEntry
{
    [SerializeField] private DeliveryRequestDefinitionSO request;
    [SerializeField] private DeliveryItemDefinitionSO item;
    [SerializeField] private GameObject[] revealRoots;
    [SerializeField] private UnityEvent revealed = new UnityEvent();

    public GameObject[] RevealRoots => revealRoots;
    public bool HasCriteria => request != null || item != null;
    public bool HasAnyRevealRoot => HasAnyRoot(revealRoots);

    public bool Matches(DeliveryRequestDefinitionSO candidateRequest, DeliveryItemDefinitionSO candidateItem)
    {
        return request != null && request == candidateRequest
            || item != null && item == candidateItem;
    }

    public void InvokeRevealed()
    {
        revealed.Invoke();
    }

    private static bool HasAnyRoot(GameObject[] roots)
    {
        if (roots == null)
            return false;

        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] != null)
                return true;
        }

        return false;
    }
}
