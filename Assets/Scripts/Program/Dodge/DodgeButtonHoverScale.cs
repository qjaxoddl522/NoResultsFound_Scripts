using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public sealed class DodgeButtonHoverScale : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private RectTransform textTarget;
    private float hoverScale = 1.3f;
    private Vector3 normalScale = Vector3.one;

    public void Initialize(RectTransform target, float scale)
    {
        textTarget = target;
        hoverScale = Mathf.Max(1f, scale);
        if (textTarget != null)
            normalScale = textTarget.localScale;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (textTarget != null)
            textTarget.localScale = normalScale * hoverScale;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        ResetScale();
    }

    private void OnDisable()
    {
        ResetScale();
    }

    private void ResetScale()
    {
        if (textTarget != null)
            textTarget.localScale = normalScale;
    }
}
