using UnityEngine;

[CreateAssetMenu(fileName = "MonitorCRTProfile", menuName = "Monitor/CRT Profile")]
public sealed class MonitorCRTProfileSO : ScriptableObject
{
    public const float DefaultImpact = 1f;
    public const float DefaultRgbSplitPixels = 1.25f;
    public const float DefaultRgbEdgeStart = 0.55f;
    public const float DefaultRgbEdgeSoftness = 0.35f;
    public const float DefaultPhosphorCenterStrength = 0.02f;
    public const float DefaultPhosphorEdgeStrength = 0.20f;
    public const float DefaultPhosphorPixelSize = 1f;
    public const float DefaultVignetteStrength = 0.22f;
    public const float DefaultVignetteStart = 0.58f;
    public const float DefaultVignetteSoftness = 0.32f;
    public const float DefaultVignetteRoundness = 0.65f;
    public const float DefaultCurvature = 0.018f;
    public const float DefaultScanlineStrength = 0.04f;
    public const float DefaultScanlineSpacing = 2f;
    public const float DefaultBrightness = 1f;
    public const float DefaultDynamicSignalImpact = 1f;
    public const float DefaultNoiseStrength = 0.008f;
    public const float DefaultNoiseFps = 24f;
    public const float DefaultScanlineDriftSpeed = 0.45f;
    public const float DefaultWaveIntervalMin = 3f;
    public const float DefaultWaveIntervalMax = 8f;
    public const float DefaultWaveDurationMin = 0.3f;
    public const float DefaultWaveDurationMax = 0.6f;
    public const float DefaultWaveWidth = 0.055f;
    public const float DefaultWaveStrengthPixels = 1.5f;
    public const float DefaultWaveFrequency = 20f;
    public const float DefaultWaveRgbBoostPixels = 0.75f;
    public const float DefaultWaveReverseChance = 0.2f;
    public const float DefaultGlitchCheckIntervalMin = 8f;
    public const float DefaultGlitchCheckIntervalMax = 12f;
    public const float DefaultGlitchTriggerChance = 0.35f;
    public const float DefaultGlitchDurationMin = 0.05f;
    public const float DefaultGlitchDurationMax = 0.12f;
    public const int DefaultGlitchSliceCountMin = 1;
    public const int DefaultGlitchSliceCountMax = 3;
    public const float DefaultGlitchSliceHeight = 0.025f;
    public const float DefaultGlitchShiftPixelsMin = 4f;
    public const float DefaultGlitchShiftPixelsMax = 8f;
    public const float DefaultGlitchNoiseBoost = 0.045f;
    public const float DefaultGlitchRgbBoostPixels = 2f;
    public const int DefaultSignalSeed = 1337;

    [Header("General")]
    [SerializeField] private bool effectEnabled = true;
    [SerializeField, Range(0f, 1f)] private float impact = DefaultImpact;
    [SerializeField, Range(0.5f, 1.5f)] private float brightness = DefaultBrightness;

    [Header("RGB Split")]
    [SerializeField] private bool rgbSplitEnabled = true;
    [SerializeField, Range(0f, 8f)] private float rgbSplitPixels = DefaultRgbSplitPixels;
    [SerializeField, Range(0f, 0.95f)] private float rgbEdgeStart = DefaultRgbEdgeStart;
    [SerializeField, Range(0.01f, 1f)] private float rgbEdgeSoftness = DefaultRgbEdgeSoftness;

    [Header("RGB Phosphor Mask")]
    [SerializeField] private bool phosphorEnabled = true;
    [SerializeField, Range(0f, 0.5f)] private float phosphorCenterStrength = DefaultPhosphorCenterStrength;
    [SerializeField, Range(0f, 0.75f)] private float phosphorEdgeStrength = DefaultPhosphorEdgeStrength;
    [SerializeField, Range(0.5f, 8f)] private float phosphorPixelSize = DefaultPhosphorPixelSize;

    [Header("Vignette")]
    [SerializeField] private bool vignetteEnabled = true;
    [SerializeField, Range(0f, 1f)] private float vignetteStrength = DefaultVignetteStrength;
    [SerializeField, Range(0f, 0.95f)] private float vignetteStart = DefaultVignetteStart;
    [SerializeField, Range(0.01f, 1f)] private float vignetteSoftness = DefaultVignetteSoftness;
    [SerializeField, Range(0f, 1f)] private float vignetteRoundness = DefaultVignetteRoundness;

    [Header("CRT Curvature")]
    [SerializeField] private bool curvatureEnabled = true;
    [SerializeField, Range(0f, 0.15f)] private float curvature = DefaultCurvature;

