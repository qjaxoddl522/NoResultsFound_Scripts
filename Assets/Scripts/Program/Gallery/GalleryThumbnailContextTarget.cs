using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class GalleryThumbnailContextTarget : MonoBehaviour, IPointerClickHandler
{
    private Sprite sprite;
    private Image sourceImage;
    private Action<Sprite, Image, PointerEventData> contextRequested;

    public void Configure(Sprite targetSprite, Image image, Action<Sprite, Image, PointerEventData> onContextRequested)
    {
        sprite = targetSprite;
        sourceImage = image;
        contextRequested = onContextRequested;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData == null || eventData.button != PointerEventData.InputButton.Right)
            return;

        contextRequested?.Invoke(sprite, sourceImage, eventData);
        eventData.Use();
    }
}
