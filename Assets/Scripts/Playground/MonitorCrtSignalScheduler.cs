using UnityEngine;

/// <summary>
/// Allocation-free timing and random state for the monitor's dynamic CRT signal.
/// The controller owns one instance and only forwards the resulting values to its
/// existing runtime material.
/// </summary>
public sealed class MonitorCrtSignalScheduler
{
    private const float MinimumEventStrength = 0f;
    private const float MaximumEventStrength = 2f;

    private uint randomState = 1u;
    private float waveTimer;
    private float waveElapsed;
    private float waveDuration;
    private bool waveReverse;
    private float waveStrengthMultiplier;

    private float glitchCheckTimer;
    private float glitchElapsed;
    private float glitchDuration;
    private float glitchStrengthMultiplier;

    public bool RandomEventsEnabled { get; set; } = true;
    public bool WaveActive { get; private set; }
    public float WavePulse { get; private set; }
    public float WavePosition { get; private set; } = -0.1f;
    public bool GlitchActive { get; private set; }
    public float GlitchPulse { get; private set; }
    public float GlitchSeed { get; private set; }
    public float GlitchFrame { get; private set; }
    public int GlitchSliceCount { get; private set; } = 1;
    public float GlitchShiftPixels { get; private set; }
    public int GlitchCheckCount { get; private set; }
    public float SecondsUntilWave => Mathf.Max(0f, waveTimer);
    public float SecondsUntilGlitchCheck => Mathf.Max(0f, glitchCheckTimer);

    public void Reset(MonitorCRTProfileSO profile, int seed)
    {
        randomState = unchecked((uint)seed);
        if (randomState == 0u)
            randomState = 0x6D2B79F5u;

        CancelActiveEvents();
        GlitchCheckCount = 0;

        if (profile == null)
        {
            waveTimer = 0f;
            glitchCheckTimer = 0f;
            return;
        }

        waveTimer = NextRange(profile.WaveIntervalMin, profile.WaveIntervalMax);
        glitchCheckTimer = NextRange(
            profile.GlitchCheckIntervalMin,
            profile.GlitchCheckIntervalMax);
    }

    public void CancelActiveEvents()
    {
        WaveActive = false;
        WavePulse = 0f;
        WavePosition = -0.1f;
        waveElapsed = 0f;
        waveDuration = 0f;
        waveStrengthMultiplier = 0f;

        GlitchActive = false;
        GlitchPulse = 0f;
        GlitchFrame = 0f;
        glitchElapsed = 0f;
        glitchDuration = 0f;
        glitchStrengthMultiplier = 0f;
    }

    public void Update(MonitorCRTProfileSO profile, float unscaledDeltaTime)
    {
        if (profile == null)
        {
            CancelActiveEvents();
            return;
        }

        float deltaTime = Mathf.Max(0f, unscaledDeltaTime);
        UpdateActiveWave(deltaTime);
        UpdateActiveGlitch(deltaTime);

        if (!profile.DynamicSignalEnabled || !RandomEventsEnabled)
            return;

        // Random events wait for every active event, including a story-forced
        // event. Explicit Trigger calls can still intentionally overlap.
        if (WaveActive || GlitchActive)
            return;

        if (profile.SyncWaveEnabled)
        {
            waveTimer -= deltaTime;
            if (waveTimer <= 0f)
            {
                StartWave(profile, 1f);
                waveTimer = NextRange(profile.WaveIntervalMin, profile.WaveIntervalMax);
                return;
            }
        }

        if (!profile.GlitchEnabled)
            return;

        glitchCheckTimer -= deltaTime;
        if (glitchCheckTimer > 0f)
            return;

        GlitchCheckCount++;
        if (Next01() < profile.GlitchTriggerChance)
            StartGlitch(profile, 1f);

        glitchCheckTimer = NextRange(
            profile.GlitchCheckIntervalMin,
            profile.GlitchCheckIntervalMax);
    }

