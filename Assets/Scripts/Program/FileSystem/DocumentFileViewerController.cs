using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class DocumentFileViewerController : MonoBehaviour, IOSProgramWindowSaveState
{
    [SerializeField] private Transform contentRoot;
    [SerializeField] private TMP_Text titleText;
    [Header("Window Fit")]
    [SerializeField] private bool resizeWindowToDocument = true;
    [SerializeField] private Vector2 fitPadding = new Vector2(24f, 24f);
    [SerializeField] private Vector2 minimumWindowSize = new Vector2(520f, 360f);
    [SerializeField] private Vector2 maximumWindowSize = new Vector2(1200f, 900f);

    private GameObject spawnedDocument;
    private OSDocumentFileSO shownFile;
    public string SaveStateKey => "program.document-viewer";

    public void Show(OSDocumentFileSO file)
    {
        Clear();
        shownFile = file;

        if (titleText != null)
            titleText.text = file != null ? file.DisplayName : string.Empty;

        if (file == null || file.DocumentPrefab == null)
        {
            Debug.LogWarning("Document viewer could not show file because its document prefab is missing.", this);
            return;
        }

        if (contentRoot == null)
            contentRoot = transform;

        FitWindowToFile(file);
        spawnedDocument = Instantiate(file.DocumentPrefab, contentRoot, false);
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
        OSDocumentFileSO file = snapshot != null
            ? OSFileNodeSO.FindBySaveId(snapshot.fileId) as OSDocumentFileSO
            : null;
        if (file != null)
            Show(file);
    }

    public void FitWindowToFile(OSDocumentFileSO file)
    {
        if (file == null || file.DocumentPrefab == null)
            return;

        RectTransform documentRect = file.DocumentPrefab.transform as RectTransform;
        if (documentRect == null)
            return;

        ResizeWindowToFitDocumentSize(CalculateDocumentSize(documentRect));
    }

    private void OnDestroy()
    {
        Clear();
    }

    private void Clear()
    {
        if (spawnedDocument == null)
            return;

        Destroy(spawnedDocument);
        spawnedDocument = null;
    }

    private void ResizeWindowToFitDocumentSize(Vector2 documentSize)
    {
        if (!resizeWindowToDocument)
            return;

        RectTransform contentRect = contentRoot as RectTransform;
        RectTransform viewportRect = contentRect != null ? contentRect.parent as RectTransform : null;
        OSProgramWindow window = GetComponentInParent<OSProgramWindow>(true);

        if (contentRect == null || viewportRect == null || window == null)
            return;

        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
        LayoutRebuilder.ForceRebuildLayoutImmediate(viewportRect);
        Canvas.ForceUpdateCanvases();

        Vector2 viewportSize = viewportRect.rect.size;
        Vector2 windowSize = window.RectTransform.rect.size;

        if (documentSize.x <= 1f || documentSize.y <= 1f || viewportSize.x <= 1f || viewportSize.y <= 1f)
            return;

        Vector2 missingSize = new Vector2(
            Mathf.Max(0f, documentSize.x - viewportSize.x),
            Mathf.Max(0f, documentSize.y - viewportSize.y));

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

    private static Vector2 CalculateDocumentSize(RectTransform documentRect)
    {
        Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(documentRect, documentRect);
        float preferredWidth = LayoutUtility.GetPreferredWidth(documentRect);
        float preferredHeight = LayoutUtility.GetPreferredHeight(documentRect);

        return new Vector2(
            Mathf.Max(documentRect.rect.width, Positive(documentRect.sizeDelta.x), bounds.size.x, preferredWidth),
            Mathf.Max(documentRect.rect.height, Positive(documentRect.sizeDelta.y), bounds.size.y, preferredHeight));
    }

    private static float Positive(float value)
    {
        return value > 0f ? value : 0f;
    }
}
