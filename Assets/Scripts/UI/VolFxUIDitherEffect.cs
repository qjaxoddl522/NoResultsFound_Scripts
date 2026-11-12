using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Sprites;
using UnityEngine.UI;
using VolFx;

#if UNITY_EDITOR
using UnityEditor;
#endif

public enum VolFxUIMonochromePreset
{
    [InspectorName("Neutral")]
    Neutral,
    [InspectorName("Film Noir")]
    FilmNoir,
    [InspectorName("Silver Film")]
    SilverFilm,
    [InspectorName("Newspaper")]
    Newspaper,
    [InspectorName("Photocopy")]
    Photocopy,
    [InspectorName("Surveillance")]
    Surveillance,
    [InspectorName("Custom")]
    Custom
}

public enum VolFxUILuminanceMode
{
    [InspectorName("Rec.709")]
    Rec709,
    [InspectorName("Rec.601")]
    Rec601,
    [InspectorName("Average")]
    Average
}

[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(Graphic))]
[AddComponentMenu("UI/Effects/VolFx UI Dither Effect")]
public sealed class VolFxUIDitherEffect : UIBehaviour, IMaterialModifier
{
    private const string ShaderName = "UI/VolFx Pixel Dither";
    private const string DefaultPalettePath =
        "Assets/VolFx/VolFx/Runtime/Passes/Lib/Dither/Data/Palette/" +
        "dither-windows-95-256-colours-1x.png";
    private const string DefaultPatternPath =
        "Assets/VolFx/VolFx/Runtime/Passes/Lib/Dither/Data/Pattern/dither-pattern-a.png";
    private const DitherPass.LutGenerator.Gamma DefaultPaletteGamma =
        DitherPass.LutGenerator.Gamma.rec709;
    private const float DefaultImpact = 1f;
    private const float DefaultDitherPower = 0.45f;
    private const bool DefaultPixelate = true;
    private const int DefaultVerticalPixels = 192;
    private const VolFxUIDitherPaletteSource DefaultPaletteSource =
        VolFxUIDitherPaletteSource.Preset;
    private const VolFxUIDitherPalettePreset DefaultPalettePreset =
        VolFxUIDitherPalettePreset.RetroWeb32;
    private const VolFxUIDitherSampling DefaultSampling =
        VolFxUIDitherSampling.Soft4Tap;
    private const float DefaultPrefilterStrength = 0.6f;

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int StencilCompId = Shader.PropertyToID("_StencilComp");
    private static readonly int StencilId = Shader.PropertyToID("_Stencil");
    private static readonly int StencilOpId = Shader.PropertyToID("_StencilOp");
    private static readonly int StencilWriteMaskId = Shader.PropertyToID("_StencilWriteMask");
    private static readonly int StencilReadMaskId = Shader.PropertyToID("_StencilReadMask");
    private static readonly int ColorMaskId = Shader.PropertyToID("_ColorMask");
    private static readonly int UseUiAlphaClipId = Shader.PropertyToID("_UseUIAlphaClip");
    private static readonly int PaletteTexId = Shader.PropertyToID("_PaletteTex");
    private static readonly int QuantTexId = Shader.PropertyToID("_QuantTex");
    private static readonly int MeasureTexId = Shader.PropertyToID("_MeasureTex");
    private static readonly int DitherTexId = Shader.PropertyToID("_DitherTex");
    private static readonly int EffectWeightId = Shader.PropertyToID("_EffectWeight");
    private static readonly int DitherPowerId = Shader.PropertyToID("_DitherPower");
    private static readonly int UsePaletteDitherId = Shader.PropertyToID("_UsePaletteDither");
    private static readonly int PixelateId = Shader.PropertyToID("_Pixelate");
    private static readonly int PixelGridId = Shader.PropertyToID("_PixelGrid");
    private static readonly int DitherMadId = Shader.PropertyToID("_DitherMad");
    private static readonly int PatternDataId = Shader.PropertyToID("_PatternData");
    private static readonly int UvRectId = Shader.PropertyToID("_UvRect");
    private static readonly int SamplingModeId = Shader.PropertyToID("_SamplingMode");
    private static readonly int PrefilterStrengthId =
        Shader.PropertyToID("_PrefilterStrength");
    private static readonly int MonochromeEnabledId =
        Shader.PropertyToID("_MonochromeEnabled");
    private static readonly int MonochromeAmountId =
        Shader.PropertyToID("_MonochromeAmount");
    private static readonly int MonochromeLuminanceModeId =
        Shader.PropertyToID("_MonochromeLuminanceMode");
    private static readonly int MonochromeExposureId =
        Shader.PropertyToID("_MonochromeExposure");
    private static readonly int MonochromeContrastId =
        Shader.PropertyToID("_MonochromeContrast");
    private static readonly int MonochromeGammaId =
        Shader.PropertyToID("_MonochromeGamma");
    private static readonly int MonochromeBlackPointId =
        Shader.PropertyToID("_MonochromeBlackPoint");
    private static readonly int MonochromeWhitePointId =
        Shader.PropertyToID("_MonochromeWhitePoint");
    private static readonly int MonochromePosterizeId =
        Shader.PropertyToID("_MonochromePosterize");
    private static readonly int MonochromeToneStepsId =
        Shader.PropertyToID("_MonochromeToneSteps");
    private static readonly int MonochromeHighlightProtectionId =
        Shader.PropertyToID("_MonochromeHighlightProtection");
    private static readonly int MonochromeThresholdAmountId =
        Shader.PropertyToID("_MonochromeThresholdAmount");
    private static readonly int MonochromeThresholdId =
        Shader.PropertyToID("_MonochromeThreshold");
    private static readonly int MonochromeGrainId =
        Shader.PropertyToID("_MonochromeGrain");
    private static readonly int MonochromeShadowTintId =
        Shader.PropertyToID("_MonochromeShadowTint");
    private static readonly int MonochromeHighlightTintId =
        Shader.PropertyToID("_MonochromeHighlightTint");
    private static readonly int ApplyPaletteAfterMonochromeId =
        Shader.PropertyToID("_ApplyPaletteAfterMonochrome");

