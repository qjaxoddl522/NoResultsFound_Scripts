using UnityEngine;

[DisallowMultipleComponent]
public sealed class RoomWindowLightController : MonoBehaviour
{
    private const float HoursPerDay = 24f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [Header("References")]
    [SerializeField] private RoomDayTimeController timeController;
    [SerializeField] private Renderer exteriorGlowRenderer;
    [SerializeField] private Renderer frameBleedRenderer;
    [SerializeField] private Renderer floorLightPatchRenderer;
    [SerializeField] private Renderer beamVolumeRenderer;
    [SerializeField] private Light windowSpotLight;

    [Header("Time")]
    [SerializeField] private AnimationCurve lightAmountByDayProgress = CreateDefaultLightCurve();
    [SerializeField, Min(0f)] private float nightDisableThreshold = 0.01f;
    [SerializeField] private bool disableRenderersAtNight = true;
    [SerializeField] private bool disableSpotLightAtNight = true;

    [Header("Color")]
    [SerializeField, ColorUsage(false, true)] private Color daylightColor = new Color(1f, 0.96f, 0.84f, 1f);

    [Header("Renderer Strength")]
    [SerializeField, Min(0f)] private float exteriorGlowHdrIntensity = 7f;
    [SerializeField, Range(0f, 1f)] private float exteriorGlowMaxAlpha = 1f;
    [SerializeField, Min(0f)] private float frameBleedHdrIntensity = 2.6f;
    [SerializeField, Range(0f, 1f)] private float frameBleedMaxAlpha = 0.55f;
    [SerializeField, Min(0f)] private float floorPatchHdrIntensity = 1.8f;
    [SerializeField, Range(0f, 1f)] private float floorPatchMaxAlpha = 0.28f;
    [SerializeField, Min(0f)] private float beamHdrIntensity = 1.2f;
    [SerializeField, Range(0f, 1f)] private float beamMaxAlpha = 0.16f;
    [SerializeField, Range(0f, 1f)] private float beamVisibleStartAmount = 0.45f;
    [SerializeField, Range(0f, 1f)] private float beamFullAmount = 0.85f;

    [Header("Spot Light")]
    [SerializeField, Min(0f)] private float spotLightMaxIntensity = 1.8f;
    [SerializeField, Min(0f)] private float spotLightMaxRange = 4f;

    private MaterialPropertyBlock propertyBlock;
    private RoomDayTimeController subscribedTimeController;

    public void SetRigReferences(
        RoomDayTimeController roomTimeController,
        Renderer exteriorGlow,
        Renderer frameBleed,
        Renderer floorLightPatch,
        Renderer beamVolume,
        Light spotLight)
    {
        timeController = roomTimeController;
        exteriorGlowRenderer = exteriorGlow;
        frameBleedRenderer = frameBleed;
        floorLightPatchRenderer = floorLightPatch;
        beamVolumeRenderer = beamVolume;
        windowSpotLight = spotLight;

        Subscribe();
        RefreshNow();
    }

    public void RefreshNow()
    {
        ResolveReferences();

        float amount = EvaluateLightAmount();
        ApplyRenderer(exteriorGlowRenderer, amount, exteriorGlowHdrIntensity, exteriorGlowMaxAlpha);
        ApplyRenderer(frameBleedRenderer, amount, frameBleedHdrIntensity, frameBleedMaxAlpha);
        ApplyRenderer(floorLightPatchRenderer, amount, floorPatchHdrIntensity, floorPatchMaxAlpha);
        ApplyRenderer(beamVolumeRenderer, EvaluateBeamAmount(amount), beamHdrIntensity, beamMaxAlpha);
        ApplySpotLight(amount);
    }

    private void Awake()
    {
        ResolveReferences();
    }

