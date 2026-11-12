using System;
using UnityEngine;
using UnityEngine.EventSystems;

// 확대 뷰어에서 스크롤(줌)과 좌클릭 드래그(이동) 입력을 ImageViewer로 전달한다.
// 배경/사진 등 raycast를 받는 그래픽에 붙는다.
public class ImageViewerInteractor : MonoBehaviour, IScrollHandler, IDragHandler
{
    public Action<float, Vector2> Zoomed;   // (스크롤량, 커서 스크린좌표)
    public Action<Vector2> Dragged;         // (스크린 이동량)

    public void OnScroll(PointerEventData eventData)
    {
        Zoomed?.Invoke(eventData.scrollDelta.y, eventData.position);
        eventData.Use();
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left)
            return;

        Dragged?.Invoke(eventData.delta);
        eventData.Use();
    }
}