    [Header("VolFx Assets")]
    [SerializeField]
    [Tooltip("Preset은 공통 대표 팔레트를 사용하고 Custom Texture는 직접 지정한 팔레트를 사용합니다.")]
    private VolFxUIDitherPaletteSource paletteSource = DefaultPaletteSource;

    [SerializeField]
    [Tooltip("모든 사진이 공유할 고정 대표 팔레트입니다. 사진 자체에서는 색을 추출하지 않습니다.")]
    private VolFxUIDitherPalettePreset palettePreset = DefaultPalettePreset;

    [SerializeField]
    [Tooltip("Custom Texture 모드에서 사용할 가로 팔레트입니다. Editor LUT 생성을 위해 Read/Write가 필요합니다.")]
    private Texture2D palette;

    [SerializeField]
    [Tooltip("VolFx dither pattern atlas, for example dither-pattern-a.")]
    private Texture2D pattern;

    [SerializeField]
    [Tooltip("Color-distance weighting used by VolFx while generating the palette lookup.")]
    private DitherPass.LutGenerator.Gamma paletteGamma = DefaultPaletteGamma;

    [Header("Effect")]
    [SerializeField, Range(0f, 1f)]
    [Tooltip("0 keeps the original image and 1 fully applies the palette result.")]
    private float impact = DefaultImpact;

    [SerializeField, Range(0f, 1f)]
    [Tooltip("0이면 가장 가까운 팔레트색만 사용하고 값이 커질수록 디더 무늬가 강해집니다.")]
    private float ditherPower = DefaultDitherPower;

    [SerializeField]
    [Tooltip("Snaps source sampling to the same grid used by the dither pattern.")]
    private bool pixelate = DefaultPixelate;

    [SerializeField, Range(4, 2048)]
    [Tooltip("Number of source pixels down the UI element. Width follows the rendered aspect ratio.")]
    private int verticalPixels = DefaultVerticalPixels;

