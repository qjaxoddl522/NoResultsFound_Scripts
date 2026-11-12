using System;
using System.Collections;
using System.Globalization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Playables;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.SceneManagement;

public sealed class FinaleSequenceController : MonoBehaviour
{
    private const float MaximumPresentationDeltaTime = 0.05f;

    public enum FinaleState
    {
        SceneEntry,
        Awakening,
        FixedDialogue,
        FreeInput,
        Outro,
        Completed
    }

    [Header("References")]
    [SerializeField] private FinaleConversationSO conversation;
    [SerializeField] private FinaleDialogueUI dialogueUI;
    [SerializeField] private FinaleLimitedLookController limitedLookController;
    [SerializeField] private PlayableDirector introDirector;

    [Header("Exit")]
    [SerializeField] private string exitSceneName = "TitleScene";
    [SerializeField] private string fallbackExitSceneName = "TitleScene";

    private Coroutine sequenceRoutine;
    private FinaleState state;
    private int validSubmissionCount;
    private int totalCharacterCount;
    private bool pauseMenuPaused;
    private bool sceneTransitionStarted;
    private bool savedLimitedLookInputEnabled;
    private bool resumeIntroDirectorOnUnpause;

    public FinaleState State => state;
    public int ValidSubmissionCount => validSubmissionCount;
    public int TotalCharacterCount => totalCharacterCount;
    public bool CanOpenPauseMenu => !sceneTransitionStarted;
    public bool IsPauseMenuPaused => pauseMenuPaused;

    private void Start()
    {
        pauseMenuPaused = false;
        sceneTransitionStarted = false;
        sequenceRoutine = StartCoroutine(RunSequence());
    }

    public void SetPauseMenuPaused(bool paused)
    {
        if (pauseMenuPaused == paused)
            return;

        if (paused && !CanOpenPauseMenu)
            return;

        pauseMenuPaused = paused;

        if (paused)
        {
            savedLimitedLookInputEnabled = limitedLookController != null
                && limitedLookController.InputEnabled;
            if (limitedLookController != null)
                limitedLookController.SetInputEnabled(false);

            resumeIntroDirectorOnUnpause = introDirector != null
                && introDirector.state == PlayState.Playing;
            if (resumeIntroDirectorOnUnpause)
                introDirector.Pause();

            if (dialogueUI != null)
                dialogueUI.SetPauseMenuPaused(true);
            return;
        }

        if (dialogueUI != null)
            dialogueUI.SetPauseMenuPaused(false);

        if (resumeIntroDirectorOnUnpause && introDirector != null)
            introDirector.Resume();
        resumeIntroDirectorOnUnpause = false;

        if (limitedLookController != null)
            limitedLookController.SetInputEnabled(savedLimitedLookInputEnabled);
    }

