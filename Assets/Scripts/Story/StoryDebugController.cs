using UnityEngine;

[DisallowMultipleComponent]
public sealed class StoryDebugController : MonoBehaviour
{
    [SerializeField] private StoryEventSO eventToRaise;
    [SerializeField] private string eventIdToRaise;
    [SerializeField] private string subjectKey;
    [SerializeField] private bool logRaisedEvents;
    [SerializeField] private StoryReactionManager reactionManager;
    [SerializeField] private StoryFlagStore flagStore;

    private void OnEnable()
    {
        if (logRaisedEvents)
            StoryEventBus.Raised += HandleStoryEventRaised;
    }

    private void OnDisable()
    {
        if (logRaisedEvents)
            StoryEventBus.Raised -= HandleStoryEventRaised;
    }

    public void RaiseConfiguredEvent()
    {
        if (!string.IsNullOrWhiteSpace(eventIdToRaise))
            StoryEventBus.Raise(eventIdToRaise, subjectKey, this);
        else if (eventToRaise != null)
            StoryEventBus.Raise(eventToRaise, subjectKey, this);
    }

    public void ClearReactionSessionState()
    {
        ResolveReactionManager();
        if (reactionManager != null)
            reactionManager.ClearSessionState();
    }

    public void ResetStoryFlags()
    {
        ResolveFlagStore();
        if (flagStore != null)
            flagStore.ResetToInitialFlags();
    }

    private void HandleStoryEventRaised(StoryEvent storyEvent)
    {
        Debug.Log(
            $"Story event raised: {storyEvent.EventId} subject={storyEvent.SubjectKey} day={storyEvent.RaisedAtDay} time={storyEvent.RaisedAtClockText}",
            this);
    }

    private void ResolveReactionManager()
    {
        if (reactionManager == null)
            reactionManager = StoryReactionManager.Instance != null
                ? StoryReactionManager.Instance
                : FindFirstObjectByType<StoryReactionManager>(FindObjectsInactive.Include);
    }

    private void ResolveFlagStore()
    {
        if (flagStore == null)
            flagStore = StoryFlagStore.Instance != null
                ? StoryFlagStore.Instance
                : FindFirstObjectByType<StoryFlagStore>(FindObjectsInactive.Include);
    }
}
