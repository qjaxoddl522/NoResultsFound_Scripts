using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 저장한 이미지를 Preview(GridLayoutGroup) 안에 정사각 썸네일로 채우고,
// 썸네일을 클릭하면 독립 이미지 뷰어 프로그램으로 원본을 연다.
public class ProgramGalleryController : MonoBehaviour, IOSProgramWindowSaveState
{
    private const string DownloadCompleteMessage = "다운로드 완료";
    private const string DefaultExternalFolderName = "Gallery";

    private static readonly List<ProgramGalleryController> controllers = new List<ProgramGalleryController>();

    [Tooltip("미리보기 썸네일이 채워질 GridLayoutGroup 컨테이너. 비우면 'Preview' 자식을 자동으로 찾음")]
    [SerializeField] private Transform previewRoot;
    [Tooltip("갤러리와 사진 선택기가 공유하는 보유 사진 데이터")]
    [SerializeField] private GalleryImageLibrarySO imageLibrary;
    [Tooltip("이전 프리팹 호환용 초기 이미지. Image Library가 비었을 때만 fallback으로 사용")]
    [SerializeField] private List<Sprite> images = new List<Sprite>();
    [Header("External Images")]
    [Tooltip("외부 사진 폴더를 불러오는 버튼. 비우면 'ExternalButton' 자식을 자동으로 찾음")]
    [SerializeField] private Button externalButton;
    [Tooltip("외부/내부 전환 상태를 표시할 버튼 텍스트. 비우면 ExternalButton 자식 TMP_Text를 자동으로 찾음")]
    [SerializeField] private TMP_Text externalButtonText;
    [SerializeField] private string showExternalText = "외부";
    [SerializeField] private string showInternalText = "내부";
    [Tooltip("에디터에서는 프로젝트 루트, 빌드에서는 실행 파일 폴더 아래에 만들 외부 사진 폴더 이름")]
    [SerializeField] private string externalFolderName = DefaultExternalFolderName;
    [Header("Context Menu")]
    [SerializeField] private OSWallpaperManager wallpaperManager;
    [SerializeField] private RectTransform contextMenuPrefab;
    [SerializeField] private string setWallpaperText = "배경화면으로 지정";

    private readonly List<GameObject> spawnedThumbnails = new List<GameObject>();
    private readonly List<Sprite> externalSprites = new List<Sprite>();
    private RectTransform contextMenuOverlay;
    private RectTransform contextMenuPanel;
    private MenubarItem contextMenuItem;
    private Canvas rootCanvas;
    private bool showingExternalImages;
    public string SaveStateKey => "program.gallery";

    private void Awake()
    {
        RegisterController();
        CachePreviewRoot();
        CacheExternalButton();
        CacheWallpaperManager();
        HookExternalButton();
        GalleryImageStore.EnsureInitialized(imageLibrary, images);
        SyncStoreImages();
        UpdateExternalButtonText();
    }

    private void OnEnable()
    {
        if (IsSelectionVariant())
            return;

        GalleryImageStore.EnsureInitialized(imageLibrary, images);
        GalleryImageStore.Changed += HandleGalleryImagesChanged;
        SyncStoreImages();
        Refresh();
    }

    private void OnDisable()
    {
        GalleryImageStore.Changed -= HandleGalleryImagesChanged;
    }

    private void OnDestroy()
    {
        ReleaseExternalSprites();
        controllers.Remove(this);
    }

    public static bool ContainsSavedImage(Sprite sprite)
    {
        return GalleryImageStore.Contains(sprite);
    }

    public static bool SaveImage(Sprite sprite)
    {
        if (!GalleryImageStore.Add(sprite))
            return false;

        ShowDownloadCompleteNotification();
        return true;
    }

    // 외부(스크랩 시스템 등)에서 이미지 목록을 통째로 교체.
    public void SetImages(IReadOnlyList<Sprite> sprites)
    {
        GalleryImageStore.SetImages(sprites);
    }

    public void AddImage(Sprite sprite)
    {
        if (sprite == null)
            return;

        SaveImage(sprite);
    }

    public void Refresh()
    {
        BuildThumbnails();
    }

    public string CaptureWindowStateJson()
    {
        return JsonUtility.ToJson(new OSGalleryWindowSnapshot
        {
            showingExternalImages = showingExternalImages
        });
    }

    public void RestoreWindowStateJson(string json)
    {
        OSGalleryWindowSnapshot snapshot = JsonUtility.FromJson<OSGalleryWindowSnapshot>(json);
        if (snapshot != null && snapshot.showingExternalImages)
            ShowExternalImages();
        else
            ShowInternalImages();
    }

