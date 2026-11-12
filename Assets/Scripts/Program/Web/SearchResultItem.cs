using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

public class SearchResultItem : MonoBehaviour
{
    private const float ExpandedBottomPadding = 0f;
    private const float ExpandedImageBottomSpacing = 16f;
    private const float ExpandedImageMaxHeight = 360f;
    private const float ExpandedImageMinHeight = 120f;
    private const float CollapsedPreviewImageSpacing = 10f;

    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text categoryText;
    [SerializeField] private TMP_Text authorText;
    [SerializeField] private TMP_Text previewText;
    [SerializeField] private TMP_Text commentText;
    [SerializeField] private TMP_Text moderationText;
    [SerializeField] private Image postImage;
    [SerializeField] private GameObject commentIcon;
    [SerializeField] private Button postImageButton;
    [SerializeField] private Button clickButton;
    [SerializeField] private Button arrowButton;
    [SerializeField] private Button bookmarkButton;
    [SerializeField] private Image bookmarkImage;
    [SerializeField] private Sprite bookmarkOffSprite;
    [SerializeField] private Sprite bookmarkOnSprite;
    [SerializeField] private GameObject separatorLine;
    [SerializeField] private RectTransform commentGroup;
    [SerializeField] private RectTransform commentListRoot;
    [SerializeField] private CommentItem commentItemPrefab;
    [SerializeField] private CommentItem replyCommentItemPrefab;
    [Header("Expanded Layout Spacing")]
    [SerializeField, Min(0f)] private float expandedTitleContentSpacing = 12f;
    [SerializeField, Min(0f)] private float expandedBodyAuthorSpacing = 12f;
    [SerializeField, Min(0f)] private float expandedAuthorCommentsSpacing = 12f;
    [SerializeField, Range(0f, 1f)] private float readSaturationMultiplier = 0.42f;
    [SerializeField, Range(0f, 1f)] private float readValueMultiplier = 0.68f;
    [SerializeField, Range(0f, 1f)] private float readOpacityMultiplier = 0.62f;

    private readonly List<GameObject> spawnedComments = new List<GameObject>();
    private readonly Dictionary<CommentItem, Stack<CommentItem>> commentPools = new Dictionary<CommentItem, Stack<CommentItem>>();
    private readonly Dictionary<GameObject, CommentItem> commentSources = new Dictionary<GameObject, CommentItem>();
    private readonly List<SelectableTMPText> selectableTexts = new List<SelectableTMPText>();
    private Transform commentPoolRoot;
    private RectTransform itemRect;
    private RectTransform titleRect;
    private RectTransform authorRect;
    private RectTransform previewRect;
    private RectTransform postImageRect;
    private LayoutElement layoutElement;
    private GameObject clickAreaObject;
    private WebSearchHit hit;
    private Action<WebSearchHit> hitSelected;
    private Action layoutChanged;
    private Action<Image, Sprite> imageSelected;
    private Func<WebSearchHit, bool> bookmarkToggled;
    private Func<WebSearchHit, bool> bookmarkStateResolver;
    private Func<WebSearchHit, bool> readStateResolver;
    private Action<WebSearchHit> readMarked;
    private Sprite originalPostImageSprite;
    private string communitySiteAddress = string.Empty;
    private Color originalTitleColor;
    private Color originalCategoryColor;
    private Color originalAuthorColor;
    private Color originalPreviewColor;
    private Color originalCommentColor;
    private Color originalModerationColor;
    private Color originalPostImageColor = Color.white;
    private float defaultItemHeight;
    private float defaultTitleHeight;
    private Vector2 defaultTitleOffsetMin;
    private Vector2 defaultTitleOffsetMax;
    private float defaultAuthorHeight;
    private Vector2 defaultAuthorOffsetMin;
    private Vector2 defaultAuthorOffsetMax;
    private float defaultPreviewHeight;
    private Vector2 defaultPreviewOffsetMin;
    private Vector2 defaultPreviewOffsetMax;
    private Vector2 defaultPostImageAnchorMin;
    private Vector2 defaultPostImageAnchorMax;
    private Vector2 defaultPostImageAnchoredPosition;
    private Vector2 defaultPostImageSizeDelta;
    private Vector2 defaultPostImagePivot;
    private TextOverflowModes defaultTitleOverflowMode;
    private TextOverflowModes defaultAuthorOverflowMode;
    private TextOverflowModes defaultPreviewOverflowMode;
    private bool hasDefaultLayout;
    private bool hasOriginalColors;
    private bool hasHit;
    private bool isExpanded;
    private bool isBookmarked;
    private bool isRead;
    private bool ignoreHitPreviewSnippet;
    private string currentModeratedBy = string.Empty;
    private string currentModerationReason = string.Empty;
    private CommunityImageEffectApplier communityImageEffectApplier;
    private SearchResultState resultState;

    public SearchResultState State => resultState;
    public bool IsExpanded => isExpanded;
    public float CurrentHeight => layoutElement != null && layoutElement.preferredHeight > 0f
        ? layoutElement.preferredHeight
        : itemRect != null ? itemRect.rect.height : 0f;
    public bool HasActiveTextSelection
    {
        get
        {
            GetComponentsInChildren(false, selectableTexts);
            foreach (SelectableTMPText text in selectableTexts)
                if (text.IsSelectionInUse)
                    return true;
            return false;
        }
    }

    private void Awake()
    {
        CacheReferences();
    }

    private void OnEnable()
    {
        RefreshLocaleSubscription();
    }

