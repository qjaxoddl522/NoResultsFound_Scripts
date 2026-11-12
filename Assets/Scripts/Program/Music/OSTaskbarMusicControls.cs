using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class OSTaskbarMusicControls : MonoBehaviour
{
    [Header("Authored Controls")]
    [SerializeField] private Button previousButton;
    [SerializeField] private Button stopButton;
    [SerializeField] private Button playPauseButton;
    [SerializeField] private Button nextButton;
    [SerializeField] private Sprite playSprite;
    [SerializeField] private Sprite pauseSprite;

    [Header("Now Playing Marquee")]
    [SerializeField] private RectTransform trackTitleViewport;
    [SerializeField] private TMP_Text trackTitleText;
    [SerializeField, Min(1f)] private float marqueeFramesPerSecond = 5f;
    [SerializeField, Min(1f)] private float marqueePixelsPerSecond = 24f;
    [SerializeField, Min(0f)] private float marqueeRepeatGap = 24f;

    private ProgramMusicController musicController;
    private bool controlsBound;
    private string displayedTitle = string.Empty;
    private float marqueePositionX;
    private float marqueeTextWidth;
    private float nextMarqueeFrameTime;
    private Image[] playPauseImages;

    private void Awake()
    {
        KeepControlsInteractable();
        CachePlayPauseImages();
        BindControls();
        RefreshPlayPauseImage();
        RefreshTrackTitle(true);
    }

    private void OnEnable()
    {
        KeepControlsInteractable();
        CachePlayPauseImages();
        BindControls();
        nextMarqueeFrameTime = 0f;
        RefreshPlayPauseImage();
        RefreshTrackTitle(true);
    }

    private void OnDisable()
    {
        UnbindControls();
    }

    private void OnDestroy()
    {
        UnbindControls();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextMarqueeFrameTime)
            return;

        float frameInterval = 1f / Mathf.Max(1f, marqueeFramesPerSecond);
        nextMarqueeFrameTime = Time.unscaledTime + frameInterval;

        RefreshPlayPauseImage();
        RefreshTrackTitle(false);
        AdvanceMarquee(frameInterval);
    }

    private void BindControls()
    {
        if (controlsBound)
            return;

        previousButton?.onClick.AddListener(PlayPrevious);
        stopButton?.onClick.AddListener(StopPlayback);
        playPauseButton?.onClick.AddListener(TogglePlayback);
        nextButton?.onClick.AddListener(PlayNext);
        controlsBound = true;
    }

    private void UnbindControls()
    {
        if (!controlsBound)
            return;

        previousButton?.onClick.RemoveListener(PlayPrevious);
        stopButton?.onClick.RemoveListener(StopPlayback);
        playPauseButton?.onClick.RemoveListener(TogglePlayback);
        nextButton?.onClick.RemoveListener(PlayNext);
        controlsBound = false;
    }

    private void KeepControlsInteractable()
    {
        if (previousButton != null) previousButton.interactable = true;
        if (stopButton != null) stopButton.interactable = true;
        if (playPauseButton != null) playPauseButton.interactable = true;
        if (nextButton != null) nextButton.interactable = true;
    }

    private void CachePlayPauseImages()
    {
        playPauseImages = playPauseButton != null
            ? playPauseButton.GetComponentsInChildren<Image>(true)
            : null;
    }

    private void RefreshPlayPauseImage()
    {
        ResolveMusicController();
        Sprite targetSprite = musicController != null && musicController.IsPlaybackPlaying
            ? pauseSprite
            : playSprite;
        if (targetSprite == null || playPauseImages == null)
            return;

        for (int i = 0; i < playPauseImages.Length; i++)
        {
            Image image = playPauseImages[i];
            if (image == null)
                continue;

            if (image.sprite == playSprite
                || image.sprite == pauseSprite)
            {
                image.sprite = targetSprite;
            }
        }
    }

    private void ResolveMusicController()
    {
        if (musicController != null)
            return;

        musicController = FindFirstObjectByType<ProgramMusicController>(FindObjectsInactive.Include);
    }

    private void RefreshTrackTitle(bool forceReset)
    {
        if (trackTitleText == null || trackTitleViewport == null)
            return;

        ResolveMusicController();
        string title = musicController != null ? musicController.CurrentPlaybackTitle : string.Empty;
        if (!forceReset && string.Equals(displayedTitle, title, System.StringComparison.Ordinal))
            return;

        displayedTitle = title;
        trackTitleText.text = title;

        if (string.IsNullOrEmpty(title))
        {
            marqueeTextWidth = 0f;
            SetMarqueePosition(0f);
            return;
        }

        trackTitleText.ForceMeshUpdate();
        marqueeTextWidth = Mathf.Max(1f, trackTitleText.preferredWidth);
        Vector2 size = trackTitleText.rectTransform.sizeDelta;
        size.x = marqueeTextWidth;
        trackTitleText.rectTransform.sizeDelta = size;

        marqueePositionX = trackTitleViewport.rect.width;
        SetMarqueePosition(marqueePositionX);
    }

    private void AdvanceMarquee(float frameInterval)
    {
        if (trackTitleText == null || trackTitleViewport == null || string.IsNullOrEmpty(displayedTitle))
            return;

        marqueePositionX -= marqueePixelsPerSecond * frameInterval;
        if (marqueePositionX <= -marqueeTextWidth)
            marqueePositionX = trackTitleViewport.rect.width + marqueeRepeatGap;

        SetMarqueePosition(marqueePositionX);
    }

    private void SetMarqueePosition(float positionX)
    {
        if (trackTitleText == null)
            return;

        Vector2 position = trackTitleText.rectTransform.anchoredPosition;
        position.x = positionX;
        trackTitleText.rectTransform.anchoredPosition = position;
    }

    private void PlayPrevious()
    {
        ResolveMusicController();
        musicController?.PlayPrevious();
    }

    private void StopPlayback()
    {
        ResolveMusicController();
        musicController?.StopPlayback();
        RefreshPlayPauseImage();
    }

    private void TogglePlayback()
    {
        ResolveMusicController();
        if (musicController == null)
            return;

        if (musicController.IsPlaybackPlaying)
            musicController.PausePlayback();
        else
            musicController.PlayPlayback();

        RefreshPlayPauseImage();
    }

    private void PlayNext()
    {
        ResolveMusicController();
        musicController?.PlayNext();
    }
}