    [SerializeField]
    [Tooltip("Nearest는 선명한 픽셀, Bilinear는 일반 보간, Soft 4-Tap은 오래된 저화질 사진처럼 부드럽게 축소합니다.")]
    private VolFxUIDitherSampling sampling = DefaultSampling;

    [SerializeField, Range(0f, 1f)]
    [Tooltip("Soft 4-Tap에서 한 저해상도 픽셀 안의 주변 색을 섞는 정도입니다.")]
    private float prefilterStrength = DefaultPrefilterStrength;

    [Header("Monochrome")]
    [SerializeField]
    private bool monochromeEnabled;

    [SerializeField]
    private VolFxUIMonochromePreset monochromePreset =
        VolFxUIMonochromePreset.Neutral;

    [SerializeField, Range(0f, 1f)]
    private float monochromeAmount = 1f;

    [SerializeField]
    private VolFxUILuminanceMode monochromeLuminanceMode =
        VolFxUILuminanceMode.Rec709;

    [SerializeField, Range(-3f, 3f)]
    private float monochromeExposure;

    [SerializeField, Range(0f, 3f)]
    private float monochromeContrast = 1f;

    [SerializeField, Range(0.2f, 3f)]
    private float monochromeGamma = 1f;

    [SerializeField, Range(0f, 0.95f)]
    private float monochromeBlackPoint;

    [SerializeField, Range(0.05f, 1f)]
    private float monochromeWhitePoint = 1f;

    [SerializeField]
    private bool monochromePosterize;

    [SerializeField, Range(2, 16)]
    private int monochromeToneSteps = 8;

    [SerializeField, Range(0f, 1f)]
    private float monochromeHighlightProtection;

    [SerializeField, Range(0f, 1f)]
    private float monochromeThresholdAmount;

    [SerializeField, Range(0f, 1f)]
    private float monochromeThreshold = 0.5f;

    [SerializeField, Range(0f, 0.5f)]
    private float monochromeGrain;

    [SerializeField, ColorUsage(false)]
    private Color monochromeShadowTint = Color.black;

    [SerializeField, ColorUsage(false)]
    private Color monochromeHighlightTint = Color.white;

    [SerializeField]
    [Tooltip("Applies the currently selected color palette after the monochrome tone pass.")]
    private bool applyPaletteAfterMonochrome;

    [SerializeField, HideInInspector]
    private Shader effectShader;

    private Graphic graphic;
    private Material effectMaterial;
    private Vector2 lastRectSize;

    public Texture2D Palette
    {
        get => ResolvePalette();
        set
        {
            if (palette == value
                && paletteSource == VolFxUIDitherPaletteSource.CustomTexture)
                return;

            palette = value;
            paletteSource = VolFxUIDitherPaletteSource.CustomTexture;
            SetMaterialDirty();
        }
    }

    public Texture2D CustomPalette => palette;
    public VolFxUIDitherPaletteSource PaletteSource => paletteSource;
    public VolFxUIDitherPalettePreset PalettePreset => palettePreset;

    public DitherPass.LutGenerator.Gamma PaletteGamma
    {
        get => paletteGamma;
        set
        {
            if (paletteGamma == value)
                return;

            paletteGamma = value;
            SetMaterialDirty();
        }
    }

    public Texture2D Pattern
    {
        get => pattern;
        set
        {
            if (pattern == value)
                return;

            pattern = value;
            SetMaterialDirty();
        }
    }

    public float Impact
    {
        get => impact;
        set
        {
            impact = Mathf.Clamp01(value);
            SetMaterialDirty();
        }
    }

    public int VerticalPixels
    {
        get => verticalPixels;
        set
        {
            verticalPixels = Mathf.Clamp(value, 4, 2048);
            SetMaterialDirty();
        }
    }

    public float DitherPower => ditherPower;
    public bool Pixelate => pixelate;
    public VolFxUIDitherSampling Sampling => sampling;
    public float PrefilterStrength => prefilterStrength;
    public bool MonochromeEnabled => monochromeEnabled;
    public VolFxUIMonochromePreset MonochromePreset => monochromePreset;
    public float MonochromeAmount => monochromeAmount;
    public bool ApplyPaletteAfterMonochrome => applyPaletteAfterMonochrome;

