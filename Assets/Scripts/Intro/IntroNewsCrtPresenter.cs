using System;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RawImage))]
public sealed class IntroNewsCrtPresenter : MonoBehaviour
{
    public const float DefaultTubeHorizontalBow = 0.045f;
    public const float DefaultTubeVerticalBow = 0.04f;
    public const float DefaultTubeCornerRadius = 0.11f;
    public const float DefaultTubeEdgeSoftness = 0.006f;
    public const float DefaultTubeEdgeDarkness = 0.28f;

    private static readonly int ImpactId = Shader.PropertyToID("_Impact");
    private static readonly int BrightnessId = Shader.PropertyToID("_Brightness");
    private static readonly int RgbSplitEnabledId = Shader.PropertyToID("_RgbSplitEnabled");
    private static readonly int RgbSplitPixelsId = Shader.PropertyToID("_RgbSplitPixels");
    private static readonly int RgbEdgeStartId = Shader.PropertyToID("_RgbEdgeStart");
    private static readonly int RgbEdgeSoftnessId = Shader.PropertyToID("_RgbEdgeSoftness");
    private static readonly int PhosphorEnabledId = Shader.PropertyToID("_PhosphorEnabled");
    private static readonly int PhosphorCenterStrengthId = Shader.PropertyToID("_PhosphorCenterStrength");
    private static readonly int PhosphorEdgeStrengthId = Shader.PropertyToID("_PhosphorEdgeStrength");
    private static readonly int PhosphorPixelSizeId = Shader.PropertyToID("_PhosphorPixelSize");
    private static readonly int VignetteEnabledId = Shader.PropertyToID("_VignetteEnabled");
    private static readonly int VignetteStrengthId = Shader.PropertyToID("_VignetteStrength");
    private static readonly int VignetteStartId = Shader.PropertyToID("_VignetteStart");
    private static readonly int VignetteSoftnessId = Shader.PropertyToID("_VignetteSoftness");
    private static readonly int VignetteRoundnessId = Shader.PropertyToID("_VignetteRoundness");
    private static readonly int CurvatureEnabledId = Shader.PropertyToID("_CurvatureEnabled");
    private static readonly int CurvatureId = Shader.PropertyToID("_Curvature");
    private static readonly int ScanlinesEnabledId = Shader.PropertyToID("_ScanlinesEnabled");
    private static readonly int ScanlineStrengthId = Shader.PropertyToID("_ScanlineStrength");
    private static readonly int ScanlineSpacingId = Shader.PropertyToID("_ScanlineSpacing");
    private static readonly int DynamicSignalEnabledId = Shader.PropertyToID("_DynamicSignalEnabled");
    private static readonly int DynamicSignalImpactId = Shader.PropertyToID("_DynamicSignalImpact");
    private static readonly int NoiseEnabledId = Shader.PropertyToID("_NoiseEnabled");
    private static readonly int NoiseStrengthId = Shader.PropertyToID("_NoiseStrength");
    private static readonly int NoiseFpsId = Shader.PropertyToID("_NoiseFps");
    private static readonly int ScanlineDriftSpeedId = Shader.PropertyToID("_ScanlineDriftSpeed");
    private static readonly int WaveEnabledId = Shader.PropertyToID("_WaveEnabled");
    private static readonly int WaveWidthId = Shader.PropertyToID("_WaveWidth");
    private static readonly int WaveStrengthPixelsId = Shader.PropertyToID("_WaveStrengthPixels");
    private static readonly int WaveFrequencyId = Shader.PropertyToID("_WaveFrequency");
    private static readonly int WaveRgbBoostPixelsId = Shader.PropertyToID("_WaveRgbBoostPixels");
    private static readonly int WavePulseId = Shader.PropertyToID("_WavePulse");
    private static readonly int WavePositionId = Shader.PropertyToID("_WavePosition");
    private static readonly int GlitchEnabledId = Shader.PropertyToID("_GlitchEnabled");
    private static readonly int GlitchSliceHeightId = Shader.PropertyToID("_GlitchSliceHeight");
    private static readonly int GlitchNoiseBoostId = Shader.PropertyToID("_GlitchNoiseBoost");
    private static readonly int GlitchRgbBoostPixelsId = Shader.PropertyToID("_GlitchRgbBoostPixels");
    private static readonly int GlitchPulseId = Shader.PropertyToID("_GlitchPulse");
    private static readonly int GlitchSeedId = Shader.PropertyToID("_GlitchSeed");
    private static readonly int GlitchFrameId = Shader.PropertyToID("_GlitchFrame");
    private static readonly int GlitchSliceCountId = Shader.PropertyToID("_GlitchSliceCount");
    private static readonly int GlitchShiftPixelsId = Shader.PropertyToID("_GlitchShiftPixels");
    private static readonly int CrtTimeId = Shader.PropertyToID("_CrtTime");
    private static readonly int TubeHorizontalBowId =
        Shader.PropertyToID("_TubeHorizontalBow");
    private static readonly int TubeVerticalBowId =
        Shader.PropertyToID("_TubeVerticalBow");
    private static readonly int TubeCornerRadiusId =
        Shader.PropertyToID("_TubeCornerRadius");
    private static readonly int TubeEdgeSoftnessId =
        Shader.PropertyToID("_TubeEdgeSoftness");
    private static readonly int TubeEdgeDarknessId =
        Shader.PropertyToID("_TubeEdgeDarkness");