    private void BuildThumbnails()
    {
        CachePreviewRoot();
        ClearThumbnails();

        if (previewRoot == null)
            return;

        for (int i = 0; i < images.Count; i++)
        {
            Sprite original = images[i];
            if (original == null)
                continue;

            CreateThumbnail(original);
        }
    }

    private void CreateThumbnail(Sprite original)
    {
        GameObject thumbObject = new GameObject(
            "GalleryThumbnail",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button));
        thumbObject.layer = previewRoot.gameObject.layer;
        thumbObject.transform.SetParent(previewRoot, false);

        Image thumbImage = thumbObject.GetComponent<Image>();
        thumbImage.sprite = SpriteUtility.GetCenterCroppedSquare(original);
        thumbImage.preserveAspect = false;
        thumbImage.raycastTarget = true;

        Button button = thumbObject.GetComponent<Button>();
        button.targetGraphic = thumbImage;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => ShowDetail(original, thumbImage));

        GalleryThumbnailContextTarget contextTarget = thumbObject.AddComponent<GalleryThumbnailContextTarget>();
        contextTarget.Configure(original, thumbImage, ShowContextMenu);

        spawnedThumbnails.Add(thumbObject);
    }

    private void ShowDetail(Sprite original, Image source)
    {
        if (original == null)
            return;

        OSFileNodeOpener.OpenImageViewer(this, original, source);
    }

    private void ClearThumbnails()
    {
        HideContextMenu();

        for (int i = 0; i < spawnedThumbnails.Count; i++)
        {
            if (spawnedThumbnails[i] != null)
                Destroy(spawnedThumbnails[i]);
        }

        spawnedThumbnails.Clear();
    }

    private void CachePreviewRoot()
    {
        if (previewRoot != null)
            return;

        previewRoot = FindChildByName(transform, "Preview");
    }

    private void CacheExternalButton()
    {
        if (externalButton != null)
            return;

        Transform buttonTransform = FindChildByName(transform, "ExternalButton");

        if (buttonTransform == null)
            return;

        externalButton = buttonTransform.GetComponent<Button>();

        if (externalButton == null)
        {
            externalButton = buttonTransform.gameObject.AddComponent<Button>();
            externalButton.transition = Selectable.Transition.None;
        }

        if (externalButton.targetGraphic == null)
            externalButton.targetGraphic = buttonTransform.GetComponent<Graphic>();

        CacheExternalButtonText();
    }

    private void CacheExternalButtonText()
    {
        if (externalButtonText != null || externalButton == null)
            return;

        externalButtonText = externalButton.GetComponentInChildren<TMP_Text>(true);
    }

    private void HookExternalButton()
    {
        if (externalButton == null)
            return;

        externalButton.onClick.RemoveListener(ToggleImageSource);
        externalButton.onClick.AddListener(ToggleImageSource);
    }

    private void CacheWallpaperManager()
    {
        if (wallpaperManager == null)
            wallpaperManager = FindFirstObjectByType<OSWallpaperManager>();

        if (rootCanvas == null)
            rootCanvas = GetComponentInParent<Canvas>();
    }

    private void ShowContextMenu(Sprite sprite, Image source, PointerEventData eventData)
    {
        if (sprite == null || eventData == null)
            return;

        CacheWallpaperManager();

        if (wallpaperManager == null)
        {
            Debug.LogWarning("배경화면을 변경할 OSWallpaperManager를 찾지 못했습니다.", this);
            return;
        }

        EnsureContextMenu();

        if (contextMenuOverlay == null || contextMenuPanel == null)
            return;

        contextMenuOverlay.gameObject.SetActive(true);
        contextMenuOverlay.SetAsLastSibling();
        PositionContextMenu(eventData.position);

        if (contextMenuItem != null)
            contextMenuItem.Configure(setWallpaperText, () =>
            {
                wallpaperManager.SetWallpaper(sprite);
                HideContextMenu();
            });
    }

    private void EnsureContextMenu()
    {
        if (contextMenuOverlay != null)
            return;

        RectTransform parent = ResolveContextMenuParent();
        if (parent == null)
            return;

        int layer = parent.gameObject.layer;
        GameObject overlayObject = new GameObject("GalleryContextMenuOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        overlayObject.layer = layer;
        overlayObject.transform.SetParent(parent, false);

        contextMenuOverlay = overlayObject.GetComponent<RectTransform>();
        StretchToParent(contextMenuOverlay);

        Image overlayImage = overlayObject.GetComponent<Image>();
        overlayImage.color = new Color(0f, 0f, 0f, 0f);
        overlayImage.raycastTarget = true;

        Button overlayButton = overlayObject.GetComponent<Button>();
        overlayButton.targetGraphic = overlayImage;
        overlayButton.transition = Selectable.Transition.None;
        overlayButton.onClick.AddListener(HideContextMenu);

        contextMenuPanel = CreateContextMenuPanel(contextMenuOverlay, layer);
        contextMenuOverlay.gameObject.SetActive(false);
    }

    private RectTransform CreateContextMenuPanel(Transform parent, int layer)
    {
        RectTransform panelRect;

        if (contextMenuPrefab != null)
        {
            panelRect = Instantiate(contextMenuPrefab, parent, false);
        }
        else
        {
            GameObject panelObject = new GameObject("GalleryContextMenu", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            panelRect = panelObject.GetComponent<RectTransform>();
            panelObject.transform.SetParent(parent, false);
        }

        panelRect.gameObject.layer = layer;
        panelRect.anchorMin = new Vector2(0f, 1f);
        panelRect.anchorMax = new Vector2(0f, 1f);
        panelRect.pivot = new Vector2(0f, 1f);
        panelRect.gameObject.SetActive(true);

        Image targetGraphic = panelRect.GetComponent<Image>();
        if (targetGraphic != null)
            targetGraphic.raycastTarget = true;

        contextMenuItem = panelRect.GetComponent<MenubarItem>();
        if (contextMenuItem == null)
            contextMenuItem = panelRect.gameObject.AddComponent<MenubarItem>();

        contextMenuItem.SetText(setWallpaperText);

        return panelRect;
    }

    private void PositionContextMenu(Vector2 screenPosition)
    {
        RectTransform parent = contextMenuOverlay;
        if (parent == null || contextMenuPanel == null)
            return;

        Camera eventCamera = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? rootCanvas.worldCamera
            : null;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPosition, eventCamera, out Vector2 localPoint))
            return;

        Rect rect = parent.rect;
        Vector2 size = contextMenuPanel.rect.size;
        float x = Mathf.Clamp(localPoint.x, rect.xMin, rect.xMax - size.x);
        float y = Mathf.Clamp(localPoint.y, rect.yMin + size.y, rect.yMax);
        contextMenuPanel.anchoredPosition = new Vector2(x - rect.xMin, y - rect.yMax);
    }

    private RectTransform ResolveContextMenuParent()
    {
        OSProgramWindow window = GetComponentInParent<OSProgramWindow>(true);
        if (window != null && window.transform is RectTransform windowRect)
            return windowRect;

        return transform as RectTransform;
    }

    private void HideContextMenu()
    {
        if (contextMenuOverlay != null)
            contextMenuOverlay.gameObject.SetActive(false);
    }

    private void RegisterController()
    {
        if (!controllers.Contains(this))
            controllers.Add(this);
    }

    private bool IsSelectionVariant()
    {
        return GetComponent<ProgramGallerySelecterController>() != null;
    }

    private void HandleGalleryImagesChanged()
    {
        if (showingExternalImages)
            return;

        SyncStoreImages();
        Refresh();
    }

    private void SyncStoreImages()
    {
        showingExternalImages = false;
        ReleaseExternalSprites();
        images.Clear();

        IReadOnlyList<Sprite> storeImages = GalleryImageStore.Images;

        for (int i = 0; i < storeImages.Count; i++)
        {
            Sprite sprite = storeImages[i];

            if (sprite != null)
                images.Add(sprite);
        }

        UpdateExternalButtonText();
    }

    private void ToggleImageSource()
    {
        if (showingExternalImages)
        {
            ShowInternalImages();
            return;
        }

        ShowExternalImages();
    }

    private void ShowInternalImages()
    {
        ClearThumbnails();
        SyncStoreImages();
        Refresh();
    }

    private void ShowExternalImages()
    {
        string folderPath = GetExternalGalleryFolderPath();

        try
        {
            Directory.CreateDirectory(folderPath);
        }
        catch (IOException exception)
        {
            Debug.LogWarning($"외부 갤러리 폴더를 만들지 못했습니다: {folderPath}\n{exception.Message}");
            return;
        }
        catch (System.UnauthorizedAccessException exception)
        {
            Debug.LogWarning($"외부 갤러리 폴더 생성 권한이 없습니다: {folderPath}\n{exception.Message}");
            return;
        }

        ClearThumbnails();
        ReleaseExternalSprites();
        images.Clear();

        string[] imagePaths = GetExternalImagePaths(folderPath);

        for (int i = 0; i < imagePaths.Length; i++)
        {
            Sprite sprite = LoadSpriteFromFile(imagePaths[i]);

            if (sprite == null)
                continue;

            externalSprites.Add(sprite);
            images.Add(sprite);
        }

        showingExternalImages = true;
        UpdateExternalButtonText();
        Refresh();
    }

    private void UpdateExternalButtonText()
    {
        CacheExternalButtonText();

        if (externalButtonText != null)
            externalButtonText.text = showingExternalImages ? showInternalText : showExternalText;
    }

    private void ReleaseExternalSprites()
    {
        for (int i = 0; i < externalSprites.Count; i++)
        {
            Sprite sprite = externalSprites[i];

            if (sprite == null)
                continue;

            Texture2D texture = sprite.texture;
            Destroy(sprite);

            if (texture != null)
                Destroy(texture);
        }

        externalSprites.Clear();
    }

    private string GetExternalGalleryFolderPath()
    {
        string root = null;
        DirectoryInfo dataDirectory = Directory.GetParent(Application.dataPath);

        if (dataDirectory != null)
            root = dataDirectory.FullName;

        if (string.IsNullOrEmpty(root))
            root = Application.persistentDataPath;

        string folderName = string.IsNullOrWhiteSpace(externalFolderName)
            ? DefaultExternalFolderName
            : externalFolderName;

        return Path.Combine(root, folderName);
    }

    private static string[] GetExternalImagePaths(string folderPath)
    {
        List<string> paths = new List<string>();
        AddFiles(paths, folderPath, "*.png");
        AddFiles(paths, folderPath, "*.jpg");
        AddFiles(paths, folderPath, "*.jpeg");
        paths.Sort();
        return paths.ToArray();
    }

    private static void AddFiles(List<string> paths, string folderPath, string searchPattern)
    {
        try
        {
            paths.AddRange(Directory.GetFiles(folderPath, searchPattern, SearchOption.TopDirectoryOnly));
        }
        catch (IOException exception)
        {
            Debug.LogWarning($"외부 갤러리 폴더를 읽지 못했습니다: {exception.Message}");
        }
        catch (System.UnauthorizedAccessException exception)
        {
            Debug.LogWarning($"외부 갤러리 폴더 접근 권한이 없습니다: {exception.Message}");
        }
    }

    private static Sprite LoadSpriteFromFile(string path)
    {
        try
        {
            byte[] bytes = File.ReadAllBytes(path);
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);

            if (!texture.LoadImage(bytes))
            {
                Destroy(texture);
                return null;
            }

            texture.name = Path.GetFileNameWithoutExtension(path);

            Rect rect = new Rect(0f, 0f, texture.width, texture.height);
            Vector2 pivot = new Vector2(0.5f, 0.5f);
            Sprite sprite = Sprite.Create(texture, rect, pivot, 100f);
            sprite.name = texture.name;
            return sprite;
        }
        catch (IOException exception)
        {
            Debug.LogWarning($"외부 이미지를 읽지 못했습니다: {path}\n{exception.Message}");
        }
        catch (System.UnauthorizedAccessException exception)
        {
            Debug.LogWarning($"외부 이미지 접근 권한이 없습니다: {path}\n{exception.Message}");
        }

        return null;
    }

    private static void ShowDownloadCompleteNotification()
    {
        OSProgramIcon galleryIcon = FindGalleryIcon();

        if (galleryIcon == null)
        {
            Debug.LogWarning("다운로드 완료 알림을 띄울 GalleryIcon을 찾지 못했습니다.");
            return;
        }

        galleryIcon.ShowAlert(DownloadCompleteMessage);
    }

    private static OSProgramIcon FindGalleryIcon()
    {
        OSProgramIcon[] icons = FindAllProgramIcons();

        for (int i = 0; i < icons.Length; i++)
        {
            OSProgramIcon icon = icons[i];

            if (icon == null || icon.Program == null || icon.Program.ProgramPrefab == null)
                continue;

            if (icon.Program.ProgramPrefab.GetComponentInChildren<ProgramGalleryController>(true) != null)
                return icon;
        }

        for (int i = 0; i < icons.Length; i++)
        {
            OSProgramIcon icon = icons[i];

            if (icon != null && icon.name.Contains("Gallery"))
                return icon;
        }

        return null;
    }

    private static OSProgramIcon[] FindAllProgramIcons()
    {
#if UNITY_2023_1_OR_NEWER
        return FindObjectsByType<OSProgramIcon>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
        return FindObjectsOfType<OSProgramIcon>(true);
#endif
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

    private static void StretchToParent(RectTransform rectTransform)
    {
        rectTransform.anchorMin = Vector2.zero;
        rectTransform.anchorMax = Vector2.one;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;
        rectTransform.localPosition = Vector3.zero;
        rectTransform.localScale = Vector3.one;
    }
}