    private void RefreshLocaleSubscription()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        if (isActiveAndEnabled && resultState == null)
            LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
    }

    private void OnDestroy()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;

        if (clickButton != null)
            clickButton.onClick.RemoveListener(Select);

        if (arrowButton != null)
            arrowButton.onClick.RemoveListener(CollapseFromArrow);

        if (postImageButton != null)
            postImageButton.onClick.RemoveListener(SelectImage);

        if (bookmarkButton != null)
            bookmarkButton.onClick.RemoveListener(ToggleBookmark);
    }

    public void Configure(
        WebSearchHit hit,
        Action<WebSearchHit> selected,
        Action layoutChanged = null,
        Action<Image, Sprite> imageSelected = null,
        Func<WebSearchHit, bool> bookmarkToggled = null,
        Func<WebSearchHit, bool> bookmarkStateResolver = null,
        Func<WebSearchHit, bool> readStateResolver = null,
        Action<WebSearchHit> readMarked = null,
        string communitySiteAddress = null,
        SearchResultState state = null)
    {
        ClearTextSelections();
        resultState = state;
        RefreshLocaleSubscription();
        if (state != null)
            hit = state.Hit;
        this.hit = hit;
        hitSelected = selected;
        this.layoutChanged = layoutChanged;
        this.imageSelected = imageSelected;
        this.bookmarkToggled = bookmarkToggled;
        this.bookmarkStateResolver = bookmarkStateResolver;
        this.readStateResolver = readStateResolver;
        this.readMarked = readMarked;
        this.communitySiteAddress = communitySiteAddress ?? string.Empty;
        hasHit = true;
        isExpanded = state != null && state.IsExpanded;
        ignoreHitPreviewSnippet = false;

        CacheReferences();
        ConfigureArrowButton();
        SetArrowButtonVisible(isExpanded);
        CaptureOriginalColors();

        if (titleText != null)
            titleText.text = GetDisplayTitle(hit);

        if (categoryText != null)
            categoryText.text = hit.Category;

        SetAuthorText(BuildAuthorLine(hit.CommunityPost));

        if (previewText != null)
        {
            previewText.text = isExpanded ? BuildExpandedText(hit.CommunityPost) : GetCollapsedPreviewText();
            ConfigurePreviewTextInteractions();
        }

        SetPostImage(
            hit.CommunityPost != null ? hit.CommunityPost.ImageSprite : null,
            hit.CommunityPost != null ? hit.CommunityPost.ImageFilterStrength : 1f);
        if (isExpanded)
            ApplyExpandedLayout();
        else
            ApplyCollapsedLayout();
        SetCommentCount(CommunityPostLocalization.GetCommentCount(hit.CommunityPost));
        SetModerationInfo(string.Empty, string.Empty);
        SetBookmarkVisible(bookmarkToggled != null);
        SetBookmarked(bookmarkStateResolver != null && bookmarkStateResolver(hit));
        SetRead(readStateResolver != null && readStateResolver(hit));
        ConfigureHeaderTextClickRelays();

        if (clickButton != null)
        {
            clickButton.onClick.RemoveListener(Select);
            clickButton.onClick.AddListener(Select);
        }

        if (bookmarkButton != null)
        {
            bookmarkButton.onClick.RemoveListener(ToggleBookmark);
            bookmarkButton.onClick.AddListener(ToggleBookmark);
        }

        RecordLayoutState();
    }

    public void SetBookmarked(bool bookmarked)
    {
        isBookmarked = bookmarked;

        if (bookmarkImage != null)
            bookmarkImage.sprite = isBookmarked && bookmarkOnSprite != null ? bookmarkOnSprite : bookmarkOffSprite;
    }

    public void SetRead(bool read)
    {
        isRead = read;
        ApplyReadVisualState();
    }

    public void SetSeparatorVisible(bool visible)
    {
        if (separatorLine == null)
        {
            Transform separator = transform.Find("Line");
            separatorLine = separator != null ? separator.gameObject : null;
        }

        if (separatorLine != null)
            separatorLine.SetActive(visible);
    }

    public void ResetForReuse()
    {
        // Detach before resetting the visual card so the saved post stays expanded.
        ClearTextSelections();
        resultState = null;
        layoutChanged = null;
        isExpanded = false;
        SetArrowButtonVisible(false);
        ClearComments();
    }

    private void ClearTextSelections()
    {
        GetComponentsInChildren(true, selectableTexts);
        foreach (SelectableTMPText text in selectableTexts)
            text.ClearSelection();
    }

    private void SetBookmarkVisible(bool visible)
    {
        if (bookmarkButton != null)
            bookmarkButton.gameObject.SetActive(visible);
    }

    public void ShowExpanded()
    {
        MarkRead();
        SetExpanded(true);
    }

    private void Select()
    {
        if (!hasHit)
            return;

        if (hit.CommunityPost != null)
        {
            if (isExpanded)
                return;
            MarkRead();
            SetExpanded(true);
            return;
        }

        MarkRead();
        hitSelected?.Invoke(hit);
    }

    private void CollapseFromArrow()
    {
        if (!hasHit || !isExpanded || hit.CommunityPost == null)
            return;

        SetExpanded(false);
    }

    private void CacheReferences()
    {
        if (itemRect == null)
            itemRect = GetComponent<RectTransform>();

        if (layoutElement == null)
            layoutElement = GetComponent<LayoutElement>();

        if (titleText == null)
            titleText = FindText("Text_Title");

        if (categoryText == null)
            categoryText = FindText("Text_Category");

        if (authorText == null)
            authorText = FindText("Text_Author");

        if (previewText == null)
            previewText = FindText("Text_Description");

        if (commentText == null)
            commentText = FindText("Comment") ?? FindText("Text_Comment");

        if (moderationText == null)
            moderationText = FindText("Text_Moderation")
                ?? FindText("Text_ModerationInfo")
                ?? FindText("Text_Deletion")
                ?? FindText("ModerationText");

        if (postImage == null)
            postImage = FindImage("PostImage") ?? FindImage("Thumbnail") ?? FindImage("PhotoImage") ?? FindImage("Image");

        if (postImageButton == null && postImage != null)
        {
            postImageButton = postImage.GetComponent<Button>();
            if (postImageButton == null)
            {
                postImageButton = postImage.gameObject.AddComponent<Button>();
                postImageButton.transition = Selectable.Transition.None;
            }
        }

        if (arrowButton == null)
        {
            Transform arrow = FindChild(transform, "ArrowButton");
            arrowButton = arrow != null ? arrow.GetComponent<Button>() : null;
        }

        if (clickAreaObject == null)
        {
            Transform clickArea = FindChild(transform, "ClickArea");
            clickAreaObject = clickArea != null ? clickArea.gameObject : null;
        }

        if (clickButton == null)
            clickButton = clickAreaObject != null
                ? clickAreaObject.GetComponent<Button>()
                : FindFirstButtonExcept(arrowButton);

        if (bookmarkButton == null)
        {
            Transform bookmark = FindChild(transform, "BookmarkButton");
            bookmarkButton = bookmark != null ? bookmark.GetComponent<Button>() : null;
        }

        if (bookmarkImage == null && bookmarkButton != null)
            bookmarkImage = bookmarkButton.GetComponent<Image>();

        if (bookmarkOffSprite == null && bookmarkImage != null)
            bookmarkOffSprite = bookmarkImage.sprite;

        if (bookmarkButton != null)
            bookmarkButton.transform.SetAsLastSibling();

        if (titleRect == null && titleText != null)
            titleRect = titleText.GetComponent<RectTransform>();

        if (authorRect == null && authorText != null)
            authorRect = authorText.GetComponent<RectTransform>();

        if (previewRect == null && previewText != null)
            previewRect = previewText.GetComponent<RectTransform>();

        if (postImageRect == null && postImage != null)
            postImageRect = postImage.GetComponent<RectTransform>();

        CaptureDefaultLayout();
    }

    private void ToggleBookmark()
    {
        if (!hasHit || bookmarkToggled == null)
            return;

        SetBookmarked(bookmarkToggled(hit));
    }

    private void SetCommentCount(int commentCount)
    {
        if (commentText != null)
            commentText.text = Math.Max(0, commentCount).ToString();
    }

    private void ConfigureArrowButton()
    {
        if (arrowButton == null)
            return;

        arrowButton.onClick.RemoveListener(CollapseFromArrow);
        arrowButton.onClick.AddListener(CollapseFromArrow);
        arrowButton.transform.SetAsLastSibling();
    }

    private void SetArrowButtonVisible(bool visible)
    {
        if (arrowButton == null)
            return;

        bool active = visible && hasHit && hit.CommunityPost != null;
        arrowButton.interactable = active;
        arrowButton.gameObject.SetActive(active);
    }

    public void SetModerationInfo(string moderatedBy, string moderationReason)
    {
        CacheReferences();

        currentModeratedBy = moderatedBy != null ? moderatedBy.Trim() : string.Empty;
        currentModerationReason = moderationReason != null ? moderationReason.Trim() : string.Empty;
        RefreshModerationText();
    }

    private static string BuildModerationLine(string moderatedBy, string moderationReason)
    {
        bool hasHandler = !string.IsNullOrEmpty(moderatedBy);
        bool hasReason = !string.IsNullOrEmpty(moderationReason);

        if (hasHandler && hasReason)
            return NineOctoCommunityText.Get(
                "ui.moderation.both",
                "처리자: {0} / 사유: {1}",
                moderatedBy,
                moderationReason);

        if (hasHandler)
            return NineOctoCommunityText.Get("ui.moderation.handler", "처리자: {0}", moderatedBy);

        if (hasReason)
            return NineOctoCommunityText.Get("ui.moderation.reason", "사유: {0}", moderationReason);

        return string.Empty;
    }

    private void HandleSelectedLocaleChanged(Locale _)
    {
        RefreshModerationText();
        RefreshLocalizedCommunityContent();
    }

    private void RefreshModerationText()
    {
        if (moderationText != null)
            moderationText.text = BuildModerationLine(currentModeratedBy, currentModerationReason);

        ApplyReadVisualState();
    }

    private void RefreshLocalizedCommunityContent()
    {
        if (!hasHit || hit.CommunityPost == null)
            return;

        ignoreHitPreviewSnippet = true;
        RefreshContentLayout();
    }

    public void RefreshContentLayout()
    {
        if (!hasHit)
            return;

        ClearTextSelections();

        if (titleText != null)
            titleText.text = GetDisplayTitle(hit);

        SetAuthorText(BuildAuthorLine(hit.CommunityPost));

        if (previewText != null)
        {
            previewText.text = isExpanded ? BuildExpandedText(hit.CommunityPost) : GetCollapsedPreviewText();
            ConfigurePreviewTextInteractions();
        }

        SetCommentCount(CommunityPostLocalization.GetCommentCount(hit.CommunityPost));

        if (isExpanded)
            ApplyExpandedLayout();
        else
            ApplyCollapsedLayout();

        ApplyReadVisualState();
        RecordLayoutState();
        layoutChanged?.Invoke();
    }

    private void SetCommentUiVisible(bool visible)
    {
        if (commentText != null)
            commentText.gameObject.SetActive(visible);

        if (commentIcon != null)
            commentIcon.SetActive(visible);
    }

    private void SetAuthorText(string author)
    {
        if (authorText == null)
            return;

        string value = author != null ? author.Trim() : string.Empty;
        authorText.text = value;
        authorText.gameObject.SetActive(!string.IsNullOrEmpty(value));
    }

    private string BuildAuthorLine(PostDataSO post)
    {
        if (post == null)
            return string.Empty;

        return post.AuthorId != null ? post.AuthorId.Trim() : string.Empty;
    }

    private void SetExpanded(bool expanded)
    {
        if (!hasHit || hit.CommunityPost == null)
            return;

        isExpanded = expanded;
        SetArrowButtonVisible(isExpanded);

        if (titleText != null)
            titleText.text = GetDisplayTitle(hit);

        SetAuthorText(BuildAuthorLine(hit.CommunityPost));
        ConfigureHeaderTextClickRelays();

        if (previewText != null)
        {
            previewText.text = isExpanded ? BuildExpandedText(hit.CommunityPost) : GetCollapsedPreviewText();
            ConfigurePreviewTextInteractions();
        }

        SetPostImage(
            hit.CommunityPost.ImageSprite,
            hit.CommunityPost.ImageFilterStrength);

        if (isExpanded)
            ApplyExpandedLayout();
        else
            ApplyCollapsedLayout();

        ApplyReadVisualState();
        RecordLayoutState();
        layoutChanged?.Invoke();
    }

    private string GetCollapsedPreviewText()
    {
        if (!ignoreHitPreviewSnippet && !string.IsNullOrWhiteSpace(hit.PreviewSnippet))
            return hit.PreviewSnippet;

        return hit.CommunityPost != null
            ? CommunityPostLocalization.GetPreview(hit.CommunityPost)
            : hit.PreviewSnippet ?? string.Empty;
    }

    private void MarkRead()
    {
        if (!hasHit)
            return;

        readMarked?.Invoke(hit);
        SetRead(readStateResolver != null && readStateResolver(hit));
    }

    private void CaptureDefaultLayout()
    {
        if (hasDefaultLayout)
            return;

        defaultItemHeight = layoutElement != null && layoutElement.preferredHeight > 0f
            ? layoutElement.preferredHeight
            : itemRect != null ? itemRect.rect.height : 0f;

        defaultTitleHeight = titleRect != null ? titleRect.rect.height : 0f;
        defaultTitleOffsetMin = titleRect != null ? titleRect.offsetMin : Vector2.zero;
        defaultTitleOffsetMax = titleRect != null ? titleRect.offsetMax : Vector2.zero;
        defaultAuthorHeight = authorRect != null ? authorRect.rect.height : 0f;
        defaultAuthorOffsetMin = authorRect != null ? authorRect.offsetMin : Vector2.zero;
        defaultAuthorOffsetMax = authorRect != null ? authorRect.offsetMax : Vector2.zero;
        defaultPreviewHeight = previewRect != null ? previewRect.rect.height : 0f;
        defaultPreviewOffsetMin = previewRect != null ? previewRect.offsetMin : Vector2.zero;
        defaultPreviewOffsetMax = previewRect != null ? previewRect.offsetMax : Vector2.zero;
        defaultPostImageAnchorMin = postImageRect != null ? postImageRect.anchorMin : Vector2.zero;
        defaultPostImageAnchorMax = postImageRect != null ? postImageRect.anchorMax : Vector2.zero;
        defaultPostImageAnchoredPosition = postImageRect != null ? postImageRect.anchoredPosition : Vector2.zero;
        defaultPostImageSizeDelta = postImageRect != null ? postImageRect.sizeDelta : Vector2.zero;
        defaultPostImagePivot = postImageRect != null ? postImageRect.pivot : Vector2.zero;
        defaultTitleOverflowMode = titleText != null ? titleText.overflowMode : TextOverflowModes.Ellipsis;
        defaultAuthorOverflowMode = authorText != null ? authorText.overflowMode : TextOverflowModes.Ellipsis;
        defaultPreviewOverflowMode = previewText != null ? previewText.overflowMode : TextOverflowModes.Ellipsis;

        hasDefaultLayout = defaultItemHeight > 0f;
    }

    private void CaptureOriginalColors()
    {
        if (hasOriginalColors)
            return;

        originalTitleColor = titleText != null ? titleText.color : Color.white;
        originalCategoryColor = categoryText != null ? categoryText.color : Color.white;
        originalAuthorColor = authorText != null ? authorText.color : Color.white;
        originalPreviewColor = previewText != null ? previewText.color : Color.white;
        originalCommentColor = commentText != null ? commentText.color : Color.white;
        originalModerationColor = moderationText != null ? moderationText.color : Color.white;
        originalPostImageColor = postImage != null ? postImage.color : Color.white;
        hasOriginalColors = true;
    }

    private void ApplyReadVisualState()
    {
        CaptureOriginalColors();

        bool dimReadState = isRead && !isExpanded;
        SetGraphicColor(titleText, dimReadState ? DimReadColor(originalTitleColor) : originalTitleColor);
        SetGraphicColor(categoryText, dimReadState ? DimReadColor(originalCategoryColor) : originalCategoryColor);
        SetGraphicColor(authorText, dimReadState ? DimReadColor(originalAuthorColor) : originalAuthorColor);
        SetGraphicColor(previewText, dimReadState ? DimReadColor(originalPreviewColor) : originalPreviewColor);
        SetGraphicColor(commentText, dimReadState ? DimReadColor(originalCommentColor) : originalCommentColor);
        SetGraphicColor(moderationText, dimReadState ? DimReadColor(originalModerationColor) : originalModerationColor);
        SetGraphicColor(postImage, dimReadState ? DimReadColor(originalPostImageColor) : originalPostImageColor);
    }

    private Color DimReadColor(Color source)
    {
        Color.RGBToHSV(source, out float hue, out float saturation, out float value);
        Color result = Color.HSVToRGB(hue, saturation * readSaturationMultiplier, value * readValueMultiplier);
        // 검은색 계열은 채도와 명도만 낮춰도 거의 달라 보이지 않는다.
        // 알파도 함께 낮춰 흰 목록 배경 위에서 확실한 읽음(회색) 상태가 되게 한다.
        result.a = source.a * readOpacityMultiplier;
        return result;
    }

    private static void SetGraphicColor(Graphic graphic, Color color)
    {
        if (graphic != null)
            graphic.color = color;
    }

    private void ApplyCollapsedLayout()
    {
        CaptureDefaultLayout();
        SetClickAreaActive(true);

        // Recycled cards may still carry the previous post's expanded geometry.
        RestorePostImageLayout();
        RestoreRectOffsets(titleRect, defaultTitleOffsetMin, defaultTitleOffsetMax);
        RestoreRectOffsets(authorRect, defaultAuthorOffsetMin, defaultAuthorOffsetMax);
        RestoreRectOffsets(previewRect, defaultPreviewOffsetMin, defaultPreviewOffsetMax);
        SetItemHeight(defaultItemHeight);

        SetTextCompact(titleText, defaultTitleOverflowMode);
        ApplyManualEllipsis(titleText, titleRect, defaultTitleHeight);
        SetTextCompact(authorText, defaultAuthorOverflowMode);
        ApplyManualEllipsis(authorText, authorRect, defaultAuthorHeight);

        SetTextPreviewCollapsed(previewText, defaultPreviewOverflowMode);
        ApplyCollapsedPreviewWidth();
        SetCommentUiVisible(true);

        // 접힘 상태에서는 펼침용 댓글 영역을 비우고 숨긴다.
        ClearComments();
        RectTransform collapsedGroup = commentGroup != null ? commentGroup : commentListRoot;
        if (collapsedGroup != null)
            collapsedGroup.gameObject.SetActive(false);

        ApplyManualEllipsis(previewText, previewRect, defaultPreviewHeight);
        // Virtualized collapsed cards already have an explicit size and position.
        if (resultState == null)
            RebuildItemLayout();
    }

    private void ApplyCollapsedPreviewWidth()
    {
        if (previewRect == null)
            return;

        Vector2 offsetMin = previewRect.offsetMin;
        Vector2 offsetMax = previewRect.offsetMax;
        offsetMin.x = defaultPreviewOffsetMin.x;
        offsetMax.x = defaultPreviewOffsetMax.x;

        if (HasPostImage() && postImageRect != null && previewRect.parent == postImageRect.parent)
        {
            float imageLeftOffsetFromRight = postImageRect.anchoredPosition.x - postImageRect.rect.width;
            offsetMax.x = Mathf.Min(
                offsetMax.x,
                imageLeftOffsetFromRight - CollapsedPreviewImageSpacing);
        }

        previewRect.offsetMin = offsetMin;
        previewRect.offsetMax = offsetMax;
    }

    private void ApplyExpandedPreviewWidth()
    {
        if (previewRect == null)
            return;

        Vector2 offsetMin = previewRect.offsetMin;
        Vector2 offsetMax = previewRect.offsetMax;
        float leftInset = Mathf.Max(0f, offsetMin.x);
        offsetMax.x = -leftInset;

        previewRect.offsetMin = offsetMin;
        previewRect.offsetMax = offsetMax;
    }

    private void ApplyExpandedLayout()
    {
        CaptureDefaultLayout();
        SetClickAreaActive(false);

        RestoreRectOffsets(titleRect, defaultTitleOffsetMin, defaultTitleOffsetMax);
        RestoreRectOffsets(authorRect, defaultAuthorOffsetMin, defaultAuthorOffsetMax);
        RestoreRectOffsets(previewRect, defaultPreviewOffsetMin, defaultPreviewOffsetMax);
        ApplyExpandedPreviewWidth();
        SetTextExpanded(titleText);
        SetTextCompact(authorText, defaultAuthorOverflowMode);
        SetTextExpanded(previewText);
        SetCommentUiVisible(false);

        float titleHeight = GetPreferredHeightWithDefaultPadding(titleText, titleRect, defaultTitleHeight);
        SetRectHeight(titleRect, titleHeight);
        float titleBottom = Mathf.Abs(titleRect != null ? titleRect.anchoredPosition.y : 0f) + titleHeight;

        float contentTop = titleBottom + expandedTitleContentSpacing;

        if (HasPostImage())
            contentTop = PlaceExpandedImage(contentTop) + ExpandedImageBottomSpacing;

        if (previewRect != null)
        {
            Vector2 anchoredPosition = previewRect.anchoredPosition;
            anchoredPosition.y = -contentTop;
            previewRect.anchoredPosition = anchoredPosition;
        }

        float previewHeight = GetPreferredHeight(previewText, previewRect, 0f);
        SetRectHeight(previewRect, previewHeight);

        float contentBottom = contentTop + previewHeight;
        contentBottom = PlaceExpandedAuthor(contentBottom);

        // 본문 바로 아래에 댓글 리스트를 배치하고, 카드 높이를 내용에 딱 맞춘다.
        // (펼침에는 최소 높이를 강제하지 않아 아래쪽 빈 공간이 생기지 않는다.)
        float commentsBottom = PopulateComments(contentBottom);

        float bottomPadding = spawnedComments.Count == 0
            ? expandedAuthorCommentsSpacing
            : ExpandedBottomPadding;
        float expandedHeight = commentsBottom + bottomPadding;
        SetItemHeight(expandedHeight);
        if (resultState == null)
            RebuildItemLayout();
    }

    private void SetClickAreaActive(bool active)
    {
        if (clickAreaObject != null && clickAreaObject.activeSelf != active)
            clickAreaObject.SetActive(active);
    }

    private float PopulateComments(float contentBottom)
    {
        ClearComments();

        // 보여주고/배치/측정할 대상은 CommentGroup, CommentItem을 담을 부모는 CommentList.
        RectTransform group = commentGroup != null ? commentGroup : commentListRoot;
        RectTransform spawnParent = commentListRoot != null ? commentListRoot : commentGroup;

        if (group == null || spawnParent == null || !hasHit || hit.CommunityPost == null)
        {
            if (group != null)
                group.gameObject.SetActive(false);

            return contentBottom;
        }

        int commentCount = CommunityPostLocalization.GetCommentCount(hit.CommunityPost);
        if (commentCount <= 0 || commentItemPrefab == null)
        {
            group.gameObject.SetActive(false);
            return contentBottom;
        }

        group.gameObject.SetActive(true);

        for (int i = 0; i < commentCount; i++)
        {
            string text = CommunityPostLocalization.GetComment(hit.CommunityPost, i).Trim();
            if (string.IsNullOrEmpty(text))
                continue;

            CommentItem prefab = CommunityPostLocalization.IsReplyComment(hit.CommunityPost, i)
                && replyCommentItemPrefab != null
                    ? replyCommentItemPrefab
                    : commentItemPrefab;
            CommentItem item = AcquireComment(prefab, spawnParent);
            item.gameObject.SetActive(true);
            Sprite commentImage = hit.CommunityPost.TryGetCommentImageSprite(i, out Sprite imageSprite) ? imageSprite : null;
            string commentImageFileName = hit.CommunityPost.TryGetCommentImageSourceId(i, communitySiteAddress, out string sourceId)
                ? sourceId
                : string.Empty;
            item.Configure(text, commentImage, imageSelected, commentImageFileName);
            spawnedComments.Add(item.gameObject);
        }

        // 줄바꿈 높이를 측정하기 전에 자식 너비를 확정한다. 이 카드의 댓글 영역만 갱신한다.
        LayoutRebuilder.ForceRebuildLayoutImmediate(group);
        RefreshCommentItemHeights(spawnParent);

        // 댓글 → 목록 → 그룹 → 카드 순서로 높이를 확정한다.
        // 그룹은 목록의 실제 높이를 사용한다(childControlHeight가 꺼져 있음).
        if (spawnParent != group)
            LayoutRebuilder.ForceRebuildLayoutImmediate(spawnParent);
        LayoutRebuilder.ForceRebuildLayoutImmediate(group);

        float groupY = -(contentBottom + expandedAuthorCommentsSpacing);
        Vector2 position = group.anchoredPosition;
        position.y = groupY;
        group.anchoredPosition = position;

        return Mathf.Abs(groupY) + group.rect.height;
    }

    private void RefreshCommentItemHeights(RectTransform spawnParent)
    {
        float parentWidth = spawnParent != null ? spawnParent.rect.width : 0f;

        for (int i = 0; i < spawnedComments.Count; i++)
        {
            if (spawnedComments[i] == null)
                continue;

            CommentItem item = spawnedComments[i].GetComponent<CommentItem>();
            if (item != null)
                item.RefreshHeight(parentWidth);
        }
    }

    private void ClearComments()
    {
        for (int i = 0; i < spawnedComments.Count; i++)
        {
            GameObject comment = spawnedComments[i];
            if (comment == null)
                continue;

            comment.GetComponentsInChildren(true, selectableTexts);
            foreach (SelectableTMPText text in selectableTexts)
                text.ClearSelection();
            comment.SetActive(false);
            comment.transform.SetParent(GetCommentPoolRoot(), false);
            CommentItem prefab = commentSources[comment];
            commentPools[prefab].Push(comment.GetComponent<CommentItem>());
        }

        spawnedComments.Clear();
    }

    private CommentItem AcquireComment(CommentItem prefab, RectTransform parent)
    {
        if (!commentPools.TryGetValue(prefab, out Stack<CommentItem> pool))
        {
            pool = new Stack<CommentItem>();
            commentPools.Add(prefab, pool);
        }

        CommentItem item = null;
        while (pool.Count > 0 && item == null)
            item = pool.Pop();
        if (item == null)
        {
            item = Instantiate(prefab, parent, false);
            commentSources[item.gameObject] = prefab;
        }
        else
        {
            item.transform.SetParent(parent, false);
        }
        item.transform.SetAsLastSibling();
        return item;
    }

    private Transform GetCommentPoolRoot()
    {
        if (commentPoolRoot == null)
        {
            var pool = new GameObject("CommentPool", typeof(RectTransform));
            pool.transform.SetParent(transform, false);
            pool.SetActive(false);
            commentPoolRoot = pool.transform;
        }
        return commentPoolRoot;
    }

    private void SetItemHeight(float height)
    {
        if (height <= 0f)
            return;

        if (layoutElement != null)
        {
            layoutElement.minHeight = height;
            layoutElement.preferredHeight = height;
        }

        SetRectHeight(itemRect, height);
    }

    private void RecordLayoutState()
    {
        resultState?.RecordLayout(isExpanded, CurrentHeight);
    }

    private void RebuildItemLayout()
    {
        if (itemRect != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(itemRect);
    }

    private static float GetPreferredHeight(TMP_Text text, RectTransform rectTransform, float fallbackHeight)
    {
        if (text == null || rectTransform == null)
            return fallbackHeight;

        float width = GetLayoutWidth(rectTransform);

        text.ForceMeshUpdate(true);
        float preferredHeight = text.GetPreferredValues(text.text, width, 0f).y;
        return Mathf.Max(fallbackHeight, Mathf.Ceil(preferredHeight));
    }

    private static float GetPreferredHeightWithDefaultPadding(TMP_Text text, RectTransform rectTransform, float defaultHeight)
    {
        if (text == null || rectTransform == null)
            return defaultHeight;

        float width = GetLayoutWidth(rectTransform);

        text.ForceMeshUpdate(true);
        int lineCount = Mathf.Max(1, text.textInfo.lineCount);
        if (lineCount <= 1)
            return defaultHeight;

        float singleLineHeight = text.GetPreferredValues("Ag", width, 0f).y;
        float twoLineHeight = text.GetPreferredValues("Ag\nAg", width, 0f).y;
        float additionalLineHeight = Mathf.Max(1f, Mathf.Ceil(twoLineHeight - singleLineHeight));

        return defaultHeight + additionalLineHeight * (lineCount - 1);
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

        return Mathf.Max(1f, rectTransform.sizeDelta.x);
    }

    private static void SetRectHeight(RectTransform rectTransform, float height)
    {
        if (rectTransform != null && height > 0f)
            rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
    }

    private static string BuildExpandedText(PostDataSO post)
    {
        if (post == null)
            return string.Empty;

        // \uB313\uAE00\uC740 \uBCC4\uB3C4 \uD504\uB9AC\uD339(CommentItem)\uC73C\uB85C \uD45C\uC2DC\uD558\uBBC0\uB85C \uBCF8\uBB38\uB9CC \uBC18\uD658\uD55C\uB2E4.
        return CommunityPostContentFormatter.ToRichText(CommunityPostLocalization.GetContent(post)).Trim();
    }

    private void ConfigurePreviewTextInteractions()
    {
        if (previewText == null)
            return;

        SelectableTMPText.Ensure(previewText);

        CommunityPostTextClickRelay textClickRelay = previewText.GetComponent<CommunityPostTextClickRelay>();
        if (textClickRelay == null)
            textClickRelay = previewText.gameObject.AddComponent<CommunityPostTextClickRelay>();

        textClickRelay.Setup(previewText, Select);
        textClickRelay.enabled = !isExpanded;

        CommunityPostLinkOpener textLinkOpener = previewText.GetComponent<CommunityPostLinkOpener>();
        if (textLinkOpener == null)
            textLinkOpener = previewText.gameObject.AddComponent<CommunityPostLinkOpener>();

        textLinkOpener.Setup(previewText, null);

        if (clickButton == null || clickButton.gameObject == previewText.gameObject)
            return;

        CommunityPostLinkOpener clickAreaLinkOpener = clickButton.GetComponent<CommunityPostLinkOpener>();
        if (clickAreaLinkOpener == null)
            clickAreaLinkOpener = clickButton.gameObject.AddComponent<CommunityPostLinkOpener>();

        clickAreaLinkOpener.Setup(previewText, clickButton);
    }

    private void ConfigureHeaderTextClickRelays()
    {
        ConfigureTextClickRelay(titleText);
        ConfigureTextClickRelay(categoryText);
        ConfigureTextClickRelay(authorText);
    }

    private void ConfigureTextClickRelay(TMP_Text text)
    {
        if (text == null)
            return;

        CommunityPostTextClickRelay textClickRelay = text.GetComponent<CommunityPostTextClickRelay>();
        if (textClickRelay == null)
            textClickRelay = text.gameObject.AddComponent<CommunityPostTextClickRelay>();

        textClickRelay.Setup(text, Select);
        textClickRelay.enabled = !isExpanded;
    }

    private void SetPostImage(Sprite sprite, float filterStrength = 1f)
    {
        if (postImage == null)
            return;

        originalPostImageSprite = sprite;
        postImage.sprite = SpriteUtility.GetCenterCroppedSquare(sprite);
        postImage.enabled = sprite != null;
        postImage.gameObject.SetActive(sprite != null);
        ApplyReadVisualState();
        ResolveCommunityImageEffectApplier()?.ApplyPostImage(postImage, filterStrength);

        if (postImageButton != null)
        {
            // The photo itself is the Button target graphic. ColorTint modifies the
            // Image color while hovered, which also changes the VolFx-filtered output.
            // Keep the photo visually stable while retaining its click behaviour.
            postImageButton.transition = Selectable.Transition.None;
            postImageButton.targetGraphic = postImage;
            postImage.raycastTarget = sprite != null;
            postImageButton.interactable = sprite != null;
            postImageButton.onClick.RemoveListener(SelectImage);

            if (sprite != null)
                postImageButton.onClick.AddListener(SelectImage);
        }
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

    private void SelectImage()
    {
        if (!isExpanded)
        {
            Select();
            return;
        }

        if (originalPostImageSprite != null)
        {
            if (imageSelected != null)
                imageSelected.Invoke(postImage, originalPostImageSprite);
            else
                OSFileNodeOpener.OpenImageViewer(this, originalPostImageSprite, postImage);
        }
    }

    private float PlaceExpandedAuthor(float contentBottom)
    {
        if (authorText == null || authorRect == null)
            return contentBottom;

        bool hasAuthor = !string.IsNullOrWhiteSpace(authorText.text);
        authorText.gameObject.SetActive(hasAuthor);

        if (!hasAuthor)
            return contentBottom;

        SetTextCompact(authorText, defaultAuthorOverflowMode);
        SetRectHeight(authorRect, defaultAuthorHeight);

        Vector2 position = authorRect.anchoredPosition;
        position.y = -(contentBottom + expandedBodyAuthorSpacing);
        authorRect.anchoredPosition = position;

        return contentBottom + expandedBodyAuthorSpacing + defaultAuthorHeight;
    }

    private float PlaceExpandedImage(float topY)
    {
        if (postImage == null || postImageRect == null || originalPostImageSprite == null)
            return topY;

        postImage.sprite = originalPostImageSprite;
        postImage.preserveAspect = true;

        float availableWidth = GetLayoutWidth(previewRect);
        if (availableWidth <= 1f && itemRect != null)
            availableWidth = Mathf.Max(1f, itemRect.rect.width + defaultPreviewOffsetMax.x - defaultPreviewOffsetMin.x);

        Vector2 imageSize = GetFittedImageSize(originalPostImageSprite, availableWidth, ExpandedImageMaxHeight);
        if (imageSize.y < ExpandedImageMinHeight)
        {
            float scale = ExpandedImageMinHeight / imageSize.y;
            imageSize = new Vector2(imageSize.x * scale, ExpandedImageMinHeight);

            if (imageSize.x > availableWidth)
            {
                float widthScale = availableWidth / imageSize.x;
                imageSize = new Vector2(availableWidth, imageSize.y * widthScale);
            }
        }

        postImageRect.anchorMin = new Vector2(0.5f, 1f);
        postImageRect.anchorMax = new Vector2(0.5f, 1f);
        postImageRect.pivot = new Vector2(0.5f, 1f);
        postImageRect.anchoredPosition = new Vector2(0f, -topY);
        postImageRect.sizeDelta = imageSize;

        return topY + imageSize.y;
    }

    private void RestorePostImageLayout()
    {
        if (postImageRect == null)
            return;

        postImageRect.anchorMin = defaultPostImageAnchorMin;
        postImageRect.anchorMax = defaultPostImageAnchorMax;
        postImageRect.anchoredPosition = defaultPostImageAnchoredPosition;
        postImageRect.sizeDelta = defaultPostImageSizeDelta;
        postImageRect.pivot = defaultPostImagePivot;

        if (postImage != null)
            postImage.preserveAspect = false;
    }

    private static void RestoreRectOffsets(RectTransform rectTransform, Vector2 defaultOffsetMin, Vector2 defaultOffsetMax)
    {
        if (rectTransform == null)
            return;

        rectTransform.offsetMin = defaultOffsetMin;
        rectTransform.offsetMax = defaultOffsetMax;
    }

    private bool HasPostImage()
    {
        return postImage != null && postImage.sprite != null && postImage.gameObject.activeSelf;
    }

    private static Vector2 GetFittedImageSize(Sprite sprite, float maxWidth, float maxHeight)
    {
        if (sprite == null || sprite.rect.width <= 0f || sprite.rect.height <= 0f)
            return new Vector2(maxWidth, maxHeight);

        float scale = Mathf.Min(maxWidth / sprite.rect.width, maxHeight / sprite.rect.height);
        scale = Mathf.Max(0.01f, scale);

        return new Vector2(sprite.rect.width * scale, sprite.rect.height * scale);
    }

    private static string GetDisplayTitle(WebSearchHit hit)
    {
        if (hit.CommunityPost != null)
        {
            string communityPostTitle = CommunityPostLocalization.GetTitle(hit.CommunityPost).Trim();
            if (!string.IsNullOrEmpty(communityPostTitle))
                return communityPostTitle;

            string contentTitle = WebSearchEntryTextReader.Shorten(
                WebSearchEntryTextReader.NormalizeWhitespace(CommunityPostLocalization.GetPlainContent(hit.CommunityPost)),
                32);

            if (!string.IsNullOrEmpty(contentTitle))
                return contentTitle;
        }

        return hit.Title ?? string.Empty;
    }

    private static void SetTextCompact(TMP_Text text, TextOverflowModes overflowMode)
    {
        if (text == null)
            return;

        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = overflowMode;
        text.ForceMeshUpdate(true);
    }

    private static void SetTextPreviewCollapsed(TMP_Text text, TextOverflowModes overflowMode)
    {
        if (text == null)
            return;

        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = overflowMode;
        text.ForceMeshUpdate(true);
    }

    private static void SetTextExpanded(TMP_Text text)
    {
        if (text == null)
            return;

        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Overflow;
        text.ForceMeshUpdate(true);
    }

    // TMP 기본 Ellipsis(…) 글자가 폰트에 없을 때를 대비해, 들어갈 만큼만 자르고 "..."를 직접 붙인다.
    private static void ApplyManualEllipsis(TMP_Text text, RectTransform rectTransform, float boxHeight)
    {
        if (text == null || rectTransform == null)
            return;

        string full = text.text;
        if (string.IsNullOrEmpty(full))
            return;

        if (text.richText && ContainsRichTextTag(full))
        {
            text.ForceMeshUpdate(true);
            return;
        }

        float width = GetLayoutWidth(rectTransform);
        if (width <= 0f)
            return;

        bool wraps = text.textWrappingMode == TextWrappingModes.Normal;

        // 전체가 박스에 들어가면 손대지 않는다.
        if (TextFits(text, full, width, wraps, boxHeight))
            return;

        const string dots = "...";
        int low = 0;
        int high = full.Length;
        int best = 0;

        while (low <= high)
        {
            int mid = (low + high) / 2;
            string candidate = full.Substring(0, mid).TrimEnd() + dots;

            if (TextFits(text, candidate, width, wraps, boxHeight))
            {
                best = mid;
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
            }
        }

        text.text = full.Substring(0, best).TrimEnd() + dots;
        text.ForceMeshUpdate(true);
    }

    private static bool TextFits(TMP_Text text, string candidate, float width, bool wraps, float boxHeight)
    {
        if (wraps)
            return text.GetPreferredValues(candidate, width, 0f).y <= boxHeight + 0.5f;

        // NoWrap(제목 등): 한 줄 폭이 박스 폭 이내인지 확인.
        return text.GetPreferredValues(candidate, 0f, 0f).x <= width + 0.5f;
    }

    private static bool ContainsRichTextTag(string value)
    {
        return !string.IsNullOrEmpty(value)
            && value.IndexOf('<') >= 0
            && value.IndexOf('>') >= 0;
    }

    private TMP_Text FindText(string childName)
    {
        Transform child = FindChild(transform, childName);
        return child != null ? child.GetComponent<TMP_Text>() : null;
    }

    private Image FindImage(string childName)
    {
        Transform child = FindChild(transform, childName);
        return child != null ? child.GetComponent<Image>() : null;
    }

    private Button FindFirstButtonExcept(Button excluded)
    {
        Button[] buttons = GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] != null && buttons[i] != excluded)
                return buttons[i];
        }

        return null;
    }

    private static Transform FindChild(Transform root, string childName)
    {
        if (root == null)
            return null;

        if (root.name == childName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform result = FindChild(root.GetChild(i), childName);

            if (result != null)
                return result;
        }

        return null;
    }
}

