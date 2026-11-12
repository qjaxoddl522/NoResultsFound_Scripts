using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ChatPictureMessageView : MonoBehaviour
{
    [SerializeField] private Image thumbnailImage;
    [SerializeField] private OSProgramDefinition imageViewerProgram;
    [SerializeField] private RectTransform messageRect;
    [SerializeField] private RectTransform rowRect;
    [SerializeField] private bool preserveAspect = true;
    [SerializeField] private bool centerCropThumbnail;
    [SerializeField] private float minAspectRatio = 0.75f;
    [SerializeField] private float maxAspectRatio = 2.4f;
    [SerializeField] private Vector2 thumbnailInset = new Vector2(7f, 7f);
    [SerializeField] private bool disableLayoutElements = true;
    [SerializeField] private bool disableRowHeightFitter = true;

    private Button thumbnailButton;
    private Sprite currentSprite;
    private readonly List<Sprite> currentPictures = new List<Sprite>();

    public void SetPicture(Sprite picture)
    {
        currentPictures.Clear();
        if (picture != null)
        {
            currentPictures.Add(picture);
            RegisterPictureSource(picture);
        }

        ApplyCurrentThumbnail(picture);
    }

    public void SetPictures(IReadOnlyList<Sprite> pictures)
    {
        currentPictures.Clear();
        if (pictures != null)
        {
            for (int i = 0; i < pictures.Count; i++)
            {
                if (pictures[i] != null)
                {
                    currentPictures.Add(pictures[i]);
                    RegisterPictureSource(pictures[i]);
                }
            }
        }

        ApplyCurrentThumbnail(FindFirstValidSprite(currentPictures));
    }

    private void ApplyCurrentThumbnail(Sprite picture)
    {
        CacheReferences();
        currentSprite = picture;

        if (thumbnailImage == null)
            return;

        thumbnailImage.sprite = centerCropThumbnail
            ? SpriteUtility.GetCenterCroppedSquare(currentSprite)
            : currentSprite;
        thumbnailImage.preserveAspect = preserveAspect;
        thumbnailImage.enabled = currentSprite != null;
        thumbnailImage.raycastTarget = currentSprite != null;

        ApplyRectHeightSize();
        ConfigureButton();
    }

    private void ConfigureButton()
    {
        if (thumbnailImage == null)
            return;

        if (thumbnailButton == null)
            thumbnailButton = thumbnailImage.GetComponent<Button>();

        if (thumbnailButton == null)
        {
            thumbnailButton = thumbnailImage.gameObject.AddComponent<Button>();
            thumbnailButton.transition = Selectable.Transition.None;
        }

        thumbnailButton.targetGraphic = thumbnailImage;
        thumbnailButton.onClick.RemoveListener(OpenCurrentPicture);
        thumbnailButton.interactable = currentSprite != null;

        if (currentSprite != null)
            thumbnailButton.onClick.AddListener(OpenCurrentPicture);
    }

    private void OpenCurrentPicture()
    {
        if (currentSprite == null)
            return;

        if (imageViewerProgram == null)
        {
            Debug.LogWarning("채팅 이미지 뷰어 프로그램 SO가 지정되지 않았습니다.", this);
            return;
        }

        OSProgramManager manager = GetComponentInParent<OSProgramManager>();
        if (manager == null)
            manager = FindFirstObjectByType<OSProgramManager>();

        if (manager == null)
        {
            Debug.LogWarning("채팅 이미지 뷰어를 열 OSProgramManager를 찾지 못했습니다.", this);
            return;
        }

        OSProgramWindow window = manager.OpenProgram(imageViewerProgram, true);
        if (window == null)
            return;

        ImageViewerController viewer = window.GetComponentInChildren<ImageViewerController>(true);
        if (viewer == null)
        {
            Debug.LogWarning("이미지 뷰어 프리팹에 ImageViewerController가 없습니다.", window);
            return;
        }

        BuildConversationPictureList(out List<Sprite> conversationPictures, out int startIndex);
        viewer.Show(conversationPictures, startIndex, thumbnailImage);
    }

    private void BuildConversationPictureList(out List<Sprite> result, out int startIndex)
    {
        result = new List<Sprite>();
        startIndex = -1;

        ChatScenarioView chatView = GetComponentInParent<ChatScenarioView>();
        ChatPictureMessageView[] pictureMessages = chatView != null
            ? chatView.GetComponentsInChildren<ChatPictureMessageView>(false)
            : new[] { this };

        for (int i = 0; i < pictureMessages.Length; i++)
        {
            ChatPictureMessageView pictureMessage = pictureMessages[i];
            if (pictureMessage == null)
                continue;

            if (pictureMessage == this)
                startIndex = result.Count;

            pictureMessage.AppendPicturesTo(result);
        }

        if (result.Count == 0 && currentSprite != null)
            result.Add(currentSprite);

        if (startIndex < 0 || startIndex >= result.Count)
            startIndex = 0;
    }

    private void AppendPicturesTo(List<Sprite> target)
    {
        if (target == null)
            return;

        if (currentPictures.Count == 0)
        {
            if (currentSprite != null)
                target.Add(currentSprite);
            return;
        }

        for (int i = 0; i < currentPictures.Count; i++)
        {
            if (currentPictures[i] != null)
                target.Add(currentPictures[i]);
        }
    }

    private void CacheReferences()
    {
        if (thumbnailImage == null)
            thumbnailImage = GetComponent<Image>();

        if (thumbnailImage == null)
        {
            Transform namedImage = FindChildByName(transform, "Image");
            if (namedImage != null)
                thumbnailImage = namedImage.GetComponent<Image>();
        }

        if (thumbnailImage == null)
        {
            Image[] images = GetComponentsInChildren<Image>(true);
            if (images != null && images.Length > 0)
                thumbnailImage = images[images.Length - 1];
        }

        if (thumbnailButton == null && thumbnailImage != null)
            thumbnailButton = thumbnailImage.GetComponent<Button>();

        if (messageRect == null)
            messageRect = ResolveMessageRect();

        if (rowRect == null)
            rowRect = ResolveRowRect();
    }

    private void ApplyRectHeightSize()
    {
        if (messageRect == null)
            messageRect = ResolveMessageRect();

        if (rowRect == null)
            rowRect = ResolveRowRect();

        float height = ResolveMessageHeight();
        float aspectRatio = Mathf.Clamp(GetSpriteAspectRatio(currentSprite), GetMinAspectRatio(), GetMaxAspectRatio());
        float width = height * aspectRatio;

        if (messageRect != null)
        {
            messageRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            messageRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        }

        if (rowRect != null)
            rowRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);

        ApplyThumbnailInset();
        DisableLayoutComponents();
        DisableHeightFitter();
    }

    private float ResolveMessageHeight()
    {
        float height = ReadRectHeight(messageRect);

        if (height > 0f)
            return height;

        height = ReadRectHeight(rowRect);

        if (height > 0f)
            return height;

        if (thumbnailImage != null)
        {
            RectTransform thumbnailRect = thumbnailImage.transform as RectTransform;
            height = ReadRectHeight(thumbnailRect);
        }

        return height > 0f ? height : 100f;
    }

    private static float ReadRectHeight(RectTransform rect)
    {
        if (rect == null)
            return 0f;

        float height = rect.rect.height;

        if (height > 0f)
            return height;

        return Mathf.Max(0f, rect.sizeDelta.y);
    }

    private void ApplyThumbnailInset()
    {
        if (thumbnailImage == null || messageRect == null)
            return;

        RectTransform thumbnailRect = thumbnailImage.transform as RectTransform;

        if (thumbnailRect == null || thumbnailRect == messageRect || thumbnailRect.parent != messageRect)
            return;

        thumbnailRect.anchorMin = Vector2.zero;
        thumbnailRect.anchorMax = Vector2.one;
        thumbnailRect.offsetMin = thumbnailInset;
        thumbnailRect.offsetMax = -thumbnailInset;
    }

    private void DisableLayoutComponents()
    {
        if (!disableLayoutElements)
            return;

        DisableLayoutElement(rowRect);
        DisableLayoutElement(messageRect);
    }

    private void DisableHeightFitter()
    {
        if (!disableRowHeightFitter || rowRect == null)
            return;

        MessageRowHeightFitter heightFitter = rowRect.GetComponent<MessageRowHeightFitter>();

        if (heightFitter != null)
            heightFitter.enabled = false;
    }

    private void DisableLayoutElement(RectTransform rect)
    {
        if (rect == null)
            return;

        LayoutElement layoutElement = rect.GetComponent<LayoutElement>();

        if (layoutElement != null)
            layoutElement.enabled = false;
    }

    private RectTransform ResolveMessageRect()
    {
        if (thumbnailImage != null && thumbnailImage.transform.parent is RectTransform parentRect)
            return parentRect;

        return transform as RectTransform;
    }

    private RectTransform ResolveRowRect()
    {
        if (messageRect != null && messageRect.parent is RectTransform parentRect)
            return parentRect;

        return transform as RectTransform;
    }

    private float GetMinAspectRatio()
    {
        return Mathf.Max(0.01f, minAspectRatio);
    }

    private float GetMaxAspectRatio()
    {
        return Mathf.Max(GetMinAspectRatio(), maxAspectRatio);
    }

    private static float GetSpriteAspectRatio(Sprite sprite)
    {
        if (sprite == null || sprite.rect.height <= 0f)
            return 1f;

        return Mathf.Max(0.01f, sprite.rect.width / sprite.rect.height);
    }

    private static Sprite FindFirstValidSprite(IReadOnlyList<Sprite> pictures)
    {
        if (pictures == null)
            return null;

        for (int i = 0; i < pictures.Count; i++)
        {
            if (pictures[i] != null)
                return pictures[i];
        }

        return null;
    }

    private static void RegisterPictureSource(Sprite picture)
    {
        if (picture != null)
            SavedPhotoRuntime.RegisterSource(ImageViewerController.BuildSourceId(picture), picture);
    }

    private static Transform FindChildByName(Transform root, string childName)
    {
        if (root == null)
            return null;

        if (root.name == childName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildByName(root.GetChild(i), childName);

            if (found != null)
                return found;
        }

        return null;
    }
}