    [Header("Scanlines")]
    [SerializeField] private bool scanlinesEnabled = true;
    [SerializeField, Range(0f, 0.5f)] private float scanlineStrength = DefaultScanlineStrength;
    [SerializeField, Range(1f, 12f)] private float scanlineSpacing = DefaultScanlineSpacing;

    [Header("Dynamic Signal")]
    [SerializeField] private bool dynamicSignalEnabled = true;
    [SerializeField, Range(0f, 1f)] private float dynamicSignalImpact = DefaultDynamicSignalImpact;
    [SerializeField] private bool noiseEnabled = true;
    [SerializeField, Range(0f, 0.1f)] private float noiseStrength = DefaultNoiseStrength;
    [SerializeField, Range(1f, 60f)] private float noiseFps = DefaultNoiseFps;
    [SerializeField, Range(-10f, 10f)] private float scanlineDriftSpeed = DefaultScanlineDriftSpeed;

    [Header("Sync Wave")]
    [SerializeField] private bool syncWaveEnabled = true;
    [SerializeField, Min(0.1f)] private float waveIntervalMin = DefaultWaveIntervalMin;
    [SerializeField, Min(0.1f)] private float waveIntervalMax = DefaultWaveIntervalMax;
    [SerializeField, Min(0.02f)] private float waveDurationMin = DefaultWaveDurationMin;
    [SerializeField, Min(0.02f)] private float waveDurationMax = DefaultWaveDurationMax;
    [SerializeField, Range(0.005f, 0.25f)] private float waveWidth = DefaultWaveWidth;
    [SerializeField, Range(0f, 12f)] private float waveStrengthPixels = DefaultWaveStrengthPixels;
    [SerializeField, Range(1f, 60f)] private float waveFrequency = DefaultWaveFrequency;
    [SerializeField, Range(0f, 8f)] private float waveRgbBoostPixels = DefaultWaveRgbBoostPixels;
    [SerializeField, Range(0f, 1f)] private float waveReverseChance = DefaultWaveReverseChance;

    [Header("Glitch Burst")]
    [SerializeField] private bool glitchEnabled = true;
    [SerializeField, Min(0.1f)] private float glitchCheckIntervalMin = DefaultGlitchCheckIntervalMin;
    [SerializeField, Min(0.1f)] private float glitchCheckIntervalMax = DefaultGlitchCheckIntervalMax;
    [SerializeField, Range(0f, 1f)] private float glitchTriggerChance = DefaultGlitchTriggerChance;
    [SerializeField, Min(0.01f)] private float glitchDurationMin = DefaultGlitchDurationMin;
    [SerializeField, Min(0.01f)] private float glitchDurationMax = DefaultGlitchDurationMax;
    [SerializeField, Range(1, 3)] private int glitchSliceCountMin = DefaultGlitchSliceCountMin;
    [SerializeField, Range(1, 3)] private int glitchSliceCountMax = DefaultGlitchSliceCountMax;
    [SerializeField, Range(0.002f, 0.2f)] private float glitchSliceHeight = DefaultGlitchSliceHeight;
    [SerializeField, Range(0f, 16f)] private float glitchShiftPixelsMin = DefaultGlitchShiftPixelsMin;
    [SerializeField, Range(0f, 16f)] private float glitchShiftPixelsMax = DefaultGlitchShiftPixelsMax;
    [SerializeField, Range(0f, 0.2f)] private float glitchNoiseBoost = DefaultGlitchNoiseBoost;
    [SerializeField, Range(0f, 8f)] private float glitchRgbBoostPixels = DefaultGlitchRgbBoostPixels;

    [Header("Dynamic Signal Random")]
    [SerializeField] private bool useFixedSignalSeed;
    [SerializeField] private int signalSeed = DefaultSignalSeed;