[DisallowMultipleComponent]
[RequireComponent(typeof(TMP_Text))]
public class CommunityPostTextClickRelay : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IEndDragHandler
{
    [SerializeField] private TMP_Text text;

    private Action clicked;
    private bool dragging;

    public void Setup(TMP_Text targetText, Action onClicked)
    {
        text = targetText != null ? targetText : GetComponent<TMP_Text>();
        clicked = onClicked;

        if (text != null)
            text.raycastTarget = true;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        dragging = true;
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        dragging = false;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!OSPointerClickRules.IsPrimaryClick(eventData)
            || dragging
            || clicked == null
            || IsPointerOverLink(eventData))
        {
            return;
        }

        clicked.Invoke();
    }

    private bool IsPointerOverLink(PointerEventData eventData)
    {
        if (text == null || eventData == null)
            return false;

        text.ForceMeshUpdate();

        int linkIndex = TMP_TextUtilities.FindIntersectingLink(
            text,
            eventData.position,
            ResolveEventCamera(eventData));

        return linkIndex >= 0 && linkIndex < text.textInfo.linkCount;
    }

    private Camera ResolveEventCamera(PointerEventData eventData)
    {
        Canvas canvas = text != null ? text.canvas : GetComponentInParent<Canvas>();
        if (canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            return null;

        return eventData.pressEventCamera != null ? eventData.pressEventCamera : eventData.enterEventCamera;
    }
}
