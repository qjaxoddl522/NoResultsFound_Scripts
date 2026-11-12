using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

[DisallowMultipleComponent]
public sealed class ExperimentalRecordDetailView : MonoBehaviour
{
    private const float DynamicBottomPadding = 72f;
    [SerializeField] private TMP_Text titleText = null;
    [SerializeField] private TMP_Text recordIdText = null;
    [SerializeField] private TMP_Text subjectNameText = null;
    [SerializeField] private TMP_Text ageText = null;
    [SerializeField] private TMP_Text genderText = null;
    [SerializeField] private TMP_Text subjectMetadataText = null;
    [SerializeField] private TMP_Text evaluationText = null;
    [SerializeField] private TMP_Text registeredAtText = null;
    [SerializeField] private TMP_Text researcherText = null;
    [SerializeField] private TMP_Text subjectNumberText = null;
    [SerializeField] private TMP_Text bodyConditionText = null;
    [SerializeField] private Image recordImage = null;
    [SerializeField] private RawImage recordVideoRawImage = null;
    [SerializeField] private VideoPlayer recordVideoPlayer = null;
    [SerializeField] private Button recordVideoPlayButton = null;
    [SerializeField] private Slider recordVideoTimeline = null;
    [SerializeField] private VideoTimelineScrubHandler recordVideoTimelineScrubHandler = null;
    [SerializeField] private Color recordVideoPrePlayColor = new Color(0.6f, 0.6f, 0.6f, 1f);
    [SerializeField] private Color recordVideoPlayingColor = Color.white;
    [SerializeField] private TMP_Text metadataBlockText = null;
    [SerializeField] private TMP_Text metadataOverflowText = null;
    [SerializeField] private RectTransform metadataFloatRoot = null;
    [SerializeField, Min(0f)] private float metadataImageGap = 10f;
    [SerializeField] private TMP_Text mainContentText = null;
    [SerializeField] private TMP_Text footerText = null;
    [SerializeField] private TMP_Text preStateHeadingText = null;
    [SerializeField] private TMP_Text procedureHeadingText = null;
    [SerializeField] private TMP_Text observationResultHeadingText = null;
    [SerializeField] private TMP_Text legacyProcedureText = null;
    [SerializeField] private TMP_Text legacyObservationResultText = null;
    [SerializeField] private RectTransform footerLine = null;
    [SerializeField] private RectTransform bottomFooterLine = null;
    [SerializeField] private RectTransform appendixContentRoot = null;
    [SerializeField] private ExperimentalRecordAppendixGroupView appendixGroupTemplate = null;
    [SerializeField] private ExperimentalRecordSO editorPreviewRecord = null;
    [SerializeField] private bool autoFindByName = true;

    private readonly List<ExperimentalRecordAppendixGroupView> spawnedAppendixGroups = new List<ExperimentalRecordAppendixGroupView>();
    private ExperimentalRecordFormat currentRecordFormat = ExperimentalRecordFormat.Form1;
    private string currentMetadataBlockText = string.Empty;
    private float defaultRecordImageHeight = -1f;
    private double pendingRecordVideoSeekTime = -1d;
    private bool playRecordVideoWhenPrepared;
    private bool resumeRecordVideoAfterScrub;

    private void Awake()
    {
        CacheReferences();
        SubscribeRecordVideoControls();
    }

    private void OnEnable()
    {
        CacheReferences();
        SubscribeRecordVideoControls();
    }

    private void OnDisable()
    {
        StopRecordVideo();
        ShowRecordVideoPrePlayState();
        UnsubscribeRecordVideoControls();
    }

    private void Update()
    {
        RefreshRecordVideoTimeline();
    }

#if UNITY_EDITOR
    [ContextMenu("Apply Editor Preview")]
    private void Editor_ApplyPreview()
    {
        if (editorPreviewRecord == null)
            return;

        Bind(editorPreviewRecord);
    }
#endif

    public void Bind(ExperimentalRecordSO record)
    {
        CacheReferences();
        SubscribeRecordVideoControls();

        if (record == null)
            return;

        currentRecordFormat = record.RecordFormat;
        ExperimentalSubjectSO subject = record.Subject;
        string genderLabel = subject != null ? ExperimentalSubjectSO.GetGenderLabel(subject.Gender) : "미상";
        string researcher = !string.IsNullOrEmpty(record.ResearcherName) ? record.ResearcherName : "미상";
        string subjectNumber = !string.IsNullOrEmpty(record.SubjectNumber)
            ? record.SubjectNumber
            : subject != null ? subject.DisplayName : "대상 미상";

        SetText(titleText, record.BuildDetailTitle());
        SetText(recordIdText, record.RecordId);
        SetText(subjectNameText, subject != null ? subject.DisplayName : "대상 미상");
        SetText(ageText, subject != null && subject.Age > 0 ? $"{subject.Age}세" : "나이 미상");
        SetText(genderText, genderLabel);
        SetText(subjectMetadataText, BuildSubjectMetadata(record));
        SetText(evaluationText, record.EvaluationText);
        SetText(registeredAtText, record.RegisteredAtText);
        SetText(researcherText, researcher);
        SetText(subjectNumberText, subjectNumber);
        SetText(bodyConditionText, record.BodyConditionText);
        currentMetadataBlockText = BuildMetadataBlock(record, researcher, subjectNumber, genderLabel);
        BindRecordMedia(record);
        RefreshMetadataFloatLayout(currentMetadataBlockText);
        EnsureRuntimeOptionalTexts(record);
        string footer = BuildFooterText(record);
        if (footerText != null)
            footerText.richText = true;
        SetOptionalText(footerText, footer);
        BindMainContent(record, !string.IsNullOrWhiteSpace(footer));
        HideLegacyMainContentPieces();
        HideLegacyFooterPieces();
        RefreshDynamicLayout();
    }

    public static string BuildSubjectMetadata(ExperimentalRecordSO record)
    {
        ExperimentalSubjectSO subject = record != null ? record.Subject : null;
        string subjectText = subject != null && !string.IsNullOrEmpty(subject.DisplayName)
            ? subject.DisplayName
            : "대상 미상";
        string ageText = subject != null && subject.Age > 0 ? $"{subject.Age}세" : "나이 미상";
        string genderText = subject != null ? ExperimentalSubjectSO.GetGenderLabel(subject.Gender) : "미상";
        return $"대상: {subjectText}  |  {ageText}  |  {genderText}";
    }