    [SerializeField] private RawImage output;
    [SerializeField] private MonitorCRTProfileSO crtProfile;
    [SerializeField] private Material materialTemplate;
    [SerializeField] private bool randomEventsEnabled = true;

    private readonly MonitorCrtSignalScheduler signalScheduler = new();
    private Material runtimeMaterial;
    private MonitorCRTProfileSO runtimeCrtProfile;
    private MonitorCRTProfileSO scheduledProfile;
    private bool schedulerInitialized;
    private bool runtimeCrtBypass;
    private float signalTime;

    public MonitorCRTProfileSO Profile => crtProfile;
    public Material RuntimeMaterial => runtimeMaterial;
    public Material MaterialTemplate => materialTemplate;
    public bool CrtRandomEventsEnabled => randomEventsEnabled;

    private void Awake()
    {
        ResolveOutput();
        EnsureMaterial();
        ApplyPresentationSettings();
    }

    private void Update()
    {
        MonitorCRTProfileSO profile = GetActiveCrtProfile();
        if (runtimeCrtBypass
            || profile == null
            || !profile.EffectEnabled
            || !profile.DynamicSignalEnabled
            || runtimeMaterial == null
            || output == null
            || output.material != runtimeMaterial)
        {
            return;
        }

        EnsureScheduler(profile);
        float deltaTime = Mathf.Max(0f, Time.unscaledDeltaTime);
        signalTime += deltaTime;
        signalScheduler.Update(profile, deltaTime);
        ApplyDynamicProperties();
    }

    private void OnDestroy()
    {
        if (output != null && output.material == runtimeMaterial)
            output.material = null;

        if (runtimeMaterial != null)
            Destroy(runtimeMaterial);
    }

    public void SetOutputTexture(Texture texture)
    {
        ResolveOutput();
        if (output != null)
            output.texture = texture;
    }

    public void RefreshPresentation()
    {
        EnsureMaterial();
        ResetScheduler();
        ApplyPresentationSettings();
    }

    public void SetRuntimeCrtProfile(MonitorCRTProfileSO profile)
    {
        bool profileChanged = runtimeCrtProfile != profile;
        runtimeCrtProfile = profile;
        if (profileChanged)
            ResetScheduler();
        ApplyPresentationSettings();
    }

    public void ClearRuntimeCrtProfile()
    {
        runtimeCrtProfile = null;
        runtimeCrtBypass = false;
        ResetScheduler();
        ApplyPresentationSettings();
    }

    public void SetRuntimeCrtBypass(bool bypass)
    {
        runtimeCrtBypass = bypass;
        ApplyPresentationSettings();
    }

    public bool TriggerCrtWave(float strengthMultiplier = 1f)
    {
        MonitorCRTProfileSO profile = GetActiveCrtProfile();
        if (!CanRunCrtSignal(profile))
            return false;

        EnsureScheduler(profile);
        bool triggered = signalScheduler.TriggerWave(
            profile,
            Mathf.Clamp(strengthMultiplier, 0f, 2f));
        if (triggered)
            ApplyDynamicProperties();
        return triggered;
    }

    public bool TriggerCrtGlitch(float strengthMultiplier = 1f)
    {
        MonitorCRTProfileSO profile = GetActiveCrtProfile();
        if (!CanRunCrtSignal(profile))
            return false;

        EnsureScheduler(profile);
        bool triggered = signalScheduler.TriggerGlitch(
            profile,
            Mathf.Clamp(strengthMultiplier, 0f, 2f));
        if (triggered)
            ApplyDynamicProperties();
        return triggered;
    }

    public void SetCrtRandomEventsEnabled(bool enabled)
    {
        randomEventsEnabled = enabled;
        signalScheduler.RandomEventsEnabled = enabled;
    }

    public void SetRuntimeTubeShape(
        float horizontalBow,
        float verticalBow,
        float cornerRadius,
        float edgeSoftness,
        float edgeDarkness)
    {
        EnsureMaterial();
        if (runtimeMaterial == null)
            return;

        SetTubeShape(
            runtimeMaterial,
            horizontalBow,
            verticalBow,
            cornerRadius,
            edgeSoftness,
            edgeDarkness);
    }

