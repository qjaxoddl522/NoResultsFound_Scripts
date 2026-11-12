using UnityEngine;
using UnityEngine.Serialization;

public sealed class DeliveryPickupItemInteractable : RoomInteractable
{
    [Header("Delivery")]
    [SerializeField] private DeliveryController deliveryController;
    [FormerlySerializedAs("item")]
    [SerializeField] private DeliveryItemDefinitionSO defaultItem;
    [SerializeField] private bool hideObjectOnPickup = true;
    [SerializeField] private Transform runtimeVisualRoot;

    [Header("Prompt")]
    [SerializeField] private string pickupPrompt = "\uBB3C\uD488 \uD68D\uB4DD";

    private bool pickupAvailable;
    private DeliveryItemDefinitionSO runtimeItem;
    private GameObject spawnedRuntimeVisual;

    public override string PromptText => pickupPrompt;
    public DeliveryItemDefinitionSO Item => runtimeItem != null ? runtimeItem : defaultItem;

    private void Awake()
    {
        ResolveController();
        SetPickupAvailable(false);
        RefreshRuntimeVisual();
    }

    private void OnDestroy()
    {
        ClearSpawnedRuntimeVisual();
    }

    public void SetPickupAvailable(bool available)
    {
        pickupAvailable = available;
    }

    public void SetRuntimeItem(DeliveryItemDefinitionSO item)
    {
        runtimeItem = item;
        RefreshRuntimeVisual();
    }

    public void ClearRuntimeItem()
    {
        runtimeItem = null;
        RefreshRuntimeVisual();
    }

    public override bool CanInteract(RoomInteractionController interactor)
    {
        ResolveController();
        return base.CanInteract(interactor)
            && pickupAvailable
            && Item != null
            && deliveryController != null
            && deliveryController.CanPickupItem(this);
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

        DeliveryItemDefinitionSO itemToPickup = Item;
        if (!DeliveryInventoryRuntime.TrySetItem(itemToPickup))
            return;

        pickupAvailable = false;
        if (hideObjectOnPickup)
            gameObject.SetActive(false);

        deliveryController?.NotifyItemTaken(this, itemToPickup);
    }

    private void ResolveController()
    {
        if (deliveryController == null)
            deliveryController = FindFirstObjectByType<DeliveryController>(FindObjectsInactive.Include);
    }

    private void RefreshRuntimeVisual()
    {
        ClearSpawnedRuntimeVisual();

        DeliveryItemDefinitionSO itemToShow = Item;
        if (runtimeVisualRoot == null || itemToShow == null || itemToShow.PickupVisualPrefab == null)
            return;

        spawnedRuntimeVisual = Instantiate(itemToShow.PickupVisualPrefab, runtimeVisualRoot, false);
    }

    private void ClearSpawnedRuntimeVisual()
    {
        if (spawnedRuntimeVisual == null)
            return;

        Destroy(spawnedRuntimeVisual);
        spawnedRuntimeVisual = null;
    }
}
