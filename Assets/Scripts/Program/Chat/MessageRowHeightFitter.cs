using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
public class MessageRowHeightFitter : MonoBehaviour
{
    [SerializeField] private RectTransform message;
    [SerializeField] private bool usePreferredHeight = true;
    [SerializeField] private bool updateInLateUpdate = true;
    [SerializeField] private bool updateLayoutElement = true;
    [SerializeField] private float extraHeight;

    private RectTransform rowRect;
    private LayoutElement rowLayoutElement;

    private void Awake()
    {
        CacheComponents();
    }

    private void OnEnable()
    {
        CacheComponents();
    }

    private void LateUpdate()
    {
        if (updateInLateUpdate)
            RefreshHeight();
    }

    private void OnTransformChildrenChanged()
    {
        CacheComponents();
    }

    public void RefreshHeight()
    {
        CacheComponents();

        if (rowRect == null || message == null)
            return;

        float height = GetMessageHeight() + extraHeight;

        if (height < 0f)
            height = 0f;

        rowRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);

        if (updateLayoutElement)
            ApplyLayoutElementHeight(height);

        LayoutRebuilder.MarkLayoutForRebuild(rowRect);
    }

    private void CacheComponents()
    {
        if (rowRect == null)
            rowRect = GetComponent<RectTransform>();

        if (message == null && transform.childCount > 0)
            message = transform.GetChild(0) as RectTransform;

        if (rowLayoutElement == null)
            rowLayoutElement = GetComponent<LayoutElement>();
    }

    private float GetMessageHeight()
    {
        if (!usePreferredHeight)
            return message.rect.height;

        float preferredHeight = LayoutUtility.GetPreferredHeight(message);

        if (preferredHeight > 0f)
            return preferredHeight;

        return message.rect.height;
    }

    private void ApplyLayoutElementHeight(float height)
    {
        if (rowLayoutElement == null)
            rowLayoutElement = GetComponent<LayoutElement>();

        if (rowLayoutElement == null)
            rowLayoutElement = gameObject.AddComponent<LayoutElement>();

        rowLayoutElement.minHeight = height;
        rowLayoutElement.preferredHeight = height;
    }
}
