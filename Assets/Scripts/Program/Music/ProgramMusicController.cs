using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

[DisallowMultipleComponent]
[DefaultExecutionOrder(-10000)]
public sealed class ProgramMusicController : MonoBehaviour
{
    private enum TrackSelectionArea
    {
        None,
        Library,
        Playlist,
    }

    [Header("Data")]
    [SerializeField] private MusicLibrarySO library;
    [SerializeField] private MusicTrackListItemView rowPrefab;

    [Header("Library")]
    [SerializeField] private RectTransform libraryRowsRoot;
    [SerializeField] private TMP_Text libraryEmptyText;
    [SerializeField] private Button addButton;
    [SerializeField] private Button addAllButton;

    [Header("Now Playing")]
    [SerializeField] private TMP_Text nowPlayingText;
    [SerializeField] private TMP_Text elapsedText;
    [SerializeField] private TMP_Text totalText;
    [SerializeField] private Slider seekSlider;
    [SerializeField] private MusicSeekBar seekBar;
    [SerializeField] private Slider musicVolumeSlider;
    [SerializeField, Range(0f, 1f)] private float defaultMusicVolume = 0.7f;
    [SerializeField] private Button previousButton;
    [SerializeField] private Button playPauseButton;
    [SerializeField] private Image playPauseIcon;
    [SerializeField] private Sprite playSprite;
    [SerializeField] private Sprite pauseSprite;
    [SerializeField] private Button stopButton;
    [SerializeField] private Button nextButton;

    [Header("Playlist")]
    [SerializeField] private RectTransform playlistRowsRoot;
    [SerializeField] private TMP_Text playlistEmptyText;
    [SerializeField] private Button removeButton;
    [SerializeField] private Button clearButton;

    [Header("Localization")]
    [SerializeField] private LocalizedString noTrackText = new LocalizedString();
    [SerializeField] private string noTrackFallback = "No track selected";

    private readonly MusicPlaylistModel playlist = new MusicPlaylistModel();
    private readonly List<MusicTrackListItemView> libraryRows = new List<MusicTrackListItemView>();
    private readonly List<MusicTrackListItemView> playlistRows = new List<MusicTrackListItemView>();
    private readonly List<RaycastResult> pointerRaycastResults = new List<RaycastResult>();
    private int selectedLibraryIndex = -1;
    private TrackSelectionArea selectedArea;
    private OSProgramWindow programWindow;
    private OSProgramManager subscribedProgramManager;
    private SoundManager subscribedSoundManager;
    private bool controlsBound;
    private MusicTrackSO achievementListeningTrack;
    private bool achievementListeningAttemptValid;
    private bool achievementHasPlaybackSample;
    private float achievementLastPlaybackTime;
    private float achievementFurthestPlaybackTime;
    private float musicVolume;

    public MusicPlaylistModel Playlist => playlist;
    public MusicLibrarySO Library => library;
    public bool HasPlaylist => playlist.Count > 0;
    public bool CanPlayPlayback
    {
        get
        {
            SoundManager manager = SoundManager.Instance;
            return manager != null && HasPlaylist && !manager.IsMediaPlaying;
        }
    }
    public bool CanPausePlayback
    {
        get
        {
            SoundManager manager = SoundManager.Instance;
            return OwnsCurrentMedia(manager) && manager.IsMediaPlaying;
        }
    }
    public bool CanStopPlayback
    {
        get
        {
            SoundManager manager = SoundManager.Instance;
            return OwnsCurrentMedia(manager)
                && (manager.IsMediaPlaying || manager.IsMediaPaused);
        }
    }
    public bool CanPlayPrevious => playlist.CurrentIndex > 0;
    public bool CanPlayNext => playlist.CurrentIndex >= 0
        && playlist.CurrentIndex < playlist.Count - 1;
    public bool IsPlaybackPlaying
    {
        get
        {
            SoundManager manager = SoundManager.Instance;
            return OwnsCurrentMedia(manager) && manager.IsMediaPlaying;
        }
    }
    public string CurrentPlaybackTitle
    {
        get
        {
            SoundManager manager = SoundManager.Instance;
            MusicTrackSO current = playlist.CurrentTrack;
            if (current == null
                || !OwnsCurrentMedia(manager)
                || (!manager.IsMediaPlaying && !manager.IsMediaPaused))
            {
                return string.Empty;
            }

            return current.GetDisplayTitle();
        }
    }