    public void CopySettingsFrom(VolFxUIDitherEffect source)
    {
        if (source == null || ReferenceEquals(source, this))
            return;

        paletteSource = source.paletteSource;
        palettePreset = source.palettePreset;
        palette = source.palette;
        pattern = source.pattern;
        paletteGamma = source.paletteGamma;
        impact = source.impact;
        ditherPower = source.ditherPower;
        pixelate = source.pixelate;
        verticalPixels = source.verticalPixels;
        sampling = source.sampling;
        prefilterStrength = source.prefilterStrength;
        monochromeEnabled = source.monochromeEnabled;
        monochromePreset = source.monochromePreset;
        monochromeAmount = source.monochromeAmount;
        monochromeLuminanceMode = source.monochromeLuminanceMode;
        monochromeExposure = source.monochromeExposure;
        monochromeContrast = source.monochromeContrast;
        monochromeGamma = source.monochromeGamma;
        monochromeBlackPoint = source.monochromeBlackPoint;
        monochromeWhitePoint = source.monochromeWhitePoint;
        monochromePosterize = source.monochromePosterize;
        monochromeToneSteps = source.monochromeToneSteps;
        monochromeHighlightProtection = source.monochromeHighlightProtection;
        monochromeThresholdAmount = source.monochromeThresholdAmount;
        monochromeThreshold = source.monochromeThreshold;
        monochromeGrain = source.monochromeGrain;
        monochromeShadowTint = source.monochromeShadowTint;
        monochromeHighlightTint = source.monochromeHighlightTint;
        applyPaletteAfterMonochrome = source.applyPaletteAfterMonochrome;
        effectShader = source.effectShader;

        EnsureReferences();
        SetMaterialDirty();
    }

    public void RefreshMaterial()
    {
        SetMaterialDirty();
    }

    public void EnableMonochromeDithering(int toneSteps = 16)
    {
        // Keep pixelation and soft sampling, but avoid colored palette bands
        // on grayscale artwork. Ordered dithering smooths the tone transitions.
        ApplyMonochromePreset(VolFxUIMonochromePreset.Neutral);
        monochromeEnabled = true;
        monochromePreset = VolFxUIMonochromePreset.Custom;
        monochromePosterize = true;
        monochromeToneSteps = Mathf.Clamp(toneSteps, 2, 16);
        monochromeHighlightProtection = 1f;
        SetMaterialDirty();
    }

