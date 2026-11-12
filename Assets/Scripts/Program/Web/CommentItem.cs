using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CommentItem : MonoBehaviour
{
    [SerializeField] private TMP_Text commentText;
    [SerializeField] private Image commentImage;
    [SerializeField, Min(1f)] private float imageCommentHeight = 120f;
    [SerializeField, Min(0f)] private float imageCommentLeftPadding = 16f;
    [SerializeField, Min(0f)] private float imageCommentVerticalPadding = 8f;

    private RectTransform itemRect;
    private RectTransform textRect;
    private RectTransform imageRect;
    private LayoutElement layoutElement;
    private float defaultItemHeight;
    private float topPadding;
    private float bottomPadding;
    private bool isImageComment;
    private Sprite imageSprite;
    private Action<Image, Sprite> imageSelected;
    private Button imageButton;
    private CommunityImageEffectApplier communityImageEffectApplier;

    public void Configure(
        string text,
        Sprite imageSprite = null,
        Action<Image, Sprite> imageSelected = null,
        string imageFileName = null)
    {
        CacheReferences();

        this.imageSprite = imageSprite;
        this.imageSelected = imageSelected;
        isImageComment = imageSprite != null;

        if (commentText != null)
        {
            commentText.gameObject.SetActive(!isImageComment);
            commentText.text = isImageComment ? string.Empty : text ?? string.Empty;
            commentText.textWrappingMode = TextWrappingModes.Normal;
            commentText.overflowMode = TextOverflowModes.Overflow;

            if (!isImageComment)
                SelectableTMPText.Ensure(commentText);
        }

        if (commentImage != null)
        {
            commentImage.gameObject.SetActive(isImageComment);
            commentImage.sprite = imageSprite;
            commentImage.preserveAspect = true;
            commentImage.raycastTarget = isImageComment;
            ResolveCommunityImageEffectApplier()?.ApplyCommentImage(commentImage);
        }

        ConfigureImageButton();
        RefreshHeight();
    }

    public float RefreshHeight(float fallbackWidth = 0f)
    {
        CacheReferences();

        if (isImageComment)
            return RefreshImageHeight();

        if (commentText == null)
            return defaultItemHeight;

        float textWidth = GetTextWidth(fallbackWidth);
        commentText.ForceMeshUpdate(true);

        float preferredTextHeight = Mathf.Ceil(commentText.GetPreferredValues(commentText.text, textWidth, 0f).y);
        float singleLineHeight = Mathf.Ceil(commentText.GetPreferredValues("Ag", textWidth, 0f).y);
        float extraHeight = Mathf.Max(0f, preferredTextHeight - singleLineHeight);
        float fallbackHeight = preferredTextHeight + topPadding + bottomPadding;
        float itemHeight = defaultItemHeight > 0f
            ? defaultItemHeight + extraHeight
            : fallbackHeight;

        if (layoutElement != null)
        {
            layoutElement.minHeight = itemHeight;
            layoutElement.preferredHeight = itemHeight;
        }

        if (itemRect != null)
            itemRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, itemHeight);

        commentText.ForceMeshUpdate(true);
        return itemHeight;
    }

    private void CacheReferences()
    {
        if (itemRect == null)
            itemRect = GetComponent<RectTransform>();

        if (commentText == null)
            commentText = GetComponentInChildren<TMP_Text>(true);

        if (textRect == null && commentText != null)
            textRect = commentText.GetComponent<RectTransform>();

        if (commentImage == null)
            commentImage = FindCommentImage();

        if (commentImage == null)
            commentImage = CreateCommentImage();

        if (imageRect == null && commentImage != null)
            imageRect = commentImage.GetComponent<RectTransform>();

        if (imageButton == null && commentImage != null)
            imageButton = commentImage.GetComponent<Button>();

        if (layoutElement == null)
        {
            layoutElement = GetComponent<LayoutElement>();
            if (layoutElement == null)
                layoutElement = gameObject.AddComponent<LayoutElement>();
        }

        if (defaultItemHeight <= 0f)
            defaultItemHeight = itemRect != null && itemRect.rect.height > 0f ? itemRect.rect.height : 40f;

        CaptureTextPadding();
    }

    private float RefreshImageHeight()
    {
        float imageWidth = imageCommentHeight;
        if (imageSprite != null && imageSprite.rect.height > 0f)
            imageWidth = imageSprite.rect.width / imageSprite.rect.height * imageCommentHeight;

        if (imageRect != null)
        {
            float leftPadding = GetImageLeftPadding();
            imageRect.anchorMin = new Vector2(0f, 0.5f);
            imageRect.anchorMax = new Vector2(0f, 0.5f);
            imageRect.pivot = new Vector2(0f, 0.5f);
            imageRect.anchoredPosition = new Vector2(leftPadding, 0f);
            imageRect.sizeDelta = new Vector2(imageWidth, imageCommentHeight);
        }

        float itemHeight = imageCommentHeight + imageCommentVerticalPadding * 2f;
        if (layoutElement != null)
        {
            layoutElement.minHeight = itemHeight;
            layoutElement.preferredHeight = itemHeight;
        }

        if (itemRect != null)
            itemRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, itemHeight);

        return itemHeight;
    }

    private void ConfigureImageButton()
    {
        if (commentImage == null)
            return;

        if (imageButton == null)
            imageButton = commentImage.GetComponent<Button>();

        if (isImageComment)
        {
            if (imageButton == null)
            {
                imageButton = commentImage.gameObject.AddComponent<Button>();
                imageButton.transition = Selectable.Transition.None;
            }

            imageButton.targetGraphic = commentImage;
            imageButton.interactable = true;
            imageButton.onClick.RemoveListener(SelectImage);
            imageButton.onClick.AddListener(SelectImage);
            return;
        }

        if (imageButton != null)
        {
            imageButton.onClick.RemoveListener(SelectImage);
            imageButton.interactable = false;
        }
    }

    private void SelectImage()
    {
        if (commentImage != null && imageSprite != null)
        {
            if (imageSelected != null)
                imageSelected.Invoke(commentImage, imageSprite);
            else
                OSFileNodeOpener.OpenImageViewer(this, imageSprite, commentImage);
        }
    }

    private Image FindCommentImage()
    {
        Image[] images = GetComponentsInChildren<Image>(true);
        for (int i = 0; i < images.Length; i++)
        {
            if (images[i] != null && images[i].gameObject.name == "CommentImage")
                return images[i];
        }

        return null;
    }

    private Image CreateCommentImage()
    {
        GameObject imageObject = new GameObject("CommentImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        imageObject.layer = gameObject.layer;
        imageObject.transform.SetParent(transform, false);
        imageObject.SetActive(false);

        Image image = imageObject.GetComponent<Image>();
        image.raycastTarget = false;

        RectTransform rect = imageObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0.5f);
        rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(imageCommentHeight, imageCommentHeight);

        return image;
    }

    private CommunityImageEffectApplier ResolveCommunityImageEffectApplier()
    {
        if (communityImageEffectApplier == null)
        {
            communityImageEffectApplier =
                GetComponentInParent<CommunityImageEffectApplier>(true);
        }

        return communityImageEffectApplier;
    }

    private float GetImageLeftPadding()
    {
        if (imageCommentLeftPadding > 0f)
            return imageCommentLeftPadding;

        if (textRect == null)
            return 0f;

        if (Mathf.Approximately(textRect.anchorMin.x, 0f))
            return Mathf.Max(0f, textRect.offsetMin.x);

        return Mathf.Max(0f, textRect.anchoredPosition.x - textRect.rect.width * textRect.pivot.x);
    }

    private float GetTextWidth(float fallbackWidth)
    {
        float width = GetLayoutWidth(textRect);
        if (width > 0f)
            return width;

        float rootWidth = GetLayoutWidth(itemRect);
        if (rootWidth <= 0f)
            rootWidth = fallbackWidth;

        if (textRect != null)
            rootWidth += textRect.sizeDelta.x;

        return Mathf.Max(1f, rootWidth);
    }

    private void CaptureTextPadding()
    {
        if (textRect == null)
        {
            topPadding = 0f;
            bottomPadding = 0f;
            return;
        }

        if (Mathf.Approximately(textRect.anchorMin.y, 0f)
            && Mathf.Approximately(textRect.anchorMax.y, 1f))
        {
            topPadding = Mathf.Max(0f, -textRect.offsetMax.y);
            bottomPadding = Mathf.Max(0f, textRect.offsetMin.y);
            return;
        }

        float textHeight = textRect.rect.height > 0f ? textRect.rect.height : defaultItemHeight;
        float totalPadding = Mathf.Max(0f, defaultItemHeight - textHeight);
        topPadding = totalPadding * 0.5f;
        bottomPadding = totalPadding * 0.5f;
    }

    private static float GetLayoutWidth(RectTransform rectTransform)
    {
        if (rectTransform == null)
            return 0f;

        float width = rectTransform.rect.width;
        if (width > 0f)
            return width;

        RectTransform parentRect = rectTransform.parent as RectTransform;
        if (parentRect != null)
        {
            float anchorWidth = parentRect.rect.width * (rectTransform.anchorMax.x - rectTransform.anchorMin.x);
            width = anchorWidth + rectTransform.sizeDelta.x;
            if (width > 0f)
                return width;
        }

        return rectTransform.sizeDelta.x;
    }

}