    private void Awake()
    {
        programWindow = GetComponent<OSProgramWindow>();
        InitializeMusicVolume();
        BindControls();
        BuildLibraryRows();
        BuildPlaylistRows();
        MusicPlayerRuntime.Register(this);
        RefreshAll();
    }

    private void OnEnable()
    {
        BindControls();
        SubscribeRuntimeEvents();
        LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleLocaleChanged;
        RefreshAll();
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;
        UnsubscribeRuntimeEvents();
    }

    private void OnDestroy()
    {
        UnbindControls();
        LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;
        UnsubscribeRuntimeEvents();

        bool wasActiveController = MusicPlayerRuntime.Unregister(this);
        SoundManager manager = SoundManager.Instance;
        if (wasActiveController
            && manager != null
            && playlist.CurrentTrack != null
            && manager.CurrentMediaClip == playlist.CurrentTrack.AudioClip)
        {
            manager.StopMedia();
        }
        InvalidateAchievementListeningAttempt();
    }

    public MusicPlayerSnapshot CaptureSnapshot()
    {
        var snapshot = new MusicPlayerSnapshot
        {
            initialized = true,
            windowOpen = programWindow != null && programWindow.IsOpen,
            selectedPlaylistIndex = playlist.SelectedIndex,
            currentIndex = playlist.CurrentIndex,
            selectedLibraryIndex = selectedLibraryIndex,
            selectedArea = (int)selectedArea,
            volume = musicVolume,
            achievementAttemptValid = achievementListeningAttemptValid
                && achievementListeningTrack != null
                && achievementListeningTrack == playlist.CurrentTrack,
            achievementFurthestPlaybackTime = achievementFurthestPlaybackTime
        };

        for (int i = 0; i < playlist.Count; i++)
        {
            MusicTrackSO track = playlist.Tracks[i];
            if (track == null)
                continue;

            snapshot.playlist.Add(new MusicPlaylistTrackSnapshot
            {
                trackId = track.TrackId ?? string.Empty,
                libraryIndex = FindLibraryTrackIndex(track)
            });
        }

        SoundManager manager = SoundManager.Instance;
        if (OwnsCurrentMedia(manager))
        {
            snapshot.playbackTime = Mathf.Max(0f, manager.MediaTime);
            if (manager.IsMediaPlaying)
                snapshot.playbackState = MusicPlaybackSaveState.Playing;
            else if (manager.IsMediaPaused)
                snapshot.playbackState = MusicPlaybackSaveState.Paused;
        }

        return snapshot;
    }

