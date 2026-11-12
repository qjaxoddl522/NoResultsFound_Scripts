using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

public static class DocumentUILocalization
{
    private static readonly Guid TableGuid =
        new Guid("efdbdb1b9f42235478989c816e20de51");

    public static string Get(string key, string koreanFallback)
    {
        koreanFallback ??= string.Empty;

        try
        {
            if (LocalizationSettings.HasSettings
                && LocalizationSettings.StringDatabase != null)
            {
                string localized = LocalizationSettings.StringDatabase
                    .GetLocalizedString(TableGuid, key);
                if (!string.IsNullOrWhiteSpace(localized)
                    && !string.Equals(localized, key, StringComparison.Ordinal))
                {
                    return localized;
                }
            }
        }
        catch (Exception)
        {
            // Keep document UI usable while localization is initializing.
        }

        return koreanFallback;
    }
}

public static class ProgramSubmissionStoryEvents
{
    public const string SucceededEventId = "program.submission.succeeded";
    public const string DiagramSubjectKey = "diagram";
}

public static class ProgramSubmissionFeedback
{
    public const string InsufficientEvidenceMessage = "이대로 보내기엔 근거가 부족하다";
    public const string InaccurateDiagramPersonMessage = "아직 정확하지 않은 인물이 있는 것 같아.";

    public static void ShowInsufficientEvidence(UnityEngine.Object context)
    {
        StoryMonologuePresenter presenter = ResolvePresenter(context);
        if (presenter != null)
        {
            presenter.Show(DocumentUILocalization.Get(
                "document.feedback.insufficient_evidence",
                InsufficientEvidenceMessage));
        }
    }

    public static void ShowInaccurateDiagramPerson(UnityEngine.Object context)
    {
        StoryMonologuePresenter presenter = ResolvePresenter(context);
        if (presenter != null)
        {
            presenter.Show(DocumentUILocalization.Get(
                "document.feedback.inaccurate_diagram_person",
                InaccurateDiagramPersonMessage));
        }
    }

    private static StoryMonologuePresenter ResolvePresenter(UnityEngine.Object context)
    {
        StoryMonologuePresenter presenter = StoryMonologuePresenter.Instance != null
            ? StoryMonologuePresenter.Instance
            : UnityEngine.Object.FindFirstObjectByType<StoryMonologuePresenter>(
                FindObjectsInactive.Include);

        if (presenter == null)
        {
            Debug.LogWarning(
                "Program submission feedback could not find a StoryMonologuePresenter.",
                context);
        }

        return presenter;
    }
}

[DisallowMultipleComponent]
public sealed class ProgramSubmissionModal : MonoBehaviour
{
    private static readonly int[] StageBlockTargets = { 2, 4, 7, 9, 13, 14 };
    private static readonly float[] StageBlockDelays = { 0.08f, 0.09f, 0.07f, 0.13f, 0.06f, 0.1f };
    private static readonly float[] StageHoldDurations = { 0.22f, 0.36f, 0.3f, 0.78f, 0.32f, 0.62f };