    private void CacheReferences()
    {
        if (!autoFindByName)
            return;

        if (titleText == null)
            titleText = FindChildText("TitleText");

        if (recordIdText == null)
            recordIdText = FindChildText("RecordIdText");

        if (subjectNameText == null)
            subjectNameText = FindChildText("SubjectNameText", "SubjectText");

        if (ageText == null)
            ageText = FindChildText("AgeText");

        if (genderText == null)
            genderText = FindChildText("GenderText");

        if (subjectMetadataText == null)
            subjectMetadataText = FindChildText("SubjectMetadataText", "MetadataText");

        if (evaluationText == null)
            evaluationText = FindChildText("EvaluationText");

        if (registeredAtText == null)
            registeredAtText = FindChildText("RegisteredAtText", "DateText");

        if (researcherText == null)
            researcherText = FindChildText("ResearcherText");

        if (subjectNumberText == null)
            subjectNumberText = FindChildText("SubjectNumberText");

        if (bodyConditionText == null)
            bodyConditionText = FindChildText("BodyConditionText", "ConditionText");

        if (recordImage == null)
            recordImage = FindChildImage("RecordImage", "ExperimentalRecordImage", "ExperimentImage", "Image");

        if (recordVideoRawImage == null)
            recordVideoRawImage = FindChildRawImage("VideoRawImage", "RecordVideoRawImage", "ExperimentalRecordVideo");

        if (recordVideoPlayer == null)
            recordVideoPlayer = FindChildVideoPlayer("VideoRawImage", "RecordVideoPlayer", "ExperimentalRecordVideo");

        if (recordVideoPlayButton == null)
            recordVideoPlayButton = FindChildButton("PlayButton", "RecordVideoPlayButton");

        if (recordVideoTimeline == null)
            recordVideoTimeline = FindChildSlider("VideoTimeline", "RecordVideoTimeline");

        if (recordVideoTimelineScrubHandler == null && recordVideoTimeline != null)
            recordVideoTimelineScrubHandler = recordVideoTimeline.GetComponent<VideoTimelineScrubHandler>();

        if (metadataBlockText == null)
            metadataBlockText = FindChildText("MetadataBlockText", "InfoText1", "InfoText", "AuthorText");

        if (metadataOverflowText == null)
            metadataOverflowText = FindChildText("MetadataOverflowText", "InfoText2");

        if (metadataFloatRoot == null)
            metadataFloatRoot = FindChildRect("InfoUpper", "MetadataFloatRoot", "MetadataBlockRoot");

        if (mainContentText == null)
            mainContentText = FindChildText("MainContentText", "PurposeText");

        if (footerText == null)
            footerText = FindChildText("FooterText", "ResearcherNoteText", "NoteText");

        if (preStateHeadingText == null)
            preStateHeadingText = FindChildText("PreStateHeadingText", "PurposeRawtext");

        if (procedureHeadingText == null)
            procedureHeadingText = FindChildText("ProcedureHeadingText", "RoadRawtext");

        if (observationResultHeadingText == null)
            observationResultHeadingText = FindChildText("ObservationResultHeadingText", "ResultRawtext");

        if (legacyProcedureText == null)
            legacyProcedureText = FindChildText("ProcedureText", "RoadText");

        if (legacyObservationResultText == null)
            legacyObservationResultText = FindChildText("ObservationResultText", "ResultText");

        if (footerLine == null)
            footerLine = FindChildRect("FooterLine", "Line");

        if (bottomFooterLine == null)
            bottomFooterLine = FindChildRect("BottomFooterLine");

        if (appendixContentRoot == null)
            appendixContentRoot = FindChildRect("MainContent");

        if (appendixGroupTemplate == null)
        {
            Transform appendixGroup = FindChild(transform, "AppendixGroupTemplate");
            if (appendixGroup != null)
                appendixGroupTemplate = appendixGroup.GetComponent<ExperimentalRecordAppendixGroupView>();
        }

        if (appendixGroupTemplate == null && appendixContentRoot != null)
            appendixGroupTemplate = appendixContentRoot.GetComponentInChildren<ExperimentalRecordAppendixGroupView>(true);
    }

    private TMP_Text FindChildText(params string[] childNames)
    {
        for (int i = 0; i < childNames.Length; i++)
        {
            Transform child = FindChild(transform, childNames[i]);
            if (child == null)
                continue;

            TMP_Text text = child.GetComponent<TMP_Text>();
            if (text != null)
                return text;
        }

        return null;
    }

    private RectTransform FindChildRect(params string[] childNames)
    {
        for (int i = 0; i < childNames.Length; i++)
        {
            Transform child = FindChild(transform, childNames[i]);
            if (child is RectTransform rectTransform)
                return rectTransform;
        }

        return null;
    }

    private Image FindChildImage(params string[] childNames)
    {
        for (int i = 0; i < childNames.Length; i++)
        {
            Transform child = FindChild(transform, childNames[i]);
            Image image = child != null ? child.GetComponent<Image>() : null;
            if (image != null)
                return image;
        }

        return null;
    }

    private RawImage FindChildRawImage(params string[] childNames)
    {
        for (int i = 0; i < childNames.Length; i++)
        {
            Transform child = FindChild(transform, childNames[i]);
            RawImage image = child != null ? child.GetComponent<RawImage>() : null;
            if (image != null)
                return image;
        }

        return null;
    }

    private VideoPlayer FindChildVideoPlayer(params string[] childNames)
    {
        for (int i = 0; i < childNames.Length; i++)
        {
            Transform child = FindChild(transform, childNames[i]);
            VideoPlayer player = child != null ? child.GetComponent<VideoPlayer>() : null;
            if (player != null)
                return player;
        }

        return null;
    }

    private Button FindChildButton(params string[] childNames)
    {
        for (int i = 0; i < childNames.Length; i++)
        {
            Transform child = FindChild(transform, childNames[i]);
            Button button = child != null ? child.GetComponent<Button>() : null;
            if (button != null)
                return button;
        }

        return null;
    }