    public void RestoreSnapshot(MusicPlayerSnapshot snapshot)
    {
        snapshot ??= new MusicPlayerSnapshot();
        SoundManager manager = SoundManager.Instance;
        bool ownedPreviousMedia = OwnsCurrentMedia(manager);

        playlist.Clear();
        if (snapshot.playlist != null)
        {
            for (int i = 0; i < snapshot.playlist.Count; i++)
            {
                MusicTrackSO track = ResolveSavedTrack(snapshot.playlist[i]);
                if (track != null)
                    playlist.Add(track);
            }
        }

        playlist.RestoreIndices(snapshot.selectedPlaylistIndex, snapshot.currentIndex);
        selectedLibraryIndex = IsValidLibraryIndex(snapshot.selectedLibraryIndex)
            ? snapshot.selectedLibraryIndex
            : -1;
        selectedArea = System.Enum.IsDefined(typeof(TrackSelectionArea), snapshot.selectedArea)
            ? (TrackSelectionArea)snapshot.selectedArea
            : TrackSelectionArea.None;
        if (selectedArea == TrackSelectionArea.Library && selectedLibraryIndex < 0)
            selectedArea = TrackSelectionArea.None;
        if (selectedArea == TrackSelectionArea.Playlist && playlist.SelectedIndex < 0)
            selectedArea = TrackSelectionArea.None;

        musicVolume = snapshot.initialized
            ? Mathf.Clamp01(snapshot.volume)
            : Mathf.Clamp01(defaultMusicVolume);
        musicVolumeSlider?.SetValueWithoutNotify(musicVolume);
        manager?.SetMediaPlayerVolume(musicVolume);

        MusicTrackSO currentTrack = playlist.CurrentTrack;
        if (manager != null && currentTrack != null && currentTrack.AudioClip != null)
        {
            manager.RestoreMediaPlayback(
                currentTrack.AudioClip,
                currentTrack.Volume,
                snapshot.playbackTime,
                snapshot.playbackState);

            achievementListeningTrack = currentTrack;
            achievementListeningAttemptValid = snapshot.achievementAttemptValid
                && snapshot.playbackState != MusicPlaybackSaveState.Stopped
                && currentTrack.Duration > 0f;
            achievementHasPlaybackSample = achievementListeningAttemptValid;
            achievementLastPlaybackTime = Mathf.Max(0f, snapshot.playbackTime);
            achievementFurthestPlaybackTime = achievementListeningAttemptValid
                ? Mathf.Max(achievementLastPlaybackTime, snapshot.achievementFurthestPlaybackTime)
                : 0f;
        }
        else
        {
            if (ownedPreviousMedia)
                manager?.StopMedia();
            InvalidateAchievementListeningAttempt();
        }

        BuildPlaylistRows();
        RefreshAll();
    }

    private MusicTrackSO ResolveSavedTrack(MusicPlaylistTrackSnapshot savedTrack)
    {
        if (savedTrack == null || library == null || library.Tracks == null)
            return null;

        if (savedTrack.libraryIndex >= 0 && savedTrack.libraryIndex < library.Tracks.Count)
        {
            MusicTrackSO indexedTrack = library.Tracks[savedTrack.libraryIndex];
            if (indexedTrack != null
                && (string.IsNullOrWhiteSpace(savedTrack.trackId)
                    || string.Equals(indexedTrack.TrackId, savedTrack.trackId, System.StringComparison.Ordinal)))
            {
                return indexedTrack;
            }
        }

        if (string.IsNullOrWhiteSpace(savedTrack.trackId))
            return null;

        for (int i = 0; i < library.Tracks.Count; i++)
        {
            MusicTrackSO track = library.Tracks[i];
            if (track != null
                && string.Equals(track.TrackId, savedTrack.trackId, System.StringComparison.Ordinal))
            {
                return track;
            }
        }

        return null;
    }

    private int FindLibraryTrackIndex(MusicTrackSO target)
    {
        if (target == null || library == null || library.Tracks == null)
            return -1;

        for (int i = 0; i < library.Tracks.Count; i++)
        {
            if (ReferenceEquals(library.Tracks[i], target))
                return i;
        }

        return -1;
    }

    private bool IsValidLibraryIndex(int index)
    {
        return library != null && library.Tracks != null
            && index >= 0 && index < library.Tracks.Count;
    }

    private void Update()
    {
        TrackMusicRowPointerPress();
        EnsureSoundManagerSubscription();
        UpdateAchievementListeningProgress();
        RefreshPlaybackProgress();
    }

    private void BindControls()
    {
        if (controlsBound)
            return;

        if (addButton != null)
            addButton.onClick.AddListener(AddSelectedLibraryTrack);
        if (addAllButton != null)
            addAllButton.onClick.AddListener(AddAllLibraryTracks);
        if (removeButton != null)
            removeButton.onClick.AddListener(RemoveSelectedPlaylistTrack);
        if (clearButton != null)
            clearButton.onClick.AddListener(ClearPlaylist);
        if (previousButton != null)
            previousButton.onClick.AddListener(PlayPrevious);
        if (playPauseButton != null)
            playPauseButton.onClick.AddListener(TogglePlayPause);
        if (stopButton != null)
            stopButton.onClick.AddListener(StopPlayback);
        if (nextButton != null)
            nextButton.onClick.AddListener(PlayNext);
        if (seekBar != null)
            seekBar.SeekCommitted += SeekNormalized;
        if (seekSlider != null)
            seekSlider.onValueChanged.AddListener(HandleSeekValueChanged);
        if (musicVolumeSlider != null)
            musicVolumeSlider.onValueChanged.AddListener(HandleMusicVolumeChanged);

        controlsBound = true;
    }

