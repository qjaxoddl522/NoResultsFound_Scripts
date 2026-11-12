using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class SaveableBrowserImage : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private Image image;
    [SerializeField] private Sprite sprite;
    [SerializeField] private string fileName;
    [SerializeField] private bool openInstantly;

    public string FileName => SourceId;
    public string SourceId => NormalizeSourceId(fileName);
    public Sprite SourceSprite => ResolveSprite();
    public bool IsSaveable => !string.IsNullOrEmpty(SourceId) && SourceSprite != null;
    public bool OpenInstantly => openInstantly;

    private void Awake()
    {
        CacheImage();
        RefreshRaycastTarget();
        RegisterCurrentSource();
    }

    private void OnEnable()
    {
        CacheImage();
        RefreshRaycastTarget();
        RegisterCurrentSource();
    }

    public void Configure(Sprite nextSprite, string nextSourceId, bool shouldOpenInstantly = false)
    {
        sprite = nextSprite;
        fileName = nextSourceId ?? string.Empty;
        openInstantly = shouldOpenInstantly;
        CacheImage();
        RefreshRaycastTarget();
        RegisterCurrentSource();
    }

    public void ClearRuntimeConfiguration()
    {
        sprite = null;
        fileName = string.Empty;
        openInstantly = false;
        RefreshRaycastTarget();
    }

    public void RegisterCurrentSource()
    {
        if (!IsSaveable)
            return;

        SavedPhotoRuntime.RegisterSource(SourceId, SourceSprite);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData == null || eventData.button != PointerEventData.InputButton.Left)
            return;

        ShowLarge();
        eventData.Use();
    }

    public void ShowLarge()
    {
        Sprite source = SourceSprite;
        if (source == null)
            return;

        if (IsSaveable)
            RegisterCurrentSource();

        OSFileNodeOpener.OpenImageViewer(this, source, image);
    }

    private Sprite ResolveSprite()
    {
        if (sprite != null)
            return sprite;

        CacheImage();
        return image != null ? image.sprite : null;
    }

    private void CacheImage()
    {
        if (image == null)
            image = GetComponent<Image>();
    }

    private void RefreshRaycastTarget()
    {
        if (image != null && SourceSprite != null)
            image.raycastTarget = true;
    }

    private static string NormalizeSourceId(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }
}