    private Slider FindChildSlider(params string[] childNames)
    {
        for (int i = 0; i < childNames.Length; i++)
        {
            Transform child = FindChild(transform, childNames[i]);
            Slider slider = child != null ? child.GetComponent<Slider>() : null;
            if (slider != null)
                return slider;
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

    private static void SetText(TMP_Text text, string value)
    {
        if (text != null)
            text.text = value ?? string.Empty;
    }

    private static void SetOptionalText(TMP_Text text, string value)
    {
        if (text == null)
            return;

        string normalized = value ?? string.Empty;
        text.text = normalized;
        text.gameObject.SetActive(!string.IsNullOrWhiteSpace(normalized));
    }

    private void BindRecordMedia(ExperimentalRecordSO record)
    {
        VideoClip videoClip = record != null ? record.RecordVideo : null;
        bool canShowVideo = videoClip != null && recordVideoRawImage != null && recordVideoPlayer != null;
        Sprite sprite = !canShowVideo && record != null ? record.RecordImage : null;
        bool hasImage = sprite != null && recordImage != null;

        if (recordImage != null)
        {
            recordImage.sprite = sprite;
            recordImage.preserveAspect = true;
            recordImage.enabled = hasImage;
            recordImage.raycastTarget = hasImage;
            SetActive(recordImage.gameObject, hasImage || canShowVideo);
        }

        BindRecordVideo(videoClip, canShowVideo);
    }

    private void BindRecordVideo(VideoClip videoClip, bool active)
    {
        pendingRecordVideoSeekTime = -1d;
        playRecordVideoWhenPrepared = false;
        resumeRecordVideoAfterScrub = false;

        if (!active)
        {
            if (recordVideoPlayer != null)
            {
                StopRecordVideo();
                recordVideoPlayer.clip = null;
            }

            if (recordVideoRawImage != null)
            {
                recordVideoRawImage.raycastTarget = false;
                recordVideoRawImage.color = recordVideoPlayingColor;
                SetActive(recordVideoRawImage.gameObject, false);
            }

            SetActive(recordVideoPlayButton, false);
            SetActive(recordVideoTimeline, false);
            SetRecordVideoTimelineWithoutNotify(0f);

            return;
        }

        if (recordVideoPlayer != null)
        {
            StopRecordVideo();
            recordVideoPlayer.playOnAwake = false;
            recordVideoPlayer.isLooping = false;
            recordVideoPlayer.source = VideoSource.VideoClip;
            recordVideoPlayer.renderMode = VideoRenderMode.RenderTexture;
            recordVideoPlayer.clip = videoClip;
            AssignRecordVideoRenderTexture();
            recordVideoPlayer.Prepare();
        }

        if (recordVideoRawImage != null)
        {
            recordVideoRawImage.raycastTarget = false;
            SetActive(recordVideoRawImage.gameObject, true);
        }

        SetActive(recordVideoTimeline, false);
        if (recordVideoTimeline != null)
            recordVideoTimeline.interactable = true;
        SetRecordVideoTimelineWithoutNotify(0f);
        ShowRecordVideoPrePlayState();
    }

    private void PlayRecordVideo()
    {
        if (recordVideoPlayer == null || recordVideoPlayer.clip == null)
            return;

        resumeRecordVideoAfterScrub = false;
        SetActive(recordVideoTimeline, true);

        double duration = GetRecordVideoDuration();
        if (duration > 0d && (recordVideoTimeline != null && recordVideoTimeline.value >= 0.999f
            || recordVideoPlayer.isPrepared && recordVideoPlayer.time >= duration - 0.05d))
        {
            pendingRecordVideoSeekTime = 0d;
            SetRecordVideoTimelineWithoutNotify(0f);
        }

        if (recordVideoRawImage != null)
            recordVideoRawImage.color = recordVideoPlayingColor;

        if (recordVideoPlayButton != null)
        {
            recordVideoPlayButton.interactable = false;
            SetActive(recordVideoPlayButton, false);
        }

        if (recordVideoPlayer.isPrepared)
        {
            ApplyPendingRecordVideoSeek();
            recordVideoPlayer.Play();
            return;
        }

        playRecordVideoWhenPrepared = true;
        recordVideoPlayer.Prepare();
    }

    private void ShowRecordVideoPrePlayState()
    {
        bool hasVideo = recordVideoPlayer != null && recordVideoPlayer.clip != null;

        if (recordVideoRawImage != null && hasVideo)
            recordVideoRawImage.color = recordVideoPrePlayColor;

        if (recordVideoPlayButton != null)
        {
            recordVideoPlayButton.interactable = hasVideo;
            SetActive(recordVideoPlayButton, hasVideo);
        }
    }

    private void SubscribeRecordVideoControls()
    {
        if (recordVideoPlayButton != null)
        {
            recordVideoPlayButton.onClick.RemoveListener(PlayRecordVideo);
            recordVideoPlayButton.onClick.AddListener(PlayRecordVideo);
        }

        if (recordVideoTimeline != null)
        {
            recordVideoTimeline.onValueChanged.RemoveListener(SeekRecordVideo);
            recordVideoTimeline.onValueChanged.AddListener(SeekRecordVideo);
        }

        if (recordVideoTimelineScrubHandler != null)
        {
            recordVideoTimelineScrubHandler.ScrubStarted -= BeginRecordVideoScrub;
            recordVideoTimelineScrubHandler.ScrubStarted += BeginRecordVideoScrub;
            recordVideoTimelineScrubHandler.ScrubEnded -= EndRecordVideoScrub;
            recordVideoTimelineScrubHandler.ScrubEnded += EndRecordVideoScrub;
        }

        if (recordVideoPlayer != null)
        {
            recordVideoPlayer.prepareCompleted -= HandleRecordVideoPrepared;
            recordVideoPlayer.prepareCompleted += HandleRecordVideoPrepared;
            recordVideoPlayer.loopPointReached -= HandleRecordVideoEnded;
            recordVideoPlayer.loopPointReached += HandleRecordVideoEnded;
        }
    }

    private void UnsubscribeRecordVideoControls()
    {
        if (recordVideoPlayButton != null)
            recordVideoPlayButton.onClick.RemoveListener(PlayRecordVideo);

        if (recordVideoTimeline != null)
            recordVideoTimeline.onValueChanged.RemoveListener(SeekRecordVideo);

        if (recordVideoTimelineScrubHandler != null)
        {
            recordVideoTimelineScrubHandler.ScrubStarted -= BeginRecordVideoScrub;
            recordVideoTimelineScrubHandler.ScrubEnded -= EndRecordVideoScrub;
        }

        if (recordVideoPlayer != null)
        {
            recordVideoPlayer.prepareCompleted -= HandleRecordVideoPrepared;
            recordVideoPlayer.loopPointReached -= HandleRecordVideoEnded;
        }
    }

    private void SeekRecordVideo(float normalizedTime)
    {
        if (recordVideoPlayer == null || recordVideoPlayer.clip == null)
            return;

        double duration = GetRecordVideoDuration();
        if (duration <= 0d)
            return;

        pendingRecordVideoSeekTime = Mathf.Clamp01(normalizedTime) * duration;
        if (recordVideoPlayer.isPrepared)
            ApplyPendingRecordVideoSeek();
        else
            recordVideoPlayer.Prepare();
    }

    private void BeginRecordVideoScrub()
    {
        resumeRecordVideoAfterScrub = recordVideoPlayer != null && recordVideoPlayer.isPlaying;
        if (resumeRecordVideoAfterScrub)
            recordVideoPlayer.Pause();
    }

    private void EndRecordVideoScrub()
    {
        bool shouldResume = resumeRecordVideoAfterScrub;
        resumeRecordVideoAfterScrub = false;
        if (!shouldResume || recordVideoPlayer == null || recordVideoPlayer.clip == null)
            return;

        if (recordVideoTimeline != null && recordVideoTimeline.value >= 0.999f)
        {
            SetRecordVideoTimelineWithoutNotify(1f);
            ShowRecordVideoPrePlayState();
            return;
        }

        if (recordVideoPlayer.isPrepared)
            recordVideoPlayer.Play();
        else
        {
            playRecordVideoWhenPrepared = true;
            recordVideoPlayer.Prepare();
        }
    }

    private void HandleRecordVideoPrepared(VideoPlayer source)
    {
        if (source != recordVideoPlayer)
            return;

        ApplyPendingRecordVideoSeek();
        if (!playRecordVideoWhenPrepared)
            return;

        playRecordVideoWhenPrepared = false;
        recordVideoPlayer.Play();
    }

    private void HandleRecordVideoEnded(VideoPlayer source)
    {
        if (source != recordVideoPlayer)
            return;

        playRecordVideoWhenPrepared = false;
        pendingRecordVideoSeekTime = -1d;
        SetRecordVideoTimelineWithoutNotify(1f);
        ShowRecordVideoPrePlayState();
    }

    private void ApplyPendingRecordVideoSeek()
    {
        if (recordVideoPlayer == null || !recordVideoPlayer.isPrepared || pendingRecordVideoSeekTime < 0d)
            return;

        double duration = GetRecordVideoDuration();
        recordVideoPlayer.time = duration > 0d
            ? System.Math.Min(pendingRecordVideoSeekTime, duration)
            : pendingRecordVideoSeekTime;
        pendingRecordVideoSeekTime = -1d;
    }

    private void RefreshRecordVideoTimeline()
    {
        if (recordVideoTimeline == null
            || recordVideoPlayer == null
            || !recordVideoPlayer.isPlaying
            || recordVideoTimelineScrubHandler != null && recordVideoTimelineScrubHandler.IsScrubbing)
            return;

        double duration = GetRecordVideoDuration();
        if (duration <= 0d)
            return;

        SetRecordVideoTimelineWithoutNotify((float)(recordVideoPlayer.time / duration));
    }

    private double GetRecordVideoDuration()
    {
        if (recordVideoPlayer == null || recordVideoPlayer.clip == null)
            return 0d;

        double duration = recordVideoPlayer.length;
        if (duration <= 0d || double.IsNaN(duration) || double.IsInfinity(duration))
            duration = recordVideoPlayer.clip.length;
        return duration > 0d && !double.IsNaN(duration) && !double.IsInfinity(duration) ? duration : 0d;
    }

    private void SetRecordVideoTimelineWithoutNotify(float normalizedTime)
    {
        if (recordVideoTimeline != null)
            recordVideoTimeline.SetValueWithoutNotify(Mathf.Clamp01(normalizedTime));
    }

    private void AssignRecordVideoRenderTexture()
    {
        if (recordVideoPlayer == null)
            return;

        if (recordVideoPlayer.targetTexture != null)
        {
            if (recordVideoRawImage != null && recordVideoRawImage.texture == null)
                recordVideoRawImage.texture = recordVideoPlayer.targetTexture;

            return;
        }

        RenderTexture renderTexture = recordVideoRawImage != null
            ? recordVideoRawImage.texture as RenderTexture
            : null;
        if (renderTexture != null)
            recordVideoPlayer.targetTexture = renderTexture;
    }

    private void StopRecordVideo()
    {
        playRecordVideoWhenPrepared = false;
        pendingRecordVideoSeekTime = -1d;
        resumeRecordVideoAfterScrub = false;
        if (recordVideoPlayer != null && (recordVideoPlayer.isPlaying || recordVideoPlayer.isPaused))
            recordVideoPlayer.Stop();

        SetRecordVideoTimelineWithoutNotify(0f);
    }

    private void RefreshMetadataFloatLayout(string metadataText)
    {
        string normalizedText = metadataText ?? string.Empty;
        bool hasMetadata = !string.IsNullOrWhiteSpace(normalizedText);
        bool hasMedia = HasRecordMedia();
        bool canUseFloatLayout = metadataBlockText != null && metadataOverflowText != null && metadataFloatRoot != null;

        if (!canUseFloatLayout)
        {
            SetText(metadataBlockText, normalizedText);
            SetActive(metadataBlockText, hasMetadata);
            SetActive(metadataOverflowText, false);
            FitTextHeight(metadataBlockText);
            FitSingleMetadataBlockHeightToTextOrImage();
            return;
        }

        SetActive(metadataFloatRoot, hasMetadata || hasMedia);
        if (!metadataFloatRoot.gameObject.activeSelf)
        {
            SetActive(metadataBlockText, false);
            SetActive(metadataOverflowText, false);
            return;
        }

        RectTransform mediaRect = GetRecordMediaRect();
        if (mediaRect != null)
        {
            LayoutElement imageLayoutElement = mediaRect.GetComponent<LayoutElement>();
            if (imageLayoutElement != null)
                imageLayoutElement.ignoreLayout = true;
        }

        float rootWidth = GetRectWidth(metadataFloatRoot);
        if (rootWidth <= 0f)
        {
            RectTransform blockRect = metadataBlockText.rectTransform;
            rootWidth = blockRect != null ? GetRectWidth(blockRect) : 0f;
        }

        if (!hasMedia || mediaRect == null)
        {
            SetActive(recordImage, false);
            SetActive(recordVideoRawImage, false);
            SetActive(metadataBlockText, hasMetadata);
            SetActive(metadataOverflowText, false);
            SetTopAlignedWidth(metadataBlockText.rectTransform, rootWidth);
            SetText(metadataBlockText, normalizedText);
            FitTextHeight(metadataBlockText);
            SetMetadataFloatRootHeight(metadataFloatRoot, GetRectHeight(metadataBlockText.rectTransform));
            LayoutRebuilder.ForceRebuildLayoutImmediate(metadataFloatRoot);
            return;
        }

        Sprite sprite = GetActiveRecordImageSprite();
        VideoClip videoClip = GetActiveRecordVideoClip();
        float imageWidth = GetRectWidth(mediaRect);
        if (imageWidth <= 0f)
            imageWidth = Mathf.Max(0f, mediaRect.sizeDelta.x);

        float imageHeight = Mathf.Max(
            CalculateMediaHeight(sprite, videoClip, imageWidth, mediaRect),
            GetDefaultRecordImageHeight(mediaRect));
        mediaRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, imageHeight);

        float upperTextWidth = Mathf.Max(0f, rootWidth - imageWidth - metadataImageGap);
        SetTopAlignedWidth(metadataBlockText.rectTransform, upperTextWidth);
        SetTopAlignedWidth(metadataOverflowText.rectTransform, rootWidth);

        float upperTextHeight = 0f;
        int splitIndex = upperTextWidth > 0f
            ? FindMetadataLineSplitIndex(metadataBlockText, normalizedText, upperTextWidth, imageHeight, out upperTextHeight)
            : 0;
        string upperText = splitIndex > 0 ? normalizedText.Substring(0, splitIndex).TrimEnd() : string.Empty;
        string overflowText = splitIndex < normalizedText.Length ? normalizedText.Substring(splitIndex).TrimStart() : string.Empty;

        if (!string.IsNullOrWhiteSpace(upperText) && upperTextHeight <= 0f)
            upperTextHeight = CalculatePreferredTextHeight(metadataBlockText, upperText, upperTextWidth);

        SetActive(metadataBlockText, !string.IsNullOrWhiteSpace(upperText));
        SetText(metadataBlockText, upperText);
        SetTextHeight(metadataBlockText, upperTextHeight);

        SetOptionalText(metadataOverflowText, overflowText);
        FitTextHeight(metadataOverflowText);
        float overflowHeight = metadataOverflowText != null && metadataOverflowText.gameObject.activeSelf
            ? GetRectHeight(metadataOverflowText.rectTransform)
            : 0f;
        SetMetadataFloatRootHeight(metadataFloatRoot, Mathf.Max(imageHeight, upperTextHeight + overflowHeight));
        LayoutRebuilder.ForceRebuildLayoutImmediate(metadataFloatRoot);
    }

    private static float CalculateMediaHeight(Sprite sprite, VideoClip videoClip, float imageWidth, RectTransform imageRect)
    {
        if (sprite != null && sprite.rect.width > 0f)
            return Mathf.Ceil(Mathf.Max(0f, imageWidth * sprite.rect.height / sprite.rect.width));

        if (videoClip != null && videoClip.width > 0 && videoClip.height > 0)
            return Mathf.Ceil(Mathf.Max(0f, imageWidth * videoClip.height / (float)videoClip.width));

        return imageRect != null ? Mathf.Ceil(GetRectHeight(imageRect)) : 0f;
    }

    private float GetDefaultRecordImageHeight(RectTransform imageRect)
    {
        if (defaultRecordImageHeight <= 0f && imageRect != null)
            defaultRecordImageHeight = Mathf.Max(0f, imageRect.rect.height, imageRect.sizeDelta.y);

        return Mathf.Max(0f, defaultRecordImageHeight);
    }

    private bool HasRecordMedia()
    {
        return GetActiveRecordImageSprite() != null || GetActiveRecordVideoClip() != null;
    }

    private Sprite GetActiveRecordImageSprite()
    {
        return recordImage != null
            && recordImage.gameObject.activeSelf
            && recordImage.enabled
            ? recordImage.sprite
            : null;
    }

    private VideoClip GetActiveRecordVideoClip()
    {
        return recordVideoRawImage != null
            && recordVideoRawImage.gameObject.activeSelf
            && recordVideoPlayer != null
            ? recordVideoPlayer.clip
            : null;
    }

    private RectTransform GetRecordMediaRect()
    {
        if (recordImage != null && recordImage.gameObject.activeSelf)
            return recordImage.rectTransform;

        if (recordVideoRawImage != null && recordVideoRawImage.gameObject.activeSelf)
            return recordVideoRawImage.rectTransform;

        return null;
    }

    private static int FindMetadataLineSplitIndex(
        TMP_Text text,
        string value,
        float width,
        float maxHeight,
        out float splitPreferredHeight)
    {
        splitPreferredHeight = 0f;

        if (text == null || string.IsNullOrEmpty(value))
            return 0;

        if (width <= 0f || maxHeight <= 0f)
            return 0;

        RectTransform rectTransform = text.rectTransform;
        if (rectTransform == null)
            return 0;

        string previousText = text.text;
        TextOverflowModes previousOverflowMode = text.overflowMode;
        float previousHeight = GetRectHeight(rectTransform);

        text.overflowMode = TextOverflowModes.Overflow;
        text.text = value;
        rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(maxHeight, 4096f));
        text.ForceMeshUpdate(true, true);

        int splitIndex = FindMetadataLineSplitIndex(text, text.textInfo, value, width, maxHeight, out splitPreferredHeight);

        text.text = previousText;
        text.overflowMode = previousOverflowMode;
        rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, previousHeight);