    public bool EffectEnabled => effectEnabled;
    public float Impact => impact;
    public float Brightness => brightness;
    public bool RgbSplitEnabled => rgbSplitEnabled;
    public float RgbSplitPixels => rgbSplitPixels;
    public float RgbEdgeStart => rgbEdgeStart;
    public float RgbEdgeSoftness => rgbEdgeSoftness;
    public bool PhosphorEnabled => phosphorEnabled;
    public float PhosphorCenterStrength => phosphorCenterStrength;
    public float PhosphorEdgeStrength => phosphorEdgeStrength;
    public float PhosphorPixelSize => phosphorPixelSize;
    public bool VignetteEnabled => vignetteEnabled;
    public float VignetteStrength => vignetteStrength;
    public float VignetteStart => vignetteStart;
    public float VignetteSoftness => vignetteSoftness;
    public float VignetteRoundness => vignetteRoundness;
    public bool CurvatureEnabled => curvatureEnabled;
    public float Curvature => curvature;
    public bool ScanlinesEnabled => scanlinesEnabled;
    public float ScanlineStrength => scanlineStrength;
    public float ScanlineSpacing => scanlineSpacing;
    public bool DynamicSignalEnabled => dynamicSignalEnabled;
    public float DynamicSignalImpact => dynamicSignalImpact;
    public bool NoiseEnabled => noiseEnabled;
    public float NoiseStrength => noiseStrength;
    public float NoiseFps => noiseFps;
    public float ScanlineDriftSpeed => scanlineDriftSpeed;
    public bool SyncWaveEnabled => syncWaveEnabled;
    public float WaveIntervalMin => waveIntervalMin;
    public float WaveIntervalMax => waveIntervalMax;
    public float WaveDurationMin => waveDurationMin;
    public float WaveDurationMax => waveDurationMax;
    public float WaveWidth => waveWidth;
    public float WaveStrengthPixels => waveStrengthPixels;
    public float WaveFrequency => waveFrequency;
    public float WaveRgbBoostPixels => waveRgbBoostPixels;
    public float WaveReverseChance => waveReverseChance;
    public bool GlitchEnabled => glitchEnabled;
    public float GlitchCheckIntervalMin => glitchCheckIntervalMin;
    public float GlitchCheckIntervalMax => glitchCheckIntervalMax;
    public float GlitchTriggerChance => glitchTriggerChance;
    public float GlitchDurationMin => glitchDurationMin;
    public float GlitchDurationMax => glitchDurationMax;
    public int GlitchSliceCountMin => glitchSliceCountMin;
    public int GlitchSliceCountMax => glitchSliceCountMax;
    public float GlitchSliceHeight => glitchSliceHeight;
    public float GlitchShiftPixelsMin => glitchShiftPixelsMin;
    public float GlitchShiftPixelsMax => glitchShiftPixelsMax;
    public float GlitchNoiseBoost => glitchNoiseBoost;
    public float GlitchRgbBoostPixels => glitchRgbBoostPixels;
    public bool UseFixedSignalSeed => useFixedSignalSeed;
    public int SignalSeed => signalSeed;

    public void ResetToDefaults()
    {
        effectEnabled = true;
        impact = DefaultImpact;
        brightness = DefaultBrightness;
        rgbSplitEnabled = true;
        rgbSplitPixels = DefaultRgbSplitPixels;
        rgbEdgeStart = DefaultRgbEdgeStart;
        rgbEdgeSoftness = DefaultRgbEdgeSoftness;
        phosphorEnabled = true;
        phosphorCenterStrength = DefaultPhosphorCenterStrength;
        phosphorEdgeStrength = DefaultPhosphorEdgeStrength;
        phosphorPixelSize = DefaultPhosphorPixelSize;
        vignetteEnabled = true;
        vignetteStrength = DefaultVignetteStrength;
        vignetteStart = DefaultVignetteStart;
        vignetteSoftness = DefaultVignetteSoftness;
        vignetteRoundness = DefaultVignetteRoundness;
        curvatureEnabled = true;
        curvature = DefaultCurvature;
        scanlinesEnabled = true;
        scanlineStrength = DefaultScanlineStrength;
        scanlineSpacing = DefaultScanlineSpacing;
        dynamicSignalEnabled = true;
        dynamicSignalImpact = DefaultDynamicSignalImpact;
        noiseEnabled = true;
        noiseStrength = DefaultNoiseStrength;
        noiseFps = DefaultNoiseFps;
        scanlineDriftSpeed = DefaultScanlineDriftSpeed;
        syncWaveEnabled = true;
        waveIntervalMin = DefaultWaveIntervalMin;
        waveIntervalMax = DefaultWaveIntervalMax;
        waveDurationMin = DefaultWaveDurationMin;
        waveDurationMax = DefaultWaveDurationMax;
        waveWidth = DefaultWaveWidth;
        waveStrengthPixels = DefaultWaveStrengthPixels;
        waveFrequency = DefaultWaveFrequency;
        waveRgbBoostPixels = DefaultWaveRgbBoostPixels;
        waveReverseChance = DefaultWaveReverseChance;
        glitchEnabled = true;
        glitchCheckIntervalMin = DefaultGlitchCheckIntervalMin;
        glitchCheckIntervalMax = DefaultGlitchCheckIntervalMax;
        glitchTriggerChance = DefaultGlitchTriggerChance;
        glitchDurationMin = DefaultGlitchDurationMin;
        glitchDurationMax = DefaultGlitchDurationMax;
        glitchSliceCountMin = DefaultGlitchSliceCountMin;
        glitchSliceCountMax = DefaultGlitchSliceCountMax;
        glitchSliceHeight = DefaultGlitchSliceHeight;
        glitchShiftPixelsMin = DefaultGlitchShiftPixelsMin;
        glitchShiftPixelsMax = DefaultGlitchShiftPixelsMax;
        glitchNoiseBoost = DefaultGlitchNoiseBoost;
        glitchRgbBoostPixels = DefaultGlitchRgbBoostPixels;
        useFixedSignalSeed = false;
        signalSeed = DefaultSignalSeed;
    }

