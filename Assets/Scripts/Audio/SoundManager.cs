using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class SoundManager : MonoBehaviour
{
    private sealed class RandomPlaybackHistory
    {
        public AudioClip Clip;
        public readonly List<Vector2> UsedRanges = new List<Vector2>();
    }

    private static SoundManager instance;

    [Header("Volume")]
    [Range(0f, 1f)]
    [SerializeField] private float masterVolume = 1f;
    [Range(0f, 1f)]
    [SerializeField] private float bgmVolume = 0.7f;
    [Range(0f, 1f)]
    [SerializeField] private float sfxVolume = 1f;

    [Header("Catalog")]
    [SerializeField] private SoundCatalog activeCatalog;

    [Header("Positioned Loop Fade")]
    [SerializeField, Min(0f)] private float positionedLoopFadeInDuration = 0.35f;
    [SerializeField, Min(0f)] private float positionedLoopFadeOutDuration = 0.35f;

    [Header("Footstep Fade")]
    [SerializeField, Min(0f)] private float footstepFadeOutDuration = 0.25f;

    private float savedFootstepLoopTime;
    private float savedTypingTime;
    private float typingSliceRemaining;
    private float currentBgmVolumeScale = 1f;
    private float bgmFadeMultiplier = 1f;
    private float pauseBgmMultiplier = 1f;
    private float currentMediaVolumeScale = 1f;
    private float mediaPlayerVolumeMultiplier = 1f;
    private float mediaProgramMuteMultiplier = 1f;
    private float currentFootstepVolumeScale = 1f;
    private float currentTypingVolumeScale = 1f;
    private AudioSource bgmSource;
    private AudioSource mediaSource;
    private AudioSource footstepSource;
    private AudioSource typingSource;
    private Coroutine bgmFadeRoutine;
    private Coroutine footstepFadeRoutine;
    private bool mediaPaused;
    private bool mediaCompletionArmed;
    private bool mediaHasStartedPlaying;
    private bool mediaPausedForFocusLoss;
    private bool applicationHasFocus = true;
    private float mediaTimeBeforeFocusLoss;
    private int mediaCompletionRecoveryFrames;
    private readonly Dictionary<string, AudioSource> positionedLoopSources = new Dictionary<string, AudioSource>();
    private readonly Dictionary<string, float> positionedLoopVolumeScales = new Dictionary<string, float>();
    private readonly Dictionary<string, Coroutine> positionedLoopFadeRoutines = new Dictionary<string, Coroutine>();
    private readonly Dictionary<string, bool> positionedLoopFadeStops = new Dictionary<string, bool>();
    private readonly Dictionary<string, AudioSource> programBgmLoopSources = new Dictionary<string, AudioSource>();
    private readonly Dictionary<string, float> programBgmLoopVolumeScales = new Dictionary<string, float>();
    private readonly Dictionary<string, RandomPlaybackHistory> randomPlaybackHistories =
        new Dictionary<string, RandomPlaybackHistory>();

    public static SoundManager Instance
    {
        get
        {
            if (instance == null)
                instance = FindFirstObjectByType<SoundManager>();

            return instance;
        }
    }

    public static bool HasInstance => Instance != null;
    public SoundCatalog ActiveCatalog => activeCatalog;
    public AudioClip CurrentMediaClip => mediaSource != null ? mediaSource.clip : null;
    public float MediaTime => mediaSource != null && mediaSource.clip != null
        ? mediaSource.time
        : 0f;
    public float MediaDuration => CurrentMediaClip != null ? CurrentMediaClip.length : 0f;
    public bool IsMediaPlaying => mediaSource != null && mediaSource.isPlaying;
    public bool IsMediaPaused => mediaPaused;
    public bool IsMediaMutedByProgram => mediaProgramMuteMultiplier <= 0f;

    public event Action MediaPlaybackCompleted;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        // SoundEssentials owns this component as a child. Preserve the complete
        // sound rig instead of asking Unity to preserve a non-root child.
        DontDestroyOnLoad(transform.root.gameObject);
        ResolveSources();

        if (SettingsRuntimeState.HasSettings)
        {
            SettingsWindowController.SettingsSnapshot settings = SettingsRuntimeState.CurrentSettings;
            ApplyVolumeSettings(settings.masterVolume, settings.bgmVolume, settings.sfxVolume);
        }
    }

    private void Update()
    {
        UpdateTypingSlice();
        UpdateMediaPlaybackCompletion();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        applicationHasFocus = hasFocus;
        if (!hasFocus)
        {
            CaptureMediaPlaybackForFocusLoss();
            return;
        }

        RestoreMediaPlaybackAfterFocusGain();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
        {
            CaptureMediaPlaybackForFocusLoss();
            return;
        }

        RestoreMediaPlaybackAfterFocusGain();
    }

    private void OnValidate()
    {
        masterVolume = Mathf.Clamp01(masterVolume);
        bgmVolume = Mathf.Clamp01(bgmVolume);
        sfxVolume = Mathf.Clamp01(sfxVolume);

        if (Application.isPlaying)
            ApplyPersistentSourceVolumes();
    }

    public void PlayBgm(string id, bool loop = true)
    {
        PlayBgm(FindSound(id, SoundBus.Bgm), loop);
    }

    public void PlayBgm(AudioClip clip, bool loop = true)
    {
        if (clip == null)
            return;

        PlayBgm(clip, 1f, 1f, loop);
    }

    public void StartProgramBgmLoop(string loopKey, AudioClip clip, float volumeScale = 1f)
    {
        if (string.IsNullOrWhiteSpace(loopKey) || clip == null)
            return;

        if (programBgmLoopSources.TryGetValue(loopKey, out AudioSource existing))
        {
            if (existing != null && existing.clip == clip)
            {
                programBgmLoopVolumeScales[loopKey] = Mathf.Clamp01(volumeScale);
                existing.volume = GetEffectiveProgramBgmVolume(volumeScale);
                if (!existing.isPlaying)
                    existing.UnPause();
                return;
            }

            StopProgramBgmLoop(loopKey);
        }

        GameObject sourceObject = new GameObject($"Program BGM - {loopKey}");
        sourceObject.transform.SetParent(transform, false);
        AudioSource source = sourceObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0f;
        source.clip = clip;
        source.volume = GetEffectiveProgramBgmVolume(volumeScale);
        programBgmLoopSources[loopKey] = source;
        programBgmLoopVolumeScales[loopKey] = Mathf.Clamp01(volumeScale);
        source.Play();
    }

    public void PauseProgramBgmLoop(string loopKey)
    {
        if (!string.IsNullOrWhiteSpace(loopKey)
            && programBgmLoopSources.TryGetValue(loopKey, out AudioSource source)
            && source != null)
        {
            source.Pause();
        }
    }

    public void ResumeProgramBgmLoop(string loopKey)
    {
        if (!string.IsNullOrWhiteSpace(loopKey)
            && programBgmLoopSources.TryGetValue(loopKey, out AudioSource source)
            && source != null)
        {
            source.UnPause();
        }
    }

    public void StopProgramBgmLoop(string loopKey)
    {
        if (string.IsNullOrWhiteSpace(loopKey))
            return;

        if (programBgmLoopSources.TryGetValue(loopKey, out AudioSource source) && source != null)
        {
            source.Stop();
            Destroy(source.gameObject);
        }

        programBgmLoopSources.Remove(loopKey);
        programBgmLoopVolumeScales.Remove(loopKey);
    }

    public void PlayBgmWithFade(
        AudioClip clip,
        float volumeScale,
        float fadeInDuration,
        bool loop = true)
    {
        if (clip == null)
            return;

        ResolveSources();
        if (bgmSource == null)
            return;

        StopBgmFade();
        bgmSource.clip = clip;
        bgmSource.loop = loop;
        bgmSource.pitch = 1f;
        currentBgmVolumeScale = Mathf.Clamp01(volumeScale);
        bgmFadeMultiplier = fadeInDuration > 0f ? 0f : 1f;
        bgmSource.volume = GetEffectiveBgmVolume(currentBgmVolumeScale);
        bgmSource.Play();

        if (fadeInDuration > 0f)
        {
            bgmFadeRoutine = StartCoroutine(
                FadeBgmRoutine(1f, fadeInDuration, stopAfterFade: false));
        }
    }

    public void PlayBgmWithFade(
        string id,
        float fadeInDuration,
        bool loop = true)
    {
        SoundDefinition sound = FindSound(id, SoundBus.Bgm);
        if (sound == null || sound.Clip == null)
            return;

        PlayBgmWithFade(
            sound.Clip,
            sound.Volume,
            sound.Pitch,
            fadeInDuration,
            loop);
    }

    private void PlayBgm(SoundDefinition sound, bool loop)
    {
        if (sound == null || sound.Clip == null)
            return;

        PlayBgm(sound.Clip, sound.Volume, sound.Pitch, loop);
    }

    private void PlayBgm(AudioClip clip, float volumeScale, float pitch, bool loop)
    {
        ResolveSources();

        if (bgmSource == null)
            return;

        StopBgmFade();
        bgmFadeMultiplier = 1f;
        bgmSource.clip = clip;
        bgmSource.loop = loop;
        bgmSource.pitch = pitch;
        currentBgmVolumeScale = Mathf.Clamp01(volumeScale);
        bgmSource.volume = GetEffectiveBgmVolume(currentBgmVolumeScale);
        bgmSource.Play();
    }

    private void PlayBgmWithFade(
        AudioClip clip,
        float volumeScale,
        float pitch,
        float fadeInDuration,
        bool loop)
    {
        if (clip == null)
            return;

        ResolveSources();
        if (bgmSource == null)
            return;

        StopBgmFade();
        bgmSource.clip = clip;
        bgmSource.loop = loop;
        bgmSource.pitch = Mathf.Max(0.1f, pitch);
        currentBgmVolumeScale = Mathf.Clamp01(volumeScale);
        bgmFadeMultiplier = fadeInDuration > 0f ? 0f : 1f;
        bgmSource.volume = GetEffectiveBgmVolume(currentBgmVolumeScale);
        bgmSource.Play();

        if (fadeInDuration > 0f)
        {
            bgmFadeRoutine = StartCoroutine(
                FadeBgmRoutine(1f, fadeInDuration, stopAfterFade: false));
        }
    }

    public void StopBgm()
    {
        StopBgmFade();
        bgmFadeMultiplier = 1f;
        if (bgmSource != null)
            bgmSource.Stop();
    }

    public void FadeOutBgm(float duration)
    {
        if (bgmSource == null || !bgmSource.isPlaying)
            return;

        StopBgmFade();
        if (duration <= 0f)
        {
            bgmSource.Stop();
            bgmFadeMultiplier = 1f;
            return;
        }

        bgmFadeRoutine = StartCoroutine(
            FadeBgmRoutine(0f, duration, stopAfterFade: true));
    }

    public void PlayMedia(AudioClip clip, float volumeScale = 1f)
    {
        if (clip == null)
            return;

        ResolveSources();
        if (mediaSource == null)
            return;

        mediaSource.Stop();
        mediaSource.clip = clip;
        mediaSource.loop = false;
        mediaSource.pitch = 1f;
        mediaSource.time = 0f;
        currentMediaVolumeScale = Mathf.Clamp01(volumeScale);
        mediaSource.volume = GetEffectiveMediaVolume(currentMediaVolumeScale);
        mediaPaused = false;
        mediaCompletionArmed = true;
        mediaHasStartedPlaying = false;
        ClearMediaFocusRecovery();
        mediaSource.Play();
    }

    public void PauseMedia()
    {
        if (mediaSource == null || !mediaSource.isPlaying)
            return;

        mediaSource.Pause();
        mediaPaused = true;
    }

    public void ResumeMedia()
    {
        if (mediaSource == null || mediaSource.clip == null || !mediaPaused)
            return;

        mediaPaused = false;
        mediaCompletionArmed = true;
        mediaSource.UnPause();
    }

    public void StopMedia()
    {
        mediaPaused = false;
        mediaCompletionArmed = false;
        mediaHasStartedPlaying = false;
        ClearMediaFocusRecovery();

        if (mediaSource == null)
            return;

        mediaSource.Stop();
        mediaSource.time = 0f;
    }

    public void SeekMedia(float seconds)
    {
        if (mediaSource == null || mediaSource.clip == null)
            return;

        float maximumTime = Mathf.Max(0f, mediaSource.clip.length - 0.001f);
        mediaSource.time = Mathf.Clamp(seconds, 0f, maximumTime);
    }

    public void RestoreMediaPlayback(
        AudioClip clip,
        float volumeScale,
        float seconds,
        MusicPlaybackSaveState playbackState)
    {
        if (clip == null)
            return;

        ResolveSources();
        if (mediaSource == null)
            return;

        mediaSource.Stop();
        mediaSource.clip = clip;
        mediaSource.loop = false;
        mediaSource.pitch = 1f;
        currentMediaVolumeScale = Mathf.Clamp01(volumeScale);
        mediaSource.volume = GetEffectiveMediaVolume(currentMediaVolumeScale);
        float maximumTime = Mathf.Max(0f, clip.length - 0.001f);
        mediaSource.time = Mathf.Clamp(seconds, 0f, maximumTime);
        mediaPaused = false;
        mediaCompletionArmed = false;
        mediaHasStartedPlaying = false;
        ClearMediaFocusRecovery();

        if (playbackState == MusicPlaybackSaveState.Stopped)
            return;

        mediaCompletionArmed = true;
        mediaSource.Play();
        if (playbackState == MusicPlaybackSaveState.Paused)
        {
            mediaSource.Pause();
            mediaPaused = true;
            mediaHasStartedPlaying = true;
        }
    }

    private void UpdateMediaPlaybackCompletion()
    {
        if (!mediaCompletionArmed || mediaSource == null || mediaPaused || !applicationHasFocus)
            return;

        // Losing application focus can make AudioSource.isPlaying report false
        // while the standalone player is suspended. That is not a natural end.
        if (mediaPausedForFocusLoss)
            return;

        if (mediaCompletionRecoveryFrames > 0)
        {
            mediaCompletionRecoveryFrames--;
            return;
        }

        if (mediaSource.isPlaying)
        {
            mediaHasStartedPlaying = true;
            return;
        }

        if (!mediaHasStartedPlaying)
            return;

        mediaCompletionArmed = false;
        mediaHasStartedPlaying = false;
        MediaPlaybackCompleted?.Invoke();
    }

    private void CaptureMediaPlaybackForFocusLoss()
    {
        if (mediaSource == null
            || mediaSource.clip == null
            || mediaPaused
            || !mediaCompletionArmed)
        {
            return;
        }

        mediaTimeBeforeFocusLoss = mediaSource.time;
        mediaPausedForFocusLoss = true;
        mediaCompletionRecoveryFrames = 0;
        mediaSource.Pause();
    }

    private void RestoreMediaPlaybackAfterFocusGain()
    {
        if (!mediaPausedForFocusLoss)
            return;

        mediaPausedForFocusLoss = false;
        mediaCompletionRecoveryFrames = 2;

        if (mediaSource == null || mediaSource.clip == null || mediaPaused)
            return;

        float maximumTime = Mathf.Max(0f, mediaSource.clip.length - 0.001f);
        mediaSource.time = Mathf.Clamp(mediaTimeBeforeFocusLoss, 0f, maximumTime);
        mediaCompletionArmed = true;
        mediaSource.Play();
    }

    private void ClearMediaFocusRecovery()
    {
        mediaPausedForFocusLoss = false;
        mediaTimeBeforeFocusLoss = 0f;
        mediaCompletionRecoveryFrames = 0;
    }

    private IEnumerator FadeBgmRoutine(
        float targetMultiplier,
        float duration,
        bool stopAfterFade)
    {
        float startMultiplier = bgmFadeMultiplier;
        float elapsed = 0f;
        float safeDuration = Mathf.Max(0.01f, duration);
        while (bgmSource != null && elapsed < safeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.SmoothStep(
                0f,
                1f,
                Mathf.Clamp01(elapsed / safeDuration));
            bgmFadeMultiplier = Mathf.Lerp(
                startMultiplier,
                targetMultiplier,
                progress);
            bgmSource.volume = GetEffectiveBgmVolume(currentBgmVolumeScale);
            yield return null;
        }

        bgmFadeMultiplier = targetMultiplier;
        if (bgmSource != null)
        {
            bgmSource.volume = GetEffectiveBgmVolume(currentBgmVolumeScale);
            if (stopAfterFade)
                bgmSource.Stop();
        }

        if (stopAfterFade)
            bgmFadeMultiplier = 1f;
        bgmFadeRoutine = null;
    }

    private void StopBgmFade()
    {
        if (bgmFadeRoutine == null)
            return;

        StopCoroutine(bgmFadeRoutine);
        bgmFadeRoutine = null;
    }

    public void SetBgmVolume(float volume)
    {
        bgmVolume = Mathf.Clamp01(volume);
        ApplyPersistentSourceVolumes();
    }

    public void SetMediaPlayerVolume(float volume)
    {
        mediaPlayerVolumeMultiplier = Mathf.Clamp01(volume);
        ApplyPersistentSourceVolumes();
    }

    /// <summary>
    /// Temporarily silences the music-player channel without pausing or seeking it.
    /// The user's volume setting remains unchanged and is restored immediately when unmuted.
    /// </summary>
    public void SetMediaMutedByProgram(bool muted)
    {
        float nextMultiplier = muted ? 0f : 1f;
        if (Mathf.Approximately(mediaProgramMuteMultiplier, nextMultiplier))
            return;

        mediaProgramMuteMultiplier = nextMultiplier;
        ApplyPersistentSourceVolumes();
    }

    public void SetPauseBgmMultiplier(float multiplier)
    {
        pauseBgmMultiplier = Mathf.Clamp01(multiplier);
        ApplyPersistentSourceVolumes();
    }

    public void SetSfxVolume(float volume)
    {
        sfxVolume = Mathf.Clamp01(volume);
        ApplyPersistentSourceVolumes();
    }

    public void SetMasterVolume(float volume)
    {
        masterVolume = Mathf.Clamp01(volume);
        ApplyPersistentSourceVolumes();
    }

    public void ApplyVolumeSettings(float master, float bgm, float sfx)
    {
        masterVolume = Mathf.Clamp01(master);
        bgmVolume = Mathf.Clamp01(bgm);
        sfxVolume = Mathf.Clamp01(sfx);
        ApplyPersistentSourceVolumes();
    }

    public void PlaySfx(string id)
    {
        PlayConfiguredSfx(FindSound(id, SoundBus.Sfx), null);
    }

    public void PlaySfxAt(string id, Vector3 position)
    {
        PlayConfiguredSfx(FindSound(id, SoundBus.Sfx), position);
    }

    public void PlaySfx(AudioClip clip)
    {
        if (clip == null)
            return;

        PlayOneShot(clip, 1f, 1f, 0f, 1f, 500f, AudioRolloffMode.Logarithmic, null);
    }

    public void StartSfxLoop(
        string loopKey,
        string id,
        float fadeInDuration = 0.03f,
        bool randomizeStartTime = false,
        float requiredPlaybackDuration = 0f,
        float excludedTailDuration = 0f,
        string randomHistoryKey = null)
    {
        SoundDefinition sound = FindSound(id, SoundBus.Sfx);
        if (sound == null || sound.Clip == null)
            return;

        StartSfxLoop(
            loopKey,
            sound.Clip,
            sound.Volume,
            fadeInDuration,
            randomizeStartTime,
            requiredPlaybackDuration,
            sound.Pitch,
            excludedTailDuration,
            randomHistoryKey);
    }

    public void StartSfxLoop(
        string loopKey,
        AudioClip clip,
        float volumeScale = 1f,
        float fadeInDuration = 0.03f,
        bool randomizeStartTime = false,
        float requiredPlaybackDuration = 0f,
        float pitch = 1f,
        float excludedTailDuration = 0f,
        string randomHistoryKey = null)
    {
        if (string.IsNullOrWhiteSpace(loopKey) || clip == null)
            return;

        if (!positionedLoopSources.TryGetValue(loopKey, out AudioSource source)
            || source == null)
        {
            source = CreatePositionedLoopSource(loopKey);
            positionedLoopSources[loopKey] = source;
        }

        bool clipChanged = source.clip != clip;
        source.clip = clip;
        source.loop = true;
        source.playOnAwake = false;
        source.pitch = Mathf.Clamp(pitch, 0.1f, 3f);
        source.spatialBlend = 0f;
        source.minDistance = 1f;
        source.maxDistance = 500f;
        source.rolloffMode = AudioRolloffMode.Logarithmic;

        float clampedVolume = Mathf.Clamp01(volumeScale);
        float targetVolume = GetEffectiveSfxVolume(clampedVolume);
        positionedLoopVolumeScales[loopKey] = clampedVolume;

        if (!source.isPlaying)
        {
            if (randomizeStartTime)
            {
                float clipPlaybackDuration = Mathf.Max(
                    0.01f,
                    Mathf.Max(0f, requiredPlaybackDuration) * source.pitch);
                if (!string.IsNullOrWhiteSpace(randomHistoryKey))
                {
                    if (!TryReserveRandomPlaybackRange(
                            randomHistoryKey,
                            clip,
                            clipPlaybackDuration,
                            excludedTailDuration,
                            out float reservedStartTime))
                    {
                        RemovePositionedLoopSource(loopKey, source);
                        return;
                    }

                    source.time = reservedStartTime;
                }
                else
                {
                    float maximumStartTime = Mathf.Max(
                        0f,
                        clip.length
                        - clipPlaybackDuration
                        - Mathf.Max(0f, excludedTailDuration));
                    source.time = maximumStartTime > 0f
                        ? UnityEngine.Random.Range(0f, maximumStartTime)
                        : 0f;
                }
            }
            else if (clipChanged)
            {
                source.time = 0f;
            }

            source.volume = 0f;
            source.Play();
            StartPositionedLoopFade(
                loopKey,
                source,
                targetVolume,
                Mathf.Max(0f, fadeInDuration),
                stopAfterFade: false);
            return;
        }

        bool isFadingOut = positionedLoopFadeStops.TryGetValue(
            loopKey,
            out bool willStop) && willStop;
        if (isFadingOut)
        {
            StartPositionedLoopFade(
                loopKey,
                source,
                targetVolume,
                Mathf.Max(0f, fadeInDuration),
                stopAfterFade: false);
            return;
        }

        if (!positionedLoopFadeRoutines.ContainsKey(loopKey))
            source.volume = targetVolume;
    }

    public void ResetSfxRandomHistory(string historyKey)
    {
        if (string.IsNullOrWhiteSpace(historyKey))
            return;

        randomPlaybackHistories.Remove(historyKey.Trim());
    }

    private bool TryReserveRandomPlaybackRange(
        string historyKey,
        AudioClip clip,
        float playbackDuration,
        float excludedTailDuration,
        out float startTime)
    {
        startTime = 0f;
        if (clip == null || string.IsNullOrWhiteSpace(historyKey))
            return false;

        float usableEnd = Mathf.Max(
            0f,
            clip.length - Mathf.Max(0f, excludedTailDuration));
        float requiredLength = Mathf.Max(0.01f, playbackDuration);
        if (usableEnd < requiredLength)
            return false;

        string normalizedKey = historyKey.Trim();
        if (!randomPlaybackHistories.TryGetValue(
                normalizedKey,
                out RandomPlaybackHistory history)
            || history == null
            || history.Clip != clip)
        {
            history = new RandomPlaybackHistory { Clip = clip };
            randomPlaybackHistories[normalizedKey] = history;
        }

        history.UsedRanges.Sort((left, right) => left.x.CompareTo(right.x));

        List<Vector2> availableGaps = new List<Vector2>();
        float cursor = 0f;
        for (int index = 0; index < history.UsedRanges.Count; index++)
        {
            Vector2 usedRange = history.UsedRanges[index];
            float usedStart = Mathf.Clamp(usedRange.x, 0f, usableEnd);
            float usedEnd = Mathf.Clamp(usedRange.y, usedStart, usableEnd);
            if (usedStart - cursor >= requiredLength)
                availableGaps.Add(new Vector2(cursor, usedStart));

            cursor = Mathf.Max(cursor, usedEnd);
        }

        if (usableEnd - cursor >= requiredLength)
            availableGaps.Add(new Vector2(cursor, usableEnd));

        if (availableGaps.Count == 0)
            return false;

        float totalGapLength = 0f;
        for (int index = 0; index < availableGaps.Count; index++)
        {
            Vector2 gap = availableGaps[index];
            totalGapLength += Mathf.Max(requiredLength, gap.y - gap.x);
        }

        int selectedGapIndex = 0;
        if (availableGaps.Count > 1 && totalGapLength > 0.0001f)
        {
            float selection = UnityEngine.Random.Range(0f, totalGapLength);
            for (int index = 0; index < availableGaps.Count; index++)
            {
                Vector2 gap = availableGaps[index];
                float weight = Mathf.Max(requiredLength, gap.y - gap.x);
                if (selection <= weight)
                {
                    selectedGapIndex = index;
                    break;
                }

                selection -= weight;
            }
        }

        // Reserve against either edge instead of cutting a free gap into two.
        // This keeps the remaining audio contiguous, so a later long effect can
        // still play without reusing any range from the current scene.
        Vector2 selectedGap = availableGaps[selectedGapIndex];
        bool reserveFromStart = selectedGap.y - selectedGap.x
            <= requiredLength + 0.0001f
            || UnityEngine.Random.value < 0.5f;
        startTime = reserveFromStart
            ? selectedGap.x
            : selectedGap.y - requiredLength;

        history.UsedRanges.Add(
            new Vector2(startTime, startTime + requiredLength));
        return true;
    }

    public void ConfigureSfxLoopFilters(
        string loopKey,
        bool enabled,
        float highPassCutoff,
        float lowPassCutoff,
        float distortionLevel)
    {
        if (string.IsNullOrWhiteSpace(loopKey)
            || !positionedLoopSources.TryGetValue(loopKey, out AudioSource source)
            || source == null)
        {
            return;
        }

        AudioHighPassFilter highPass =
            source.GetComponent<AudioHighPassFilter>();
        AudioLowPassFilter lowPass =
            source.GetComponent<AudioLowPassFilter>();
        AudioDistortionFilter distortion =
            source.GetComponent<AudioDistortionFilter>();

        if (enabled)
        {
            if (highPass == null)
                highPass = source.gameObject.AddComponent<AudioHighPassFilter>();
            if (lowPass == null)
                lowPass = source.gameObject.AddComponent<AudioLowPassFilter>();
            if (distortion == null)
                distortion = source.gameObject.AddComponent<AudioDistortionFilter>();

            float clampedHighPass = Mathf.Clamp(highPassCutoff, 10f, 21990f);
            float clampedLowPass = Mathf.Clamp(
                lowPassCutoff,
                clampedHighPass + 10f,
                22000f);
            highPass.cutoffFrequency = clampedHighPass;
            lowPass.cutoffFrequency = clampedLowPass;
            distortion.distortionLevel = Mathf.Clamp01(distortionLevel);
        }

        if (highPass != null)
            highPass.enabled = enabled;
        if (lowPass != null)
            lowPass.enabled = enabled;
        if (distortion != null)
            distortion.enabled = enabled;
    }

    public void StopSfxLoop(string loopKey, float fadeOutDuration = 0.03f)
    {
        if (string.IsNullOrWhiteSpace(loopKey))
            return;

        if (!positionedLoopSources.TryGetValue(loopKey, out AudioSource source))
            return;

        if (source != null)
        {
            StartPositionedLoopFade(
                loopKey,
                source,
                0f,
                Mathf.Max(0f, fadeOutDuration),
                stopAfterFade: true);
            return;
        }

        positionedLoopSources.Remove(loopKey);
        positionedLoopVolumeScales.Remove(loopKey);
        StopPositionedLoopFade(loopKey);
    }

    public void StartPositionedLoop(string loopKey, string id, Vector3 position)
    {
        if (string.IsNullOrWhiteSpace(loopKey))
            return;

        SoundDefinition sound = FindSound(id, SoundBus.Sfx);
        if (sound == null || sound.Clip == null)
            return;

        if (!positionedLoopSources.TryGetValue(loopKey, out AudioSource source) || source == null)
        {
            source = CreatePositionedLoopSource(loopKey);
            positionedLoopSources[loopKey] = source;
        }

        source.transform.position = position;

        if (source.clip != sound.Clip)
            source.clip = sound.Clip;

        source.loop = true;
        source.playOnAwake = false;
        float targetVolume = GetEffectiveSfxVolume(sound.Volume);
        source.pitch = sound.Pitch;
        source.spatialBlend = sound.SpatialBlend;
        source.minDistance = sound.MinDistance;
        source.maxDistance = sound.MaxDistance;
        source.rolloffMode = sound.RolloffMode;
        positionedLoopVolumeScales[loopKey] = sound.Volume;

        if (!source.isPlaying)
        {
            source.volume = 0f;
            source.Play();
            StartPositionedLoopFade(loopKey, source, targetVolume, positionedLoopFadeInDuration, stopAfterFade: false);
            return;
        }

        bool isFading = positionedLoopFadeRoutines.ContainsKey(loopKey);
        bool isFadingOut = positionedLoopFadeStops.TryGetValue(loopKey, out bool willStop) && willStop;
        if (isFadingOut)
        {
            StartPositionedLoopFade(loopKey, source, targetVolume, positionedLoopFadeInDuration, stopAfterFade: false);
            return;
        }

        if (!isFading)
            source.volume = targetVolume;
    }

    public void StopPositionedLoop(string loopKey)
    {
        if (string.IsNullOrWhiteSpace(loopKey))
            return;

        if (!positionedLoopSources.TryGetValue(loopKey, out AudioSource source))
            return;

        if (source != null)
        {
            StartPositionedLoopFade(loopKey, source, 0f, positionedLoopFadeOutDuration, stopAfterFade: true);
            return;
        }

        positionedLoopSources.Remove(loopKey);
        positionedLoopVolumeScales.Remove(loopKey);
        StopPositionedLoopFade(loopKey);
    }

    public void StartFootstepLoop(string id)
    {
        SoundDefinition sound = FindSound(id, SoundBus.Sfx);
        if (sound == null || sound.Clip == null)
            return;

        AudioClip clip = sound.Clip;
        ResolveSources();
        StopFootstepFade();

        if (footstepSource == null)
            return;

        bool clipChanged = footstepSource.clip != clip;
        if (clipChanged)
        {
            savedFootstepLoopTime = 0f;
            if (footstepSource.isPlaying)
                footstepSource.Stop();

            footstepSource.clip = clip;
        }

        footstepSource.loop = true;
        footstepSource.pitch = sound.Pitch;
        footstepSource.spatialBlend = sound.SpatialBlend;
        footstepSource.minDistance = sound.MinDistance;
        footstepSource.maxDistance = sound.MaxDistance;
        footstepSource.rolloffMode = sound.RolloffMode;
        currentFootstepVolumeScale = sound.Volume;
        footstepSource.volume = GetEffectiveSfxVolume(currentFootstepVolumeScale);

        if (!clipChanged && footstepSource.isPlaying)
            return;

        if (savedFootstepLoopTime > 0f && savedFootstepLoopTime < clip.length)
            footstepSource.time = savedFootstepLoopTime;

        footstepSource.Play();
    }

    public void PauseFootstepLoop()
    {
        if (footstepSource == null || !footstepSource.isPlaying)
            return;

        if (footstepFadeRoutine != null)
            return;

        footstepFadeRoutine = StartCoroutine(FadeFootstepPauseRoutine());
    }

    public void StopFootstepLoop()
    {
        StopFootstepFade();

        if (footstepSource == null)
            return;

        savedFootstepLoopTime = 0f;
        footstepSource.Stop();
    }

    public void PlayTypingSlice(string id, float sliceDuration)
    {
        SoundDefinition sound = FindSound(id, SoundBus.Sfx);
        if (sound == null || sound.Clip == null)
            return;

        AudioClip clip = sound.Clip;
        ResolveSources();

        if (typingSource == null)
            return;

        if (typingSource.clip != clip)
        {
            savedTypingTime = 0f;
            typingSource.clip = clip;
        }

        typingSource.loop = true;
        typingSource.pitch = sound.Pitch;
        typingSource.spatialBlend = sound.SpatialBlend;
        typingSource.minDistance = sound.MinDistance;
        typingSource.maxDistance = sound.MaxDistance;
        typingSource.rolloffMode = sound.RolloffMode;
        currentTypingVolumeScale = sound.Volume;
        typingSource.volume = GetEffectiveSfxVolume(currentTypingVolumeScale);
        typingSliceRemaining = Mathf.Max(0.01f, sliceDuration);

        if (typingSource.isPlaying)
            return;

        if (savedTypingTime > 0f && savedTypingTime < clip.length)
            typingSource.time = savedTypingTime;

        typingSource.Play();
    }

    public void PauseTypingSlice()
    {
        typingSliceRemaining = 0f;

        if (typingSource == null || !typingSource.isPlaying)
            return;

        savedTypingTime = typingSource.time;
        typingSource.Pause();
    }

    private void UpdateTypingSlice()
    {
        if (typingSource == null || !typingSource.isPlaying)
            return;

        typingSliceRemaining -= Time.deltaTime;
        if (typingSliceRemaining > 0f)
            return;

        PauseTypingSlice();
    }

    private void PlayConfiguredSfx(SoundDefinition sound, Vector3? position)
    {
        if (sound == null || sound.Clip == null)
            return;

        PlayOneShot(
            sound.Clip,
            sound.Volume,
            sound.Pitch,
            position.HasValue ? sound.SpatialBlend : 0f,
            sound.MinDistance,
            sound.MaxDistance,
            sound.RolloffMode,
            position);
    }

    private void PlayOneShot(
        AudioClip clip,
        float volume,
        float pitch,
        float spatialBlend,
        float minDistance,
        float maxDistance,
        AudioRolloffMode rolloffMode,
        Vector3? position)
    {
        if (clip == null)
            return;

        GameObject sourceObject = new GameObject($"SFX One Shot - {clip.name}");
        sourceObject.transform.SetParent(transform, false);

        if (position.HasValue)
            sourceObject.transform.position = position.Value;

        AudioSource source = sourceObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = false;
        source.playOnAwake = false;
        source.volume = GetEffectiveSfxVolume(volume);
        source.pitch = pitch;
        source.spatialBlend = spatialBlend;
        source.minDistance = minDistance;
        source.maxDistance = maxDistance;
        source.rolloffMode = rolloffMode;
        source.Play();

        float destroyDelay = clip.length / source.pitch;
        Destroy(sourceObject, destroyDelay + 0.1f);
    }

    private SoundDefinition FindSound(string id, SoundBus bus)
    {
        if (string.IsNullOrWhiteSpace(id) || activeCatalog == null)
            return null;

        string normalizedId = id.Trim();
        if (activeCatalog.TryGet(normalizedId, bus, out SoundDefinition sound))
            return sound;

        Debug.LogWarning($"{bus} sound id not found in active catalog: {normalizedId}");
        return null;
    }

    private void ResolveSources()
    {
        if (bgmSource == null)
            bgmSource = CreateSource("BGM Source", true);

        if (mediaSource == null)
            mediaSource = CreateSource("Media Source", false);

        if (footstepSource == null)
            footstepSource = CreateSource("Footstep Source", true);

        if (typingSource == null)
            typingSource = CreateSource("Typing Source", true);
    }

    private AudioSource CreateSource(string sourceName, bool loop)
    {
        Transform existing = transform.Find(sourceName);
        GameObject sourceObject = existing != null ? existing.gameObject : new GameObject(sourceName);
        sourceObject.transform.SetParent(transform, false);

        AudioSource source = sourceObject.GetComponent<AudioSource>();
        if (source == null)
            source = sourceObject.AddComponent<AudioSource>();

        source.playOnAwake = false;
        source.loop = loop;
        return source;
    }

    private AudioSource CreatePositionedLoopSource(string loopKey)
    {
        GameObject sourceObject = new GameObject($"SFX Loop - {loopKey}");
        sourceObject.transform.SetParent(transform, false);

        AudioSource source = sourceObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        return source;
    }

    private void StartPositionedLoopFade(
        string loopKey,
        AudioSource source,
        float targetVolume,
        float duration,
        bool stopAfterFade)
    {
        if (source == null)
            return;

        StopPositionedLoopFade(loopKey);

        if (duration <= 0f)
        {
            source.volume = targetVolume;
            if (stopAfterFade)
                RemovePositionedLoopSource(loopKey, source);
            return;
        }

        positionedLoopFadeStops[loopKey] = stopAfterFade;
        positionedLoopFadeRoutines[loopKey] = StartCoroutine(
            FadePositionedLoopRoutine(loopKey, source, targetVolume, duration, stopAfterFade));
    }

    private void StopPositionedLoopFade(string loopKey)
    {
        if (!positionedLoopFadeRoutines.TryGetValue(loopKey, out Coroutine routine))
            return;

        if (routine != null)
            StopCoroutine(routine);

        positionedLoopFadeRoutines.Remove(loopKey);
        positionedLoopFadeStops.Remove(loopKey);
    }

    private IEnumerator FadePositionedLoopRoutine(
        string loopKey,
        AudioSource source,
        float targetVolume,
        float duration,
        bool stopAfterFade)
    {
        float startVolume = source != null ? source.volume : 0f;
        float elapsed = 0f;

        while (source != null && elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            source.volume = Mathf.Lerp(startVolume, targetVolume, t);
            yield return null;
        }

        if (source != null)
            source.volume = targetVolume;

        positionedLoopFadeRoutines.Remove(loopKey);
        positionedLoopFadeStops.Remove(loopKey);

        if (stopAfterFade)
            RemovePositionedLoopSource(loopKey, source);
    }

    private IEnumerator FadeFootstepPauseRoutine()
    {
        if (footstepSource == null)
        {
            footstepFadeRoutine = null;
            yield break;
        }

        float duration = Mathf.Max(0f, footstepFadeOutDuration);
        if (duration <= 0f)
        {
            savedFootstepLoopTime = footstepSource.time;
            footstepSource.Pause();
            footstepFadeRoutine = null;
            yield break;
        }

        float startVolume = footstepSource.volume;
        float elapsed = 0f;

        while (footstepSource != null && elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            footstepSource.volume = Mathf.Lerp(startVolume, 0f, t);
            yield return null;
        }

        if (footstepSource != null)
        {
            savedFootstepLoopTime = footstepSource.time;
            footstepSource.Pause();
            footstepSource.volume = GetEffectiveSfxVolume(currentFootstepVolumeScale);
        }

        footstepFadeRoutine = null;
    }

    private void StopFootstepFade()
    {
        if (footstepFadeRoutine == null)
            return;

        StopCoroutine(footstepFadeRoutine);
        footstepFadeRoutine = null;
    }

    private void RemovePositionedLoopSource(string loopKey, AudioSource source)
    {
        if (source != null)
        {
            source.Stop();
            Destroy(source.gameObject);
        }

        positionedLoopSources.Remove(loopKey);
        positionedLoopVolumeScales.Remove(loopKey);
        positionedLoopFadeRoutines.Remove(loopKey);
        positionedLoopFadeStops.Remove(loopKey);
    }

    private void ApplyPersistentSourceVolumes()
    {
        if (bgmSource != null)
            bgmSource.volume = GetEffectiveBgmVolume(currentBgmVolumeScale);

        if (mediaSource != null)
            mediaSource.volume = GetEffectiveMediaVolume(currentMediaVolumeScale);

        if (footstepSource != null)
            footstepSource.volume = GetEffectiveSfxVolume(currentFootstepVolumeScale);

        if (typingSource != null)
            typingSource.volume = GetEffectiveSfxVolume(currentTypingVolumeScale);

        foreach (AudioSource source in positionedLoopSources.Values)
        {
            if (source != null)
            {
                string key = null;
                foreach (KeyValuePair<string, AudioSource> pair in positionedLoopSources)
                {
                    if (pair.Value == source)
                    {
                        key = pair.Key;
                        break;
                    }
                }

                float volumeScale = key != null && positionedLoopVolumeScales.TryGetValue(key, out float scale)
                    ? scale
                    : 1f;
                source.volume = GetEffectiveSfxVolume(volumeScale);
            }
        }

        foreach (KeyValuePair<string, AudioSource> pair in programBgmLoopSources)
        {
            if (pair.Value == null)
                continue;

            float scale = programBgmLoopVolumeScales.TryGetValue(pair.Key, out float value)
                ? value
                : 1f;
            pair.Value.volume = GetEffectiveProgramBgmVolume(scale);
        }
    }

    private float GetEffectiveBgmVolume(float volumeScale)
    {
        return masterVolume
            * bgmVolume
            * Mathf.Clamp01(volumeScale)
            * pauseBgmMultiplier
            * bgmFadeMultiplier;
    }

    private float GetEffectiveMediaVolume(float volumeScale)
    {
        return masterVolume
            * bgmVolume
            * Mathf.Clamp01(volumeScale)
            * mediaPlayerVolumeMultiplier
            * mediaProgramMuteMultiplier
            * pauseBgmMultiplier;
    }

    private float GetEffectiveSfxVolume(float volumeScale)
    {
        return masterVolume * sfxVolume * Mathf.Clamp01(volumeScale);
    }

    private float GetEffectiveProgramBgmVolume(float volumeScale)
    {
        return masterVolume * bgmVolume * Mathf.Clamp01(volumeScale) * pauseBgmMultiplier;
    }
}
