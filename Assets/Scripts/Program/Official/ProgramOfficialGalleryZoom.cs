using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// 공식 페이지의 "ImageBlock*" 이미지를 독립 이미지 뷰어 프로그램으로 연다.
public class ProgramOfficialGalleryZoom : MonoBehaviour
{
    private readonly List<BoundImage> boundImages = new List<BoundImage>();

    private void OnEnable()
    {
        BindImages();
    }

    private void OnDisable()
    {
        UnbindImages();
    }

    private void BindImages()
    {
        UnbindImages();

        Transform searchRoot = transform.parent != null ? transform.parent : transform;
        Image[] images = searchRoot.GetComponentsInChildren<Image>(true);
        for (int i = 0; i < images.Length; i++)
        {
            Image image = images[i];
            if (!IsGalleryImage(image))
                continue;

            image.raycastTarget = true;

            Button button = image.GetComponent<Button>();
            if (button == null)
                button = image.gameObject.AddComponent<Button>();

            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;

            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;

            // Button's default Color Tint changes the CanvasRenderer color on
            // hover. Palette quantization amplifies that small color change and
            // makes many dither pixels appear to shimmer at once.
            image.canvasRenderer.SetColor(Color.white);

            Image capturedImage = image;
            UnityAction action = () => Show(capturedImage);
            button.onClick.AddListener(action);
            boundImages.Add(new BoundImage(button, action));
        }
    }

    private void UnbindImages()
    {
        for (int i = 0; i < boundImages.Count; i++)
            boundImages[i].Unbind();

        boundImages.Clear();
    }

    private void Show(Image source)
    {
        if (source != null && source.sprite != null)
            OSFileNodeOpener.OpenImageViewer(this, source.sprite, source);
    }

    private bool IsGalleryImage(Image image)
    {
        return image != null
            && image.sprite != null
            && image.GetComponent<SaveableBrowserImage>() == null
            && image.gameObject.name.StartsWith("ImageBlock", StringComparison.OrdinalIgnoreCase);
    }

    private readonly struct BoundImage
    {
        private readonly Button button;
        private readonly UnityAction action;

        public BoundImage(Button button, UnityAction action)
        {
            this.button = button;
            this.action = action;
        }

        public void Unbind()
        {
            if (button != null)
                button.onClick.RemoveListener(action);
        }
    }
}