    [Header("Prefab UI")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private Button actionButton;
    [SerializeField] private TMP_Text actionLabel;
    [SerializeField] private ProgramSubmissionProgressBar progressBar;

    private Coroutine sequenceRoutine;
    private Func<string> completion;
    private Action<bool> setOwnerInteraction;
    private Action resultConfirmed;
    private bool resultVisible;
    private bool isHiding;

    public static ProgramSubmissionModal Create(
        ProgramSubmissionModal prefab,
        RectTransform host)
    {
        if (prefab == null)
        {
            Debug.LogError("Program submission modal prefab is not assigned in the inspector.");
            return null;
        }

        if (host == null)
            return null;

        ProgramSubmissionModal instance = Instantiate(prefab, host, false);
        instance.name = prefab.name;
        RectTransform rect = instance.transform as RectTransform;
        if (rect != null)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        return instance;
    }

    public void Configure(TMP_FontAsset font)
    {
        if (font == null)
            return;

        if (titleText != null)
            titleText.font = font;
        if (statusText != null)
            statusText.font = font;
        if (actionLabel != null)
            actionLabel.font = font;
    }

    public bool Begin(
        string title,
        IReadOnlyList<string> stageMessages,
        Func<string> completionCallback,
        Action<bool> interactionCallback,
        Action resultConfirmedCallback = null)
    {
        if (sequenceRoutine != null || resultVisible || !HasRequiredReferences())
            return false;

        BindConfirmationButton();
        completion = completionCallback;
        setOwnerInteraction = interactionCallback;
        resultConfirmed = resultConfirmedCallback;
        resultVisible = false;
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        titleText.text = title ?? string.Empty;
        SetProgress(0);
        SetStatus(GetStageMessage(stageMessages, 0));
        actionLabel.text = DocumentUILocalization.Get(
            "document.action.confirm",
            "확인");
        actionButton.gameObject.SetActive(false);
        setOwnerInteraction?.Invoke(false);
        sequenceRoutine = StartCoroutine(PlaySequence(stageMessages));
        return true;
    }

    public void ConfirmAndHide()
    {
        Hide(confirmResult: true);
    }

    private void OnDisable()
    {
        if (!isHiding && (sequenceRoutine != null || resultVisible))
            Hide(confirmResult: false);
    }

    private void OnDestroy()
    {
        if (actionButton != null)
            actionButton.onClick.RemoveListener(ConfirmAndHide);
    }

    private IEnumerator PlaySequence(IReadOnlyList<string> stageMessages)
    {
        for (int i = 0; i < StageBlockTargets.Length; i++)
        {
            yield return PlayStage(
                GetStageMessage(stageMessages, i),
                StageBlockTargets[i],
                StageBlockDelays[i],
                StageHoldDurations[i]);
        }

        Func<string> completionCallback = completion;
        sequenceRoutine = null;
        resultVisible = true;
        actionLabel.text = DocumentUILocalization.Get(
            "document.action.confirm",
            "확인");
        actionButton.gameObject.SetActive(true);
        actionButton.interactable = true;
        SetStatus(completionCallback != null ? completionCallback.Invoke() : string.Empty);
    }

    private IEnumerator PlayStage(string message, int targetBlockCount, float blockDelay, float holdSeconds)
    {
        SetStatus(message);

        int visibleBlocks = progressBar.VisibleBlockCount;
        int clampedTarget = Mathf.Clamp(targetBlockCount, 0, progressBar.BlockCount);
        while (visibleBlocks < clampedTarget)
        {
            visibleBlocks++;
            progressBar.SetVisibleBlockCount(visibleBlocks);
            yield return new WaitForSecondsRealtime(Mathf.Max(0.01f, blockDelay));
        }

        if (holdSeconds > 0f)
            yield return new WaitForSecondsRealtime(holdSeconds);
    }

    private void Hide(bool confirmResult)
    {
        if (isHiding)
            return;

        isHiding = true;
        if (sequenceRoutine != null)
        {
            StopCoroutine(sequenceRoutine);
            sequenceRoutine = null;
        }

        bool invokeConfirmation = confirmResult && resultVisible;
        resultVisible = false;
        Action<bool> interactionCallback = setOwnerInteraction;
        Action confirmationCallback = resultConfirmed;
        completion = null;
        setOwnerInteraction = null;
        resultConfirmed = null;
        interactionCallback?.Invoke(true);
        gameObject.SetActive(false);
        isHiding = false;

        if (invokeConfirmation)
            confirmationCallback?.Invoke();
    }

    private void BindConfirmationButton()
    {
        actionButton.onClick.RemoveListener(ConfirmAndHide);
        actionButton.onClick.AddListener(ConfirmAndHide);
    }

    private bool HasRequiredReferences()
    {
        bool valid = titleText != null
            && statusText != null
            && actionButton != null
            && actionLabel != null
            && progressBar != null
            && progressBar.BlockCount >= StageBlockTargets[StageBlockTargets.Length - 1];
        if (!valid)
            Debug.LogError("Program submission modal prefab has incomplete UI references.", this);

        return valid;
    }

    private void SetStatus(string value)
    {
        statusText.text = value ?? string.Empty;
    }

    private void SetProgress(int visibleBlockCount)
    {
        progressBar.SetVisibleBlockCount(visibleBlockCount);
    }

    private static string GetStageMessage(IReadOnlyList<string> messages, int index)
    {
        return messages != null && index >= 0 && index < messages.Count
            ? messages[index] ?? string.Empty
            : string.Empty;
    }
}