        return splitIndex;
    }

    private static int FindMetadataLineSplitIndex(
        TMP_Text text,
        TMP_TextInfo textInfo,
        string value,
        float width,
        float maxHeight,
        out float splitPreferredHeight)
    {
        splitPreferredHeight = 0f;

        if (textInfo == null || string.IsNullOrEmpty(value) || textInfo.lineCount <= 0)
            return 0;

        int splitIndex = 0;
        for (int i = 0; i < textInfo.lineCount; i++)
        {
            TMP_LineInfo lineInfo = textInfo.lineInfo[i];
            int candidateIndex = MoveSplitIndexOutsideRichTextTag(
                value,
                GetSourceIndexAfterLine(textInfo, lineInfo, value.Length));
            string candidateText = candidateIndex > 0 ? value.Substring(0, candidateIndex).TrimEnd() : string.Empty;
            float candidateHeight = CalculatePreferredTextHeight(text, candidateText, width);

            splitIndex = candidateIndex;
            splitPreferredHeight = candidateHeight;

            if (candidateHeight > maxHeight + 0.5f)
                break;
        }

        return MoveSplitIndexOutsideRichTextTag(value, splitIndex);
    }

    private static int GetSourceIndexAfterLine(TMP_TextInfo textInfo, TMP_LineInfo lineInfo, int sourceLength)
    {
        if (textInfo == null || textInfo.characterCount <= 0)
            return 0;

        int characterIndex = Mathf.Clamp(lineInfo.lastCharacterIndex, 0, textInfo.characterCount - 1);
        int nextCharacterIndex = characterIndex + 1;
        if (nextCharacterIndex < textInfo.characterCount)
            return Mathf.Clamp(textInfo.characterInfo[nextCharacterIndex].index, 0, sourceLength);

        return sourceLength;
    }

    private static int MoveSplitIndexOutsideRichTextTag(string value, int index)
    {
        if (string.IsNullOrEmpty(value) || index <= 0 || index >= value.Length)
            return Mathf.Clamp(index, 0, value != null ? value.Length : 0);

        int previousOpen = value.LastIndexOf('<', index - 1);
        if (previousOpen < 0)
            return index;

        int previousClose = value.LastIndexOf('>', index - 1);
        if (previousOpen > previousClose)
            return previousOpen;

        return index;
    }

    private static void SetTopAlignedWidth(RectTransform rectTransform, float width)
    {
        if (rectTransform == null)
            return;

        float normalizedWidth = Mathf.Max(0f, width);
        rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, normalizedWidth);
        Vector2 anchoredPosition = rectTransform.anchoredPosition;
        anchoredPosition.x = normalizedWidth * rectTransform.pivot.x;
        rectTransform.anchoredPosition = anchoredPosition;
    }

    private void BindMainContent(ExperimentalRecordSO record, bool hasFooter)
    {
        if (record == null)
            return;

        if (record.RecordFormat == ExperimentalRecordFormat.Form2)
        {
            BindAppendices(record, hasFooter);
            return;
        }

        ClearSpawnedAppendixGroups();
        SetActive(appendixGroupTemplate, false);
        SetActive(appendixContentRoot, true);
        SetActive(mainContentText, true);

        if (mainContentText != null)
            mainContentText.richText = true;
        string mainContent = record.BuildMainContentText();
        SetText(mainContentText, mainContent);
        SetBottomFooterLineVisible(!string.IsNullOrWhiteSpace(mainContent) || hasFooter);
    }

    private void BindAppendices(ExperimentalRecordSO record, bool hasFooter)
    {
        ClearSpawnedAppendixGroups();

        ExperimentalRecordAppendixGroupView template = EnsureAppendixGroupTemplate();
        if (mainContentText != null && (template == null || !IsChildOf(mainContentText.transform, template.transform)))
            SetActive(mainContentText, false);
        SetActive(template, false);

        if (template == null || appendixContentRoot == null)
        {
            SetActive(appendixContentRoot, hasFooter);
            return;
        }

        ExperimentalRecordAppendixData[] appendices = record != null ? record.Appendices : null;
        List<ExperimentalRecordAppendixData> bindableAppendices = new List<ExperimentalRecordAppendixData>();
        if (appendices != null)
        {
            for (int i = 0; i < appendices.Length; i++)
            {
                if (ExperimentalRecordAppendixGroupView.HasBindableContent(appendices[i]))
                    bindableAppendices.Add(appendices[i]);
            }
        }

        bool hasAppendixContent = bindableAppendices.Count > 0;
        SetActive(appendixContentRoot, hasAppendixContent || hasFooter);
        for (int i = 0; i < bindableAppendices.Count; i++)
        {
            ExperimentalRecordAppendixGroupView group = Instantiate(template, appendixContentRoot, false);
            group.name = $"AppendixGroup_{i + 1:00}";
            SetAppendixGroupSiblingBeforeFooter(group);
            group.gameObject.SetActive(true);
            group.Bind(bindableAppendices[i], i < bindableAppendices.Count - 1 || hasFooter);
            spawnedAppendixGroups.Add(group);
        }

        SetBottomFooterLineVisible(hasAppendixContent || hasFooter);
    }

    private ExperimentalRecordAppendixGroupView EnsureAppendixGroupTemplate()
    {
        if (appendixGroupTemplate != null)
            return appendixGroupTemplate;

        if (appendixContentRoot == null)
            appendixContentRoot = FindChildRect("MainContent");

        if (appendixContentRoot == null)
            return null;

        Transform existingGroup = FindChild(appendixContentRoot, "AppendixGroupTemplate");
        if (existingGroup != null)
        {
            appendixGroupTemplate = existingGroup.GetComponent<ExperimentalRecordAppendixGroupView>();
            if (appendixGroupTemplate == null)
                appendixGroupTemplate = existingGroup.gameObject.AddComponent<ExperimentalRecordAppendixGroupView>();

            return appendixGroupTemplate;
        }

        Transform supplement = FindChild(appendixContentRoot, "SupplementText");
        Transform interview = FindChild(appendixContentRoot, "Interview");
        Transform line = FindChild(appendixContentRoot, "FooterLine");
        if (supplement == null || interview == null || line == null)
            return null;

        int siblingIndex = supplement.GetSiblingIndex();
        GameObject groupObject = new GameObject(
            "AppendixGroupTemplate",
            typeof(RectTransform),
            typeof(VerticalLayoutGroup),
            typeof(ContentSizeFitter),
            typeof(ExperimentalRecordAppendixGroupView));
        RectTransform groupRect = groupObject.transform as RectTransform;
        groupRect.SetParent(appendixContentRoot, false);
        groupRect.SetSiblingIndex(siblingIndex);
        groupRect.anchorMin = new Vector2(0f, 1f);
        groupRect.anchorMax = new Vector2(1f, 1f);
        groupRect.pivot = new Vector2(0.5f, 1f);
        groupRect.sizeDelta = new Vector2(0f, 0f);

        ConfigureAppendixGroupLayout(groupObject);
        supplement.SetParent(groupRect, false);
        interview.SetParent(groupRect, false);
        line.SetParent(groupRect, false);

        appendixGroupTemplate = groupObject.GetComponent<ExperimentalRecordAppendixGroupView>();
        appendixGroupTemplate.RefreshLayout();
        return appendixGroupTemplate;
    }

    private static void ConfigureAppendixGroupLayout(GameObject groupObject)
    {
        if (groupObject == null)
            return;

        VerticalLayoutGroup layoutGroup = groupObject.GetComponent<VerticalLayoutGroup>();
        if (layoutGroup != null)
        {
            layoutGroup.padding = new RectOffset();
            layoutGroup.childAlignment = TextAnchor.UpperCenter;
            layoutGroup.spacing = 20f;
            layoutGroup.childControlWidth = false;
            layoutGroup.childControlHeight = false;
            layoutGroup.childForceExpandWidth = false;
            layoutGroup.childForceExpandHeight = false;
        }

        ContentSizeFitter fitter = groupObject.GetComponent<ContentSizeFitter>();
        if (fitter != null)
        {
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }
    }

    private static bool IsChildOf(Transform child, Transform parent)
    {
        if (child == null || parent == null)
            return false;

        Transform current = child;
        while (current != null)
        {
            if (current == parent)
                return true;

            current = current.parent;
        }

        return false;
    }

    private void SetAppendixGroupSiblingBeforeFooter(ExperimentalRecordAppendixGroupView group)
    {
        if (group == null || appendixContentRoot == null)
            return;

        RectTransform groupRect = group.transform as RectTransform;
        RectTransform footerRect = footerText != null ? footerText.rectTransform : null;
        if (groupRect == null || footerRect == null || footerRect.parent != appendixContentRoot)
            return;

        groupRect.SetSiblingIndex(footerRect.GetSiblingIndex());
    }

    private void SetBottomFooterLineVisible(bool visible)
    {
        RectTransform line = visible ? EnsureBottomFooterLine() : bottomFooterLine;
        if (line == null)
            return;

        SetActive(line, visible);
        if (!visible)
            return;

        RectTransform parent = GetBottomFooterLineParent();
        if (parent != null && line.parent != parent)
            line.SetParent(parent, false);

        line.SetAsLastSibling();
    }

    private RectTransform EnsureBottomFooterLine()
    {
        if (bottomFooterLine != null)
            return bottomFooterLine;

        RectTransform parent = GetBottomFooterLineParent();
        if (parent == null || footerLine == null)
            return null;

        bottomFooterLine = Instantiate(footerLine, parent, false);
        bottomFooterLine.name = "BottomFooterLine";
        bottomFooterLine.gameObject.SetActive(true);
        bottomFooterLine.SetAsLastSibling();
        return bottomFooterLine;
    }

    private RectTransform GetBottomFooterLineParent()
    {
        if (appendixContentRoot != null)
            return appendixContentRoot;

        RectTransform footerParent = footerText != null ? footerText.rectTransform.parent as RectTransform : null;
        if (footerParent != null)
            return footerParent;

        RectTransform mainParent = mainContentText != null ? mainContentText.rectTransform.parent as RectTransform : null;
        return mainParent != null ? mainParent : transform as RectTransform;
    }

    private void ClearSpawnedAppendixGroups()
    {
        for (int i = 0; i < spawnedAppendixGroups.Count; i++)
        {
            ExperimentalRecordAppendixGroupView group = spawnedAppendixGroups[i];
            if (group == null)
                continue;

            DestroyAppendixGroup(group.gameObject);
        }

        spawnedAppendixGroups.Clear();

        if (appendixContentRoot == null)
            return;

        for (int i = appendixContentRoot.childCount - 1; i >= 0; i--)
        {
            Transform child = appendixContentRoot.GetChild(i);
            if (child == null || !child.name.StartsWith("AppendixGroup_", System.StringComparison.Ordinal))
                continue;

            DestroyAppendixGroup(child.gameObject);
        }
    }

    private static void DestroyAppendixGroup(GameObject groupObject)
    {
        if (groupObject == null)
            return;

        groupObject.SetActive(false);
        if (Application.isPlaying)
            Destroy(groupObject);
        else
            DestroyImmediate(groupObject);
    }

    private void RefreshAppendixGroups()
    {
        for (int i = 0; i < spawnedAppendixGroups.Count; i++)
        {
            if (spawnedAppendixGroups[i] != null)
                spawnedAppendixGroups[i].RefreshLayout();
        }
    }

    private void HideLegacyMainContentPieces()
    {
        SetActive(preStateHeadingText, false);
        SetActive(procedureHeadingText, false);
        SetActive(observationResultHeadingText, false);
        SetActive(legacyProcedureText, false);
        SetActive(legacyObservationResultText, false);
    }

    private void RefreshDynamicLayout()
    {
        RefreshMetadataFloatLayout(currentMetadataBlockText);
        FitTextHeight(bodyConditionText);
        FitTextHeight(mainContentText);
        FitTextHeight(footerText);
        RefreshAppendixGroups();

        bool hasFooter = footerText != null && footerText.gameObject.activeSelf;
        if (currentRecordFormat != ExperimentalRecordFormat.Form2)
            SetActive(footerLine, hasFooter);
        if (bottomFooterLine != null && bottomFooterLine.gameObject.activeSelf)
            bottomFooterLine.SetAsLastSibling();

        RectTransform contentRoot = GetDynamicContentRoot();
        if (contentRoot != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRoot);

        Canvas.ForceUpdateCanvases();

        if (contentRoot != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRoot);

        RefreshMetadataFloatLayout(currentMetadataBlockText);

        if (contentRoot != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRoot);

        RectTransform root = transform as RectTransform;
        if (root != null)
        {
            float contentBottom = CalculateDirectChildrenHeight(root);
            root.SetSizeWithCurrentAnchors(
                RectTransform.Axis.Vertical,
                Mathf.Max(0f, contentBottom + DynamicBottomPadding));

            LayoutElement layoutElement = root.GetComponent<LayoutElement>();
            if (layoutElement != null)
                layoutElement.preferredHeight = GetRectHeight(root);
        }
    }

    private static void FitTextHeight(TMP_Text text)
    {
        if (text == null || !text.gameObject.activeInHierarchy)
            return;

        RectTransform rectTransform = text.rectTransform;
        if (rectTransform == null)
            return;

        float width = Mathf.Max(0f, rectTransform.rect.width);
        if (width <= 0f)
            width = Mathf.Max(0f, rectTransform.sizeDelta.x);

        if (width <= 0f)
            return;

        float height = CalculatePreferredTextHeight(text, text.text, width);
        SetTextHeight(text, height);
    }

    private static float CalculatePreferredTextHeight(TMP_Text text, string value, float width)
    {
        if (text == null || string.IsNullOrEmpty(value) || width <= 0f)
            return 0f;

        Vector2 preferred = text.GetPreferredValues(value, width, 0f);
        return Mathf.Ceil(Mathf.Max(0f, preferred.y));
    }

    private static void SetMetadataFloatRootHeight(RectTransform root, float height)
    {
        if (root == null)
            return;

        float normalizedHeight = Mathf.Ceil(Mathf.Max(0f, height));
        root.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, normalizedHeight);
    }

    private static void SetTextHeight(TMP_Text text, float height)
    {
        if (text == null)
            return;

        RectTransform rectTransform = text.rectTransform;
        if (rectTransform == null)
            return;

        float normalizedHeight = Mathf.Ceil(Mathf.Max(0f, height));
        rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, normalizedHeight);
    }

    private void FitSingleMetadataBlockHeightToTextOrImage()
    {
        if (metadataBlockText == null || !metadataBlockText.gameObject.activeInHierarchy)
            return;

        RectTransform metadataRect = metadataBlockText.rectTransform;
        if (metadataRect == null)
            return;

        float textHeight = GetRectHeight(metadataRect);
        float imageHeight = 0f;
        RectTransform imageRect = GetRecordMediaRect();
        if (imageRect != null && imageRect.gameObject.activeInHierarchy)
            imageHeight = GetRectHeight(imageRect);

        float targetHeight = Mathf.Ceil(Mathf.Max(textHeight, imageHeight));
        if (targetHeight <= 0f)
            return;

        SetTextHeight(metadataBlockText, targetHeight);
    }

    private static float GetBottom(TMP_Text text)
    {
        RectTransform rectTransform = text != null ? text.rectTransform : null;
        return GetBottom(rectTransform);
    }

    private static float GetBottom(RectTransform rectTransform)
    {
        if (rectTransform == null)
            return 0f;

        return Mathf.Max(0f, -rectTransform.anchoredPosition.y + GetRectHeight(rectTransform));
    }

    private static float GetRectHeight(RectTransform rectTransform)
    {
        return rectTransform != null
            ? Mathf.Max(0f, rectTransform.rect.height, rectTransform.sizeDelta.y)
            : 0f;
    }

    private static float GetRectWidth(RectTransform rectTransform)
    {
        return rectTransform != null
            ? Mathf.Max(0f, rectTransform.rect.width, rectTransform.sizeDelta.x)
            : 0f;
    }

    private static float CalculateDirectChildrenHeight(RectTransform parent)
    {
        if (parent == null)
            return 0f;

        float parentTop = parent.rect.yMax;
        float height = 0f;
        for (int i = 0; i < parent.childCount; i++)
        {
            RectTransform child = parent.GetChild(i) as RectTransform;
            if (child == null || !child.gameObject.activeSelf)
                continue;

            LayoutElement layoutElement = child.GetComponent<LayoutElement>();
            if (layoutElement != null && layoutElement.ignoreLayout)
                continue;

            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(parent, child);
            height = Mathf.Max(height, parentTop - bounds.min.y);
        }

        return height;
    }

    private static void SetActive(TMP_Text text, bool active)
    {
        if (text != null && text.gameObject.activeSelf != active)
            text.gameObject.SetActive(active);
    }

    private static void SetActive(RectTransform rectTransform, bool active)
    {
        if (rectTransform != null && rectTransform.gameObject.activeSelf != active)
            rectTransform.gameObject.SetActive(active);
    }

    private static void SetActive(Component component, bool active)
    {
        if (component != null)
            SetActive(component.gameObject, active);
    }

    private static void SetActive(GameObject target, bool active)
    {
        if (target != null && target.activeSelf != active)
            target.SetActive(active);
    }

    private static string BuildMetadataBlock(
        ExperimentalRecordSO record,
        string researcher,
        string subjectNumber,
        string genderLabel)
    {
        string overrideText = record != null ? record.MetadataBlockOverrideText : string.Empty;
        if (!string.IsNullOrWhiteSpace(overrideText))
            return overrideText.Trim();

        string bodyCondition = record != null ? record.BodyConditionText : string.Empty;
        string evaluation = record != null ? record.EvaluationText : string.Empty;
        string registeredAt = record != null ? record.RegisteredAtText : string.Empty;

        return $"평가: {Fallback(evaluation)}\n"
            + $"일자: {Fallback(registeredAt)}\n"
            + $"■ 담당 연구원: {Fallback(researcher)}\n"
            + $"■ 대상 번호: {Fallback(subjectNumber)}\n"
            + $"■ 성별 : {Fallback(genderLabel)}\n"
            + $"■ 신체 조건 / 특이사항: {Fallback(bodyCondition)}";
    }

    private static string Fallback(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? "-" : value.Trim();
    }

    private void EnsureRuntimeOptionalTexts(ExperimentalRecordSO record)
    {
        if (record == null)
            return;

        if (footerText == null && HasFooterContent(record))
            footerText = CreateRuntimeText("FooterText");
    }

    private TMP_Text CreateRuntimeText(string objectName)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        Transform parent = mainContentText != null && mainContentText.rectTransform != null && mainContentText.rectTransform.parent != null
            ? mainContentText.rectTransform.parent
            : transform;
        textObject.transform.SetParent(parent, false);

        TMP_Text text = textObject.GetComponent<TMP_Text>();
        CopyTextStyle(mainContentText != null ? mainContentText : metadataBlockText, text);

        RectTransform rectTransform = text.rectTransform;
        RectTransform templateRect = mainContentText != null ? mainContentText.rectTransform : null;
        if (templateRect != null)
        {
            rectTransform.anchorMin = templateRect.anchorMin;
            rectTransform.anchorMax = templateRect.anchorMax;
            rectTransform.pivot = templateRect.pivot;
            rectTransform.offsetMin = new Vector2(templateRect.offsetMin.x, rectTransform.offsetMin.y);
            rectTransform.offsetMax = new Vector2(templateRect.offsetMax.x, rectTransform.offsetMax.y);
        }
        else
        {
            rectTransform.anchorMin = new Vector2(0f, 1f);
            rectTransform.anchorMax = new Vector2(1f, 1f);
            rectTransform.pivot = new Vector2(0.5f, 1f);
            rectTransform.offsetMin = new Vector2(110f, rectTransform.offsetMin.y);
            rectTransform.offsetMax = new Vector2(-110f, rectTransform.offsetMax.y);
        }

        rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 48f);
        return text;
    }

    private static void CopyTextStyle(TMP_Text source, TMP_Text target)
    {
        if (target == null)
            return;

        if (source != null)
        {
            target.font = source.font;
            target.fontSize = source.fontSize;
            target.fontStyle = source.fontStyle;
            target.color = source.color;
            target.alignment = source.alignment;
            target.textWrappingMode = source.textWrappingMode;
            target.overflowMode = source.overflowMode;
            target.richText = source.richText;
            target.lineSpacing = source.lineSpacing;
            target.paragraphSpacing = source.paragraphSpacing;
            target.margin = source.margin;
        }

        target.raycastTarget = true;
    }

    private RectTransform GetDynamicContentRoot()
    {
        if (currentRecordFormat == ExperimentalRecordFormat.Form2 && appendixContentRoot != null)
            return appendixContentRoot;

        RectTransform mainRect = mainContentText != null ? mainContentText.rectTransform : null;
        RectTransform footerRect = footerText != null ? footerText.rectTransform : null;
        RectTransform lineParent = footerLine != null ? footerLine.parent as RectTransform : null;

        if (mainRect != null && mainRect.parent == lineParent)
            return lineParent;

        if (footerRect != null && footerRect.parent == lineParent)
            return lineParent;

        if (mainRect != null && mainRect.parent is RectTransform mainParent)
            return mainParent;

        return footerRect != null ? footerRect.parent as RectTransform : transform as RectTransform;
    }

    private void HideLegacyFooterPieces()
    {
        TMP_Text legacyDispositionText = FindChildText("DispositionText", "TreatmentText", "ProcessingText");
        if (legacyDispositionText != null && legacyDispositionText != footerText)
            SetActive(legacyDispositionText, false);
    }

    private static bool HasFooterContent(ExperimentalRecordSO record)
    {
        return record != null
            && (!string.IsNullOrWhiteSpace(record.ResearcherNoteText)
                || !string.IsNullOrWhiteSpace(record.OtherText)
                || !string.IsNullOrWhiteSpace(record.DispositionText));
    }

    private static string BuildFooterText(ExperimentalRecordSO record)
    {
        if (!HasFooterContent(record))
            return string.Empty;

        StringBuilder builder = new StringBuilder();
        AppendFooterSection(builder, "연구원 주석", record.ResearcherNoteText);
        AppendFooterSection(builder, "기타", record.OtherText);
        AppendFooterSection(builder, "처리", record.DispositionText);
        return builder.ToString();
    }

    private static void AppendFooterSection(StringBuilder builder, string heading, string value)
    {
        if (builder == null || string.IsNullOrWhiteSpace(value))
            return;

        if (builder.Length > 0)
            builder.AppendLine().AppendLine();

        builder.Append("<b>").Append(heading).Append("</b>").AppendLine();
        builder.Append(value.Trim());
    }
}
