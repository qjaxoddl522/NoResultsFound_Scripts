using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

public sealed class RoomSunCycleController : MonoBehaviour
{
    private const float SunriseProgress = 6f / 24f;
    private const float MorningProgress = 9f / 24f;
    private const float NoonProgress = 12f / 24f;
    private const float EveningFadeStartProgress = 18f / 24f;
    private const float EveningFadeEndProgress = 19f / 24f;

    [Header("References")]
    [SerializeField] private RoomDayTimeController timeController;
    [SerializeField] private Light sunLight;

    [Header("Sun Rotation")]
    [SerializeField] private bool useProceduralSunArc = true;
    [SerializeField] private AnimationCurve sunPitchByProgress = CreateSunPitchCurve();
    [SerializeField] private AnimationCurve sunYawOffsetByProgress = CreateSunYawOffsetCurve();
    [FormerlySerializedAs("sunYaw")]
    [SerializeField] private float baseSunYaw = 60f;
    [SerializeField] private float sunRoll;
    [SerializeField] private float morningPitch = 25f;
    [SerializeField] private float noonPitch = 65f;
    [SerializeField] private float sunsetPitch = -8f;
    [SerializeField] private float nightPitch = -18f;
    [SerializeField] private float morningYawOffset = -35f;
    [SerializeField] private float nightYawOffset = 55f;

    [Header("Sun Light")]
    [SerializeField] private Gradient sunColorByProgress = CreateSunColorGradient();
    [SerializeField] private AnimationCurve sunIntensityByProgress = CreateSunIntensityCurve();
    [SerializeField, Min(0f)] private float sunIntensityMultiplier = 1f;
    [SerializeField] private float sunFadeStartHour = 18f;
    [SerializeField] private float sunOffHour = 19f;

    [Header("Ambient")]
    [SerializeField] private bool forceFlatAmbientMode = true;
    [SerializeField] private Gradient ambientColorByProgress = CreateAmbientColorGradient();
    [SerializeField] private AnimationCurve ambientIntensityByProgress = CreateAmbientIntensityCurve();

    private void Awake()
    {
        ResolveReferences();
        ApplyLighting();
    }

    private void Update()
    {
        ResolveReferences();
        ApplyLighting();
    }

    private void Reset()
    {
        ApplyDefaultPreset();
        ResolveReferences();
    }

    [ContextMenu("Apply Default Sun Cycle Preset")]
    private void ApplyDefaultPreset()
    {
        sunPitchByProgress = CreateSunPitchCurve();
        sunYawOffsetByProgress = CreateSunYawOffsetCurve();
        useProceduralSunArc = true;
        baseSunYaw = 60f;
        sunRoll = 0f;
        morningPitch = 25f;
        noonPitch = 65f;
        sunsetPitch = -8f;
        nightPitch = -18f;
        morningYawOffset = -35f;
        nightYawOffset = 55f;
        sunColorByProgress = CreateSunColorGradient();
        sunIntensityByProgress = CreateSunIntensityCurve();
        sunIntensityMultiplier = 1f;
        sunFadeStartHour = 18f;
        sunOffHour = 19f;
        forceFlatAmbientMode = true;
        ambientColorByProgress = CreateAmbientColorGradient();
        ambientIntensityByProgress = CreateAmbientIntensityCurve();
    }

    private void ApplyLighting()
    {
        if (timeController == null || sunLight == null)
            return;

        float progress = timeController.DayProgress01;
        Vector2 sunAngles = GetSunAngles(progress);

        sunLight.transform.rotation = Quaternion.Euler(
            sunAngles.x,
            baseSunYaw + sunAngles.y,
            sunRoll);
        sunLight.color = sunColorByProgress.Evaluate(progress);
        sunLight.intensity = Mathf.Max(0f, sunIntensityByProgress.Evaluate(progress))
            * Mathf.Max(0f, sunIntensityMultiplier)
            * GetSunsetIntensityMultiplier(progress);

        if (forceFlatAmbientMode)
            RenderSettings.ambientMode = AmbientMode.Flat;

        Color ambientColor = ambientColorByProgress.Evaluate(progress);
        float ambientIntensity = Mathf.Max(0f, ambientIntensityByProgress.Evaluate(progress));
        RenderSettings.ambientLight = ambientColor * ambientIntensity;
    }

    private float GetSunsetIntensityMultiplier(float progress)
    {
        float fadeStartProgress = GetProgressForHour(sunFadeStartHour);
        float offProgress = GetProgressForHour(sunOffHour);

        if (offProgress <= fadeStartProgress)
            return progress >= offProgress ? 0f : 1f;

        if (progress <= fadeStartProgress)
            return 1f;

        if (progress >= offProgress)
            return 0f;

        return 1f - Mathf.InverseLerp(fadeStartProgress, offProgress, progress);
    }

    private static float GetProgressForHour(float hour)
    {
        return Mathf.Clamp01(hour / 24f);
    }

