using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class StoryDeliveryBridge : MonoBehaviour
{
    [Header("Delivery")]
    [SerializeField] private DeliveryController deliveryController;

    [Header("Story Trigger")]
    [SerializeField] private StoryEventSO startDeliveryEvent;
    [SerializeField] private string startDeliveryEventId;
    [SerializeField] private string startSubjectFilter;

    [Header("Delivery Request")]
    [SerializeField] private DeliveryRequestDefinitionSO defaultRequest;
    [SerializeField] private DeliveryItemDefinitionSO defaultItem;
    [SerializeField] private List<StoryDeliveryRequestMapping> requestMappings = new List<StoryDeliveryRequestMapping>();

    [Header("Investigation Output")]
    [SerializeField] private string defaultSubjectKey = "front-door";
    [SerializeField] private bool emitInvestigationEvents = true;
    [SerializeField] private string deliveryStartedEventId = "delivery.started";
    [SerializeField] private string doorOpenedEventId = "delivery.door_opened";
    [SerializeField] private string boxOpenedEventId = "delivery.box_opened";
    [SerializeField] private string itemTakenEventId = "delivery.item_taken";
    [SerializeField] private string deliveryCompletedEventId = "delivery.completed";

    private DeliveryController subscribedController;

    private void Awake()
    {
        ResolveDeliveryController();
    }

    private void OnEnable()
    {
        ResolveDeliveryController();
        StoryEventBus.Raised += HandleStoryEvent;
        SubscribeDeliveryController();
    }

    private void OnDisable()
    {
        StoryEventBus.Raised -= HandleStoryEvent;
        UnsubscribeDeliveryController();
    }

    private void Reset()
    {
        ResolveDeliveryController();
    }

    private void HandleStoryEvent(StoryEvent storyEvent)
    {
        string configuredEventId = !string.IsNullOrWhiteSpace(startDeliveryEventId)
            ? startDeliveryEventId
            : startDeliveryEvent != null ? startDeliveryEvent.Id : string.Empty;

        if (string.IsNullOrWhiteSpace(configuredEventId)
            || !string.Equals(
                StoryEventBus.NormalizeKey(configuredEventId),
                storyEvent.EventId,
                StringComparison.Ordinal))
        {
            return;
        }

        string normalizedSubjectFilter = StoryEventBus.NormalizeKey(startSubjectFilter);
        if (!string.IsNullOrEmpty(normalizedSubjectFilter)
            && !string.Equals(normalizedSubjectFilter, storyEvent.SubjectKey, StringComparison.Ordinal))
        {
            return;
        }

        ResolveDeliveryController();
        SubscribeDeliveryController();

        if (deliveryController != null)
        {
            TryStartMappedDelivery(storyEvent);
            return;
        }

        Debug.LogWarning($"{nameof(StoryDeliveryBridge)} could not find a {nameof(DeliveryController)}.", this);
    }

    private void SubscribeDeliveryController()
    {
        if (deliveryController == null || subscribedController == deliveryController)
            return;

        UnsubscribeDeliveryController();
        subscribedController = deliveryController;
        subscribedController.Started += HandleDeliveryStarted;
        subscribedController.DoorOpened += HandleDoorOpened;
        subscribedController.BoxOpened += HandleBoxOpened;
        subscribedController.ItemTaken += HandleItemTaken;
        subscribedController.Completed += HandleDeliveryCompleted;
    }

    private void UnsubscribeDeliveryController()
    {
        if (subscribedController == null)
            return;

        subscribedController.Started -= HandleDeliveryStarted;
        subscribedController.DoorOpened -= HandleDoorOpened;
        subscribedController.BoxOpened -= HandleBoxOpened;
        subscribedController.ItemTaken -= HandleItemTaken;
        subscribedController.Completed -= HandleDeliveryCompleted;
        subscribedController = null;
    }

    private void HandleDeliveryStarted()
    {
        RaiseInvestigation(deliveryStartedEventId, ResolveDefaultSubjectKey());
    }

    private void HandleDoorOpened()
    {
        RaiseInvestigation(doorOpenedEventId, ResolveDefaultSubjectKey());
    }

    private void HandleBoxOpened()
    {
        RaiseInvestigation(boxOpenedEventId, ResolveDefaultSubjectKey());
    }

    private void HandleItemTaken(DeliveryItemDefinitionSO item)
    {
        RaiseInvestigation(itemTakenEventId, item != null ? item.name : string.Empty);
    }

    private void HandleDeliveryCompleted()
    {
        RaiseInvestigation(deliveryCompletedEventId, ResolveDefaultSubjectKey());
    }

    private void RaiseInvestigation(string eventId, string subjectKey)
    {
        if (!emitInvestigationEvents)
            return;

        InvestigationEventBus.Raise(eventId, this, subjectKey);
    }

    private string ResolveDefaultSubjectKey()
    {
        return string.IsNullOrWhiteSpace(defaultSubjectKey) ? "front-door" : defaultSubjectKey;
    }

    private void ResolveDeliveryController()
    {
        if (deliveryController != null)
            return;

        deliveryController = FindFirstObjectByType<DeliveryController>(FindObjectsInactive.Include);
    }

    private void TryStartMappedDelivery(StoryEvent storyEvent)
    {
        StoryDeliveryRequestMapping mapping = ResolveRequestMapping(storyEvent.SubjectKey);
        if (mapping != null)
        {
            if (mapping.Request != null)
            {
                deliveryController.TryStartDelivery(mapping.Request);
                return;
            }

            if (mapping.Item != null)
            {
                deliveryController.TryStartDelivery(mapping.Item);
                return;
            }
        }

        if (defaultRequest != null)
        {
            deliveryController.TryStartDelivery(defaultRequest);
            return;
        }

        if (defaultItem != null)
        {
            deliveryController.TryStartDelivery(defaultItem);
            return;
        }

        deliveryController.TryStartDelivery();
    }

    private StoryDeliveryRequestMapping ResolveRequestMapping(string subjectKey)
    {
        string normalizedSubject = StoryEventBus.NormalizeKey(subjectKey);
        if (string.IsNullOrEmpty(normalizedSubject) || requestMappings == null)
            return null;

        for (int i = 0; i < requestMappings.Count; i++)
        {
            StoryDeliveryRequestMapping mapping = requestMappings[i];
            if (mapping != null && mapping.Matches(normalizedSubject))
                return mapping;
        }

        return null;
    }
}

[Serializable]
public sealed class StoryDeliveryRequestMapping
{
    [SerializeField] private string subjectKey;
    [SerializeField] private DeliveryRequestDefinitionSO request;
    [SerializeField] private DeliveryItemDefinitionSO item;

    public DeliveryRequestDefinitionSO Request => request;
    public DeliveryItemDefinitionSO Item => item;

    public bool Matches(string normalizedSubjectKey)
    {
        return !string.IsNullOrEmpty(normalizedSubjectKey)
            && string.Equals(
                StoryEventBus.NormalizeKey(subjectKey),
                normalizedSubjectKey,
                StringComparison.Ordinal);
    }
}
