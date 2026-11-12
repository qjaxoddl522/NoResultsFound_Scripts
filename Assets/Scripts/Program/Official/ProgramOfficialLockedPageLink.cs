using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.Serialization;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class ProgramOfficialLockedPageLink : MonoBehaviour
{
    private const int RequiredPasswordLength = 4;
    private const string LocalizationTableName = "NineoctoOfficial";
    private const string IncorrectPasswordKey = "locked.password.error.incorrect";
    private const string PasswordRequiredKey = "locked.password.error.required";
    private const string InvalidPasswordFormatKey = "locked.password.error.format";

    [SerializeField] private string targetPageId = string.Empty;
    [SerializeField] private string password = "6060";
    [SerializeField] private ProgramOfficialController controller = null;
    [SerializeField] private GameObject popupRoot = null;
    [SerializeField] private TMP_InputField passwordInput = null;
    [SerializeField] private TMP_Text errorText = null;
    [SerializeField] private Button confirmButton = null;
    [SerializeField] private Button cancelButton = null;
    [SerializeField] private Button closeButton = null;
    [SerializeField] private Button backgroundButton = null;
    [SerializeField] private string popupObjectName = "LockedArticlePasswordPopup";
    [SerializeField] private Color passwordErrorColor = new Color(0.9f, 0.08f, 0.05f, 1f);
    [SerializeField] private string banEndingSignalId = "ending_nineocto_ban";
    [SerializeField, TextArea(3, 5)] private string banNoticeText =
        "당신은 영구 밴 당하셨습니다.\n이유 : 멍청함.\n이의신청은 받지 않습니다.";
    [FormerlySerializedAs("banEyeSprite")]
    [SerializeField] private Sprite unlockFailedImageSprite = null;
    [FormerlySerializedAs("banEyeCount")]
    [SerializeField, Min(0)] private int unlockFailedImageCount = 52;
    [FormerlySerializedAs("banEyeSizeRange")]
    [SerializeField] private Vector2 unlockFailedImageSizeRange = new Vector2(72f, 150f);
    [FormerlySerializedAs("banEyeRotationRange")]
    [SerializeField] private Vector2 unlockFailedImageRotationRange = new Vector2(-18f, 18f);
    [FormerlySerializedAs("banEyeSpawnStartDelay")]
    [SerializeField, Min(0f)] private float unlockFailedImageSpawnStartDelay = 0.18f;
    [FormerlySerializedAs("banEyeSpawnEndDelay")]
    [SerializeField, Min(0f)] private float unlockFailedImageSpawnEndDelay = 0.018f;
    [FormerlySerializedAs("banEyeSpawnAcceleration")]
    [SerializeField, Min(0.1f)] private float unlockFailedImageSpawnAcceleration = 2.4f;
    [SerializeField] private Color unlockFailedBlackoutColor = Color.black;
    [SerializeField, Min(0f)] private float banEndingSignalDelay = 3f;

    private Button button;
    private Coroutine focusCoroutine;
    private TMPPinSlotDisplay pinSlotDisplay;
    private int lastPasswordAttemptFrame = -1;
    private bool suppressNextEmptyPasswordSubmit;
    private bool banned;
    private bool endingRaised;
    private GameObject banNoticeOverlay;
    private GameObject banNoticePopup;
    private GameObject unlockFailedBlackout;
    private Coroutine unlockFailedImageSpawnCoroutine;
    private Coroutine banEndingSignalCoroutine;
    private Image[] unlockFailedImages = new Image[0];
    private int unlockFailedImageVisibleCount;
    private string currentErrorLocalizationKey = string.Empty;
    private string currentErrorFallback = string.Empty;

    private void Awake()
    {
        CacheReferences();
        ConfigurePopup();
        HidePopup();
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
        CacheReferences();
        ConfigurePopup();
        BindButtons();
        HidePopup();
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        UnbindButtons();
        HidePopup();
        StopBanEffects();
    }

    private void OpenPasswordPopup()
    {
        if (banned)
        {
            ShowBanNoticeOverlay();
            return;
        }

        CacheReferences();
        ConfigurePopup();

        if (popupRoot == null)
        {
            Debug.LogWarning("Locked article popup was not found. Create a LockedArticlePasswordPopup object under ProgramOfficial.", this);
            return;
        }

        popupRoot.SetActive(true);
        popupRoot.transform.SetAsLastSibling();
        suppressNextEmptyPasswordSubmit = false;
        ClearInput();
        SetError(string.Empty);
        FocusPasswordInput();
    }

    private void TryOpenPage()
    {
        if (banned)
        {
            ShowBanNoticeOverlay();
            return;
        }

        if (lastPasswordAttemptFrame == Time.frameCount)
            return;

        lastPasswordAttemptFrame = Time.frameCount;
        string enteredPassword = GetEnteredPassword();

        if (string.Equals(enteredPassword, password, System.StringComparison.Ordinal))
        {
            HidePopup();

            if (controller == null)
                controller = GetComponentInParent<ProgramOfficialController>(true);

            if (controller != null)
                controller.NavigateToPage(targetPageId);

            return;
        }

        SetLocalizedError(IncorrectPasswordKey, "비밀번호가 맞지 않습니다.");
        suppressNextEmptyPasswordSubmit = true;
        ClearInput();
        FocusPasswordInput();
    }

    private void TryOpenPageFromControls()
    {
        if (!ValidatePasswordField())
            return;

        TryOpenPage();
    }

    private bool ValidatePasswordField()
    {
        string enteredPassword = GetEnteredPassword();
        if (string.IsNullOrEmpty(enteredPassword))
        {
            if (suppressNextEmptyPasswordSubmit)
            {
                suppressNextEmptyPasswordSubmit = false;
                return false;
            }

            SetLocalizedError(PasswordRequiredKey, "4자리 숫자 비밀번호를 입력하세요.");
            FocusPasswordInput();
            return false;
        }

        suppressNextEmptyPasswordSubmit = false;
        if (IsFourDigitPin(enteredPassword))
            return true;

        SetLocalizedError(InvalidPasswordFormatKey, "비밀번호는 4자리 숫자여야 합니다.");
        FocusPasswordInput();
        return false;
    }

    private static bool IsFourDigitPin(string value)
    {
        if (string.IsNullOrEmpty(value)
            || value.Length != RequiredPasswordLength)
        {
            return false;
        }

        for (int i = 0; i < value.Length; i++)
        {
            if (value[i] < '0' || value[i] > '9')
                return false;
        }

        return true;
    }

    private string GetEnteredPassword()
    {
        return passwordInput != null
            ? passwordInput.text.Trim()
            : string.Empty;
    }

    private void ClosePopup()
    {
        HidePopup();
    }

    private void HidePopup()
    {
        suppressNextEmptyPasswordSubmit = false;

        if (popupRoot != null)
            popupRoot.SetActive(false);

        if (focusCoroutine != null)
        {
            StopCoroutine(focusCoroutine);
            focusCoroutine = null;
        }
    }

    private void BanPermanently()
    {
        banned = true;
        SetPopupInteractable(false);
        HidePopup();
        ShowBanNoticeOverlay();
    }

    private void SetPopupInteractable(bool interactable)
    {
        if (passwordInput != null)
            passwordInput.interactable = interactable;

        if (confirmButton != null)
            confirmButton.interactable = interactable;

        if (cancelButton != null)
            cancelButton.interactable = interactable;

        if (closeButton != null)
            closeButton.interactable = interactable;

        if (backgroundButton != null)
            backgroundButton.interactable = interactable;
    }

    private void ShowBanNoticeOverlay()
    {
        if (banNoticeOverlay != null)
        {
            banNoticeOverlay.SetActive(true);
            banNoticeOverlay.transform.SetAsLastSibling();
            StartUnlockFailedImageSpawn();
            return;
        }

        Transform parent = ResolvePageOverlayParent();
        banNoticeOverlay = new GameObject(
            "NineOcto Ban Notice Overlay",
            typeof(RectTransform),
            typeof(CanvasGroup),
            typeof(Image));
        banNoticeOverlay.transform.SetParent(parent, false);
        banNoticeOverlay.transform.SetAsLastSibling();

        RectTransform overlayRect = banNoticeOverlay.GetComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;

        CanvasGroup canvasGroup = banNoticeOverlay.GetComponent<CanvasGroup>();
        canvasGroup.alpha = 1f;
        canvasGroup.interactable = true;
        canvasGroup.blocksRaycasts = true;

        Image blocker = banNoticeOverlay.GetComponent<Image>();
        blocker.color = new Color(0f, 0f, 0f, 0f);
        blocker.raycastTarget = true;

        CreateUnlockFailedImageField(banNoticeOverlay.transform);
        StartUnlockFailedImageSpawn();
    }

    private void CreateUnlockFailedImageField(Transform parent)
    {
        if (unlockFailedImageSprite == null || unlockFailedImageCount <= 0)
        {
            unlockFailedImages = new Image[0];
            return;
        }

        unlockFailedImages = new Image[unlockFailedImageCount];
        unlockFailedImageVisibleCount = 0;

        for (int i = 0; i < unlockFailedImages.Length; i++)
        {
            GameObject imageObject = new GameObject($"Unlock Failed Image {i + 1}", typeof(RectTransform), typeof(Image));
            imageObject.transform.SetParent(parent, false);
            imageObject.SetActive(false);

            RectTransform imageRect = imageObject.GetComponent<RectTransform>();
            imageRect.anchorMin = new Vector2(Random.Range(0f, 1f), Random.Range(0f, 1f));
            imageRect.anchorMax = imageRect.anchorMin;
            imageRect.pivot = new Vector2(0.5f, 0.5f);
            imageRect.anchoredPosition = Vector2.zero;

            float minSize = Mathf.Min(unlockFailedImageSizeRange.x, unlockFailedImageSizeRange.y);
            float maxSize = Mathf.Max(unlockFailedImageSizeRange.x, unlockFailedImageSizeRange.y);
            float size = Random.Range(minSize, maxSize);
            imageRect.sizeDelta = new Vector2(size, size);
            imageRect.localRotation = Quaternion.Euler(
                0f,
                0f,
                Random.Range(unlockFailedImageRotationRange.x, unlockFailedImageRotationRange.y));

            Image unlockFailedImage = imageObject.GetComponent<Image>();
            unlockFailedImage.sprite = unlockFailedImageSprite;
            unlockFailedImage.preserveAspect = true;
            unlockFailedImage.raycastTarget = false;
            unlockFailedImage.color = Color.white;
            unlockFailedImages[i] = unlockFailedImage;
        }
    }

    private void CreateBanNoticePopup(Transform parent)
    {
        if (banNoticePopup != null)
        {
            banNoticePopup.SetActive(true);
            banNoticePopup.transform.SetAsLastSibling();
            return;
        }

        GameObject popupObject = new GameObject("Ban Notice Popup", typeof(RectTransform), typeof(Image));
        banNoticePopup = popupObject;
        popupObject.transform.SetParent(parent, false);
        popupObject.transform.SetAsLastSibling();

        RectTransform popupRect = popupObject.GetComponent<RectTransform>();
        popupRect.anchorMin = new Vector2(0.5f, 0.5f);
        popupRect.anchorMax = new Vector2(0.5f, 0.5f);
        popupRect.pivot = new Vector2(0.5f, 0.5f);
        popupRect.anchoredPosition = Vector2.zero;
        popupRect.sizeDelta = new Vector2(430f, 220f);

        Image popupImage = popupObject.GetComponent<Image>();
        popupImage.color = new Color(0.09f, 0.07f, 0.07f, 0.98f);
        popupImage.raycastTarget = true;

        Outline outline = popupObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.85f, 0.05f, 0.05f, 0.9f);
        outline.effectDistance = new Vector2(2f, -2f);

        GameObject titleObject = new GameObject("Title", typeof(RectTransform), typeof(Image));
        titleObject.transform.SetParent(popupObject.transform, false);

        RectTransform titleRect = titleObject.GetComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.offsetMin = new Vector2(0f, -42f);
        titleRect.offsetMax = Vector2.zero;

        Image titleImage = titleObject.GetComponent<Image>();
        titleImage.color = new Color(0.42f, 0.02f, 0.02f, 1f);
        titleImage.raycastTarget = false;

        GameObject titleTextObject = new GameObject("Title Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleTextObject.transform.SetParent(titleObject.transform, false);

        RectTransform titleTextRect = titleTextObject.GetComponent<RectTransform>();
        titleTextRect.anchorMin = Vector2.zero;
        titleTextRect.anchorMax = Vector2.one;
        titleTextRect.offsetMin = new Vector2(18f, 0f);
        titleTextRect.offsetMax = new Vector2(-18f, 0f);

        TextMeshProUGUI titleText = titleTextObject.GetComponent<TextMeshProUGUI>();
        titleText.text = "공지";
        titleText.alignment = TextAlignmentOptions.MidlineLeft;
        titleText.fontSize = 22f;
        titleText.color = Color.white;
        titleText.raycastTarget = false;
        if (controller != null)
            controller.ApplySiteFont(titleText, SiteFontRole.Bold);

        GameObject textObject = new GameObject("Ban Notice", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(popupObject.transform, false);

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(28f, 22f);
        textRect.offsetMax = new Vector2(-28f, -58f);

        TextMeshProUGUI noticeText = textObject.GetComponent<TextMeshProUGUI>();
        noticeText.text = banNoticeText;
        noticeText.alignment = TextAlignmentOptions.Center;
        noticeText.fontSize = 24f;
        noticeText.color = Color.white;
        noticeText.textWrappingMode = TextWrappingModes.Normal;
        noticeText.raycastTarget = false;
        if (controller != null)
            controller.ApplySiteFont(noticeText, SiteFontRole.Regular);
    }

    private Transform ResolvePageOverlayParent()
    {
        if (controller != null && controller.transform is RectTransform)
            return controller.transform;

        if (popupRoot != null && popupRoot.transform.parent != null)
            return popupRoot.transform.parent;

        ScrollRect scrollRect = GetComponentInParent<ScrollRect>(true);
        if (scrollRect != null)
            return scrollRect.transform;

        return transform.root;
    }

    private void StartUnlockFailedImageSpawn()
    {
        if (!isActiveAndEnabled || unlockFailedImageSpawnCoroutine != null)
            return;

        if (unlockFailedImageVisibleCount >= unlockFailedImages.Length)
        {
            ShowBanNoticeAfterUnlockFailedImages();
            return;
        }

        unlockFailedImageSpawnCoroutine = StartCoroutine(SpawnUnlockFailedImages());
    }

    private void StopBanEffects()
    {
        if (unlockFailedImageSpawnCoroutine != null)
        {
            StopCoroutine(unlockFailedImageSpawnCoroutine);
            unlockFailedImageSpawnCoroutine = null;
        }

        if (banEndingSignalCoroutine != null)
        {
            StopCoroutine(banEndingSignalCoroutine);
            banEndingSignalCoroutine = null;
        }
    }

    private IEnumerator SpawnUnlockFailedImages()
    {
        while (banNoticeOverlay != null
               && banNoticeOverlay.activeInHierarchy
               && unlockFailedImageVisibleCount < unlockFailedImages.Length)
        {
            Image unlockFailedImage = unlockFailedImages[unlockFailedImageVisibleCount];
            if (unlockFailedImage != null)
            {
                unlockFailedImage.gameObject.SetActive(true);
                unlockFailedImage.color = Color.white;
            }

            unlockFailedImageVisibleCount++;

            float progress = unlockFailedImages.Length <= 1
                ? 1f
                : Mathf.Clamp01((float)unlockFailedImageVisibleCount / (unlockFailedImages.Length - 1));
            float easedProgress = Mathf.Pow(progress, unlockFailedImageSpawnAcceleration);
            float delay = Mathf.Lerp(
                unlockFailedImageSpawnStartDelay,
                unlockFailedImageSpawnEndDelay,
                easedProgress);

            yield return new WaitForSeconds(delay);
        }

        unlockFailedImageSpawnCoroutine = null;
        ShowBanNoticeAfterUnlockFailedImages();
    }

    private void ShowBanNoticeAfterUnlockFailedImages()
    {
        if (banNoticeOverlay == null)
            return;

        ShowUnlockFailedBlackout(banNoticeOverlay.transform);
        CreateBanNoticePopup(banNoticeOverlay.transform);
        StartDelayedBanEndingSignal();
    }

    private void ShowUnlockFailedBlackout(Transform parent)
    {
        if (unlockFailedBlackout != null)
        {
            unlockFailedBlackout.SetActive(true);
            unlockFailedBlackout.transform.SetAsLastSibling();
            return;
        }

        unlockFailedBlackout = new GameObject("Unlock Failed Blackout", typeof(RectTransform), typeof(Image));
        unlockFailedBlackout.transform.SetParent(parent, false);
        unlockFailedBlackout.transform.SetAsLastSibling();

        RectTransform blackoutRect = unlockFailedBlackout.GetComponent<RectTransform>();
        blackoutRect.anchorMin = Vector2.zero;
        blackoutRect.anchorMax = Vector2.one;
        blackoutRect.offsetMin = Vector2.zero;
        blackoutRect.offsetMax = Vector2.zero;

        Image blackoutImage = unlockFailedBlackout.GetComponent<Image>();
        blackoutImage.color = unlockFailedBlackoutColor;
        blackoutImage.raycastTarget = true;
    }

    private void StartDelayedBanEndingSignal()
    {
        if (endingRaised || banEndingSignalCoroutine != null)
            return;

        banEndingSignalCoroutine = StartCoroutine(RaiseBanEndingSignalAfterDelay());
    }

    private IEnumerator RaiseBanEndingSignalAfterDelay()
    {
        yield return new WaitForSeconds(banEndingSignalDelay);
        banEndingSignalCoroutine = null;
        RaiseBanEndingSignal();
    }

    private void RaiseBanEndingSignal()
    {
        if (endingRaised || string.IsNullOrWhiteSpace(banEndingSignalId))
            return;

        endingRaised = true;
        EndingSignalBus.Raise(banEndingSignalId);
    }

    private void ClearInput()
    {
        if (passwordInput == null)
            return;

        passwordInput.SetTextWithoutNotify(string.Empty);
        passwordInput.ForceLabelUpdate();
    }

    private void SetError(string message)
    {
        currentErrorLocalizationKey = string.Empty;
        currentErrorFallback = string.Empty;
        ApplyError(message);
    }

    private void SetLocalizedError(string key, string fallback)
    {
        currentErrorLocalizationKey = key ?? string.Empty;
        currentErrorFallback = fallback ?? string.Empty;
        ApplyError(ResolveLocalizedError(currentErrorLocalizationKey, currentErrorFallback));
    }

    private void ApplyError(string message)
    {
        if (errorText == null)
            return;

        errorText.text = message ?? string.Empty;

        if (!string.IsNullOrEmpty(message))
            errorText.color = passwordErrorColor;
    }

    private static string ResolveLocalizedError(string key, string fallback)
    {
        if (string.IsNullOrWhiteSpace(key))
            return fallback ?? string.Empty;

        try
        {
            if (!LocalizationSettings.HasSettings
                || LocalizationSettings.StringDatabase == null
                || !LocalizationSettings.InitializationOperation.IsDone
                || LocalizationSettings.SelectedLocale == null)
            {
                return fallback ?? string.Empty;
            }

            var result = LocalizationSettings.StringDatabase.GetTableEntry(
                LocalizationTableName,
                key,
                LocalizationSettings.SelectedLocale,
                FallbackBehavior.DontUseFallback);
            StringTableEntry entry = result.Entry;
            if (entry == null || string.IsNullOrWhiteSpace(entry.LocalizedValue))
                return fallback ?? string.Empty;

            string localized = entry.GetLocalizedString();
            return string.IsNullOrWhiteSpace(localized) ? fallback ?? string.Empty : localized;
        }
        catch
        {
            return fallback ?? string.Empty;
        }
    }

    private void HandleSelectedLocaleChanged(Locale _)
    {
        if (string.IsNullOrWhiteSpace(currentErrorLocalizationKey))
            return;

        ApplyError(ResolveLocalizedError(currentErrorLocalizationKey, currentErrorFallback));
    }

    private void FocusPasswordInput()
    {
        if (passwordInput == null || !isActiveAndEnabled)
            return;

        if (focusCoroutine != null)
            StopCoroutine(focusCoroutine);

        focusCoroutine = StartCoroutine(FocusPasswordInputNextFrame());
    }

    private IEnumerator FocusPasswordInputNextFrame()
    {
        yield return null;

        if (passwordInput != null && popupRoot != null && popupRoot.activeInHierarchy)
        {
            passwordInput.ActivateInputField();
            int textLength = passwordInput.text != null ? passwordInput.text.Length : 0;
            passwordInput.caretPosition = textLength;
            passwordInput.selectionAnchorPosition = textLength;
            passwordInput.selectionFocusPosition = textLength;
        }

        focusCoroutine = null;
    }

    private void CacheReferences()
    {
        if (button == null)
            button = GetComponent<Button>();

        if (controller == null)
            controller = GetComponentInParent<ProgramOfficialController>(true);

        if (popupRoot == null)
            popupRoot = FindPopupRoot();

        if (popupRoot == null)
            return;

        if (passwordInput == null)
            passwordInput = FindInPopup<TMP_InputField>("PasswordInput", "Input_Password");

        if (errorText == null)
            errorText = FindTextInPopup("ErrorText", "Text_Error", "LoginErrorText");

        if (confirmButton == null)
            confirmButton = FindButtonInPopup("ConfirmButton", "Btn_Confirm", "Btn_Login");

        if (cancelButton == null)
            cancelButton = FindButtonInPopup("CancelButton", "Btn_Cancel");

        if (closeButton == null)
            closeButton = FindButtonInPopup("CloseButton", "Btn_Close", "X");

        if (backgroundButton == null)
            backgroundButton = popupRoot.GetComponent<Button>();
    }

    private void ConfigurePopup()
    {
        if (passwordInput != null)
        {
            passwordInput.contentType = TMP_InputField.ContentType.Pin;
            passwordInput.characterLimit = RequiredPasswordLength;
            passwordInput.lineType = TMP_InputField.LineType.SingleLine;
            passwordInput.richText = false;
            passwordInput.caretWidth = 0;
            pinSlotDisplay ??= passwordInput.GetComponent<TMPPinSlotDisplay>();
            pinSlotDisplay ??= passwordInput.gameObject.AddComponent<TMPPinSlotDisplay>();
            pinSlotDisplay.Configure(RequiredPasswordLength);
            passwordInput.ForceLabelUpdate();
        }
    }

    private void BindButtons()
    {
        if (button != null)
        {
            button.onClick.RemoveListener(OpenPasswordPopup);
            button.onClick.AddListener(OpenPasswordPopup);
        }

        if (confirmButton != null)
        {
            confirmButton.onClick.RemoveListener(TryOpenPage);
            confirmButton.onClick.RemoveListener(TryOpenPageFromControls);
            confirmButton.onClick.AddListener(TryOpenPageFromControls);
        }

        if (passwordInput != null)
        {
            passwordInput.onSubmit.RemoveListener(HandlePasswordSubmit);
            passwordInput.onSubmit.AddListener(HandlePasswordSubmit);
        }

        if (cancelButton != null)
        {
            cancelButton.onClick.RemoveListener(ClosePopup);
            cancelButton.onClick.AddListener(ClosePopup);
        }

        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(ClosePopup);
            closeButton.onClick.AddListener(ClosePopup);
        }

        if (backgroundButton != null)
        {
            backgroundButton.onClick.RemoveListener(ClosePopup);
            backgroundButton.onClick.AddListener(ClosePopup);
        }
    }

    private void UnbindButtons()
    {
        if (button != null)
            button.onClick.RemoveListener(OpenPasswordPopup);

        if (confirmButton != null)
        {
            confirmButton.onClick.RemoveListener(TryOpenPage);
            confirmButton.onClick.RemoveListener(TryOpenPageFromControls);
        }

        if (passwordInput != null)
            passwordInput.onSubmit.RemoveListener(HandlePasswordSubmit);

        if (cancelButton != null)
            cancelButton.onClick.RemoveListener(ClosePopup);

        if (closeButton != null)
            closeButton.onClick.RemoveListener(ClosePopup);

        if (backgroundButton != null)
            backgroundButton.onClick.RemoveListener(ClosePopup);
    }

    private void HandlePasswordSubmit(string _)
    {
        TryOpenPageFromControls();
    }

    private GameObject FindPopupRoot()
    {
        if (controller != null)
        {
            Transform found = FindChild(controller.transform, popupObjectName);
            if (found != null)
                return found.gameObject;
        }

        ScrollRect scrollRect = GetComponentInParent<ScrollRect>(true);
        if (scrollRect != null)
        {
            Transform found = FindChild(scrollRect.transform, popupObjectName);
            if (found != null)
                return found.gameObject;
        }

        Transform root = transform.root;
        Transform rootFound = FindChild(root, popupObjectName);
        return rootFound != null ? rootFound.gameObject : null;
    }

    private TMP_Text FindTextInPopup(params string[] objectNames)
    {
        return FindInPopup<TMP_Text>(objectNames);
    }

    private Button FindButtonInPopup(params string[] objectNames)
    {
        return FindInPopup<Button>(objectNames);
    }

    private T FindInPopup<T>(params string[] objectNames) where T : Component
    {
        if (popupRoot == null)
            return null;

        for (int i = 0; i < objectNames.Length; i++)
        {
            Transform found = FindChild(popupRoot.transform, objectNames[i]);
            T component = found != null ? found.GetComponent<T>() : null;
            if (component != null)
                return component;
        }

        return popupRoot.GetComponentInChildren<T>(true);
    }

    private static Transform FindChild(Transform root, string childName)
    {
        if (root == null)
            return null;

        if (root.name == childName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform result = FindChild(root.GetChild(i), childName);
            if (result != null)
                return result;
        }

        return null;
    }
}