    public void ClampValues()
    {
        impact = Mathf.Clamp01(impact);
        brightness = Mathf.Clamp(brightness, 0.5f, 1.5f);
        rgbSplitPixels = Mathf.Clamp(rgbSplitPixels, 0f, 8f);
        rgbEdgeStart = Mathf.Clamp(rgbEdgeStart, 0f, 0.95f);
        rgbEdgeSoftness = Mathf.Clamp(rgbEdgeSoftness, 0.01f, 1f);
        phosphorCenterStrength = Mathf.Clamp(phosphorCenterStrength, 0f, 0.5f);
        phosphorEdgeStrength = Mathf.Clamp(phosphorEdgeStrength, 0f, 0.75f);
        phosphorPixelSize = Mathf.Clamp(phosphorPixelSize, 0.5f, 8f);
        vignetteStrength = Mathf.Clamp01(vignetteStrength);
        vignetteStart = Mathf.Clamp(vignetteStart, 0f, 0.95f);
        vignetteSoftness = Mathf.Clamp(vignetteSoftness, 0.01f, 1f);
        vignetteRoundness = Mathf.Clamp01(vignetteRoundness);
        curvature = Mathf.Clamp(curvature, 0f, 0.15f);
        scanlineStrength = Mathf.Clamp(scanlineStrength, 0f, 0.5f);
        scanlineSpacing = Mathf.Clamp(scanlineSpacing, 1f, 12f);
        dynamicSignalImpact = Mathf.Clamp01(dynamicSignalImpact);
        noiseStrength = Mathf.Clamp(noiseStrength, 0f, 0.1f);
        noiseFps = Mathf.Clamp(noiseFps, 1f, 60f);
        scanlineDriftSpeed = Mathf.Clamp(scanlineDriftSpeed, -10f, 10f);
        ClampOrderedRange(ref waveIntervalMin, ref waveIntervalMax, 0.1f, 60f);
        ClampOrderedRange(ref waveDurationMin, ref waveDurationMax, 0.02f, 5f);
        waveWidth = Mathf.Clamp(waveWidth, 0.005f, 0.25f);
        waveStrengthPixels = Mathf.Clamp(waveStrengthPixels, 0f, 12f);
        waveFrequency = Mathf.Clamp(waveFrequency, 1f, 60f);
        waveRgbBoostPixels = Mathf.Clamp(waveRgbBoostPixels, 0f, 8f);
        waveReverseChance = Mathf.Clamp01(waveReverseChance);
        ClampOrderedRange(ref glitchCheckIntervalMin, ref glitchCheckIntervalMax, 0.1f, 120f);
        ClampOrderedRange(ref glitchDurationMin, ref glitchDurationMax, 0.01f, 1f);
        glitchTriggerChance = Mathf.Clamp01(glitchTriggerChance);
        glitchSliceCountMin = Mathf.Clamp(glitchSliceCountMin, 1, 3);
        glitchSliceCountMax = Mathf.Clamp(glitchSliceCountMax, glitchSliceCountMin, 3);
        glitchSliceHeight = Mathf.Clamp(glitchSliceHeight, 0.002f, 0.2f);
        ClampOrderedRange(ref glitchShiftPixelsMin, ref glitchShiftPixelsMax, 0f, 16f);
        glitchNoiseBoost = Mathf.Clamp(glitchNoiseBoost, 0f, 0.2f);
        glitchRgbBoostPixels = Mathf.Clamp(glitchRgbBoostPixels, 0f, 8f);
    }

    private static void ClampOrderedRange(ref float minimum, ref float maximum, float lower, float upper)
    {
        minimum = Mathf.Clamp(minimum, lower, upper);
        maximum = Mathf.Clamp(maximum, minimum, upper);
    }

    private void OnValidate()
    {
        ClampValues();
    }
}
