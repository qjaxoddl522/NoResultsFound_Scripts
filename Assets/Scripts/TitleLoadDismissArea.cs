using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class TitleLoadDismissArea : MonoBehaviour, IPointerClickHandler, ICanvasRaycastFilter
{
    private RectTransform passthroughTarget;
    private Action dismissAction;

    public void Configure(RectTransform target, Action onDismiss)
    {
        passthroughTarget = target;
        dismissAction = onDismiss;
    }

    public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
    {
        return passthroughTarget == null ||
               !RectTransformUtility.RectangleContainsScreenPoint(
                   passthroughTarget,
                   screenPoint,
                   eventCamera);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
            dismissAction?.Invoke();
    }
}
