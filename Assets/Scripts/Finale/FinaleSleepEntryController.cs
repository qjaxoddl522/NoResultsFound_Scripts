using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;

public sealed class FinaleSleepEntryController : MonoBehaviour
{
    private const string DefaultArmStoryEventId = "finale.entry.arm";

    [Header("Scene Transition")]
    [SerializeField] private string finaleSceneName = "Finale_Legacy";
    [SerializeField] private int endingNumber = 7;
    [SerializeField] private bool saveBeforeFinale = true;

    [Header("Debug")]
    [FormerlySerializedAs("f4StoryEventId")]
    [SerializeField] private string debugStoryEventId;
    [FormerlySerializedAs("f4StorySubjectKey")]
    [SerializeField] private string debugStorySubjectKey;
    [SerializeField] private string armStoryEventId = DefaultArmStoryEventId;
    [SerializeField] private bool logDebugState = true;

    private bool isArmed;

    public bool IsArmed => isArmed;

    private void OnEnable()
    {
        StoryEventBus.Raised -= HandleStoryEvent;
        StoryEventBus.Raised += HandleStoryEvent;
    }

    private void OnDisable()
    {
        StoryEventBus.Raised -= HandleStoryEvent;
    }

    public void TriggerDebugProgression()
    {
        TryRaiseDebugStoryEvent();

        if (!MatchesStoryEventId(debugStoryEventId, armStoryEventId))
        {
            RaiseArmStoryEvent();
        }
    }

    private void HandleStoryEvent(StoryEvent storyEvent)
    {
        string normalizedArmEventId = StoryEventBus.NormalizeKey(armStoryEventId);
        if (string.IsNullOrEmpty(normalizedArmEventId)
            || !string.Equals(storyEvent.EventId, normalizedArmEventId, System.StringComparison.Ordinal))
        {
            return;
        }

        ArmFinaleEntry();
    }

    private bool TryRaiseDebugStoryEvent()
    {
        string eventId = Normalize(debugStoryEventId);
        if (string.IsNullOrEmpty(eventId))
        {
            return false;
        }

        StoryEventBus.Raise(eventId, debugStorySubjectKey, this);

        if (logDebugState)
            Debug.Log($"Debug progression raised story event '{eventId}'.", this);

        return true;
    }

    private void RaiseArmStoryEvent()
    {
        string eventId = Normalize(armStoryEventId);
        if (string.IsNullOrEmpty(eventId))
        {
            return;
        }

        StoryEventBus.Raise(eventId, string.Empty, this);

        if (logDebugState)
            Debug.Log($"Debug progression raised finale arm story event '{eventId}'.", this);
    }

    private void ArmFinaleEntry()
    {
        if (isArmed)
            return;

        isArmed = true;

        if (logDebugState)
            Debug.Log("Finale entry armed. The next successful bed sleep will load the finale scene.", this);
    }

    public bool TryEnterFinaleAtBlackout()
    {
        if (!isArmed)
            return false;

        string targetScene = finaleSceneName != null ? finaleSceneName.Trim() : string.Empty;
        if (string.IsNullOrEmpty(targetScene) || !Application.CanStreamedLevelBeLoaded(targetScene))
        {
            Debug.LogError(
                $"Finale entry is armed, but scene '{targetScene}' cannot be loaded. " +
                "Add it to Build Settings or correct Finale Scene Name. Normal sleep will continue.",
                this);
            return false;
        }

        if (saveBeforeFinale && !GameSaveService.SaveBeforeEnding(endingNumber))
            Debug.LogWarning("Failed to save before entering the finale. The finale will continue.", this);

        isArmed = false;

        if (logDebugState)
            Debug.Log($"Loading finale scene '{targetScene}'.", this);

        SceneManager.LoadScene(targetScene);
        return true;
    }

    private static string Normalize(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }

    private static bool MatchesStoryEventId(string left, string right)
    {
        string normalizedLeft = StoryEventBus.NormalizeKey(left);
        string normalizedRight = StoryEventBus.NormalizeKey(right);
        return !string.IsNullOrEmpty(normalizedLeft)
            && string.Equals(normalizedLeft, normalizedRight, System.StringComparison.Ordinal);
    }
}
