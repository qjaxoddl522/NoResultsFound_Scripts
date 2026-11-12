using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class PlaygroundDocumentCardView : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private RectTransform contentRoot;
    [SerializeField] private Button button;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private Image background;

    private RectTransform mountedDocumentRect;
    private Vector2 mountedDocumentSize = Vector2.zero;

    public RectTransform RectTransform => transform as RectTransform;
    public RectTransform ContentRoot => contentRoot;
    public Button Button => button;
    public CanvasGroup CanvasGroup => canvasGroup;
    public Image Background => background;

    public void SetReferences(
        RectTransform documentContentRoot,
        Button cardButton,
        CanvasGroup group,
        Image cardBackground)
    {
        contentRoot = documentContentRoot;
        button = cardButton;
        canvasGroup = group;
        background = cardBackground;
    }

    public void ResolveMissingReferences()
    {
        if (button == null)
            button = GetComponent<Button>();

        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();

        if (background == null)
            background = GetComponent<Image>();

        if (contentRoot == null)
        {
            RectTransform selfRect = transform as RectTransform;
            RectTransform[] rects = GetComponentsInChildren<RectTransform>(true);
            for (int i = 0; i < rects.Length; i++)
            {
                if (rects[i] != null
                    && rects[i] != selfRect
                    && rects[i].name == "ContentRoot")
                {
                    contentRoot = rects[i];
                    break;
                }
            }
        }
    }

    public void EnsureRuntimeReferences()
    {
        ResolveMissingReferences();

        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();

        if (background == null)
        {
            background = gameObject.AddComponent<Image>();
            background.color = Color.clear;
            background.raycastTarget = true;
        }

        if (button == null)
            button = gameObject.AddComponent<Button>();

        button.targetGraphic = background;

        if (contentRoot == null)
        {
            GameObject contentObject = new GameObject("ContentRoot", typeof(RectTransform));
            contentObject.transform.SetParent(transform, false);
            contentRoot = contentObject.transform as RectTransform;
            Stretch(contentRoot);
        }
    }

    public void Configure(GameObject documentPrefab)
    {
        EnsureRuntimeReferences();
        ClearDocument();

        if (documentPrefab == null || contentRoot == null)
            return;

        GameObject document = Instantiate(documentPrefab, contentRoot);
        document.name = $"{documentPrefab.name}_Document";
        document.transform.SetAsLastSibling();

        if (document.transform is RectTransform documentRect)
        {
            mountedDocumentRect = documentRect;
            mountedDocumentSize = GetRectSize(documentRect);
            if (mountedDocumentSize.x <= 1f || mountedDocumentSize.y <= 1f)
                mountedDocumentSize = new Vector2(620f, 880f);

            documentRect.anchorMin = new Vector2(0.5f, 0.5f);
            documentRect.anchorMax = new Vector2(0.5f, 0.5f);
            documentRect.pivot = new Vector2(0.5f, 0.5f);
            documentRect.anchoredPosition = Vector2.zero;
            documentRect.sizeDelta = mountedDocumentSize;
            documentRect.localRotation = Quaternion.identity;
            documentRect.localScale = Vector3.one;
        }
        else
        {
            mountedDocumentRect = null;
            mountedDocumentSize = Vector2.zero;
            document.transform.localPosition = Vector3.zero;
            document.transform.localRotation = Quaternion.identity;
            document.transform.localScale = Vector3.one;
        }
    }

    public void ApplyContentFit(float padding)
    {
        if (contentRoot == null || mountedDocumentRect == null)
            return;

        Vector2 availableSize = contentRoot.rect.size;
        availableSize.x = Mathf.Max(1f, availableSize.x - padding * 2f);
        availableSize.y = Mathf.Max(1f, availableSize.y - padding * 2f);

        Vector2 documentSize = mountedDocumentSize;
        if (documentSize.x <= 1f || documentSize.y <= 1f)
            documentSize = GetRectSize(mountedDocumentRect);
        if (documentSize.x <= 1f || documentSize.y <= 1f)
            return;

        float scale = Mathf.Min(availableSize.x / documentSize.x, availableSize.y / documentSize.y);
        scale = Mathf.Max(0.01f, scale);

        mountedDocumentRect.anchoredPosition = Vector2.zero;
        mountedDocumentRect.sizeDelta = documentSize;
        mountedDocumentRect.localRotation = Quaternion.identity;
        mountedDocumentRect.localScale = Vector3.one * scale;
    }

    public void ApplyFont(TMP_FontAsset font)
    {
        if (font == null)
            return;

        TMP_Text[] labels = GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < labels.Length; i++)
        {
            if (labels[i] != null)
                labels[i].font = font;
        }
    }

    public void ClearDocument()
    {
        if (contentRoot == null)
            return;

        for (int i = contentRoot.childCount - 1; i >= 0; i--)
        {
            Transform child = contentRoot.GetChild(i);
            if (child == null)
                continue;

            if (Application.isPlaying)
                Destroy(child.gameObject);
            else
                DestroyImmediate(child.gameObject);
        }

        mountedDocumentRect = null;
        mountedDocumentSize = Vector2.zero;
    }

    private void Reset()
    {
        ResolveMissingReferences();
    }

    private void OnValidate()
    {
        ResolveMissingReferences();
    }

    private static void Stretch(RectTransform rect)
    {
        if (rect == null)
            return;

        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static Vector2 GetRectSize(RectTransform rect)
    {
        if (rect == null)
            return Vector2.zero;

        Vector2 size = rect.rect.size;
        if (size.x > 1f && size.y > 1f)
            return size;

        size = rect.sizeDelta;
        if (size.x > 1f && size.y > 1f)
            return size;

        return new Vector2(Mathf.Abs(size.x), Mathf.Abs(size.y));
    }
}