    private void OnEnable()
    {
        ResolveReferences();
        Subscribe();
        RefreshNow();
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    private void OnValidate()
    {
        ClampSettings();
        ResolveChildReferences();
        RefreshNow();
    }

    private void ResolveReferences()
    {
        ResolveChildReferences();

        if (timeController == null)
            timeController = FindFirstObjectByType<RoomDayTimeController>();
    }

    private void ResolveChildReferences()
    {
        if (exteriorGlowRenderer == null)
            exteriorGlowRenderer = FindChildRenderer("WindowExteriorGlow");

        if (frameBleedRenderer == null)
            frameBleedRenderer = FindChildRenderer("WindowFrameBleed");

        if (floorLightPatchRenderer == null)
            floorLightPatchRenderer = FindChildRenderer("FloorLightPatch");

        if (beamVolumeRenderer == null)
            beamVolumeRenderer = FindChildRenderer("WindowBeamVolume");

        if (windowSpotLight == null)
        {
            Transform spotTransform = transform.Find("WindowSpotLight");
            if (spotTransform != null)
                windowSpotLight = spotTransform.GetComponent<Light>();
        }
    }

    private Renderer FindChildRenderer(string childName)
    {
        Transform child = transform.Find(childName);
        return child != null ? child.GetComponent<Renderer>() : null;
    }

    private void Subscribe()
    {
        if (subscribedTimeController == timeController)
            return;

        Unsubscribe();

        if (timeController == null)
            return;

        subscribedTimeController = timeController;
        subscribedTimeController.TimeChanged += HandleTimeChanged;
        subscribedTimeController.NewDayStarted += HandleTimeChanged;
    }

    private void Unsubscribe()
    {
        if (subscribedTimeController == null)
            return;

        subscribedTimeController.TimeChanged -= HandleTimeChanged;
        subscribedTimeController.NewDayStarted -= HandleTimeChanged;
        subscribedTimeController = null;
    }

    private void HandleTimeChanged(RoomDayTimeController controller)
    {
        RefreshNow();
    }

    private float EvaluateLightAmount()
    {
        if (timeController == null || lightAmountByDayProgress == null || lightAmountByDayProgress.length == 0)
            return 0f;

        return Mathf.Clamp01(lightAmountByDayProgress.Evaluate(timeController.DayProgress01));
    }

    private float EvaluateBeamAmount(float lightAmount)
    {
        if (beamFullAmount <= beamVisibleStartAmount)
            return lightAmount;

        float beam01 = Mathf.InverseLerp(beamVisibleStartAmount, beamFullAmount, lightAmount);
        return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(beam01));
    }

    private void ApplyRenderer(Renderer targetRenderer, float amount, float hdrIntensity, float maxAlpha)
    {
        if (targetRenderer == null)
            return;

        bool visible = amount > nightDisableThreshold;
        if (disableRenderersAtNight)
            targetRenderer.enabled = visible;
        else if (!targetRenderer.enabled)
            targetRenderer.enabled = true;

        Color color = CreateHdrColor(amount, hdrIntensity, maxAlpha);
        MaterialPropertyBlock block = GetPropertyBlock();
        block.Clear();
        block.SetColor(BaseColorId, color);
        block.SetColor(ColorId, color);
        block.SetColor(EmissionColorId, color);
        targetRenderer.SetPropertyBlock(block);
    }

    private void ApplySpotLight(float amount)
    {
        if (windowSpotLight == null)
            return;

        bool visible = amount > nightDisableThreshold;
        if (disableSpotLightAtNight)
            windowSpotLight.enabled = visible;
        else if (!windowSpotLight.enabled)
            windowSpotLight.enabled = true;

        windowSpotLight.color = daylightColor;
        windowSpotLight.intensity = Mathf.Max(0f, spotLightMaxIntensity) * amount;
        windowSpotLight.range = Mathf.Max(0f, spotLightMaxRange);
    }

    private Color CreateHdrColor(float amount, float hdrIntensity, float maxAlpha)
    {
        float intensity = Mathf.Max(0f, hdrIntensity) * Mathf.Clamp01(amount);
        return new Color(
            daylightColor.r * intensity,
            daylightColor.g * intensity,
            daylightColor.b * intensity,
            Mathf.Clamp01(maxAlpha * amount));
    }

    private MaterialPropertyBlock GetPropertyBlock()
    {
        if (propertyBlock == null)
            propertyBlock = new MaterialPropertyBlock();

        return propertyBlock;
    }

    private void ClampSettings()
    {
        nightDisableThreshold = Mathf.Max(0f, nightDisableThreshold);
        exteriorGlowHdrIntensity = Mathf.Max(0f, exteriorGlowHdrIntensity);
        frameBleedHdrIntensity = Mathf.Max(0f, frameBleedHdrIntensity);
        floorPatchHdrIntensity = Mathf.Max(0f, floorPatchHdrIntensity);
        beamHdrIntensity = Mathf.Max(0f, beamHdrIntensity);
        spotLightMaxIntensity = Mathf.Max(0f, spotLightMaxIntensity);
        spotLightMaxRange = Mathf.Max(0f, spotLightMaxRange);
        beamFullAmount = Mathf.Max(beamVisibleStartAmount, beamFullAmount);

        if (lightAmountByDayProgress == null || lightAmountByDayProgress.length == 0)
            lightAmountByDayProgress = CreateDefaultLightCurve();
    }

    private static AnimationCurve CreateDefaultLightCurve()
    {
        return new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(6f / HoursPerDay, 0f),
            new Keyframe(9f / HoursPerDay, 0.9f),
            new Keyframe(12f / HoursPerDay, 1f),
            new Keyframe(18f / HoursPerDay, 0.35f),
            new Keyframe(19f / HoursPerDay, 0f),
            new Keyframe(1f, 0f));
    }
}
