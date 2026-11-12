using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PhotoFileViewerController : MonoBehaviour, IOSProgramWindowSaveState
{
    private const string RenameLabel = "\uC774\uB984\uC218\uC815";
    private const string DeleteButtonLabel = "\uC0AD\uC81C\uD558\uAE30";
    private const string PrintButtonLabel = "\uCD9C\uB825\uD558\uAE30";
    private const string PrintingButtonLabel = "\uCD9C\uB825\uC911";
    private const string PrintedButtonLabel = "\uCD9C\uB825\uB428";
    private const string RenameTitle = "\uC0AC\uC9C4 \uC774\uB984 \uC218\uC815";
    private const string DeleteConfirmPrompt = "\uC774 \uC0AC\uC9C4\uC744 \uC0AD\uC81C\uD560\uAE4C\uC694?";
    private const string RenamedMessage = "\uC0AC\uC9C4 \uC774\uB984\uC744 \uBCC0\uACBD\uD588\uC2B5\uB2C8\uB2E4.";
    private const string DeletedToastMessage = "\uC0AC\uC9C4\uC744 \uC0AD\uC81C\uD588\uC2B5\uB2C8\uB2E4.";

    private const string DeleteLabel = "삭제하기";
    private const string PrintLabel = "출력하기";
    private const string DeleteConfirmMessage = "이 사진을 삭제할까요?";
    private const string DeletedMessage = "사진을 삭제했습니다.";

    [SerializeField] private Image photoImage;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private Button renameButton;
    [SerializeField] private Button deleteButton;
    [SerializeField] private Button printButton;
    [SerializeField] private float zoomStep = 0.12f;
    [SerializeField] private float minZoomScale = 1f;
    [SerializeField] private float maxZoomScale = 6f;
    [SerializeField] private float panPaddingRatio = 0.1f;
    [Header("Window Fit")]
    [SerializeField] private bool resizeWindowToPhoto = true;
    [SerializeField] private Vector2 fitPadding = new Vector2(24f, 24f);
    [SerializeField] private Vector2 minimumWindowSize = new Vector2(480f, 360f);
    [SerializeField] private Vector2 maximumWindowSize = new Vector2(1200f, 900f);

    private RectTransform imageRect;
    private RectTransform viewportRect;
    private ImageViewerInteractor interactor;
    private Vector2 viewportCenter;
    private Vector2 viewportSize;
    private Vector2 baseSize;
    private float zoomScale = 1f;
    private OSPhotoFileSO shownFile;
    private bool showingRuntimeSavedPhoto;
    private string shownRuntimeSavedPhotoSourceId = string.Empty;
    private string shownRuntimeSavedPhotoFileName = string.Empty;
    private bool shownPhotoCanPrint;
    private string shownPhotoSourceId = string.Empty;
    private string shownPhotoPrintFileName = string.Empty;
    private RectTransform savedPhotoActionBar;
    public string SaveStateKey => "program.photo-file-viewer";

    private void Awake()
    {
        HideInternalTitleText();
    }

    private void OnEnable()
    {
        PrintedPhotoRuntime.Changed -= HandlePrintStateChanged;
        PrintedPhotoRuntime.Changed += HandlePrintStateChanged;
        PhotoPrintController.Changed -= HandlePrintStateChanged;
        PhotoPrintController.Changed += HandlePrintStateChanged;
    }

    private void OnDisable()
    {
        PrintedPhotoRuntime.Changed -= HandlePrintStateChanged;
        PhotoPrintController.Changed -= HandlePrintStateChanged;
    }

    public void Show(OSPhotoFileSO file)
    {
        BindDisplayName(file);
        showingRuntimeSavedPhoto = file != null && file.IsRuntimeSavedPhoto;
        shownRuntimeSavedPhotoSourceId = showingRuntimeSavedPhoto
            ? file.RuntimeSavedPhotoSourceId
            : string.Empty;
        shownRuntimeSavedPhotoFileName = showingRuntimeSavedPhoto
            ? file.RuntimeSavedPhotoFileName
            : string.Empty;
        shownPhotoCanPrint = file != null && file.CanPrint;
        shownPhotoSourceId = shownPhotoCanPrint ? file.PrintSourceId : string.Empty;
        shownPhotoPrintFileName = shownPhotoCanPrint ? file.PrintFileName : string.Empty;

        if (file == null || file.Photo == null)
        {
            Debug.LogWarning("Photo viewer could not show file because its sprite is missing.", this);
            return;
        }

        if (shownPhotoCanPrint && !file.RegisterPrintSource())
        {
            Debug.LogWarning($"Photo viewer could not register print source '{shownPhotoSourceId}'.", this);
            shownPhotoCanPrint = false;
            shownPhotoSourceId = string.Empty;
            shownPhotoPrintFileName = string.Empty;
        }

        if (photoImage == null)
            photoImage = FindPhotoImage();

        if (photoImage == null)
        {
            Debug.LogWarning("Photo viewer could not find a target Image.", this);
            return;
        }

        FitWindowToFile(file);

        photoImage.sprite = file.Photo;
        photoImage.preserveAspect = true;
        photoImage.raycastTarget = true;
        photoImage.enabled = true;

        CacheImageReferences();
        AttachInteractor();
        ResetView();
        RefreshSavedPhotoActions();
    }

    public string CaptureWindowStateJson()
    {
        return JsonUtility.ToJson(new OSFileViewerWindowSnapshot
        {
            fileId = shownFile != null ? shownFile.SaveId : string.Empty
        });
    }

    public void RestoreWindowStateJson(string json)
    {
        OSFileViewerWindowSnapshot snapshot = JsonUtility.FromJson<OSFileViewerWindowSnapshot>(json);
        OSPhotoFileSO file = snapshot != null
            ? OSFileNodeSO.FindBySaveId(snapshot.fileId) as OSPhotoFileSO
            : null;
        if (file != null)
            Show(file);
    }

    private void OnDestroy()
    {
        UnbindSavedPhotoActionButtons();
        UnbindDisplayName();

        if (interactor == null)
            return;

        interactor.Zoomed = null;
        interactor.Dragged = null;
    }

    public void FitWindowToFile(OSPhotoFileSO file)
    {
        if (!resizeWindowToPhoto || file == null || file.Photo == null)
            return;

        if (photoImage == null)
            photoImage = FindPhotoImage();

        if (photoImage == null)
            return;

        CacheImageReferences();
        ResizeWindowToFitPhotoSize(file.Photo.rect.size);
    }

    private void BindDisplayName(OSPhotoFileSO file)
    {
        UnbindDisplayName();

        shownFile = file;
        if (shownFile == null)
        {
            UpdateTitle(string.Empty);
            return;
        }

        shownFile.RegisterDisplayNameChanged(UpdateTitle);
    }

    private void UnbindDisplayName()
    {
        if (shownFile == null)
            return;

        shownFile.UnregisterDisplayNameChanged(UpdateTitle);
        shownFile = null;
    }

    private void UpdateTitle(string displayName)
    {
        HideInternalTitleText();
    }

    private void HideInternalTitleText()
    {
        if (titleText == null)
            return;

        titleText.text = string.Empty;
        titleText.gameObject.SetActive(false);
    }

    public void ZoomBy(float scrollAmount, Vector2 screenPosition)
    {
        if (imageRect == null || Mathf.Approximately(scrollAmount, 0f))
            return;

        float previousScale = zoomScale;
        zoomScale = Mathf.Clamp(
            zoomScale * Mathf.Pow(1f + zoomStep, scrollAmount),
            minZoomScale,
            maxZoomScale);

        if (Mathf.Approximately(zoomScale, previousScale))
            return;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                viewportRect,
                screenPosition,
                GetEventCamera(),
                out Vector2 cursorLocal))
        {
            float ratio = zoomScale / previousScale;
            Vector2 position = imageRect.anchoredPosition;
            imageRect.anchoredPosition = cursorLocal + (position - cursorLocal) * ratio;
        }

        SetRectSize(baseSize * zoomScale);
        ClampPan();
    }

    public void PanBy(Vector2 screenDelta)
    {
        if (imageRect == null)
            return;

        imageRect.anchoredPosition += screenDelta / GetCanvasScaleFactor();
        ClampPan();
    }

    private void ResetView()
    {
        if (photoImage == null || photoImage.sprite == null)
            return;

        Canvas.ForceUpdateCanvases();
        CacheViewportFrame();

        imageRect.anchorMin = new Vector2(0.5f, 0.5f);
        imageRect.anchorMax = new Vector2(0.5f, 0.5f);
        imageRect.pivot = new Vector2(0.5f, 0.5f);
        imageRect.anchoredPosition = viewportCenter;

        zoomScale = 1f;
        baseSize = CalculateFitSize(photoImage.sprite, viewportSize);
        SetRectSize(baseSize);
        ClampPan();
    }

    private void CacheImageReferences()
    {
        if (photoImage == null)
            return;

        imageRect = photoImage.rectTransform;

        if (viewportRect == null)
            viewportRect = imageRect.parent as RectTransform;
    }

    private void CacheViewportFrame()
    {
        if (imageRect == null)
            return;

        viewportCenter = imageRect.anchoredPosition;
        viewportSize = imageRect.rect.size;

        if (viewportSize.x <= 1f || viewportSize.y <= 1f)
        {
            RectTransform parentRect = imageRect.parent as RectTransform;
            viewportSize = parentRect != null ? parentRect.rect.size : new Vector2(480f, 480f);
            viewportCenter = Vector2.zero;
        }
    }

    private void ResizeWindowToFitPhotoSize(Vector2 photoSize)
    {
        if (photoSize.x <= 1f || photoSize.y <= 1f || viewportRect == null)
            return;

        OSProgramWindow window = GetComponentInParent<OSProgramWindow>(true);
        if (window == null)
            return;

        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(viewportRect);
        Canvas.ForceUpdateCanvases();

        Vector2 viewportSize = viewportRect.rect.size;
        Vector2 windowSize = window.RectTransform.rect.size;
        if (viewportSize.x <= 1f || viewportSize.y <= 1f)
            return;

        Vector2 missingSize = new Vector2(
            Mathf.Max(0f, photoSize.x - viewportSize.x),
            Mathf.Max(0f, photoSize.y - viewportSize.y));
        Vector2 minSize = new Vector2(
            Mathf.Max(window.MinimumSize.x, minimumWindowSize.x),
            Mathf.Max(window.MinimumSize.y, minimumWindowSize.y));
        bool needsWiderWindow = missingSize.x > 0f || windowSize.x < minSize.x;
        bool needsTallerWindow = missingSize.y > 0f || windowSize.y < minSize.y;

        if (!needsWiderWindow && !needsTallerWindow)
            return;

        Vector2 targetWindowSize = windowSize + missingSize;

        if (missingSize.x > 0f)
            targetWindowSize.x += fitPadding.x;

        if (missingSize.y > 0f)
            targetWindowSize.y += fitPadding.y;

        targetWindowSize.x = Mathf.Max(minSize.x, targetWindowSize.x);
        targetWindowSize.y = Mathf.Max(minSize.y, targetWindowSize.y);

        if (maximumWindowSize.x > 0f)
            targetWindowSize.x = Mathf.Min(maximumWindowSize.x, targetWindowSize.x);

        if (maximumWindowSize.y > 0f)
            targetWindowSize.y = Mathf.Min(maximumWindowSize.y, targetWindowSize.y);

        window.ResizeToSize(targetWindowSize);
        Canvas.ForceUpdateCanvases();
    }

    private Vector2 CalculateFitSize(Sprite sprite, Vector2 bounds)
    {
        Vector2 spriteSize = sprite.rect.size;
        if (spriteSize.x <= 0f || spriteSize.y <= 0f)
            return bounds;

        if (bounds.x <= 1f || bounds.y <= 1f)
            bounds = new Vector2(480f, 480f);

        float scale = Mathf.Min(bounds.x / spriteSize.x, bounds.y / spriteSize.y);
        return spriteSize * scale;
    }

    private void SetRectSize(Vector2 size)
    {
        if (imageRect == null)
            return;

        imageRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, size.x);
        imageRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size.y);
    }

    private void ClampPan()
    {
        if (imageRect == null)
            return;

        Vector2 imageSize = imageRect.rect.size;
        float padding = Mathf.Clamp01(panPaddingRatio);
        float maxX = Mathf.Max(0f, (imageSize.x - viewportSize.x) * 0.5f) + imageSize.x * padding;
        float maxY = Mathf.Max(0f, (imageSize.y - viewportSize.y) * 0.5f) + imageSize.y * padding;

        Vector2 offset = imageRect.anchoredPosition - viewportCenter;
        offset.x = Mathf.Clamp(offset.x, -maxX, maxX);
        offset.y = Mathf.Clamp(offset.y, -maxY, maxY);
        imageRect.anchoredPosition = viewportCenter + offset;
    }

    private void AttachInteractor()
    {
        if (photoImage == null)
            return;

        interactor = photoImage.GetComponent<ImageViewerInteractor>();
        if (interactor == null)
            interactor = photoImage.gameObject.AddComponent<ImageViewerInteractor>();

        interactor.Zoomed = ZoomBy;
        interactor.Dragged = PanBy;
    }

    private void RefreshSavedPhotoActions()
    {
        bool isSavedPhoto = showingRuntimeSavedPhoto;
        bool canPrint = shownPhotoCanPrint && !string.IsNullOrEmpty(shownPhotoSourceId);

        EnsureSavedPhotoActionButtons();

        if (savedPhotoActionBar != null)
        {
            savedPhotoActionBar.gameObject.SetActive(isSavedPhoto || canPrint);
        }

        if (renameButton != null)
            renameButton.gameObject.SetActive(isSavedPhoto);

        if (deleteButton != null)
            deleteButton.gameObject.SetActive(isSavedPhoto);

        if (printButton != null)
            printButton.gameObject.SetActive(canPrint);

        if (renameButton != null)
        {
            renameButton.onClick.RemoveListener(RequestRenameSavedPhoto);
            renameButton.onClick.AddListener(RequestRenameSavedPhoto);
            renameButton.interactable = isSavedPhoto;
        }

        if (deleteButton != null)
        {
            deleteButton.onClick.RemoveListener(RequestDeleteSavedPhoto);
            deleteButton.onClick.AddListener(RequestDeleteSavedPhoto);
            deleteButton.interactable = isSavedPhoto;
        }

        if (printButton != null)
        {
            printButton.onClick.RemoveListener(RequestPrintPhoto);
            printButton.onClick.AddListener(RequestPrintPhoto);
            RefreshPrintButtonState();
        }
    }

    private void EnsureSavedPhotoActionButtons()
    {
        if (renameButton != null && deleteButton != null && printButton != null)
            return;

        RectTransform root = transform as RectTransform;
        if (root == null)
            return;

        if (savedPhotoActionBar == null)
        {
            Transform existing = FindChildByName(transform, "SavedPhotoActions");
            savedPhotoActionBar = existing as RectTransform;
        }

        if (savedPhotoActionBar == null)
        {
            GameObject barObject = new GameObject(
                "SavedPhotoActions",
                typeof(RectTransform),
                typeof(HorizontalLayoutGroup));
            barObject.layer = gameObject.layer;
            barObject.transform.SetParent(root, false);

            savedPhotoActionBar = barObject.GetComponent<RectTransform>();
            savedPhotoActionBar.anchorMin = new Vector2(1f, 1f);
            savedPhotoActionBar.anchorMax = new Vector2(1f, 1f);
            savedPhotoActionBar.pivot = new Vector2(1f, 1f);
            savedPhotoActionBar.anchoredPosition = new Vector2(-22f, -34f);
            savedPhotoActionBar.sizeDelta = new Vector2(270f, 28f);

            HorizontalLayoutGroup layout = barObject.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 6f;
            layout.childAlignment = TextAnchor.MiddleRight;
            layout.childControlWidth = false;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;
        }

        if (renameButton == null)
            renameButton = FindChildByName(savedPhotoActionBar, "RenameSavedPhotoButton")?.GetComponent<Button>();

        if (deleteButton == null)
            deleteButton = FindChildByName(savedPhotoActionBar, "DeleteSavedPhotoButton")?.GetComponent<Button>();

        if (printButton == null)
            printButton = FindChildByName(savedPhotoActionBar, "PrintSavedPhotoButton")?.GetComponent<Button>();

        if (renameButton == null)
            renameButton = CreateActionButton("RenameSavedPhotoButton", RenameLabel);

        if (deleteButton == null)
            deleteButton = CreateActionButton("DeleteSavedPhotoButton", DeleteButtonLabel);

        if (printButton == null)
            printButton = CreateActionButton("PrintSavedPhotoButton", PrintButtonLabel);
    }

    private Button CreateActionButton(string objectName, string label)
    {
        if (savedPhotoActionBar == null)
            return null;

        GameObject buttonObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button),
            typeof(LayoutElement));
        buttonObject.layer = gameObject.layer;
        buttonObject.transform.SetParent(savedPhotoActionBar, false);

        RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
        buttonRect.sizeDelta = new Vector2(84f, 28f);

        LayoutElement layoutElement = buttonObject.GetComponent<LayoutElement>();
        layoutElement.preferredWidth = 84f;
        layoutElement.preferredHeight = 28f;

        Image background = buttonObject.GetComponent<Image>();
        background.color = new Color(0.82f, 0.82f, 0.76f, 1f);
        background.raycastTarget = true;

        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = background;
        button.transition = Selectable.Transition.None;

        GameObject textObject = new GameObject(
            "Label",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        textObject.layer = gameObject.layer;
        textObject.transform.SetParent(buttonRect, false);

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(6f, 0f);
        textRect.offsetMax = new Vector2(-6f, 0f);

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.text = label;
        text.fontSize = 16f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.black;
        text.raycastTarget = false;

        return button;
    }

    private void UnbindSavedPhotoActionButtons()
    {
        if (renameButton != null)
            renameButton.onClick.RemoveListener(RequestRenameSavedPhoto);

        if (deleteButton != null)
            deleteButton.onClick.RemoveListener(RequestDeleteSavedPhoto);

        if (printButton != null)
            printButton.onClick.RemoveListener(RequestPrintPhoto);
    }

    private void RequestRenameSavedPhoto()
    {
        if (!showingRuntimeSavedPhoto || string.IsNullOrEmpty(shownRuntimeSavedPhotoSourceId))
            return;

        SavedPhotoNameDialog.Show(this, RenameTitle, shownRuntimeSavedPhotoFileName, RenameSavedPhoto);
    }

    private void RenameSavedPhoto(string requestedFileName)
    {
        if (!showingRuntimeSavedPhoto || string.IsNullOrEmpty(shownRuntimeSavedPhotoSourceId))
            return;

        if (!SavedPhotoRuntime.Rename(shownRuntimeSavedPhotoSourceId, requestedFileName, out string finalFileName))
            return;

        shownRuntimeSavedPhotoFileName = finalFileName;
        shownPhotoPrintFileName = finalFileName;

        if (shownFile != null)
        {
            Sprite sprite = photoImage != null && photoImage.sprite != null
                ? photoImage.sprite
                : shownFile.Photo;
            shownFile.ConfigureRuntimeSavedPhoto(shownRuntimeSavedPhotoSourceId, finalFileName, sprite);
        }

        OSProgramWindow window = GetComponentInParent<OSProgramWindow>(true);
        if (window != null)
            window.SetStateTextOverride(finalFileName);

        if (AlertManager.Instance != null)
            AlertManager.Instance.ShowAlert(photoImage != null ? photoImage.sprite : null, RenamedMessage);
    }

    private void RequestDeleteSavedPhoto()
    {
        if (!showingRuntimeSavedPhoto || string.IsNullOrEmpty(shownRuntimeSavedPhotoSourceId))
            return;

        SavedPhotoConfirmDialog.Show(this, DeleteConfirmPrompt, DeleteSavedPhoto);
    }

    private void DeleteSavedPhoto()
    {
        if (!showingRuntimeSavedPhoto || string.IsNullOrEmpty(shownRuntimeSavedPhotoSourceId))
            return;

        Sprite icon = photoImage != null ? photoImage.sprite : null;

        if (!SavedPhotoRuntime.Remove(shownRuntimeSavedPhotoSourceId))
            return;

        if (AlertManager.Instance != null)
            AlertManager.Instance.ShowAlert(icon, DeletedToastMessage);

        OSProgramWindow window = GetComponentInParent<OSProgramWindow>(true);
        if (window != null)
            window.RequestClose();
        else
            gameObject.SetActive(false);
    }

    private void RequestPrintPhoto()
    {
        if (!shownPhotoCanPrint || string.IsNullOrEmpty(shownPhotoSourceId))
            return;

        PhotoPrintController.TryPrintPhoto(
            shownPhotoSourceId,
            shownPhotoPrintFileName,
            this);
        RefreshSavedPhotoActions();
    }

    private void RefreshPrintButtonState()
    {
        if (printButton == null)
            return;

        if (!shownPhotoCanPrint || string.IsNullOrEmpty(shownPhotoSourceId))
        {
            SetButtonLabel(printButton, PrintButtonLabel);
            printButton.interactable = false;
            return;
        }

        if (PrintedPhotoRuntime.ContainsSource(shownPhotoSourceId))
        {
            SetButtonLabel(printButton, PrintedButtonLabel);
            printButton.interactable = false;
            return;
        }

        if (PhotoPrintController.IsPrintPending(shownPhotoSourceId))
        {
            SetButtonLabel(printButton, PrintingButtonLabel);
            printButton.interactable = false;
            return;
        }

        SetButtonLabel(printButton, PrintButtonLabel);
        printButton.interactable = true;
    }

    private void HandlePrintStateChanged()
    {
        if (shownFile != null)
            RefreshSavedPhotoActions();
    }

    private Image FindPhotoImage()
    {
        Transform target = FindChildByName(transform, "PhotoImage");
        if (target != null && target.TryGetComponent(out Image image))
            return image;

        return GetComponentInChildren<Image>(true);
    }

    private Camera GetEventCamera()
    {
        Canvas canvas = viewportRect != null ? viewportRect.GetComponentInParent<Canvas>() : null;
        if (canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            return null;

        return canvas.worldCamera;
    }

    private float GetCanvasScaleFactor()
    {
        Canvas canvas = viewportRect != null ? viewportRect.GetComponentInParent<Canvas>() : null;
        return canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
    }

    private static Transform FindChildByName(Transform root, string childName)
    {
        if (root == null)
            return null;

        if (root.name == childName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildByName(root.GetChild(i), childName);
            if (found != null)
                return found;
        }

        return null;
    }

    private static void SetButtonLabel(Button button, string label)
    {
        if (button == null)
            return;

        TMP_Text tmpText = button.GetComponentInChildren<TMP_Text>(true);
        if (tmpText != null)
        {
            tmpText.text = label;
            return;
        }

        UnityEngine.UI.Text legacyText = button.GetComponentInChildren<UnityEngine.UI.Text>(true);
        if (legacyText != null)
            legacyText.text = label;
    }

}
