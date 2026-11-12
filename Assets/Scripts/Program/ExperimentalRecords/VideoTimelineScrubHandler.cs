using System;
using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public sealed class VideoTimelineScrubHandler : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public event Action ScrubStarted;
    public event Action ScrubEnded;

    public bool IsScrubbing { get; private set; }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || IsScrubbing)
            return;

        IsScrubbing = true;
        ScrubStarted?.Invoke();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || !IsScrubbing)
            return;

        IsScrubbing = false;
        ScrubEnded?.Invoke();
    }

    private void OnDisable()
    {
        IsScrubbing = false;
    }
}