    private Vector2 GetSunAngles(float progress)
    {
        if (!useProceduralSunArc)
        {
            return new Vector2(
                sunPitchByProgress.Evaluate(progress),
                sunYawOffsetByProgress.Evaluate(progress));
        }

        float pitch;
        if (progress < SunriseProgress)
        {
            pitch = nightPitch;
        }
        else if (progress <= MorningProgress)
        {
            float sunrise01 = Mathf.InverseLerp(SunriseProgress, MorningProgress, progress);
            pitch = Mathf.Lerp(sunsetPitch, morningPitch, Mathf.SmoothStep(0f, 1f, sunrise01));
        }
        else if (progress <= NoonProgress)
        {
            float morning01 = Mathf.InverseLerp(MorningProgress, NoonProgress, progress);
            pitch = Mathf.Lerp(morningPitch, noonPitch, Mathf.SmoothStep(0f, 1f, morning01));
        }
        else if (progress <= EveningFadeEndProgress)
        {
            float afternoon01 = Mathf.InverseLerp(NoonProgress, EveningFadeStartProgress, progress);
            float dusk01 = Mathf.InverseLerp(EveningFadeStartProgress, EveningFadeEndProgress, progress);
            float lateDayPitch = Mathf.Lerp(noonPitch, 20f, Mathf.Clamp01(afternoon01));
            pitch = Mathf.Lerp(lateDayPitch, sunsetPitch, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(dusk01)));
        }
        else
        {
            float night01 = Mathf.InverseLerp(EveningFadeEndProgress, 1f, progress);
            pitch = Mathf.Lerp(sunsetPitch, nightPitch, Mathf.SmoothStep(0f, 1f, night01));
        }

        float yaw01 = Mathf.InverseLerp(SunriseProgress, EveningFadeEndProgress, progress);
        float yawOffset = Mathf.Lerp(morningYawOffset, nightYawOffset, Mathf.Clamp01(yaw01));
        return new Vector2(pitch, yawOffset);
    }

    private void ResolveReferences()
    {
        if (timeController == null)
            timeController = GetComponent<RoomDayTimeController>();

        if (timeController == null)
            timeController = FindFirstObjectByType<RoomDayTimeController>();

        if (sunLight == null)
            sunLight = GetComponent<Light>();

        if (sunLight == null)
            sunLight = FindDirectionalLight();
    }

    private static Light FindDirectionalLight()
    {
        Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null && lights[i].type == LightType.Directional)
                return lights[i];
        }

        return null;
    }

    private static AnimationCurve CreateSunPitchCurve()
    {
        return new AnimationCurve(
            new Keyframe(0f, -18f),
            new Keyframe(SunriseProgress, -8f),
            new Keyframe(MorningProgress, 25f),
            new Keyframe(NoonProgress, 65f),
            new Keyframe(EveningFadeStartProgress, 20f),
            new Keyframe(EveningFadeEndProgress, -8f),
            new Keyframe(1f, -18f));
    }

    private static AnimationCurve CreateSunYawOffsetCurve()
    {
        return new AnimationCurve(
            new Keyframe(0f, 55f),
            new Keyframe(SunriseProgress, -35f),
            new Keyframe(NoonProgress, 0f),
            new Keyframe(EveningFadeStartProgress, 32f),
            new Keyframe(1f, 55f));
    }

    private static AnimationCurve CreateSunIntensityCurve()
    {
        return new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(SunriseProgress, 0f),
            new Keyframe(MorningProgress, 0.65f),
            new Keyframe(NoonProgress, 1.05f),
            new Keyframe(EveningFadeStartProgress, 0.45f),
            new Keyframe(EveningFadeEndProgress, 0f),
            new Keyframe(1f, 0f));
    }

    private static AnimationCurve CreateAmbientIntensityCurve()
    {
        return new AnimationCurve(
            new Keyframe(0f, 0.16f),
            new Keyframe(SunriseProgress, 0.25f),
            new Keyframe(MorningProgress, 0.52f),
            new Keyframe(NoonProgress, 0.72f),
            new Keyframe(EveningFadeStartProgress, 0.4f),
            new Keyframe(EveningFadeEndProgress, 0.16f),
            new Keyframe(1f, 0.16f));
    }

    private static Gradient CreateSunColorGradient()
    {
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.42f, 0.52f, 0.75f), 0f),
                new GradientColorKey(new Color(0.42f, 0.52f, 0.75f), SunriseProgress),
                new GradientColorKey(new Color(1f, 0.82f, 0.55f), MorningProgress),
                new GradientColorKey(new Color(1f, 0.96f, 0.86f), NoonProgress),
                new GradientColorKey(new Color(1f, 0.58f, 0.28f), EveningFadeStartProgress),
                new GradientColorKey(new Color(0.42f, 0.52f, 0.75f), EveningFadeEndProgress),
                new GradientColorKey(new Color(0.42f, 0.52f, 0.75f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(1f, 1f)
            });
        return gradient;
    }

    private static Gradient CreateAmbientColorGradient()
    {
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.28f, 0.34f, 0.48f), 0f),
                new GradientColorKey(new Color(0.28f, 0.34f, 0.48f), SunriseProgress),
                new GradientColorKey(new Color(0.95f, 0.83f, 0.66f), MorningProgress),
                new GradientColorKey(new Color(0.9f, 0.92f, 0.95f), NoonProgress),
                new GradientColorKey(new Color(0.78f, 0.62f, 0.48f), EveningFadeStartProgress),
                new GradientColorKey(new Color(0.28f, 0.34f, 0.48f), EveningFadeEndProgress),
                new GradientColorKey(new Color(0.28f, 0.34f, 0.48f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(1f, 1f)
            });
        return gradient;
    }
}