    private void UnbindControls()
    {
        if (!controlsBound)
            return;

        if (addButton != null)
            addButton.onClick.RemoveListener(AddSelectedLibraryTrack);
        if (addAllButton != null)
            addAllButton.onClick.RemoveListener(AddAllLibraryTracks);
        if (removeButton != null)
            removeButton.onClick.RemoveListener(RemoveSelectedPlaylistTrack);
        if (clearButton != null)
            clearButton.onClick.RemoveListener(ClearPlaylist);
        if (previousButton != null)
            previousButton.onClick.RemoveListener(PlayPrevious);
        if (playPauseButton != null)
            playPauseButton.onClick.RemoveListener(TogglePlayPause);
        if (stopButton != null)
            stopButton.onClick.RemoveListener(StopPlayback);
        if (nextButton != null)
            nextButton.onClick.RemoveListener(PlayNext);
        if (seekBar != null)
            seekBar.SeekCommitted -= SeekNormalized;
        if (seekSlider != null)
            seekSlider.onValueChanged.RemoveListener(HandleSeekValueChanged);
        if (musicVolumeSlider != null)
            musicVolumeSlider.onValueChanged.RemoveListener(HandleMusicVolumeChanged);

        controlsBound = false;
    }

    private void SubscribeRuntimeEvents()
    {
        EnsureSoundManagerSubscription();

        OSProgramManager manager = GetComponentInParent<OSProgramManager>();
        if (manager == null)
            manager = FindFirstObjectByType<OSProgramManager>();

        if (manager == subscribedProgramManager)
            return;

        if (subscribedProgramManager != null)
            subscribedProgramManager.ProgramClosed -= HandleProgramClosed;
        subscribedProgramManager = manager;
        if (subscribedProgramManager != null)
            subscribedProgramManager.ProgramClosed += HandleProgramClosed;
    }

    private void UnsubscribeRuntimeEvents()
    {
        if (subscribedSoundManager != null)
            subscribedSoundManager.MediaPlaybackCompleted -= HandlePlaybackCompleted;
        subscribedSoundManager = null;

        if (subscribedProgramManager != null)
            subscribedProgramManager.ProgramClosed -= HandleProgramClosed;
        subscribedProgramManager = null;
    }

    private void EnsureSoundManagerSubscription()
    {
        SoundManager manager = SoundManager.Instance;
        if (manager == subscribedSoundManager)
            return;

        if (subscribedSoundManager != null)
            subscribedSoundManager.MediaPlaybackCompleted -= HandlePlaybackCompleted;
        subscribedSoundManager = manager;
        if (subscribedSoundManager != null)
        {
            subscribedSoundManager.MediaPlaybackCompleted += HandlePlaybackCompleted;
            subscribedSoundManager.SetMediaPlayerVolume(musicVolume);
        }
    }

    private void InitializeMusicVolume()
    {
        musicVolume = Mathf.Clamp01(defaultMusicVolume);
        if (musicVolumeSlider == null)
        {
            Transform sliderTransform = transform.Find("Content/PlaybackPanel/MusicVolume");
            if (sliderTransform == null)
                sliderTransform = FindDescendant(transform, "MusicVolume");
            if (sliderTransform != null)
                musicVolumeSlider = sliderTransform.GetComponent<Slider>();
        }

        if (musicVolumeSlider != null)
        {
            musicVolumeSlider.minValue = 0f;
            musicVolumeSlider.maxValue = 1f;
            musicVolumeSlider.wholeNumbers = false;
            musicVolumeSlider.SetValueWithoutNotify(musicVolume);
        }

        SoundManager.Instance?.SetMediaPlayerVolume(musicVolume);
    }

