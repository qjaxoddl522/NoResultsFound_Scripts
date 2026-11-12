using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Slider))]
public sealed class MusicSeekBar : MonoBehaviour, IBeginDragHandler, IEndDragHandler, IPointerDownHandler, IPointerUpHandler
{
    public event Action<float> SeekCommitted;
    public bool IsDragging { get; private set; }

    private Slider slider;

    private void Awake()
    {
        slider = GetComponent<Slider>();
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        IsDragging = true;
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        Commit();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        IsDragging = true;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        Commit();
    }

    private void Commit()
    {
        if (!IsDragging)
            return;

        IsDragging = false;
        if (slider == null)
            slider = GetComponent<Slider>();
        SeekCommitted?.Invoke(slider != null ? slider.value : 0f);
    }
}