    private void OnDisable()
    {
        if (sequenceRoutine != null)
        {
            StopCoroutine(sequenceRoutine);
            sequenceRoutine = null;
        }

        if (limitedLookController != null)
            limitedLookController.SetInputEnabled(false);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private IEnumerator RunSequence()
    {
        state = FinaleState.SceneEntry;
        validSubmissionCount = 0;
        totalCharacterCount = 0;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (dialogueUI != null)
        {
            dialogueUI.InitializeHidden();
            dialogueUI.SetFadeAlpha(1f);
            Canvas.ForceUpdateCanvases();
        }

        if (limitedLookController != null)
        {
            limitedLookController.ResetLook();
            limitedLookController.SetInputEnabled(false);
        }

        yield return null;
        yield return WaitWhilePauseMenuOpen();

        state = FinaleState.Awakening;
        bool hasPlayableIntro = introDirector != null
            && introDirector.playableAsset != null
            && introDirector.duration > 0.001d;

        if (hasPlayableIntro)
        {
            introDirector.extrapolationMode = DirectorWrapMode.Hold;
            introDirector.time = 0d;
            introDirector.Play();
        }
        else
        {
            Debug.LogWarning("Finale intro Timeline is missing or empty. Continuing to dialogue.", this);
        }

        float entryFadeDuration = conversation != null ? conversation.EntryFadeDuration : 1f;
        yield return FadeTo(0f, entryFadeDuration);

        if (hasPlayableIntro)
        {
            while (introDirector != null
                && introDirector.time < introDirector.duration - 0.001d)
            {
                yield return WaitWhilePauseMenuOpen();

                if (introDirector == null
                    || (introDirector.state != PlayState.Playing
                        && !resumeIntroDirectorOnUnpause))
                {
                    break;
                }

                yield return null;
            }
        }

        yield return WaitWhilePauseMenuOpen();

        if (limitedLookController != null)
            limitedLookController.SetInputEnabled(true);

        if (conversation == null || dialogueUI == null)
        {
            Debug.LogError("Finale sequence requires a conversation asset and dialogue UI.", this);
            state = FinaleState.Completed;
            sequenceRoutine = null;
            yield break;
        }

        if (conversation.DialogueEntries == null || conversation.DialogueEntries.Count == 0)
        {
            Debug.LogError("Finale conversation has no dialogue entries.", conversation);
            state = FinaleState.Completed;
            sequenceRoutine = null;
            yield break;
        }

        yield return RunConfiguredConversation();

        sequenceRoutine = null;
    }

    private IEnumerator RunConfiguredConversation()
    {
        bool completionTriggered = false;

        for (int i = 0; i < conversation.DialogueEntries.Count; i++)
        {
            yield return WaitWhilePauseMenuOpen();

            FinaleDialogueEntry entry = conversation.DialogueEntries[i];
            if (entry == null || !entry.Enabled || entry.Execution != FinaleEntryExecution.Sequence)
                continue;

            state = entry.InputMode == FinaleInputMode.FreeInput
                ? FinaleState.FreeInput
                : FinaleState.FixedDialogue;

            if (entry.InputMode == FinaleInputMode.FreeInput && entry.RepeatUntilCompletion)
            {
                while (!completionTriggered)
                {
                    yield return RunEntry(entry);

                    bool responsePlayed = false;
                    yield return RunSubmissionEntries(value => responsePlayed = value);

                    if (!HasReachedCompletion())
                        continue;

                    yield return RunCompletionEntries(responsePlayed);
                    completionTriggered = true;
                }
            }
            else
            {
                yield return RunEntry(entry);

                if (entry.InputMode != FinaleInputMode.FreeInput)
                    continue;

                bool responsePlayed = false;
                yield return RunSubmissionEntries(value => responsePlayed = value);

                if (!completionTriggered && HasReachedCompletion())
                {
                    yield return RunCompletionEntries(responsePlayed);
                    completionTriggered = true;
                }
            }
        }

        yield return RunOutro();
    }

    private IEnumerator RunEntry(FinaleDialogueEntry entry)
    {
        if (entry == null || !entry.Enabled)
            yield break;

        yield return WaitWhilePauseMenuOpen();

        if (entry.DelayBefore > 0f)
            yield return WaitRealtime(entry.DelayBefore);

        string displayedText = string.Empty;

        switch (entry.InputMode)
        {
            case FinaleInputMode.ScriptedInput:
            {
                yield return ResolveLine(entry.Line, value => displayedText = value);

                bool submitted = false;
                dialogueUI.BeginScriptedInput(displayedText, () => submitted = true);
                while (!submitted)
                    yield return null;
                break;
            }

            case FinaleInputMode.FreeInput:
            {
                string submittedText = null;
                dialogueUI.BeginFreeInput(value => submittedText = value);
                while (submittedText == null)
                    yield return null;

                displayedText = submittedText;
                if (entry.CountTowardCompletion)
                {
                    validSubmissionCount++;
                    totalCharacterCount += CountTextElements(submittedText);
                }
                break;
            }

            default:
                yield return ResolveLine(entry.Line, value => displayedText = value);
                break;
        }

        if (!string.IsNullOrEmpty(displayedText))
        {
            if (entry.PresentationMode == FinalePresentationMode.Typewriter)
            {
                yield return dialogueUI.ShowSubtitleTyped(
                    entry.Speaker,
                    displayedText,
                    entry.CharacterInterval,
                    entry.SubtitleLifetime);
            }
            else
            {
                dialogueUI.ShowSubtitle(entry.Speaker, displayedText, entry.SubtitleLifetime);
            }
        }

        if (entry.HoldAfter > 0f)
            yield return WaitRealtime(entry.HoldAfter);
    }

    private IEnumerator RunSubmissionEntries(Action<bool> completed)
    {
        bool responsePlayed = false;

        for (int i = 0; i < conversation.DialogueEntries.Count; i++)
        {
            FinaleDialogueEntry entry = conversation.DialogueEntries[i];
            if (entry == null
                || !entry.Enabled
                || entry.Execution != FinaleEntryExecution.OnSubmission
                || entry.SubmissionIndex != validSubmissionCount)
            {
                continue;
            }

            responsePlayed = true;
            yield return RunEntry(entry);
        }

        completed?.Invoke(responsePlayed);
    }

    private IEnumerator RunCompletionEntries(bool responsePlayed)
    {
        for (int i = 0; i < conversation.DialogueEntries.Count; i++)
        {
            FinaleDialogueEntry entry = conversation.DialogueEntries[i];
            if (entry == null || !entry.Enabled || entry.Execution != FinaleEntryExecution.OnCompletion)
                continue;

            if (entry.CompletionPlayback == FinaleCompletionPlayback.OnlyWhenNoSubmissionResponse
                && responsePlayed)
            {
                continue;
            }

            yield return RunEntry(entry);
        }
    }

    private IEnumerator RunOutro()
    {
        yield return WaitWhilePauseMenuOpen();

        state = FinaleState.Outro;
        dialogueUI.EndInput();

        if (limitedLookController != null)
            limitedLookController.SetInputEnabled(false);

        string targetScene = ResolveExitScene();
        if (string.IsNullOrEmpty(targetScene))
        {
            Debug.LogError("Finale exit scene is invalid and no valid fallback scene is configured.", this);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            state = FinaleState.Completed;
            yield break;
        }

        sceneTransitionStarted = true;
        yield return FadeTo(1f, conversation.BlackoutDuration);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        state = FinaleState.Completed;
        SceneManager.LoadScene(targetScene);
    }

    private bool HasReachedCompletion()
    {
        return validSubmissionCount >= conversation.MinimumSubmissionCount
            && totalCharacterCount >= conversation.MinimumTotalCharacterCount;
    }

    private string ResolveExitScene()
    {
        string configured = exitSceneName != null ? exitSceneName.Trim() : string.Empty;
        if (!string.IsNullOrEmpty(configured) && Application.CanStreamedLevelBeLoaded(configured))
            return configured;

        string fallback = fallbackExitSceneName != null ? fallbackExitSceneName.Trim() : string.Empty;
        if (!string.IsNullOrEmpty(fallback) && Application.CanStreamedLevelBeLoaded(fallback))
        {
            Debug.LogWarning(
                $"Finale exit scene '{configured}' is unavailable. Falling back to '{fallback}'.",
                this);
            return fallback;
        }

        return string.Empty;
    }

    private IEnumerator ResolveLine(FinaleLocalizedLine line, Action<string> completed)
    {
        if (line == null)
        {
            completed?.Invoke(string.Empty);
            yield break;
        }

        LocalizedString localized = line.LocalizedText;
        if (localized == null || localized.IsEmpty)
        {
            completed?.Invoke(line.FallbackKorean);
            yield break;
        }

        AsyncOperationHandle<string> operation;
        try
        {
            operation = localized.GetLocalizedStringAsync();
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Failed to start finale localization lookup: {exception.Message}", this);
            completed?.Invoke(line.FallbackKorean);
            yield break;
        }

        if (!operation.IsDone)
            yield return operation;

        yield return WaitWhilePauseMenuOpen();

        string resolved = operation.Status == AsyncOperationStatus.Succeeded
            ? operation.Result
            : string.Empty;
        completed?.Invoke(string.IsNullOrWhiteSpace(resolved) ? line.FallbackKorean : resolved);
    }

    private IEnumerator FadeTo(float targetAlpha, float duration)
    {
        if (dialogueUI == null || dialogueUI.FadeGroup == null)
            yield break;

        float startAlpha = dialogueUI.FadeGroup.alpha;
        if (duration <= 0f)
        {
            dialogueUI.SetFadeAlpha(targetAlpha);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += GetPresentationDeltaTime();
            float t = Mathf.Clamp01(elapsed / duration);
            t = t * t * (3f - 2f * t);
            dialogueUI.SetFadeAlpha(Mathf.Lerp(startAlpha, targetAlpha, t));
            yield return null;
        }

        dialogueUI.SetFadeAlpha(targetAlpha);
    }

    private IEnumerator WaitRealtime(float duration)
    {
        if (duration <= 0f)
            yield break;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += GetPresentationDeltaTime();
            yield return null;
        }
    }

    private IEnumerator WaitWhilePauseMenuOpen()
    {
        while (pauseMenuPaused)
            yield return null;
    }

    private float GetPresentationDeltaTime()
    {
        if (pauseMenuPaused)
            return 0f;

        return Mathf.Clamp(Time.unscaledDeltaTime, 0.0001f, MaximumPresentationDeltaTime);
    }

    private static int CountTextElements(string value)
    {
        if (string.IsNullOrEmpty(value))
            return 0;

        return StringInfo.ParseCombiningCharacters(value).Length;
    }
}
