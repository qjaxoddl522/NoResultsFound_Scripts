using UnityEngine;

[DisallowMultipleComponent]
public sealed class StoryTimeBridge : MonoBehaviour
{
    [SerializeField] private RoomDayTimeController timeController;
    [SerializeField] private StoryEventSO newDayStartedEvent;
    [SerializeField] private StoryEventSO timeChangedEvent;
    [SerializeField] private string newDayStartedEventId;
    [SerializeField] private string timeChangedEventId;

    private void OnEnable()
    {
        ResolveTimeController();
        Subscribe();
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    private void Subscribe()
    {
        if (timeController == null)
            return;

        timeController.NewDayStarted -= HandleNewDayStarted;
        timeController.TimeChanged -= HandleTimeChanged;
        timeController.NewDayStarted += HandleNewDayStarted;
        timeController.TimeChanged += HandleTimeChanged;
        StoryEventBus.RegisterTimeContext(timeController);
    }

    private void Unsubscribe()
    {
        if (timeController == null)
            return;

        timeController.NewDayStarted -= HandleNewDayStarted;
        timeController.TimeChanged -= HandleTimeChanged;
        StoryEventBus.UnregisterTimeContext(timeController);
    }

    private void HandleNewDayStarted(RoomDayTimeController controller)
    {
        RaiseStoryEvent(newDayStartedEventId, newDayStartedEvent, controller.CurrentDay.ToString());
    }

    private void HandleTimeChanged(RoomDayTimeController controller)
    {
        RaiseStoryEvent(timeChangedEventId, timeChangedEvent, controller.ClockText);
    }

    private void ResolveTimeController()
    {
        if (timeController == null)
            timeController = FindFirstObjectByType<RoomDayTimeController>(FindObjectsInactive.Include);
    }

    private void RaiseStoryEvent(string eventId, StoryEventSO fallbackEvent, string subject)
    {
        if (!string.IsNullOrWhiteSpace(eventId))
            StoryEventBus.Raise(eventId, subject, this);
        else if (fallbackEvent != null)
            StoryEventBus.Raise(fallbackEvent, subject, this);
    }
}
