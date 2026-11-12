using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class IntroSignatureOutsideClickArea : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private IntroSignaturePad signaturePad;
    [SerializeField] private RectTransform protectedPanel;

    private void Update()
    {
        // The contract canvas does not cover the black letterbox area around
        // the document, so that area cannot deliver UI pointer events. Check
        // the screen-space mouse position as well to make the whole screen a
        // reliable dismiss target while the editor is open.
        if (Input.GetMouseButtonDown(0))
            TryCloseAtScreenPosition(Input.mousePosition, GetCanvasEventCamera());
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData == null
            || eventData.button != PointerEventData.InputButton.Left
            || signaturePad == null
            || !signaturePad.IsExpanded)
        {
            return;
        }

        Camera eventCamera = eventData.pressEventCamera
            ?? eventData.enterEventCamera
            ?? GetCanvasEventCamera();
        TryCloseAtScreenPosition(eventData.position, eventCamera);
    }

    private void TryCloseAtScreenPosition(Vector2 screenPosition, Camera eventCamera)
    {
        if (signaturePad == null || !signaturePad.IsExpanded)
            return;

        if (IsProtectedScreenPosition(screenPosition, eventCamera))
            return;

        signaturePad.CloseExpanded();
    }

    private bool IsProtectedScreenPosition(Vector2 screenPosition, Camera eventCamera)
    {
        if (protectedPanel == null)
            return false;

        if (RectTransformUtility.RectangleContainsScreenPoint(
                protectedPanel,
                screenPosition,
                eventCamera))
        {
            return true;
        }

        // Scene layout overrides can intentionally place the Clear/Done
        // buttons just outside the panel Rect. They still belong to the editor
        // and must win over the full-screen outside-click detector.
        Button[] protectedButtons = protectedPanel.GetComponentsInChildren<Button>(false);
        for (int i = 0; i < protectedButtons.Length; i++)
        {
            Button button = protectedButtons[i];
            if (button != null
                && button.gameObject.activeInHierarchy
                && RectTransformUtility.RectangleContainsScreenPoint(
                    button.transform as RectTransform,
                    screenPosition,
                    eventCamera))
            {
                return true;
            }
        }

        return false;
    }

    private Camera GetCanvasEventCamera()
    {
        if (protectedPanel == null)
            return null;

        Canvas canvas = protectedPanel.GetComponentInParent<Canvas>();
        return canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera
            : null;
    }
}