    private void HandleMusicVolumeChanged(float value)
    {
        musicVolume = Mathf.Clamp01(value);
        SoundManager.Instance?.SetMediaPlayerVolume(musicVolume);
    }

    private static Transform FindDescendant(Transform root, string objectName)
    {
        if (root == null)
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == objectName)
                return child;

            Transform result = FindDescendant(child, objectName);
            if (result != null)
                return result;
        }

        return null;
    }

    private void BuildLibraryRows()
    {
        DestroyRows(libraryRows);
        if (library == null || rowPrefab == null || libraryRowsRoot == null)
            return;

        IReadOnlyList<MusicTrackSO> tracks = library.Tracks;
        for (int i = 0; i < tracks.Count; i++)
        {
            MusicTrackListItemView row = Instantiate(rowPrefab, libraryRowsRoot);
            row.name = $"Library Track {i + 1:00}";
            libraryRows.Add(row);
        }

        RefreshLibraryRows();
    }

    private void BuildPlaylistRows()
    {
        DestroyRows(playlistRows);
        if (rowPrefab == null || playlistRowsRoot == null)
            return;

        for (int i = 0; i < playlist.Count; i++)
        {
            MusicTrackListItemView row = Instantiate(rowPrefab, playlistRowsRoot);
            row.name = $"Playlist Track {i + 1:00}";
            playlistRows.Add(row);
        }

        RefreshPlaylistRows();
    }

    private static void DestroyRows(List<MusicTrackListItemView> rows)
    {
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i] != null)
                Destroy(rows[i].gameObject);
        }
        rows.Clear();
    }

    private void SelectLibraryTrack(int index)
    {
        selectedLibraryIndex = index;
        selectedArea = TrackSelectionArea.Library;
        RefreshLibraryRows();
        RefreshPlaylistRows();
        if (index >= 0 && index < libraryRows.Count)
            libraryRows[index].ReplaySelectedTitleMarquee();
        RefreshControls();
    }

    private void AddLibraryTrackAt(int index)
    {
        SelectLibraryTrack(index);
        AddSelectedLibraryTrack();
    }

    private void AddSelectedLibraryTrack()
    {
        if (library == null || selectedLibraryIndex < 0 || selectedLibraryIndex >= library.Tracks.Count)
            return;

        MusicTrackSO track = library.Tracks[selectedLibraryIndex];
        int previousCount = playlist.Count;
        playlist.Add(track);
        if (playlist.Count != previousCount)
            BuildPlaylistRows();
        else
            RefreshPlaylistRows();

        RefreshAll();
    }

    private void SelectPlaylistTrack(int index)
    {
        if (!playlist.Select(index))
            return;

        selectedArea = TrackSelectionArea.Playlist;
        RefreshLibraryRows();
        RefreshPlaylistRows();
        RefreshControls();
    }

    private void TrackMusicRowPointerPress()
    {
        if (!Input.GetMouseButtonDown(0))
            return;

        MusicTrackListItemView pressedRow = null;
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem != null)
        {
            var pointerData = new PointerEventData(eventSystem)
            {
                position = Input.mousePosition,
            };
            pointerRaycastResults.Clear();
            eventSystem.RaycastAll(pointerData, pointerRaycastResults);
            for (int i = 0; i < pointerRaycastResults.Count; i++)
            {
                MusicTrackListItemView candidate = pointerRaycastResults[i]
                    .gameObject
                    .GetComponentInParent<MusicTrackListItemView>();
                if (candidate != null && candidate.transform.IsChildOf(transform))
                {
                    pressedRow = candidate;
                    break;
                }
            }
        }

        MusicTrackListItemView.NotifyGlobalPointerPress(pressedRow);
    }

    private void RemovePlaylistTrackAt(int index)
    {
        if (!playlist.Select(index))
            return;

        selectedArea = TrackSelectionArea.Playlist;
        RemoveSelectedPlaylistTrack();
    }

    private void RemoveSelectedPlaylistTrack()
    {
        if (selectedArea != TrackSelectionArea.Playlist)
            return;

        SoundManager manager = SoundManager.Instance;
        bool wasActive = OwnsCurrentMedia(manager)
            && (manager.IsMediaPlaying || manager.IsMediaPaused);

        if (!playlist.RemoveSelected(out bool removedCurrent, out int replacementIndex))
            return;

        if (removedCurrent)
        {
            InvalidateAchievementListeningAttempt();
            if (wasActive)
                manager.StopMedia();

            if (wasActive && replacementIndex >= 0)
                PlayTrack(replacementIndex);
        }

        BuildPlaylistRows();
        selectedArea = TrackSelectionArea.None;
        RefreshAll();
    }

    private void ClearPlaylist()
    {
        if (playlist.Count == 0)
            return;

        InvalidateAchievementListeningAttempt();
        SoundManager manager = SoundManager.Instance;
        if (OwnsCurrentMedia(manager))
            manager.StopMedia();
        playlist.Clear();
        selectedArea = TrackSelectionArea.None;
        BuildPlaylistRows();
        RefreshAll();
    }

    private void TogglePlayPause()
    {
        if (ShouldShowPauseIcon())
        {
            PausePlayback();
            return;
        }

        PlayPlayback();
    }

    public void PlayPlayback()
    {
        SoundManager manager = SoundManager.Instance;
        if (manager == null || !HasPlaylist)
            return;

        int targetIndex = GetRequestedPlaybackIndex();
        if (targetIndex < 0)
            return;

        bool switchingTracks = !OwnsCurrentMedia(manager)
            || targetIndex != playlist.CurrentIndex;
        if (manager.IsMediaPlaying)
        {
            if (switchingTracks)
                PlayTrack(targetIndex);
            return;
        }

        if (manager.IsMediaPaused && OwnsCurrentMedia(manager) && !switchingTracks)
        {
            manager.ResumeMedia();
            RefreshAll();
            return;
        }

        PlayTrack(targetIndex);
    }

    private int GetRequestedPlaybackIndex()
    {
        if (selectedArea == TrackSelectionArea.Playlist
            && playlist.SelectedIndex >= 0
            && playlist.SelectedIndex < playlist.Count)
        {
            return playlist.SelectedIndex;
        }

        if (playlist.CurrentIndex >= 0 && playlist.CurrentIndex < playlist.Count)
            return playlist.CurrentIndex;

        return playlist.Count > 0 ? 0 : -1;
    }

    private bool ShouldShowPauseIcon()
    {
        if (!IsPlaybackPlaying)
            return false;

        return selectedArea != TrackSelectionArea.Playlist
            || playlist.SelectedIndex < 0
            || playlist.SelectedIndex == playlist.CurrentIndex;
    }

    public void PausePlayback()
    {
        SoundManager manager = SoundManager.Instance;
        if (!OwnsCurrentMedia(manager) || !manager.IsMediaPlaying)
            return;

        manager.PauseMedia();
        RefreshAll();
    }

    private void AddAllLibraryTracks()
    {
        if (library == null || library.Tracks.Count == 0)
            return;

        int previousCount = playlist.Count;
        for (int i = 0; i < library.Tracks.Count; i++)
            playlist.Add(library.Tracks[i]);

        if (playlist.Count != previousCount)
            BuildPlaylistRows();
        else
            RefreshPlaylistRows();

        RefreshAll();
    }

    public void StopPlayback()
    {
        if (!CanStopPlayback)
            return;

        InvalidateAchievementListeningAttempt();
        SoundManager manager = SoundManager.Instance;
        if (manager != null)
            manager.StopMedia();
        RefreshAll();
    }

    public void PlayPrevious()
    {
        if (playlist.TryGetPrevious(out int index))
        {
            playlist.Select(index);
            PlayTrack(index);
        }
    }

    public void PlayNext()
    {
        if (playlist.TryGetNext(out int index))
        {
            playlist.Select(index);
            PlayTrack(index);
        }
    }

    private bool PlayTrack(int index)
    {
        if (index < 0 || index >= playlist.Count)
            return false;

        MusicTrackSO track = playlist.Tracks[index];
        if (track == null || track.AudioClip == null)
        {
            Debug.LogWarning($"Music Player: '{(track != null ? track.name : "Missing Track")}' has no AudioClip.", this);
            return false;
        }

        SoundManager manager = SoundManager.Instance;
        if (manager == null)
        {
            Debug.LogWarning("Music Player: SoundManager is missing; playback was skipped.", this);
            return false;
        }

        playlist.SetCurrent(index);
        playlist.Select(index);
        manager.PlayMedia(track.AudioClip, track.Volume);
        BeginAchievementListeningAttempt(track);
        RefreshAll();
        return true;
    }

    private void SeekNormalized(float normalized)
    {
        SoundManager manager = SoundManager.Instance;
        if (manager == null || manager.CurrentMediaClip == null)
            return;

        InvalidateAchievementListeningAttempt();
        manager.SeekMedia(Mathf.Clamp01(normalized) * manager.MediaDuration);
        RefreshPlaybackProgress();
    }

    private void HandleSeekValueChanged(float normalized)
    {
        if (seekBar == null || !seekBar.IsDragging || elapsedText == null)
            return;

        float duration = SoundManager.Instance != null ? SoundManager.Instance.MediaDuration : 0f;
        elapsedText.text = MusicTrackListItemView.FormatTime(Mathf.Clamp01(normalized) * duration);
    }

    private void HandlePlaybackCompleted()
    {
        if (playlist.TryGetNext(out int nextIndex))
        {
            playlist.Select(nextIndex);
            PlayTrack(nextIndex);
        }
        else
        {
            SoundManager manager = SoundManager.Instance;
            if (manager != null)
                manager.StopMedia();
            RefreshAll();
        }
    }

    private void HandleProgramClosed(OSProgramWindow closedWindow)
    {
        if (closedWindow == null || closedWindow != programWindow)
            return;

        // Closing the player only hides its window. Playback and the session
        // playlist intentionally remain alive for the taskbar controls.
        RefreshAll();
    }

    private bool OwnsCurrentMedia(SoundManager manager)
    {
        MusicTrackSO current = playlist.CurrentTrack;
        return manager != null
            && current != null
            && current.AudioClip != null
            && manager.CurrentMediaClip == current.AudioClip;
    }

    private void BeginAchievementListeningAttempt(MusicTrackSO track)
    {
        achievementListeningTrack = track;
        achievementListeningAttemptValid = track != null
            && track.AudioClip != null
            && track.Duration > 0f;
        achievementHasPlaybackSample = false;
        achievementLastPlaybackTime = 0f;
        achievementFurthestPlaybackTime = 0f;
    }

    private void InvalidateAchievementListeningAttempt()
    {
        achievementListeningAttemptValid = false;
        achievementHasPlaybackSample = false;
        achievementLastPlaybackTime = 0f;
        achievementFurthestPlaybackTime = 0f;
    }

    private void UpdateAchievementListeningProgress()
    {
        if (!achievementListeningAttemptValid || achievementListeningTrack == null)
            return;

        SoundManager manager = SoundManager.Instance;
        if (manager == null
            || !manager.IsMediaPlaying
            || manager.CurrentMediaClip != achievementListeningTrack.AudioClip)
        {
            return;
        }

        float playbackTime = Mathf.Max(0f, manager.MediaTime);
        if (achievementHasPlaybackSample)
        {
            float playbackDelta = playbackTime - achievementLastPlaybackTime;
            float maximumNaturalAdvance = Mathf.Max(0.5f, Time.unscaledDeltaTime * 2.5f);
            if (playbackDelta < -0.05f || playbackDelta > maximumNaturalAdvance)
            {
                InvalidateAchievementListeningAttempt();
                return;
            }
        }

        achievementHasPlaybackSample = true;
        achievementLastPlaybackTime = playbackTime;
        achievementFurthestPlaybackTime = Mathf.Max(achievementFurthestPlaybackTime, playbackTime);

        if (achievementFurthestPlaybackTime < achievementListeningTrack.Duration * 0.9f)
            return;

        AchievementProgressService.ReportMusicTrackCompleted();
        achievementListeningAttemptValid = false;
    }

    private void HandleLocaleChanged(Locale locale)
    {
        RefreshAll();
    }

    private void RefreshAll()
    {
        RefreshLibraryRows();
        RefreshPlaylistRows();
        RefreshNowPlaying();
        RefreshPlaybackProgress();
        RefreshControls();
    }

    private void RefreshLibraryRows()
    {
        int trackCount = library != null ? library.Tracks.Count : 0;
        if (libraryEmptyText != null)
            libraryEmptyText.gameObject.SetActive(trackCount == 0);

        for (int i = 0; i < libraryRows.Count && i < trackCount; i++)
        {
            libraryRows[i].Configure(
                library.Tracks[i],
                i,
                selectedArea == TrackSelectionArea.Library && i == selectedLibraryIndex,
                false,
                false,
                true,
                SelectLibraryTrack,
                AddLibraryTrackAt);
        }
    }

    private void RefreshPlaylistRows()
    {
        if (playlistEmptyText != null)
            playlistEmptyText.gameObject.SetActive(playlist.Count == 0);

        SoundManager manager = SoundManager.Instance;
        bool playing = manager != null && manager.IsMediaPlaying;
        for (int i = 0; i < playlistRows.Count && i < playlist.Count; i++)
        {
            playlistRows[i].Configure(
                playlist.Tracks[i],
                i,
                selectedArea == TrackSelectionArea.Playlist && i == playlist.SelectedIndex,
                i == playlist.CurrentIndex,
                playing,
                false,
                SelectPlaylistTrack,
                RemovePlaylistTrackAt);
        }
    }

    private void RefreshNowPlaying()
    {
        if (nowPlayingText == null)
            return;

        MusicTrackSO current = playlist.CurrentTrack;
        if (current != null)
        {
            nowPlayingText.text = current.GetDisplayTitle();
            return;
        }

        string fallback = noTrackFallback;
        if (noTrackText != null && !noTrackText.IsEmpty)
        {
            string localized = noTrackText.GetLocalizedString();
            if (!string.IsNullOrWhiteSpace(localized))
                fallback = localized;
        }
        nowPlayingText.text = fallback;
    }

    private void RefreshPlaybackProgress()
    {
        SoundManager manager = SoundManager.Instance;
        float duration = manager != null ? manager.MediaDuration : 0f;
        float time = manager != null ? manager.MediaTime : 0f;

        if (seekSlider != null && (seekBar == null || !seekBar.IsDragging))
            seekSlider.SetValueWithoutNotify(duration > 0f ? Mathf.Clamp01(time / duration) : 0f);
        if (elapsedText != null && (seekBar == null || !seekBar.IsDragging))
            elapsedText.text = MusicTrackListItemView.FormatTime(time);
        if (totalText != null)
            totalText.text = MusicTrackListItemView.FormatTime(duration);
    }

    private void RefreshControls()
    {
        SoundManager manager = SoundManager.Instance;
        bool hasManager = manager != null;
        if (addButton != null)
            addButton.interactable = true;
        if (addAllButton != null)
            addAllButton.interactable = true;
        if (removeButton != null)
            removeButton.interactable = true;
        if (clearButton != null)
            clearButton.interactable = true;
        if (playPauseButton != null)
            playPauseButton.interactable = true;
        if (stopButton != null)
            stopButton.interactable = true;
        if (previousButton != null)
            previousButton.interactable = true;
        if (nextButton != null)
            nextButton.interactable = true;
        if (seekSlider != null)
            seekSlider.interactable = hasManager && manager.CurrentMediaClip != null;
        if (playPauseIcon != null)
            playPauseIcon.sprite = ShouldShowPauseIcon() ? pauseSprite : playSprite;
    }
}