    public void ApplyMonochromePreset(VolFxUIMonochromePreset preset)
    {
        monochromePreset = preset;
        if (preset == VolFxUIMonochromePreset.Custom)
        {
            SetMaterialDirty();
            return;
        }

        monochromeAmount = 1f;
        monochromeLuminanceMode = VolFxUILuminanceMode.Rec709;
        monochromeExposure = 0f;
        monochromeContrast = 1f;
        monochromeGamma = 1f;
        monochromeBlackPoint = 0f;
        monochromeWhitePoint = 1f;
        monochromePosterize = false;
        monochromeToneSteps = 8;
        monochromeHighlightProtection = 0f;
        monochromeThresholdAmount = 0f;
        monochromeThreshold = 0.5f;
        monochromeGrain = 0f;
        monochromeShadowTint = Color.black;
        monochromeHighlightTint = Color.white;
        applyPaletteAfterMonochrome = false;

        switch (preset)
        {
            case VolFxUIMonochromePreset.FilmNoir:
                monochromeExposure = -0.08f;
                monochromeContrast = 1.65f;
                monochromeGamma = 0.85f;
                monochromeBlackPoint = 0.07f;
                monochromeWhitePoint = 0.96f;
                monochromeGrain = 0.035f;
                break;

            case VolFxUIMonochromePreset.SilverFilm:
                monochromeExposure = 0.08f;
                monochromeContrast = 0.88f;
                monochromeGamma = 1.08f;
                monochromeBlackPoint = 0.015f;
                monochromeWhitePoint = 0.98f;
                monochromeGrain = 0.025f;
                monochromeShadowTint = new Color(0.025f, 0.035f, 0.05f, 1f);
                monochromeHighlightTint = new Color(1f, 0.97f, 0.9f, 1f);
                break;

            case VolFxUIMonochromePreset.Newspaper:
                monochromeContrast = 1.25f;
                monochromeGamma = 0.95f;
                monochromeBlackPoint = 0.04f;
                monochromeWhitePoint = 0.95f;
                monochromePosterize = true;
                monochromeToneSteps = 4;
                monochromeThresholdAmount = 0.08f;
                monochromeGrain = 0.08f;
                break;

            case VolFxUIMonochromePreset.Photocopy:
                monochromeExposure = 0.1f;
                monochromeContrast = 1.9f;
                monochromeGamma = 0.8f;
                monochromeBlackPoint = 0.16f;
                monochromeWhitePoint = 0.84f;
                monochromePosterize = true;
                monochromeToneSteps = 2;
                monochromeThresholdAmount = 0.72f;
                monochromeThreshold = 0.52f;
                monochromeGrain = 0.18f;
                break;

            case VolFxUIMonochromePreset.Surveillance:
                monochromeExposure = -0.08f;
                monochromeContrast = 0.9f;
                monochromeBlackPoint = 0.025f;
                monochromeWhitePoint = 0.92f;
                monochromePosterize = true;
                monochromeToneSteps = 8;
                monochromeGrain = 0.1f;
                monochromeShadowTint = new Color(0f, 0.025f, 0.035f, 1f);
                monochromeHighlightTint = new Color(0.78f, 0.92f, 0.88f, 1f);
                break;
        }

        SetMaterialDirty();
    }

    public Material GetModifiedMaterial(Material baseMaterial)
    {
        if (!isActiveAndEnabled || baseMaterial == null)
            return baseMaterial;

        EnsureReferences();
        if (effectShader == null)
            return baseMaterial;

        Texture2D resolvedPalette = ResolvePalette();
        if (resolvedPalette == null
            || pattern == null
            || !VolFxUIDitherLutCache.TryGet(
                resolvedPalette,
                paletteGamma,
                out VolFxUIDitherLutCache.Set lutSet))
        {
            return baseMaterial;
        }

        EnsureEffectMaterial();
        CopyUiMaterialState(baseMaterial, effectMaterial);
        ApplyEffectProperties(effectMaterial, lutSet);
        return effectMaterial;
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        EnsureReferences();
        SetMaterialDirty();
    }

    protected override void OnDisable()
    {
        SetMaterialDirty();
        ReleaseRuntimeResources();
        base.OnDisable();
    }

    protected override void OnDestroy()
    {
        ReleaseRuntimeResources();
        base.OnDestroy();
    }

    protected override void OnRectTransformDimensionsChange()
    {
        base.OnRectTransformDimensionsChange();
        SetMaterialDirty();
    }

    private void LateUpdate()
    {
        if (graphic == null)
            return;

        Vector2 size = graphic.rectTransform.rect.size;
        if (size == lastRectSize)
            return;

        lastRectSize = size;
        SetMaterialDirty();
    }

#if UNITY_EDITOR
    protected override void OnValidate()
    {
        base.OnValidate();
        impact = Mathf.Clamp01(impact);
        ditherPower = Mathf.Clamp01(ditherPower);
        verticalPixels = Mathf.Clamp(verticalPixels, 4, 2048);
        prefilterStrength = Mathf.Clamp01(prefilterStrength);
        monochromeAmount = Mathf.Clamp01(monochromeAmount);
        monochromeExposure = Mathf.Clamp(monochromeExposure, -3f, 3f);
        monochromeContrast = Mathf.Clamp(monochromeContrast, 0f, 3f);
        monochromeGamma = Mathf.Clamp(monochromeGamma, 0.2f, 3f);
        monochromeBlackPoint = Mathf.Clamp(monochromeBlackPoint, 0f, 0.95f);
        monochromeWhitePoint = Mathf.Clamp(monochromeWhitePoint, 0.05f, 1f);
        if (monochromeWhitePoint <= monochromeBlackPoint + 0.001f)
            monochromeWhitePoint = Mathf.Min(1f, monochromeBlackPoint + 0.001f);
        monochromeToneSteps = Mathf.Clamp(monochromeToneSteps, 2, 16);
        monochromeHighlightProtection = Mathf.Clamp01(monochromeHighlightProtection);
        monochromeThresholdAmount = Mathf.Clamp01(monochromeThresholdAmount);
        monochromeThreshold = Mathf.Clamp01(monochromeThreshold);
        monochromeGrain = Mathf.Clamp(monochromeGrain, 0f, 0.5f);
        monochromeShadowTint.a = 1f;
        monochromeHighlightTint.a = 1f;

        EnsureReferences();
        SetMaterialDirty();
    }

