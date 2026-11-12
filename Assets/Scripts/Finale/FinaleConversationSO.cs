using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;

public enum FinaleSpeaker
{
    KimSeonghyeon,
    Player
}

public enum FinaleEntryExecution
{
    Sequence,
    OnSubmission,
    OnCompletion
}

public enum FinaleInputMode
{
    Automatic,
    ScriptedInput,
    FreeInput
}

public enum FinalePresentationMode
{
    Instant,
    Typewriter
}

public enum FinaleCompletionPlayback
{
    Always,
    OnlyWhenNoSubmissionResponse
}

[Serializable]
public sealed class FinaleLocalizedLine
{
    [SerializeField] private LocalizedString localizedText = new LocalizedString();
    [SerializeField, TextArea(2, 6)] private string fallbackKorean;

    public LocalizedString LocalizedText => localizedText;
    public string FallbackKorean => fallbackKorean ?? string.Empty;

#if UNITY_EDITOR
    public void Editor_ConfigureLocalization(Guid tableGuid, string key)
    {
        localizedText = EndingLocalizedStringUtility.CreateReference(tableGuid, key);
    }
#endif

    public FinaleLocalizedLine()
    {
    }

    public FinaleLocalizedLine(string fallback)
    {
        fallbackKorean = fallback;
    }
}

[Serializable]
public sealed class FinaleDialogueEntry
{
    [Tooltip("Inspector-only name used to identify this entry.")]
    [SerializeField] private string editorLabel;
    [SerializeField] private bool enabled = true;

    [Header("Flow")]
    [Tooltip("Sequence: normal order. OnSubmission: after the specified free submission. OnCompletion: once the requirements are met.")]
    [SerializeField] private FinaleEntryExecution execution;
    [Tooltip("Used only by OnSubmission entries.")]
    [SerializeField, Min(1)] private int submissionIndex = 1;
    [Tooltip("Used only by OnCompletion entries.")]
    [SerializeField] private FinaleCompletionPlayback completionPlayback;

    [Header("Dialogue")]
    [SerializeField] private FinaleSpeaker speaker;
    [SerializeField] private FinaleInputMode inputMode;
    [SerializeField] private FinalePresentationMode presentationMode;
    [SerializeField] private FinaleLocalizedLine line = new FinaleLocalizedLine();

    [Header("Free Input")]
    [Tooltip("Repeat this free-input entry until both completion requirements are met.")]
    [SerializeField] private bool repeatUntilCompletion;
    [Tooltip("Count this free input toward the submission and character requirements.")]
    [SerializeField] private bool countTowardCompletion = true;

    [Header("Timing")]
    [Tooltip("Delay before this entry starts.")]
    [SerializeField, Min(0f)] private float delayBefore;
    [Tooltip("Delay per visible character when Presentation Mode is Typewriter. Zero reveals immediately.")]
    [SerializeField, Min(0f)] private float characterInterval = 0.045f;
    [Tooltip("Delay before the sequence advances to the next entry.")]
    [SerializeField, Min(0f)] private float holdAfter = 2f;
    [Tooltip("How long this subtitle remains in the subtitle stack after it is fully revealed.")]
    [SerializeField, Min(0.1f)] private float subtitleLifetime = 8f;

    public string EditorLabel => editorLabel ?? string.Empty;
    public bool Enabled => enabled;
    public FinaleEntryExecution Execution => execution;
    public int SubmissionIndex => Mathf.Max(1, submissionIndex);
    public FinaleCompletionPlayback CompletionPlayback => completionPlayback;
    public FinaleSpeaker Speaker => speaker;
    public FinaleInputMode InputMode => inputMode;
    public FinalePresentationMode PresentationMode => presentationMode;
    public FinaleLocalizedLine Line => line;
    public bool RepeatUntilCompletion => repeatUntilCompletion;
    public bool CountTowardCompletion => countTowardCompletion;
    public float DelayBefore => Mathf.Max(0f, delayBefore);
    public float CharacterInterval => Mathf.Max(0f, characterInterval);
    public float HoldAfter => Mathf.Max(0f, holdAfter);
    public float SubtitleLifetime => Mathf.Max(0.1f, subtitleLifetime);

    public FinaleDialogueEntry()
    {
    }

    public FinaleDialogueEntry(
        string label,
        FinaleEntryExecution execution,
        FinaleSpeaker speaker,
        FinaleInputMode inputMode,
        FinalePresentationMode presentationMode,
        string fallbackKorean,
        float delayBefore,
        float characterInterval,
        float holdAfter,
        float subtitleLifetime = 8f,
        int submissionIndex = 1,
        bool repeatUntilCompletion = false,
        bool countTowardCompletion = true,
        FinaleCompletionPlayback completionPlayback = FinaleCompletionPlayback.Always)
    {
        editorLabel = label;
        enabled = true;
        this.execution = execution;
        this.submissionIndex = submissionIndex;
        this.completionPlayback = completionPlayback;
        this.speaker = speaker;
        this.inputMode = inputMode;
        this.presentationMode = presentationMode;
        line = new FinaleLocalizedLine(fallbackKorean);
        this.repeatUntilCompletion = repeatUntilCompletion;
        this.countTowardCompletion = countTowardCompletion;
        this.delayBefore = delayBefore;
        this.characterInterval = characterInterval;
        this.holdAfter = holdAfter;
        this.subtitleLifetime = subtitleLifetime;
    }
}

[CreateAssetMenu(menuName = "Finale/Conversation", fileName = "FinaleConversation")]
public sealed class FinaleConversationSO : ScriptableObject
{
    [Header("Dialogue Timeline")]
    [SerializeField] private List<FinaleDialogueEntry> dialogueEntries = new List<FinaleDialogueEntry>();

    [Header("Free Input Completion")]
    [SerializeField, Min(1)] private int minimumSubmissionCount = 5;
    [SerializeField, Min(1)] private int minimumTotalCharacterCount = 50;

    [Header("Scene Timing")]
    [SerializeField, Min(0f)] private float entryFadeDuration = 1f;
    [SerializeField, Min(0f)] private float blackoutDuration = 1.5f;

    public IReadOnlyList<FinaleDialogueEntry> DialogueEntries => dialogueEntries;
    public int MinimumSubmissionCount => Mathf.Max(1, minimumSubmissionCount);
    public int MinimumTotalCharacterCount => Mathf.Max(1, minimumTotalCharacterCount);
    public float EntryFadeDuration => Mathf.Max(0f, entryFadeDuration);
    public float BlackoutDuration => Mathf.Max(0f, blackoutDuration);

#if UNITY_EDITOR
    public void Editor_SetDefaults(List<FinaleDialogueEntry> entries)
    {
        dialogueEntries = entries ?? new List<FinaleDialogueEntry>();
        minimumSubmissionCount = 5;
        minimumTotalCharacterCount = 50;
        entryFadeDuration = 1f;
        blackoutDuration = 1.5f;
    }
#endif
}
