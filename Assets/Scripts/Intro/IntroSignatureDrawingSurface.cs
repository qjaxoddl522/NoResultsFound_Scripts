using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public sealed class IntroSignatureDrawingSurface : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler,
    IPointerMoveHandler,
    IPointerDownHandler,
    IDragHandler,
    IPointerUpHandler
{
    [SerializeField] private IntroSignaturePad signaturePad;

    public void OnPointerEnter(PointerEventData eventData) =>
        signaturePad?.HandlePointerEnter(eventData);

    public void OnPointerExit(PointerEventData eventData) =>
        signaturePad?.HandlePointerExit(eventData);

    public void OnPointerMove(PointerEventData eventData) =>
        signaturePad?.HandlePointerMove(eventData);

    public void OnPointerDown(PointerEventData eventData) =>
        signaturePad?.HandlePointerDown(eventData);

    public void OnDrag(PointerEventData eventData) =>
        signaturePad?.HandleDrag(eventData);

    public void OnPointerUp(PointerEventData eventData) =>
        signaturePad?.HandlePointerUp(eventData);
}
