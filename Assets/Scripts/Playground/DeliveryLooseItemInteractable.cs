using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

[DisallowMultipleComponent]
public sealed class DeliveryLooseItemInteractable : RoomInteractable
{
    [Header("Delivery Item")]
    [SerializeField, Tooltip("Stable world-item save ID. Falls back to the scene hierarchy path when empty.")]
    private string saveId;
    [SerializeField] private DeliveryItemDefinitionSO item;
    [SerializeField] private bool hideObjectOnPickup = true;

    [Header("Prompt")]
    [SerializeField] private string pickupPrompt = "\uBB3C\uD488 \uD68D\uB4DD";

    [Header("Events")]
    [SerializeField] private string pickupSoundEventId = "delivery_loose_item_pickup";
    [SerializeField] private UnityEvent itemPickedUp = new UnityEvent();
    [SerializeField] private UnityEvent pickupFailed = new UnityEvent();

    public override string PromptText => pickupPrompt;
    public DeliveryItemDefinitionSO Item => item;
    public string SaveId => string.IsNullOrWhiteSpace(saveId) ? BuildHierarchyPath() : saveId.Trim();
    public event Action<DeliveryItemDefinitionSO> ItemPickedUp;

    public override bool CanInteract(RoomInteractionController interactor)
    {
        return base.CanInteract(interactor)
            && item != null
            && !DeliveryInventoryRuntime.HasItem;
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

        if (!DeliveryInventoryRuntime.TrySetItem(item))
        {
            pickupFailed.Invoke();
            return;
        }

        DeliveryInventoryRuntime.MarkLooseItemPicked(SaveId);

        SoundEventRouter.Raise(pickupSoundEventId, transform);
        itemPickedUp.Invoke();
        ItemPickedUp?.Invoke(item);

        if (hideObjectOnPickup)
            gameObject.SetActive(false);
    }

    public void ApplySavedPickupState()
    {
        if (hideObjectOnPickup && DeliveryInventoryRuntime.WasLooseItemPicked(SaveId))
            gameObject.SetActive(false);
    }

    private string BuildHierarchyPath()
    {
        List<string> parts = new List<string>();
        Transform current = transform;
        while (current != null)
        {
            parts.Insert(0, current.name);
            current = current.parent;
        }

        if (gameObject.scene.IsValid())
            parts.Insert(0, gameObject.scene.name);
        return string.Join("/", parts);
    }
}