    protected override void Reset()
    {
        base.Reset();
        graphic = GetComponent<Graphic>();
        effectShader = Shader.Find(ShaderName);
        palette = AssetDatabase.LoadAssetAtPath<Texture2D>(DefaultPalettePath);
        paletteSource = DefaultPaletteSource;
        palettePreset = DefaultPalettePreset;
        pattern = AssetDatabase.LoadAssetAtPath<Texture2D>(DefaultPatternPath);
        paletteGamma = DefaultPaletteGamma;
        impact = DefaultImpact;
        ditherPower = DefaultDitherPower;
        pixelate = DefaultPixelate;
        verticalPixels = DefaultVerticalPixels;
        sampling = DefaultSampling;
        prefilterStrength = DefaultPrefilterStrength;
        monochromeEnabled = false;
        ApplyMonochromePreset(VolFxUIMonochromePreset.Neutral);
        SetMaterialDirty();
    }
#endif

    private void EnsureReferences()
    {
        if (graphic == null)
            graphic = GetComponent<Graphic>();

        if (effectShader == null)
            effectShader = Shader.Find(ShaderName);
    }

    private void EnsureEffectMaterial()
    {
        if (effectMaterial != null && effectMaterial.shader == effectShader)
            return;

        DestroyOwnedObject(effectMaterial);
        effectMaterial = new Material(effectShader)
        {
            name = $"{name} (VolFx UI Dither)",
            hideFlags = HideFlags.HideAndDontSave
        };
    }

    private void ApplyEffectProperties(
        Material target,
        VolFxUIDitherLutCache.Set lutSet)
    {
        target.SetFloat(UsePaletteDitherId, 1f);
        target.SetFloat(EffectWeightId, impact);
        target.SetFloat(DitherPowerId, Mathf.Clamp01(ditherPower));
        target.SetFloat(PixelateId, pixelate ? 1f : 0f);
        target.SetFloat(SamplingModeId, (float)sampling);
        target.SetFloat(
            PrefilterStrengthId,
            Mathf.Clamp01(prefilterStrength));
        target.SetFloat(MonochromeEnabledId, monochromeEnabled ? 1f : 0f);
        target.SetFloat(MonochromeAmountId, Mathf.Clamp01(monochromeAmount));
        target.SetFloat(
            MonochromeLuminanceModeId,
            (float)monochromeLuminanceMode);
        target.SetFloat(MonochromeExposureId, monochromeExposure);
        target.SetFloat(MonochromeContrastId, monochromeContrast);
        target.SetFloat(MonochromeGammaId, monochromeGamma);
        target.SetFloat(MonochromeBlackPointId, monochromeBlackPoint);
        target.SetFloat(MonochromeWhitePointId, monochromeWhitePoint);
        target.SetFloat(MonochromePosterizeId, monochromePosterize ? 1f : 0f);
        target.SetFloat(MonochromeToneStepsId, monochromeToneSteps);
        target.SetFloat(MonochromeHighlightProtectionId, monochromeHighlightProtection);
        target.SetFloat(
            MonochromeThresholdAmountId,
            monochromeThresholdAmount);
        target.SetFloat(MonochromeThresholdId, monochromeThreshold);
        target.SetFloat(MonochromeGrainId, monochromeGrain);
        target.SetColor(MonochromeShadowTintId, monochromeShadowTint);
        target.SetColor(MonochromeHighlightTintId, monochromeHighlightTint);
        target.SetFloat(
            ApplyPaletteAfterMonochromeId,
            applyPaletteAfterMonochrome ? 1f : 0f);

        Vector4 uvRect = GetUvRect();
        target.SetVector(UvRectId, uvRect);

        Vector2 rectSize = graphic != null ? graphic.rectTransform.rect.size : Vector2.one;
        float aspect = Mathf.Abs(rectSize.y) > 0.001f
            ? Mathf.Abs(rectSize.x / rectSize.y)
            : 1f;
        float gridY = Mathf.Max(4f, verticalPixels);
        float gridX = Mathf.Max(4f, Mathf.Round(gridY * aspect));
        target.SetVector(PixelGridId, new Vector4(gridX, gridY, 0f, 0f));

        float patternHeight = Mathf.Max(1f, pattern.height);
        float patternDepth = Mathf.Max(1f, pattern.width / patternHeight);
        target.SetTexture(PaletteTexId, lutSet.Nearest);
        target.SetTexture(QuantTexId, lutSet.Second);
        target.SetTexture(MeasureTexId, lutSet.Measure);
        target.SetTexture(DitherTexId, pattern);
        target.SetVector(
            DitherMadId,
            new Vector4(gridX / patternHeight, gridY / patternHeight, 0f, 0f));
        target.SetVector(
            PatternDataId,
            new Vector4(gridX, gridY, 1f / patternDepth, patternDepth));
    }

