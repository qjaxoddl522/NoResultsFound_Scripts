using System;
using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class IntroContractController : MonoBehaviour
{
    private const string LocalizationTable = "IntroContract";

#if UNITY_EDITOR
    public static Func<bool> EditorSaveAutosaveOverride { get; set; }
#endif

    [Header("Flow")]
    [SerializeField] private IntroSceneController introSceneController;
    [SerializeField] private CanvasGroup fadeCanvasGroup;
    [SerializeField, Min(0f)] private float fadeDuration = 0.4f;
    [SerializeField, Min(0.1f)]
    [Tooltip("Seconds Escape must be held to skip the signature intro.")]
    private float escapeSkipHoldDuration = 1.25f;

    [Header("Skip To Game")]
    [SerializeField] private string playgroundSceneName = "OS";
    [SerializeField] private OSProgramDefinition skipIntroChatProgram;
    [SerializeField] private ChatScenarioSO skipIntroChatScenario;
    [SerializeField] private Color skipIntroBackgroundColor = Color.black;
    [SerializeField, Min(0f)] private float skipIntroAppearDelay;
    [SerializeField, Min(0f)] private float fallbackComputerIntroBlackHoldDuration = 0.2f;

    [Header("Pages")]
    [SerializeField] private RectTransform pageViewport;
    [SerializeField] private IntroContractPageView[] pages;
    [SerializeField] private Button previousButton;
    [SerializeField] private Button nextButton;

    [Header("Entrance Animation")]
    [SerializeField, Min(0f)]
    [Tooltip("Time to wait before the contract begins moving into view.")]
    private float entranceDelay = 0.12f;
    [SerializeField, Min(0f)]
    [Tooltip("Time used to move the contract from above the screen to its resting position.")]
    private float entranceDuration = 0.7f;
    [SerializeField, Min(0f)]
    [Tooltip("How far above its resting position the contract begins.")]
    private float entranceOffsetY = 1150f;
    [SerializeField]
    [Tooltip("Motion curve used by the initial upward slide.")]
    private AnimationCurve entranceCurve =
        AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Page Turn Animation")]
    [SerializeField, Min(0f), InspectorName("Side Move Duration")]
    [Tooltip("Time used to move a sheet between the stack and its side position.")]
    private float pageTransitionDuration = 0.18f;
    [SerializeField, Min(0f), InspectorName("Center Move Duration")]
    [Tooltip("Time used to move a sheet between its side position and the center.")]
    private float pageReinsertDuration = 0.28f;
    [SerializeField, Min(1f), InspectorName("Side Distance")]
    [Tooltip("Horizontal distance the current sheet travels before moving behind the stack.")]
    private float pageSlideDistance = 440f;
    [SerializeField, InspectorName("Side Move Curve")]
    private AnimationCurve pagePullOutCurve =
        AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [SerializeField, InspectorName("Center Move Curve")]
    private AnimationCurve pageReinsertCurve =
        AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Page Turn Audio")]
    [SerializeField]
    [Tooltip("Optional sound played when advancing to the next contract page.")]
    private AudioClip nextPageSound;

    [Header("Signature")]
    [SerializeField] private TMP_Text nameLabelText;
    [SerializeField] private TMP_InputField nameInput;
    [SerializeField] private TMP_Text namePlaceholderText;
    [SerializeField, Min(1f)] private float nameInputMinimumHeight = 48f;
    [SerializeField, Min(1f)] private float nameInputMaximumHeight = 78f;
    [SerializeField, Min(0f)] private float nameInputVerticalPadding = 14f;
    [SerializeField] private IntroSignaturePad signaturePad;
    [SerializeField] private Button submitButton;
    [SerializeField] private TMP_Text submitButtonText;
    [SerializeField] private TMP_Text validationText;

    private int currentPageIndex;
    private bool isSubmitting;
    private bool isTransitioning;
    private bool isAppearing;
    private bool isSkipping;
    private bool isSanitizingNameInput;
    private RectTransform nameInputRect;
    private float escapeHeldDuration;
    private Coroutine transitionRoutine;
    private Coroutine entranceRoutine;
    private RectTransform contractRect;
    private Vector2 contractRestingPosition;
    private int validationOriginalSiblingIndex = -1;

    public int CurrentPageIndex => currentPageIndex;
    public int PageCount => pages != null ? pages.Length : 0;
    public bool IsTransitioning => isTransitioning;
    public bool IsAppearing => isAppearing;
    public bool IsOnSignaturePage =>
        PageCount > 0 && currentPageIndex == PageCount - 1;

    private void Awake()
    {
        if (!OSCursorController.HasActiveVirtualCursor)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        if (introSceneController == null)
            introSceneController = FindFirstObjectByType<IntroSceneController>();

        PrepareEntranceAnimation();

        ConfigureNameInput();
        ConfigureSignaturePad();

        if (validationText != null)
            validationOriginalSiblingIndex = validationText.transform.GetSiblingIndex();

        if (previousButton != null)
            previousButton.onClick.AddListener(PreviousPage);
        if (nextButton != null)
            nextButton.onClick.AddListener(NextPage);
        if (submitButton != null)
            submitButton.onClick.AddListener(Submit);

        currentPageIndex = 0;
        SetFade(0f, false);
        SetValidationMessage(string.Empty);
        InitializePages();
        RefreshLocalizedText();
        RefreshInteractionState();
    }

    private void Start()
    {
        if (isAppearing)
            entranceRoutine = StartCoroutine(PlayEntranceAnimation());
    }

    private void Update()
    {
        HandleEscapeSkipInput();
    }

    private void HandleEscapeSkipInput()
    {
        if (isSubmitting || isSkipping)
            return;

        if (!Input.GetKey(KeyCode.Escape))
        {
            escapeHeldDuration = 0f;
            return;
        }

        escapeHeldDuration += Time.unscaledDeltaTime;
        if (escapeHeldDuration < Mathf.Max(0.1f, escapeSkipHoldDuration))
            return;

        SkipSignatureIntro();
    }

    private void SkipSignatureIntro()
    {
        isSkipping = true;
        escapeHeldDuration = 0f;

        if (!IntroSceneController.TrySkipAllIntroToPlayground(
                playgroundSceneName,
                fallbackComputerIntroBlackHoldDuration,
                skipIntroChatProgram,
                skipIntroChatScenario,
                skipIntroBackgroundColor,
                skipIntroAppearDelay,
                this))
        {
            isSkipping = false;
        }
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;

        if (transitionRoutine != null)
        {
            StopCoroutine(transitionRoutine);
            transitionRoutine = null;
            isTransitioning = false;
            InitializePages();
        }

        if (entranceRoutine != null)
        {
            StopCoroutine(entranceRoutine);
            entranceRoutine = null;
        }

        CompleteEntranceAnimation();
    }

    private void OnDestroy()
    {
        if (signaturePad != null)
        {
            signaturePad.SignatureChanged -= HandleSignatureChanged;
            signaturePad.ExpandedStateChanged -= HandleSignatureExpandedChanged;
            signaturePad.IncompleteDoneRequested -= HandleIncompleteDoneRequested;
        }
        if (nameInput != null)
            nameInput.onValueChanged.RemoveListener(HandleNameChanged);
        if (previousButton != null)
            previousButton.onClick.RemoveListener(PreviousPage);
        if (nextButton != null)
            nextButton.onClick.RemoveListener(NextPage);
        if (submitButton != null)
            submitButton.onClick.RemoveListener(Submit);
    }

    public void NextPage()
    {
        if (!CanNavigate() || currentPageIndex >= PageCount - 1)
            return;

        StartPageTransition(currentPageIndex + 1, 1);
    }

    public void PreviousPage()
    {
        if (!CanNavigate() || currentPageIndex <= 0)
            return;

        StartPageTransition(currentPageIndex - 1, -1);
    }

    public void Submit()
    {
        if (isSubmitting || isTransitioning || isAppearing || !IsOnSignaturePage)
            return;

        string enteredName = nameInput != null ? nameInput.text : string.Empty;
        if (!PlayerIdentityRuntime.TryNormalizeName(
                enteredName,
                out string normalizedName))
        {
            string errorKey = string.IsNullOrWhiteSpace(enteredName)
                ? "intro.name_required"
                : "intro.name_invalid";
            SetValidationMessage(GetLocalizedText(errorKey));
            return;
        }

        if (signaturePad == null || !signaturePad.HasValidSignature)
        {
            SetValidationMessage(GetLocalizedText("intro.signature_required"));
            signaturePad?.OpenExpanded();
            return;
        }

        if (!PlayerIdentityRuntime.TrySetName(normalizedName))
        {
            SetValidationMessage(GetLocalizedText("intro.name_invalid"));
            return;
        }

        if (nameInput != null)
            nameInput.SetTextWithoutNotify(normalizedName);

        // Keeping the signature is optional; storage failures must not block the intro.
        PlayerIdentityRuntime.ClearSignature();
        try
        {
            string signaturePngBase64 = signaturePad.ExportPngBase64();
            if (!PlayerIdentityRuntime.TrySetSignaturePngBase64(signaturePngBase64))
                Debug.LogWarning("Continuing the intro without a saved signature.", this);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"Continuing the intro without a saved signature: {ex.Message}", this);
        }

        isSubmitting = true;
        SetValidationMessage(string.Empty);
        RefreshInteractionState();

        try
        {
            if (!TryCreateInitialAutosave())
                Debug.LogWarning("Continuing the intro without an initial autosave.", this);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"Continuing the intro without an initial autosave: {ex.Message}", this);
        }

        StartCoroutine(FadeAndContinue());
    }

    private void ConfigureSignaturePad()
    {
        if (signaturePad == null)
            return;

        signaturePad.SignatureChanged -= HandleSignatureChanged;
        signaturePad.SignatureChanged += HandleSignatureChanged;
        signaturePad.ExpandedStateChanged -= HandleSignatureExpandedChanged;
        signaturePad.ExpandedStateChanged += HandleSignatureExpandedChanged;
        signaturePad.IncompleteDoneRequested -= HandleIncompleteDoneRequested;
        signaturePad.IncompleteDoneRequested += HandleIncompleteDoneRequested;
    }

    private void ConfigureNameInput()
    {
        if (nameInput == null)
            return;

        nameInput.lineType = TMP_InputField.LineType.MultiLineNewline;
        nameInput.characterLimit = 0;
        nameInput.richText = false;
        nameInput.onValidateInput = ValidateNameCharacter;
        nameInput.onValueChanged.RemoveListener(HandleNameChanged);
        nameInput.onValueChanged.AddListener(HandleNameChanged);

        if (string.IsNullOrEmpty(nameInput.text)
            && !string.IsNullOrEmpty(PlayerIdentityRuntime.PlayerName))
        {
            nameInput.SetTextWithoutNotify(PlayerIdentityRuntime.PlayerName);
        }

        ConfigureUpwardNameInputExpansion();
        RefreshNameInputHeight();
    }

    private void HandleNameChanged(string value)
    {
        if (isSanitizingNameInput || nameInput == null)
            return;

        string sanitized = SanitizeNameInput(value);
        if (!string.Equals(value, sanitized, StringComparison.Ordinal))
        {
            isSanitizingNameInput = true;
            nameInput.SetTextWithoutNotify(sanitized);
            nameInput.caretPosition = sanitized.Length;
            isSanitizingNameInput = false;
        }

        RefreshNameInputHeight();
        SetValidationMessage(string.Empty);
        RefreshSubmitTextAlpha();
    }

    private void ConfigureUpwardNameInputExpansion()
    {
        nameInputRect = nameInput.transform as RectTransform;
        if (nameInputRect == null)
            return;

        float currentHeight = nameInputRect.rect.height;
        float bottom = nameInputRect.anchoredPosition.y
            - currentHeight * nameInputRect.pivot.y;

        Vector2 pivot = nameInputRect.pivot;
        pivot.y = 0f;
        nameInputRect.pivot = pivot;

        Vector2 anchoredPosition = nameInputRect.anchoredPosition;
        anchoredPosition.y = bottom;
        nameInputRect.anchoredPosition = anchoredPosition;

        if (nameInput.textComponent != null)
        {
            nameInput.textComponent.textWrappingMode = TextWrappingModes.Normal;
            nameInput.textComponent.alignment = TextAlignmentOptions.BottomLeft;
        }

        if (namePlaceholderText != null)
        {
            namePlaceholderText.textWrappingMode = TextWrappingModes.Normal;
            namePlaceholderText.alignment = TextAlignmentOptions.BottomLeft;
        }
    }

    private void RefreshNameInputHeight()
    {
        if (nameInputRect == null || nameInput.textComponent == null)
            return;

        float minimumHeight = Mathf.Max(1f, nameInputMinimumHeight);
        float maximumHeight = Mathf.Max(minimumHeight, nameInputMaximumHeight);
        float availableWidth = nameInput.textViewport != null
            ? Mathf.Max(1f, nameInput.textViewport.rect.width)
            : Mathf.Max(1f, nameInputRect.rect.width);
        string measuredText = string.IsNullOrEmpty(nameInput.text)
            ? "Ag"
            : nameInput.text;
        float preferredTextHeight = nameInput.textComponent
            .GetPreferredValues(measuredText, availableWidth, 0f).y;
        float targetHeight = Mathf.Clamp(
            preferredTextHeight + Mathf.Max(0f, nameInputVerticalPadding),
            minimumHeight,
            maximumHeight);

        nameInputRect.SetSizeWithCurrentAnchors(
            RectTransform.Axis.Vertical,
            targetHeight);
        nameInput.ForceLabelUpdate();
    }

    private static char ValidateNameCharacter(
        string _,
        int __,
        char addedCharacter)
    {
        return addedCharacter == '\r'
            || addedCharacter == '\n'
            || addedCharacter == '<'
            || addedCharacter == '>'
                ? '\0'
                : addedCharacter;
    }

    private static string SanitizeNameInput(string value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        StringBuilder builder = new StringBuilder(value.Length);
        for (int i = 0; i < value.Length; i++)
        {
            char character = value[i];
            if (ValidateNameCharacter(string.Empty, 0, character) != '\0')
                builder.Append(character);
        }

        return builder.ToString();
    }

    private void HandleSignatureChanged()
    {
        PlayerIdentityRuntime.ClearSignature();
        SetValidationMessage(string.Empty);
        RefreshSubmitTextAlpha();
    }

    private void HandleSignatureExpandedChanged(bool expanded)
    {
        if (!expanded)
            SetValidationMessage(string.Empty);

        RefreshInteractionState();
    }

    private void HandleIncompleteDoneRequested()
    {
        SetValidationMessage(GetLocalizedText("intro.signature_incomplete"));
        if (validationText != null)
            validationText.transform.SetAsLastSibling();
    }

    private void InitializePages()
    {
        if (pages == null)
            return;

        for (int i = 0; i < pages.Length; i++)
        {
            IntroContractPageView page = pages[i];
            if (page == null)
                continue;

            page.SetAnchoredPosition(Vector2.zero);
            page.gameObject.SetActive(i == currentPageIndex);
        }
    }

    private bool CanNavigate()
    {
        return !isSubmitting && !isTransitioning && !isAppearing && PageCount > 0;
    }

    private void PrepareEntranceAnimation()
    {
        // Only the paper stack moves into view. Navigation controls belong to
        // the stationary window root and appear after the paper has arrived.
        contractRect = pageViewport != null
            ? pageViewport
            : transform as RectTransform;
        if (contractRect == null)
            return;

        contractRestingPosition = contractRect.anchoredPosition;
        float offset = Mathf.Max(0f, entranceOffsetY);
        if (offset <= 0f)
            return;

        contractRect.anchoredPosition =
            contractRestingPosition + Vector2.up * offset;
        isAppearing = true;
    }

    private IEnumerator PlayEntranceAnimation()
    {
        float delay = Mathf.Max(0f, entranceDelay);
        float waited = 0f;
        while (waited < delay)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }

        if (contractRect == null)
        {
            CompleteEntranceAnimation();
            yield break;
        }

        Vector2 startPosition = contractRect.anchoredPosition;
        yield return AnimateEntranceSegment(
            startPosition,
            contractRestingPosition,
            entranceDuration);

        CompleteEntranceAnimation();
    }

    private IEnumerator AnimateEntranceSegment(
        Vector2 from,
        Vector2 to,
        float requestedDuration)
    {
        float duration = Mathf.Max(0f, requestedDuration);
        if (duration <= 0f)
        {
            if (contractRect != null)
                contractRect.anchoredPosition = to;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration && contractRect != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float linear = Mathf.Clamp01(elapsed / duration);
            float eased = entranceCurve != null && entranceCurve.length > 0
                ? entranceCurve.Evaluate(linear)
                : Mathf.SmoothStep(0f, 1f, linear);
            contractRect.anchoredPosition = Vector2.LerpUnclamped(
                from,
                to,
                eased);
            yield return null;
        }

        if (contractRect != null)
            contractRect.anchoredPosition = to;
    }

    private void CompleteEntranceAnimation()
    {
        if (contractRect != null)
            contractRect.anchoredPosition = contractRestingPosition;

        bool wasAppearing = isAppearing;
        isAppearing = false;
        entranceRoutine = null;
        if (wasAppearing && isActiveAndEnabled)
            RefreshInteractionState();
    }

    private void StartPageTransition(int targetPageIndex, int direction)
    {
        if (targetPageIndex < 0 || targetPageIndex >= PageCount)
            return;

        if (transitionRoutine != null)
            StopCoroutine(transitionRoutine);

        transitionRoutine = StartCoroutine(
            TransitionPage(targetPageIndex, direction));
    }

    private IEnumerator TransitionPage(int targetPageIndex, int direction)
    {
        IntroContractPageView outgoing = pages[currentPageIndex];
        IntroContractPageView incoming = pages[targetPageIndex];
        if (outgoing == null || incoming == null)
        {
            transitionRoutine = null;
            yield break;
        }

        isTransitioning = true;
        RefreshInteractionState();

        SoundManager.Instance?.PlaySfx(nextPageSound);

        float distance = Mathf.Max(1f, pageSlideDistance);
        // Both actions use the left side of the stack: NEXT sends the
        // current sheet out to the left, while PREVIOUS pulls the sheet
        // behind the stack out from the left before placing it on top.
        float signedDistance = -distance;
        Vector2 center = Vector2.zero;
        Vector2 sidePosition = new Vector2(signedDistance, 0f);

        outgoing.SetAnchoredPosition(center);
        incoming.SetAnchoredPosition(center);
        incoming.gameObject.SetActive(true);

        if (direction >= 0)
        {
            // NEXT: pull the current sheet aside, place it at the back, and
            // slide it underneath the newly revealed sheet.
            incoming.transform.SetAsLastSibling();
            outgoing.transform.SetAsLastSibling();
            yield return AnimatePagePosition(
                outgoing,
                center,
                sidePosition,
                pageTransitionDuration,
                pagePullOutCurve);

            outgoing.transform.SetAsFirstSibling();
            incoming.transform.SetAsLastSibling();
            yield return AnimatePagePosition(
                outgoing,
                sidePosition,
                center,
                pageReinsertDuration,
                pageReinsertCurve);
        }
        else
        {
            // PREVIOUS: pull the target sheet out from behind the current
            // sheet, place it on top, and slide it back over the stack.
            incoming.transform.SetAsFirstSibling();
            outgoing.transform.SetAsLastSibling();
            yield return AnimatePagePosition(
                incoming,
                center,
                sidePosition,
                pageTransitionDuration,
                pagePullOutCurve);

            outgoing.transform.SetAsFirstSibling();
            incoming.transform.SetAsLastSibling();
            yield return AnimatePagePosition(
                incoming,
                sidePosition,
                center,
                pageReinsertDuration,
                pageReinsertCurve);
        }

        outgoing.gameObject.SetActive(false);
        outgoing.SetAnchoredPosition(center);
        incoming.SetAnchoredPosition(center);
        currentPageIndex = targetPageIndex;
        isTransitioning = false;
        transitionRoutine = null;
        RefreshInteractionState();

    }

    private static IEnumerator AnimatePagePosition(
        IntroContractPageView page,
        Vector2 from,
        Vector2 to,
        float duration,
        AnimationCurve curve)
    {
        float safeDuration = Mathf.Max(0f, duration);
        if (safeDuration <= 0f)
        {
            page.SetAnchoredPosition(to);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < safeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float linear = Mathf.Clamp01(elapsed / safeDuration);
            float eased = curve != null && curve.length > 0
                ? curve.Evaluate(linear)
                : Mathf.SmoothStep(0f, 1f, linear);
            page.SetAnchoredPosition(Vector2.LerpUnclamped(from, to, eased));
            yield return null;
        }

        page.SetAnchoredPosition(to);
    }

    private static bool TryCreateInitialAutosave()
    {
#if UNITY_EDITOR
        if (EditorSaveAutosaveOverride != null)
            return EditorSaveAutosaveOverride();
#endif

        return GameSaveService.SaveAutosave();
    }

    private IEnumerator FadeAndContinue()
    {
        if (fadeCanvasGroup != null)
        {
            fadeCanvasGroup.gameObject.SetActive(true);
            fadeCanvasGroup.blocksRaycasts = true;
            fadeCanvasGroup.interactable = true;

            float duration = Mathf.Max(0f, fadeDuration);
            if (duration <= 0f)
            {
                fadeCanvasGroup.alpha = 1f;
            }
            else
            {
                float elapsed = 0f;
                while (elapsed < duration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    fadeCanvasGroup.alpha = Mathf.Clamp01(elapsed / duration);
                    yield return null;
                }

                fadeCanvasGroup.alpha = 1f;
            }
        }

        if (introSceneController == null)
            introSceneController = FindFirstObjectByType<IntroSceneController>();

        if (introSceneController == null)
        {
            isSubmitting = false;
            SetFade(0f, false);
            SetValidationMessage(GetLocalizedText("intro.continue_failed"));
            RefreshInteractionState();
            yield break;
        }

        introSceneController.CompleteIntro();
    }

    private void RefreshInteractionState()
    {
        bool baseInteractionEnabled =
            !isSubmitting && !isTransitioning && !isAppearing;
        bool hasPages = PageCount > 0;
        bool signatureExpanded = signaturePad != null && signaturePad.IsExpanded;
        bool navigationEnabled = baseInteractionEnabled && !signatureExpanded;

        if (previousButton != null)
        {
            previousButton.gameObject.SetActive(
                !isAppearing && hasPages && currentPageIndex > 0);
            previousButton.interactable = navigationEnabled && currentPageIndex > 0;
        }

        if (nextButton != null)
        {
            nextButton.gameObject.SetActive(
                !isAppearing &&
                hasPages &&
                currentPageIndex < PageCount - 1);
            nextButton.interactable =
                navigationEnabled && currentPageIndex < PageCount - 1;
        }

        bool signatureEnabled = baseInteractionEnabled && IsOnSignaturePage;
        if (nameInput != null)
            nameInput.interactable = signatureEnabled && !signatureExpanded;
        if (signaturePad != null)
            signaturePad.SetInteractable(signatureEnabled);
        if (submitButton != null)
            submitButton.interactable = signatureEnabled && !signatureExpanded;

        RefreshSubmitTextAlpha();
    }

    private void RefreshSubmitTextAlpha()
    {
        if (submitButtonText == null)
            return;

        Color color = submitButtonText.color;
        bool hasValidName = nameInput != null
            && PlayerIdentityRuntime.TryNormalizeName(nameInput.text, out _);
        color.a = hasValidName
            && signaturePad != null
            && signaturePad.HasValidSignature
            ? 1f
            : signaturePad != null
                ? signaturePad.IncompleteActionTextAlpha
                : 1f;
        submitButtonText.color = color;
    }

    private void SetFade(float alpha, bool blocksRaycasts)
    {
        if (fadeCanvasGroup == null)
            return;

        fadeCanvasGroup.alpha = Mathf.Clamp01(alpha);
        fadeCanvasGroup.blocksRaycasts = blocksRaycasts;
        fadeCanvasGroup.interactable = blocksRaycasts;
    }

    private void HandleSelectedLocaleChanged(Locale _)
    {
        RefreshLocalizedText();
    }

    private void RefreshLocalizedText()
    {
        if (pages != null)
        {
            for (int i = 0; i < pages.Length; i++)
            {
                IntroContractPageView page = pages[i];
                if (page == null)
                    continue;

                page.SetInstituteName(GetLocalizedText("intro.institute_name"));
                page.SetInstituteAcronym(GetLocalizedText("intro.institute_acronym"));
                page.SetCollectionText(GetLocalizedText($"intro.page{i + 1}.collection"));
                page.SetTitle(GetLocalizedText($"intro.page{i + 1}.title"));
                page.SetBody(GetLocalizedText($"intro.page{i + 1}.body"));
                page.SetPageNumber($"{i + 1} / {pages.Length}");
            }
        }

        SetText(nameLabelText, "intro.name_label");
        SetText(namePlaceholderText, "intro.name_placeholder");
        signaturePad?.SetLocalizedText(
            GetLocalizedText("intro.signature_prompt"),
            GetLocalizedText("intro.signature_clear"),
            GetLocalizedText("intro.signature_done"));
        SetText(submitButtonText, "intro.sign_submit");

        if (validationText != null && !string.IsNullOrEmpty(validationText.text))
        {
            string key = ResolveValidationKey(validationText.text);
            if (!string.IsNullOrEmpty(key))
                SetValidationMessage(GetLocalizedText(key));
        }
    }

    private static string ResolveValidationKey(string currentText)
    {
        string[] keys =
        {
            "intro.name_required",
            "intro.name_invalid",
            "intro.signature_required",
            "intro.signature_incomplete",
            "intro.save_failed",
            "intro.continue_failed"
        };

        for (int i = 0; i < keys.Length; i++)
        {
            string key = keys[i];
            if (string.Equals(currentText, GetKoreanFallback(key), StringComparison.Ordinal) ||
                string.Equals(currentText, GetEnglishFallback(key), StringComparison.Ordinal))
            {
                return key;
            }
        }

        return string.Empty;
    }

    private static void SetText(TMP_Text target, string key)
    {
        if (target != null)
            target.text = GetLocalizedText(key);
    }

    private void SetValidationMessage(string message)
    {
        if (validationText != null)
        {
            validationText.text = message ?? string.Empty;
            if (string.IsNullOrEmpty(validationText.text))
                RestoreValidationSiblingOrder();
        }
    }

    private void RestoreValidationSiblingOrder()
    {
        if (validationText == null || validationOriginalSiblingIndex < 0)
            return;

        Transform parent = validationText.transform.parent;
        int maximumIndex = parent != null ? parent.childCount - 1 : 0;
        validationText.transform.SetSiblingIndex(
            Mathf.Clamp(validationOriginalSiblingIndex, 0, maximumIndex));
    }

    private static string GetLocalizedText(string key)
    {
        try
        {
            if (LocalizationSettings.HasSettings &&
                LocalizationSettings.StringDatabase != null)
            {
                string localized = LocalizationSettings.StringDatabase.GetLocalizedString(
                    LocalizationTable,
                    key);
                if (!string.IsNullOrWhiteSpace(localized) &&
                    !string.Equals(localized, key, StringComparison.Ordinal))
                {
                    return localized;
                }
            }
        }
        catch (Exception)
        {
            // Korean fallbacks keep direct scene previews usable before the
            // localization system has finished initializing.
        }

        return GetKoreanFallback(key);
    }

    private static string GetKoreanFallback(string key)
    {
        switch (key)
        {
            case "intro.institute_name":
                return "국립종교기록연구원";
            case "intro.institute_acronym":
                return "NIRA";
            case "intro.page1.collection":
                return string.Empty;
            case "intro.page1.title":
                return "아홉개의 문어다리교\n기록물 정리·기술 업무 위촉계약서";
            case "intro.page1.body":
                return string.Empty;
            case "intro.page2.collection":
            case "intro.page3.collection":
            case "intro.page4.collection":
                return string.Empty;
            case "intro.page2.title":
                return "위촉 목적 및 업무 대상";
            case "intro.page2.body":
                return "국립종교기록연구원은 아홉개의 문어다리교와 관련된 기록물을 장기간 보존하고 체계적으로 관리하기 위해 기록물 정리·기술 담당자를 위촉한다.\n\n\n" +
                    "가. 위촉 직무: 기록물 정리·기술 담당자\n\n" +
                    "나. 대상 기록: 아홉개의 문어다리교 관련 기록물\n\n" +
                    "다. 기록 유형: 교단 내부 문서, 연구 자료, 온라인 커뮤니티 기록, 이미지·음향 자료 및 기타 이관된 기록물\n\n" +
                    "라. 업무 환경: 연구원이 제공하는 전용 디지털 기록 단말\n\n\n\n" +
                    "계약자는 연구원이 허용한 범위 안에서만 지정된 기록물을 열람하고 취급하여야 한다.";
            case "intro.page3.title":
                return "업무 수행 및 보안 준수 사항";
            case "intro.page3.body":
                return "1. 지정 기록물의 배열·기술 및 색인을 작성한다.\n\n" +
                    "2. 디지털 기록 데이터베이스를 검색하고 문서에 등장하는 키워드·인물·사건을 자료 간 교차검증한다.\n\n" +
                    "3. 확인된 사실과 추정을 구분하고 조사 결과를 연구원이 지정한 보고서 형식으로 제출한다.\n\n" +
                    "4. 업무 중 확인한 개인정보 및 비공개 정보를 외부에 공개하지 않는다.\n\n" +
                    "5. 원본 기록물을 무단 반출·복제·변조·훼손하거나 접근 권한을 타인과 공유하지 않는다.\n\n" +
                    "6. 기록의 누락·오류 또는 훼손이 확인된 경우 즉시 연구원에 보고한다.\n\n" +
                    "※ 기록 정리에는 <b>최소 처리 원칙</b>을 적용한다. 자료를 이용하는 데 필요한 최소한의 정리만 수행하고, 과도한 분류나 수정을 피한다.";
            case "intro.page4.title":
                return "계약 확인 및 전자서명";
            case "intro.page4.body":
                return "본인은 본 계약서에 기재된 위촉 목적, 업무 범위 및 보안 준수 사항을 모두 확인하였다.\n\n" +
                    "본인은 지정 컬렉션을 성실히 정리·기술하고, 기록을 통해 확인한 사실에 근거하여 조사 보고서를 작성할 것에 동의한다. 또한 연구원의 승인 없이 기록물 또는 업무 중 취득한 정보를 외부에 공개하거나 이용하지 않는다.\n\n" +
                    "아래에 직접 작성한 서명은 본 계약에 대한 전자서명과 동일한 효력을 가지며, ‘서명 및 제출’을 선택하는 즉시 위촉 조건에 동의한 것으로 본다.";
            case "intro.name_label":
                return "계약자 성명";
            case "intro.name_placeholder":
                return "이름을 입력하십시오";
            case "intro.sign_submit":
                return "서명 및 제출";
            case "intro.signature_prompt":
                return "\uC11C\uBA85\uD574 \uC8FC\uC138\uC694.";
            case "intro.signature_clear":
                return "\uB2E4\uC2DC \uC11C\uBA85";
            case "intro.signature_done":
                return "\uC644\uB8CC";
            case "intro.signature_required":
                return "\uC11C\uBA85\uC744 \uC785\uB825\uD574 \uC8FC\uC138\uC694.";
            case "intro.signature_incomplete":
                return "\uC11C\uBA85\uC744 \uB354 \uC791\uC131\uD574\uC57C \uD568.";
            case "intro.name_required":
                return "계약자 성명을 입력해 주십시오.";
            case "intro.name_invalid":
                return "이름은 1~16자로 입력하고 <, > 및 줄바꿈은 사용할 수 없습니다.";
            case "intro.save_failed":
                return "저장에 실패했습니다. 다시 제출해 주십시오.";
            case "intro.continue_failed":
                return "게임을 시작할 수 없습니다. 다시 제출해 주십시오.";
            default:
                return key;
        }
    }

    private static string GetEnglishFallback(string key)
    {
        switch (key)
        {
            case "intro.institute_name":
                return "National Institute of Religious Archives";
            case "intro.institute_acronym":
                return "NIRA";
            case "intro.page1.collection":
                return string.Empty;
            case "intro.page1.title":
                return "NineTentaclism\nRecords Arrangement and Description Appointment Agreement";
            case "intro.page1.body":
            case "intro.page2.collection":
            case "intro.page3.collection":
            case "intro.page4.collection":
                return string.Empty;
            case "intro.page2.title":
                return "Purpose of Appointment and Assigned Records";
            case "intro.page2.body":
                return "The National Institute of Religious Archives appoints a records arrangement and description officer to preserve and systematically manage records related to NineTentaclism.\n\n\n" +
                    "a. Position: Records Arrangement and Description Officer\n\n" +
                    "b. Assigned Records: Records related to NineTentaclism\n\n" +
                    "c. Record Types: Internal documents, research materials, online community records, images, audio, and other transferred records\n\n" +
                    "d. Work Environment: A dedicated digital records terminal provided by NIRA\n\n\n\n" +
                    "The contractor shall access and handle designated records only within the authority granted by NIRA.";
            case "intro.page3.title":
                return "Work Procedures and Security Requirements";
            case "intro.page3.body":
                return "1. Arrange, describe, and index the designated records.\n\n" +
                    "2. Search the digital records database and cross-reference keywords, people, and events found in documents against other materials.\n\n" +
                    "3. Separate verified facts from assumptions and submit findings in the report format specified by NIRA.\n\n" +
                    "4. Do not disclose personal or restricted information discovered during the work.\n\n" +
                    "5. Do not remove, copy, alter, damage, or share access to original records without authorization.\n\n" +
                    "6. Report missing, incorrect, or damaged records to NIRA immediately.\n\n" +
                    "※ Apply the <b>minimal processing principle</b> when organizing records. Perform only the organization necessary to make the materials usable, and avoid excessive classification or alteration.";
            case "intro.page4.title":
                return "Acknowledgement and Electronic Signature";
            case "intro.page4.body":
                return "I acknowledge the purpose of this appointment, the assigned scope of work, and all security requirements stated in this agreement.\n\n" +
                    "I agree to arrange and describe the assigned collection faithfully and to prepare investigation reports based only on facts verified through the records. I shall not disclose or use any record or information obtained during the work without authorization from NIRA.\n\n" +
                    "The signature written below has the same effect as an electronic signature. Selecting “Sign and Submit” confirms my acceptance of these terms.";
            case "intro.name_label":
                return "Contractor Name";
            case "intro.name_placeholder":
                return "Enter your name";
            case "intro.sign_submit":
                return "Sign and Submit";
            case "intro.signature_prompt":
                return "Please sign here.";
            case "intro.signature_clear":
                return "Clear Signature";
            case "intro.signature_done":
                return "Done";
            case "intro.signature_required":
                return "Please provide your signature.";
            case "intro.signature_incomplete":
                return "Please add a little more to your signature.";
            case "intro.name_required":
                return "Enter the contractor's name.";
            case "intro.name_invalid":
                return "Enter 1–16 characters. Line breaks, <, and > are not allowed.";
            case "intro.save_failed":
                return "The save failed. Please submit again.";
            case "intro.continue_failed":
                return "The game could not be started. Please submit again.";
            default:
                return key;
        }
    }
}
