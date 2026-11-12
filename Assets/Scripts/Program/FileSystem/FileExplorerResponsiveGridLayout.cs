using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
[RequireComponent(typeof(GridLayoutGroup))]
public class FileExplorerResponsiveGridLayout : MonoBehaviour
{
    [SerializeField] private RectTransform viewport;
    [SerializeField] private GridLayoutGroup gridLayout;
    [SerializeField] private float minCellWidthForColumn = 128f;
    [SerializeField] private int minColumns = 2;
    [SerializeField] private int maxColumns = 8;

    private RectTransform rectTransform;
    private Vector2 lastViewportSize;

    private void Awake()
    {
        CacheReferences();
        ApplyLayout();
    }

    private void OnEnable()
    {
        CacheReferences();
        ApplyLayout();
    }

    private void OnRectTransformDimensionsChange()
    {
        ApplyLayout();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        CacheReferences();
        ApplyLayout();
    }
#endif

    private void LateUpdate()
    {
        if (viewport == null)
            return;

        Vector2 size = viewport.rect.size;
        if (Approximately(size, lastViewportSize))
            return;

        ApplyLayout();
    }

    private void CacheReferences()
    {
        if (rectTransform == null)
            rectTransform = transform as RectTransform;

        if (gridLayout == null)
            gridLayout = GetComponent<GridLayoutGroup>();

        if (viewport == null && rectTransform != null)
            viewport = rectTransform.parent as RectTransform;
    }

    private void ApplyLayout()
    {
        CacheReferences();

        if (gridLayout == null)
            return;

        RectTransform sourceRect = viewport != null ? viewport : rectTransform;
        if (sourceRect == null)
            return;

        Vector2 viewportSize = sourceRect.rect.size;
        lastViewportSize = viewportSize;

        float availableWidth = viewportSize.x - gridLayout.padding.left - gridLayout.padding.right;
        if (availableWidth <= 0f)
            return;

        float spacing = gridLayout.spacing.x;
        float safeCellWidth = Mathf.Max(1f, minCellWidthForColumn);
        int columns = Mathf.FloorToInt((availableWidth + spacing) / (safeCellWidth + spacing));
        columns = Mathf.Clamp(columns, Mathf.Max(1, minColumns), Mathf.Max(1, maxColumns));

        if (gridLayout.constraint != GridLayoutGroup.Constraint.FixedColumnCount)
            gridLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;

        if (gridLayout.constraintCount != columns)
            gridLayout.constraintCount = columns;
    }

    private static bool Approximately(Vector2 a, Vector2 b)
    {
        return Mathf.Approximately(a.x, b.x) && Mathf.Approximately(a.y, b.y);
    }
}