    private Texture2D ResolvePalette()
    {
        return paletteSource == VolFxUIDitherPaletteSource.Preset
            ? VolFxUIDitherPaletteLibrary.Resolve(palettePreset)
            : palette;
    }

    private Vector4 GetUvRect()
    {
        if (graphic is Image image)
        {
            Sprite sprite = image.overrideSprite != null ? image.overrideSprite : image.sprite;
            if (sprite != null)
            {
                Vector4 outer = DataUtility.GetOuterUV(sprite);
                return new Vector4(outer.x, outer.y, outer.z - outer.x, outer.w - outer.y);
            }
        }
        else if (graphic is RawImage rawImage)
        {
            Rect rect = rawImage.uvRect;
            return new Vector4(rect.x, rect.y, rect.width, rect.height);
        }

        return new Vector4(0f, 0f, 1f, 1f);
    }

    private static void CopyUiMaterialState(Material source, Material target)
    {
        CopyFloat(source, target, StencilCompId);
        CopyFloat(source, target, StencilId);
        CopyFloat(source, target, StencilOpId);
        CopyFloat(source, target, StencilWriteMaskId);
        CopyFloat(source, target, StencilReadMaskId);
        CopyFloat(source, target, ColorMaskId);
        CopyFloat(source, target, UseUiAlphaClipId);
        SetKeyword(
            target,
            "UNITY_UI_ALPHACLIP",
            source.IsKeywordEnabled("UNITY_UI_ALPHACLIP"));

        if (source.HasProperty(ColorId) && target.HasProperty(ColorId))
            target.SetColor(ColorId, source.GetColor(ColorId));
    }

    private static void CopyFloat(Material source, Material target, int propertyId)
    {
        if (source.HasProperty(propertyId) && target.HasProperty(propertyId))
            target.SetFloat(propertyId, source.GetFloat(propertyId));
    }

    private static void SetKeyword(Material material, string keyword, bool enabled)
    {
        if (enabled)
            material.EnableKeyword(keyword);
        else
            material.DisableKeyword(keyword);
    }

    private void SetMaterialDirty()
    {
        if (graphic != null)
            graphic.SetMaterialDirty();
    }

    private void ReleaseRuntimeResources()
    {
        DestroyOwnedObject(effectMaterial);
        effectMaterial = null;
    }

    private static void DestroyOwnedObject(Object value)
    {
        if (value == null)
            return;

        if (Application.isPlaying)
            Destroy(value);
        else
            DestroyImmediate(value);
    }
}