    public bool TriggerWave(MonitorCRTProfileSO profile, float strengthMultiplier)
    {
        if (profile == null
            || !profile.DynamicSignalEnabled
            || !profile.SyncWaveEnabled)
        {
            return false;
        }

        StartWave(profile, Mathf.Clamp(
            strengthMultiplier,
            MinimumEventStrength,
            MaximumEventStrength));
        return true;
    }

    public bool TriggerGlitch(MonitorCRTProfileSO profile, float strengthMultiplier)
    {
        if (profile == null
            || !profile.DynamicSignalEnabled
            || !profile.GlitchEnabled)
        {
            return false;
        }

        StartGlitch(profile, Mathf.Clamp(
            strengthMultiplier,
            MinimumEventStrength,
            MaximumEventStrength));
        return true;
    }

    private void StartWave(MonitorCRTProfileSO profile, float strengthMultiplier)
    {
        WaveActive = true;
        waveElapsed = 0f;
        waveDuration = NextRange(profile.WaveDurationMin, profile.WaveDurationMax);
        waveReverse = Next01() < profile.WaveReverseChance;
        waveStrengthMultiplier = strengthMultiplier;
        WavePulse = 0f;
        WavePosition = waveReverse ? 1.1f : -0.1f;
    }

    private void StartGlitch(MonitorCRTProfileSO profile, float strengthMultiplier)
    {
        GlitchActive = true;
        glitchElapsed = 0f;
        glitchDuration = NextRange(profile.GlitchDurationMin, profile.GlitchDurationMax);
        glitchStrengthMultiplier = strengthMultiplier;
        GlitchPulse = 0f;
        GlitchFrame = 0f;
        GlitchSeed = Next01() * 65535f;
        GlitchSliceCount = NextIntInclusive(
            profile.GlitchSliceCountMin,
            profile.GlitchSliceCountMax);
        GlitchShiftPixels = NextRange(
            profile.GlitchShiftPixelsMin,
            profile.GlitchShiftPixelsMax);
    }

    private void UpdateActiveWave(float deltaTime)
    {
        if (!WaveActive)
            return;

        waveElapsed += deltaTime;
        float progress = waveDuration > 0f
            ? Mathf.Clamp01(waveElapsed / waveDuration)
            : 1f;
        float easedProgress = Mathf.SmoothStep(0f, 1f, progress);
        float start = waveReverse ? 1.1f : -0.1f;
        float end = waveReverse ? -0.1f : 1.1f;

        WavePosition = Mathf.LerpUnclamped(start, end, easedProgress);
        WavePulse = Mathf.Sin(progress * Mathf.PI) * waveStrengthMultiplier;

        if (progress < 1f)
            return;

        WaveActive = false;
        WavePulse = 0f;
    }

    private void UpdateActiveGlitch(float deltaTime)
    {
        if (!GlitchActive)
            return;

        glitchElapsed += deltaTime;
        float progress = glitchDuration > 0f
            ? Mathf.Clamp01(glitchElapsed / glitchDuration)
            : 1f;
        float attack = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress / 0.15f));
        float release = 1f - Mathf.SmoothStep(
            0f,
            1f,
            Mathf.Clamp01((progress - 0.72f) / 0.28f));

        GlitchPulse = Mathf.Min(attack, release) * glitchStrengthMultiplier;
        GlitchFrame = Mathf.Floor(glitchElapsed * 60f);

        if (progress < 1f)
            return;

        GlitchActive = false;
        GlitchPulse = 0f;
        GlitchFrame = 0f;
    }

    private float NextRange(float minimum, float maximum)
    {
        if (maximum <= minimum)
            return minimum;

        return Mathf.Lerp(minimum, maximum, Next01());
    }

    private int NextIntInclusive(int minimum, int maximum)
    {
        if (maximum <= minimum)
            return minimum;

        uint range = unchecked((uint)(maximum - minimum + 1));
        return minimum + (int)(NextUInt() % range);
    }

    private float Next01()
    {
        return (NextUInt() & 0x00FFFFFFu) / 16777216f;
    }

    private uint NextUInt()
    {
        uint value = randomState;
        value ^= value << 13;
        value ^= value >> 17;
        value ^= value << 5;
        randomState = value != 0u ? value : 0x6D2B79F5u;
        return randomState;
    }
}