    public void RestoreRuntimeTubeShape()
    {
        EnsureMaterial();
        if (runtimeMaterial == null)
            return;

        SetRuntimeTubeShape(
            ReadTubeProperty(
                materialTemplate,
                TubeHorizontalBowId,
                DefaultTubeHorizontalBow),
            ReadTubeProperty(
                materialTemplate,
                TubeVerticalBowId,
                DefaultTubeVerticalBow),
            ReadTubeProperty(
                materialTemplate,
                TubeCornerRadiusId,
                DefaultTubeCornerRadius),
            ReadTubeProperty(
                materialTemplate,
                TubeEdgeSoftnessId,
                DefaultTubeEdgeSoftness),
            ReadTubeProperty(
                materialTemplate,
                TubeEdgeDarknessId,
                DefaultTubeEdgeDarkness));
    }

    private void ResolveOutput()
    {
        if (output == null)
            output = GetComponent<RawImage>();
    }

    private void EnsureMaterial()
    {
        if (runtimeMaterial != null)
            return;

        if (materialTemplate != null && materialTemplate.shader != null)
        {
            runtimeMaterial = Instantiate(materialTemplate);
        }
        else
        {
            Shader shader = Shader.Find("Darkweb/Intro/NewsCRTDisplay");
            if (shader != null && shader.isSupported)
                runtimeMaterial = new Material(shader);
        }

        if (runtimeMaterial != null)
            runtimeMaterial.name = "IntroNewsCRTDisplay (Runtime)";
    }

    private void ApplyPresentationSettings()
    {
        ResolveOutput();
        if (output == null)
            return;

        if (runtimeCrtBypass)
        {
            ResetScheduler();
            output.material = null;
            return;
        }

        EnsureMaterial();
        if (runtimeMaterial == null)
        {
            output.material = null;
            return;
        }

        // IntroNewsScene and ending epilogues are authored CRT sequences.
        // Their visual treatment must remain enabled regardless of the player's
        // general monitor-effect preference.
        ApplyProfile(runtimeMaterial, GetActiveCrtProfile(), effectsEnabled: true);
        ApplyDynamicProperties();
        output.material = runtimeMaterial;
    }

    private void ApplyProfile(
        Material material,
        MonitorCRTProfileSO profile,
        bool effectsEnabled)
    {
        if (profile == null)
        {
            material.SetFloat(ImpactId, 0f);
            material.SetFloat(DynamicSignalEnabledId, 0f);
            ResetScheduler();
            return;
        }

        profile.ClampValues();
        bool enabled = effectsEnabled && profile.EffectEnabled;
        material.SetFloat(ImpactId, enabled ? profile.Impact : 0f);
        material.SetFloat(BrightnessId, profile.Brightness);
        material.SetFloat(RgbSplitEnabledId, enabled && profile.RgbSplitEnabled ? 1f : 0f);
        material.SetFloat(RgbSplitPixelsId, profile.RgbSplitPixels);
        material.SetFloat(RgbEdgeStartId, profile.RgbEdgeStart);
        material.SetFloat(RgbEdgeSoftnessId, profile.RgbEdgeSoftness);
        material.SetFloat(PhosphorEnabledId, enabled && profile.PhosphorEnabled ? 1f : 0f);
        material.SetFloat(PhosphorCenterStrengthId, profile.PhosphorCenterStrength);
        material.SetFloat(PhosphorEdgeStrengthId, profile.PhosphorEdgeStrength);
        material.SetFloat(PhosphorPixelSizeId, profile.PhosphorPixelSize);
        material.SetFloat(VignetteEnabledId, enabled && profile.VignetteEnabled ? 1f : 0f);
        material.SetFloat(VignetteStrengthId, profile.VignetteStrength);
        material.SetFloat(VignetteStartId, profile.VignetteStart);
        material.SetFloat(VignetteSoftnessId, profile.VignetteSoftness);
        material.SetFloat(VignetteRoundnessId, profile.VignetteRoundness);
        material.SetFloat(CurvatureEnabledId, enabled && profile.CurvatureEnabled ? 1f : 0f);
        material.SetFloat(CurvatureId, profile.Curvature);
        material.SetFloat(ScanlinesEnabledId, enabled && profile.ScanlinesEnabled ? 1f : 0f);
        material.SetFloat(ScanlineStrengthId, profile.ScanlineStrength);
        material.SetFloat(ScanlineSpacingId, profile.ScanlineSpacing);
        material.SetFloat(DynamicSignalEnabledId, enabled && profile.DynamicSignalEnabled ? 1f : 0f);
        material.SetFloat(DynamicSignalImpactId, profile.DynamicSignalImpact);
        material.SetFloat(NoiseEnabledId, enabled && profile.NoiseEnabled ? 1f : 0f);
        material.SetFloat(NoiseStrengthId, profile.NoiseStrength);
        material.SetFloat(NoiseFpsId, profile.NoiseFps);
        material.SetFloat(ScanlineDriftSpeedId, profile.ScanlineDriftSpeed);
        material.SetFloat(WaveEnabledId, enabled && profile.SyncWaveEnabled ? 1f : 0f);
        material.SetFloat(WaveWidthId, profile.WaveWidth);
        material.SetFloat(WaveStrengthPixelsId, profile.WaveStrengthPixels);
        material.SetFloat(WaveFrequencyId, profile.WaveFrequency);
        material.SetFloat(WaveRgbBoostPixelsId, profile.WaveRgbBoostPixels);
        material.SetFloat(GlitchEnabledId, enabled && profile.GlitchEnabled ? 1f : 0f);
        material.SetFloat(GlitchSliceHeightId, profile.GlitchSliceHeight);
        material.SetFloat(GlitchNoiseBoostId, profile.GlitchNoiseBoost);
        material.SetFloat(GlitchRgbBoostPixelsId, profile.GlitchRgbBoostPixels);

        if (enabled && profile.DynamicSignalEnabled)
            EnsureScheduler(profile);
        else
            ResetScheduler();
    }

