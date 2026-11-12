using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class EndingChoiceSceneController : MonoBehaviour
{
    [Header("Scene Flow")]
    [SerializeField] private string titleSceneName = "TitleScene";
    [SerializeField] private string endingEpilogueSceneName = "EndingEpilogueScene";

    [Header("Choice Arrival")]
    [FormerlySerializedAs("finalChatStartDelay")]
    [SerializeField, Min(0f)] private float choiceRevealDelay = 3f;

    [Header("Choice UI")]
    [SerializeField] private GameObject choiceRoot;
    [SerializeField] private Button choiceAButton;
    [SerializeField] private Button choiceBButton;

    [Header("Result UI")]
    [SerializeField] private GameObject resultAPanel;
    [SerializeField] private GameObject resultBPanel;
    [SerializeField] private Button resultAConfirmButton;
    [SerializeField] private Button resultBConfirmButton;

    [Header("Ending Report")]
    [SerializeField] private EndingChoiceReportDataSO sealReportData;
    [SerializeField] private EndingChoiceReportDataSO disclosureReportData;
    [SerializeField] private EndingChoiceReportScreen endingReportScreen;
    [SerializeField, Min(0f)] private float reportTypingStartDelay = 3f;
    [SerializeField, Min(0f)]
    [Tooltip("Total report typing time for Korean. The start delay is not included.")]
    private float koreanReportTypingDuration = 24f;
    [SerializeField, Min(0f)]
    [Tooltip("Total report typing time for English. The start delay is not included.")]
    private float englishReportTypingDuration = 35f;
    [SerializeField, Min(0f)]
    [Tooltip("Total report typing time for Russian. The start delay is not included.")]
    private float russianReportTypingDuration = 42f;
    [SerializeField, Min(0f)]
    [Tooltip("Total report typing time for Japanese. The start delay is not included.")]
    private float japaneseReportTypingDuration = 24f;
    [SerializeField, Min(0f)]
    [Tooltip("Total report typing time for Chinese. The start delay is not included.")]
    private float chineseReportTypingDuration = 24f;
    [SerializeField, Min(0f)] private float reportSentenceEndDelay = 0.15f;
    [SerializeField, Min(0f)] private float reportParagraphDelay = 0.3f;
    [SerializeField, Min(0f)] private float reportHeadingEndDelay = 0.5f;
    [SerializeField, Min(0f)] private float completedReportHoldDuration = 5f;
    [SerializeField, Min(0f)] private float completedReportFadeOutDuration = 3f;
    [SerializeField] private Color endingBlackoutColor = Color.black;

    [Header("CRT Presentation")]
    [SerializeField] private MonitorCRTProfileSO monitorCrtProfile;
    [SerializeField] private Material monitorCrtMaterialTemplate;

    private MonitorVisualTransitionController monitorCrtPresenter;
    private Image transitionBlackout;
    private GameObject fallbackResultPanel;
    private bool choiceCommitted;
    private bool transitionStarted;
    private bool choicesRevealed;
    private bool reportCursorHidden;
    private int committedEndingNumber;

    private void Awake()
    {
        if (!OSCursorController.HasActiveVirtualCursor)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        if (choiceRoot != null)
            choiceRoot.SetActive(false);
        if (resultAPanel != null)
            resultAPanel.SetActive(false);
        if (resultBPanel != null)
            resultBPanel.SetActive(false);
        if (endingReportScreen != null)
            endingReportScreen.gameObject.SetActive(false);

        SetChoiceButtonsInteractable(false);
        SetConfirmButtonsInteractable(false);
        BindButtons();
        SetupMonitorCrtPresentation();

        if (!EndingChoiceReportHandoff.TryAdopt(
                ResolveHandoffHost(),
                choiceRoot != null ? choiceRoot.transform : null))
        {
            Debug.LogWarning(
                "EndingChoiceScene started without a FinalMotive report handoff. "
                + "Choices will still appear for direct scene testing.",
                this);
        }
    }

    private void Start()
    {
        StartCoroutine(RevealChoicesAfterDelay());
    }

    private IEnumerator RevealChoicesAfterDelay()
    {
        if (choiceRevealDelay > 0f)
            yield return WaitUnscaled(choiceRevealDelay);

        RevealChoices();
    }

    private void OnDestroy()
    {
        ReleaseReportCursorHidden();
        UnbindButtons();
        EndingChoiceReportHandoff.Release();
    }

    private void RevealChoices()
    {
        if (choicesRevealed || choiceCommitted)
            return;

        choicesRevealed = true;
        if (choiceRoot != null)
            choiceRoot.SetActive(true);
        if (choiceRoot != null)
            choiceRoot.transform.SetAsLastSibling();
        SetChoiceButtonsInteractable(true);
    }

    private RectTransform ResolveHandoffHost()
    {
        if (choiceRoot != null
            && choiceRoot.transform.parent is RectTransform choiceParent)
        {
            return choiceParent;
        }

        return transform as RectTransform;
    }

    private void BindButtons()
    {
        if (choiceAButton != null)
            choiceAButton.onClick.AddListener(ChooseA);
        if (choiceBButton != null)
            choiceBButton.onClick.AddListener(ChooseB);
        if (resultAConfirmButton != null)
            resultAConfirmButton.onClick.AddListener(ReturnToTitle);
        if (resultBConfirmButton != null)
            resultBConfirmButton.onClick.AddListener(ReturnToTitle);
    }

    private void UnbindButtons()
    {
        if (choiceAButton != null)
            choiceAButton.onClick.RemoveListener(ChooseA);
        if (choiceBButton != null)
            choiceBButton.onClick.RemoveListener(ChooseB);
        if (resultAConfirmButton != null)
            resultAConfirmButton.onClick.RemoveListener(ReturnToTitle);
        if (resultBConfirmButton != null)
            resultBConfirmButton.onClick.RemoveListener(ReturnToTitle);
    }

    public void ChooseA()
    {
        CommitChoice(8, resultAPanel, sealReportData);
    }

    public void ChooseB()
    {
        CommitChoice(9, resultBPanel, disclosureReportData);
    }

    private void CommitChoice(
        int endingNumber,
        GameObject selectedResultPanel,
        EndingChoiceReportDataSO reportData)
    {
        if (choiceCommitted)
            return;

        choiceCommitted = true;
        committedEndingNumber = endingNumber;
        SetChoiceButtonsInteractable(false);
        HideChoicePresentation();

        try
        {
            EndingCollectionStore.MarkCollected(endingNumber);
        }
        catch (Exception exception)
        {
            Debug.LogError(
                $"Failed to record ending {endingNumber}: {exception.Message}",
                this);
        }

        fallbackResultPanel = selectedResultPanel;
        StartCoroutine(PlayEndingReport(reportData));
    }

    private IEnumerator PlayEndingReport(EndingChoiceReportDataSO reportData)
    {
        if (reportData == null || endingReportScreen == null)
        {
            Debug.LogWarning(
                "Ending report data or scene UI is missing. Showing the fallback result panel.",
                this);
            ShowFallbackResult();
            yield break;
        }

        EndingChoiceReportDataSO.LocalizedDocument document =
            reportData.ResolveCurrentDocument();
        if (document == null || string.IsNullOrWhiteSpace(document.Title))
        {
            Debug.LogWarning(
                "Ending report content is empty. Showing the fallback result panel.",
                this);
            ShowFallbackResult();
            yield break;
        }

        AcquireReportCursorHidden();
        endingReportScreen.gameObject.SetActive(true);
        endingReportScreen.transform.SetAsLastSibling();
        bool started = endingReportScreen.Begin(
            document.Title,
            document.Body,
            reportTypingStartDelay,
            ResolveReportTypingDuration(),
            reportSentenceEndDelay,
            reportParagraphDelay,
            reportHeadingEndDelay,
            HandleEndingReportSequenceFinished);
        if (!started)
        {
            Debug.LogWarning(
                "Could not start the ending report playback. " +
                "Showing the fallback result panel.",
                this);
            ShowFallbackResult();
            yield break;
        }
    }

    private float ResolveReportTypingDuration()
    {
        string localeCode = LocalizationSettings.SelectedLocale?.Identifier.Code;
        if (string.Equals(localeCode, "ru", StringComparison.OrdinalIgnoreCase)
            || (localeCode != null && localeCode.StartsWith("ru-", StringComparison.OrdinalIgnoreCase)))
        {
            return russianReportTypingDuration;
        }
        if (string.Equals(localeCode, "en", StringComparison.OrdinalIgnoreCase))
            return englishReportTypingDuration;
        if (string.Equals(localeCode, "ja", StringComparison.OrdinalIgnoreCase))
            return japaneseReportTypingDuration;
        if (localeCode != null
            && localeCode.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
        {
            return chineseReportTypingDuration;
        }

        return koreanReportTypingDuration;
    }

    private void HideChoicePresentation()
    {
        if (choiceRoot != null)
            choiceRoot.SetActive(false);
        EndingChoiceReportHandoff.Release();
        if (resultAPanel != null)
            resultAPanel.SetActive(false);
        if (resultBPanel != null)
            resultBPanel.SetActive(false);
    }

    private void HandleEndingReportSequenceFinished()
    {
        if (!transitionStarted)
            StartCoroutine(HoldCompletedReportAndReturnToTitle());
    }

    private IEnumerator HoldCompletedReportAndReturnToTitle()
    {
        if (completedReportHoldDuration > 0f)
            yield return WaitUnscaled(completedReportHoldDuration);

        transitionStarted = true;
        transitionBlackout = CreateFullscreenBlackout(endingBlackoutColor, 0f);
        yield return FadeImageAlphaUnscaled(
            transitionBlackout,
            0f,
            1f,
            completedReportFadeOutDuration);
        LoadEndingEpilogueOrTitle();
    }

    private void ShowFallbackResult()
    {
        ReleaseReportCursorHidden();

        if (endingReportScreen != null)
            endingReportScreen.gameObject.SetActive(false);

        if (transitionBlackout != null)
        {
            Destroy(transitionBlackout.gameObject);
            transitionBlackout = null;
        }

        if (resultAPanel != null)
            resultAPanel.SetActive(resultAPanel == fallbackResultPanel);
        if (resultBPanel != null)
            resultBPanel.SetActive(resultBPanel == fallbackResultPanel);
        StartCoroutine(UnlockResultConfirmationNextFrame());
    }

    private Image CreateFullscreenBlackout(Color color, float alpha)
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        Transform parent = canvas != null && canvas.rootCanvas != null
            ? canvas.rootCanvas.transform
            : transform;
        GameObject blackoutObject = new GameObject(
            "EndingTransitionBlackout",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        blackoutObject.layer = parent.gameObject.layer;
        blackoutObject.transform.SetParent(parent, false);
        RectTransform rect = blackoutObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
        Image image = blackoutObject.GetComponent<Image>();
        color.a = Mathf.Clamp01(alpha);
        image.color = color;
        image.raycastTarget = true;
        blackoutObject.transform.SetAsLastSibling();
        return image;
    }

    private static void SetImageAlpha(Image image, float alpha)
    {
        if (image == null)
            return;

        Color color = image.color;
        color.a = Mathf.Clamp01(alpha);
        image.color = color;
    }

    private static IEnumerator FadeImageAlphaUnscaled(
        Image image,
        float from,
        float to,
        float duration)
    {
        if (image == null)
            yield break;

        SetImageAlpha(image, from);
        duration = Mathf.Max(0f, duration);
        if (duration <= 0f)
        {
            SetImageAlpha(image, to);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration && image != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            SetImageAlpha(image, Mathf.Lerp(from, to, t));
            yield return null;
        }

        if (image != null)
            SetImageAlpha(image, to);
    }

    private static IEnumerator WaitUnscaled(float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    private IEnumerator UnlockResultConfirmationNextFrame()
    {
        SetConfirmButtonsInteractable(false);
        yield return null;
        SetConfirmButtonsInteractable(true);
    }

    public void ReturnToTitle()
    {
        if (transitionStarted)
            return;

        transitionStarted = true;
        SetConfirmButtonsInteractable(false);
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        LoadEndingEpilogueOrTitle();
    }

    private void LoadEndingEpilogueOrTitle()
    {
        ReleaseReportCursorHidden();
        OSCursorController.HideActive();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = false;

        if (committedEndingNumber > 0
            && !string.IsNullOrWhiteSpace(endingEpilogueSceneName)
            && Application.CanStreamedLevelBeLoaded(endingEpilogueSceneName))
        {
            EndingEpilogueSelectionContext.SetEnding(committedEndingNumber);
            SceneManager.LoadScene(endingEpilogueSceneName);
            return;
        }

        if (committedEndingNumber > 0)
        {
            Debug.LogWarning(
                $"Ending epilogue scene '{endingEpilogueSceneName}' is unavailable. "
                + "Returning directly to TitleScene.",
                this);
        }

        SceneManager.LoadScene(titleSceneName);
    }

    private void AcquireReportCursorHidden()
    {
        if (reportCursorHidden)
            return;

        reportCursorHidden = true;
        OSCursorController.PushCursorHiddenOverride();
    }

    private void ReleaseReportCursorHidden()
    {
        if (!reportCursorHidden)
            return;

        reportCursorHidden = false;
        OSCursorController.PopCursorHiddenOverride();
    }

    private void SetChoiceButtonsInteractable(bool value)
    {
        if (choiceAButton != null)
            choiceAButton.interactable = value;
        if (choiceBButton != null)
            choiceBButton.interactable = value;
    }

    private void SetConfirmButtonsInteractable(bool value)
    {
        if (resultAConfirmButton != null)
            resultAConfirmButton.interactable = value;
        if (resultBConfirmButton != null)
            resultBConfirmButton.interactable = value;
    }

    private void SetupMonitorCrtPresentation()
    {
        Canvas targetCanvas = GetComponentInParent<Canvas>();
        Camera targetCamera = targetCanvas != null && targetCanvas.worldCamera != null
            ? targetCanvas.worldCamera
            : Camera.main;

        if (targetCanvas == null
            || targetCamera == null
            || monitorCrtProfile == null
            || monitorCrtMaterialTemplate == null)
        {
            Debug.LogWarning(
                "Ending choice CRT presentation references are incomplete.",
                this);
            return;
        }

        GameObject presenterObject = new GameObject("Ending Choice CRT Presentation");
        presenterObject.SetActive(false);
        SceneManager.MoveGameObjectToScene(presenterObject, gameObject.scene);

        monitorCrtPresenter = presenterObject.AddComponent<MonitorVisualTransitionController>();
        bool configured = monitorCrtPresenter.ConfigureFullscreenCrtPresentation(
            targetCanvas,
            targetCamera,
            monitorCrtProfile,
            monitorCrtMaterialTemplate,
            rendererIndex: 0,
            forceScreenEffects: true);

        presenterObject.SetActive(true);
        if (configured && monitorCrtPresenter.TryUseFullscreenCameraPresentation(targetCanvas))
            return;

        Debug.LogWarning("Ending choice CRT presentation could not be initialized.", this);
        Destroy(presenterObject);
        monitorCrtPresenter = null;
    }
}
