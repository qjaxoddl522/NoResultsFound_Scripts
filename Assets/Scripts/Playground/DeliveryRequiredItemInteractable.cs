using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public sealed class DeliveryRequiredItemInteractable : RoomInteractable
{
    [Header("Required Item")]
    [SerializeField] private DeliveryItemDefinitionSO requiredItem;
    [SerializeField] private List<DeliveryItemDefinitionSO> acceptedItems = new List<DeliveryItemDefinitionSO>();
    [SerializeField] private bool acceptAnyDeliveryItem;
    [SerializeField] private bool consumeOnlyOnce = true;

    [Header("USB Mount")]
    [SerializeField] private bool mountConsumedUsb = true;
    [SerializeField] private List<UsbMountDefinitionSO> usbMounts = new List<UsbMountDefinitionSO>();

    [Header("Connected USB Visual")]
    [Tooltip("Objects that represent a USB physically connected to this device. They are hidden until a valid item is used.")]
    [SerializeField] private List<GameObject> connectedUsbVisuals = new List<GameObject>();

    [Header("Prompt")]
    [SerializeField] private string usePrompt = "\uC0AC\uC6A9";

    [Header("Events")]
    [SerializeField] private string itemUsedSoundEventId = "delivery_required_item_attach";
    [SerializeField] private UnityEvent itemUsed = new UnityEvent();
    [SerializeField] private UnityEvent missingItem = new UnityEvent();

    private bool hasConsumed;

    public override string PromptText => usePrompt;
    public event Action<DeliveryItemDefinitionSO> ItemUsed;

    private void Awake()
    {
        RegisterUsbMounts();
    }

    private void OnEnable()
    {
        UsbMountRuntime.Changed -= HandleUsbMountRuntimeChanged;
        UsbMountRuntime.Changed += HandleUsbMountRuntimeChanged;
        RegisterUsbMounts();
        ApplyPersistedUsbMountState();
    }

    private void OnDisable()
    {
        UsbMountRuntime.Changed -= HandleUsbMountRuntimeChanged;
    }

    public override bool CanInteract(RoomInteractionController interactor)
    {
        return base.CanInteract(interactor)
            && (!consumeOnlyOnce || !hasConsumed);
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

        if (TryConsumeRequiredItem(out DeliveryItemDefinitionSO consumedItem))
        {
            hasConsumed = true;
            MountConsumedUsbIfNeeded(consumedItem);
            SetConnectedUsbVisualsActive(true);
            SoundEventRouter.Raise(itemUsedSoundEventId, transform);
            itemUsed.Invoke();
            ItemUsed?.Invoke(consumedItem);
            return;
        }

        missingItem.Invoke();
    }

    private bool TryConsumeRequiredItem(out DeliveryItemDefinitionSO consumedItem)
    {
        consumedItem = null;
        if (acceptAnyDeliveryItem)
            return DeliveryInventoryRuntime.TryConsumeCurrent(out consumedItem);

        if (requiredItem != null && DeliveryInventoryRuntime.TryConsume(requiredItem))
        {
            consumedItem = requiredItem;
            return true;
        }

        if (HasAcceptedItems())
        {
            DeliveryItemDefinitionSO currentItem = DeliveryInventoryRuntime.CurrentItem;
            if (currentItem != null)
            {
                for (int i = 0; i < acceptedItems.Count; i++)
                {
                    if (acceptedItems[i] == currentItem && DeliveryInventoryRuntime.TryConsume(currentItem))
                    {
                        consumedItem = currentItem;
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private void MountConsumedUsbIfNeeded(DeliveryItemDefinitionSO consumedItem)
    {
        if (!mountConsumedUsb || consumedItem == null)
            return;

        RegisterUsbMounts();

        if (!UsbMountRuntime.TryMountForItem(consumedItem, usbMounts))
        {
            Debug.LogWarning(
                $"No USB mount definition matched consumed delivery item '{consumedItem.name}'.",
                this);
        }
    }

    private bool HasAcceptedItems()
    {
        if (acceptedItems == null)
            return false;

        for (int i = 0; i < acceptedItems.Count; i++)
        {
            if (acceptedItems[i] != null)
                return true;
        }

        return false;
    }

    private void RegisterUsbMounts()
    {
        UsbMountRuntime.RegisterDefinitions(usbMounts);
    }

    private void HandleUsbMountRuntimeChanged()
    {
        ApplyPersistedUsbMountState();
    }

    private void ApplyPersistedUsbMountState()
    {
        bool connected = HasMountedOrPendingUsb();
        hasConsumed = connected;
        SetConnectedUsbVisualsActive(connected);
    }

    private bool HasMountedOrPendingUsb()
    {
        if (usbMounts == null)
            return false;

        for (int i = 0; i < usbMounts.Count; i++)
        {
            if (UsbMountRuntime.IsMountedOrPending(usbMounts[i]))
                return true;
        }

        return false;
    }

    private void SetConnectedUsbVisualsActive(bool active)
    {
        if (connectedUsbVisuals == null)
            return;

        for (int i = 0; i < connectedUsbVisuals.Count; i++)
        {
            GameObject visual = connectedUsbVisuals[i];
            if (visual == null || visual == gameObject)
                continue;

            visual.SetActive(active);
        }
    }
}