    private void EnsureScheduler(MonitorCRTProfileSO profile)
    {
        if (schedulerInitialized && scheduledProfile == profile)
            return;

        int seed = ResolveSignalSeed(profile);
        scheduledProfile = profile;
        signalTime = 0f;
        signalScheduler.RandomEventsEnabled = randomEventsEnabled;
        signalScheduler.Reset(profile, seed);
        schedulerInitialized = true;
    }

    private bool CanRunCrtSignal(MonitorCRTProfileSO profile)
    {
        return isActiveAndEnabled
            && !runtimeCrtBypass
            && profile != null
            && profile.EffectEnabled
            && profile.DynamicSignalEnabled
            && output != null
            && runtimeMaterial != null
            && output.material == runtimeMaterial;
    }

    private MonitorCRTProfileSO GetActiveCrtProfile()
    {
        return runtimeCrtProfile != null ? runtimeCrtProfile : crtProfile;
    }

    private void ResetScheduler()
    {
        signalScheduler.CancelActiveEvents();
        scheduledProfile = null;
        schedulerInitialized = false;
        signalTime = 0f;
        ApplyDynamicProperties();
    }

    private void ApplyDynamicProperties()
    {
        if (runtimeMaterial == null)
            return;

        runtimeMaterial.SetFloat(CrtTimeId, signalTime);
        runtimeMaterial.SetFloat(WavePulseId, signalScheduler.WavePulse);
        runtimeMaterial.SetFloat(WavePositionId, signalScheduler.WavePosition);
        runtimeMaterial.SetFloat(GlitchPulseId, signalScheduler.GlitchPulse);
        runtimeMaterial.SetFloat(GlitchSeedId, signalScheduler.GlitchSeed);
        runtimeMaterial.SetFloat(GlitchFrameId, signalScheduler.GlitchFrame);
        runtimeMaterial.SetFloat(GlitchSliceCountId, signalScheduler.GlitchSliceCount);
        runtimeMaterial.SetFloat(GlitchShiftPixelsId, signalScheduler.GlitchShiftPixels);
    }

    private static void SetTubeShape(
        Material material,
        float horizontalBow,
        float verticalBow,
        float cornerRadius,
        float edgeSoftness,
        float edgeDarkness)
    {
        if (material == null)
            return;

        material.SetFloat(TubeHorizontalBowId, Mathf.Clamp(horizontalBow, 0f, 0.2f));
        material.SetFloat(TubeVerticalBowId, Mathf.Clamp(verticalBow, 0f, 0.2f));
        material.SetFloat(TubeCornerRadiusId, Mathf.Clamp(cornerRadius, 0f, 0.35f));
        material.SetFloat(TubeEdgeSoftnessId, Mathf.Clamp(edgeSoftness, 0.0001f, 0.05f));
        material.SetFloat(TubeEdgeDarknessId, Mathf.Clamp01(edgeDarkness));
    }

    private static float ReadTubeProperty(
        Material material,
        int propertyId,
        float fallback)
    {
        return material != null && material.HasProperty(propertyId)
            ? material.GetFloat(propertyId)
            : fallback;
    }

    private static int ResolveSignalSeed(MonitorCRTProfileSO profile)
    {
        if (profile != null && profile.UseFixedSignalSeed)
            return profile.SignalSeed;

        long ticks = DateTime.UtcNow.Ticks;
        return unchecked((int)(ticks ^ (ticks >> 32) ^ Environment.TickCount));
    }

}
