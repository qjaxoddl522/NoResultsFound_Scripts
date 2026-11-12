using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class MonitorVisualTransitionController : MonoBehaviour
{
    private const string DefaultMonitorLayerName = "MonitorOSUI";
    private const string OutputCanvasName = "MonitorScreenOutputCanvas";
    private const string OutputImageName = "MonitorScreenOutput";
    private const string RenderCameraName = "OSRenderCamera";
    private const float MinTransitionDuration = 0.001f;
    private const int FullscreenOutputSortingOrder = -30000;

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
    private static readonly int SourceUvRectId = Shader.PropertyToID("_SourceUvRect");

    [Header("Presets")]
    [SerializeField] private MonitorVisualStatePreset normalPreset;
    [SerializeField] private MonitorVisualStatePreset focusedPreset;

    [Header("Scene References")]
    [SerializeField] private Camera mainCamera;
    [SerializeField] private Canvas osCanvas;
    [SerializeField] private Transform screenAnchor;
    [SerializeField] private Volume[] globalVolumes;
    [SerializeField] private RawImage monitorOutput;
    [SerializeField] private Camera osRenderCamera;

    [Header("CRT Display")]
    [SerializeField] private bool enableMonitorCrt;
    [SerializeField] private MonitorCRTProfileSO monitorCrtProfile;
    [SerializeField] private Material monitorCrtMaterialTemplate;

    [Header("Render Texture")]
    [SerializeField] private int renderWidth = 1920;
    [SerializeField] private int renderHeight = 1080;
    [SerializeField] private int renderDepth = 16;
    [SerializeField] private FilterMode renderFilterMode = FilterMode.Point;
    [SerializeField] private float renderCameraDistance = 1f;
    [SerializeField] private Color renderBackgroundColor = Color.black;
    [SerializeField] private string monitorLayerName = DefaultMonitorLayerName;
    [SerializeField, Min(0)] private int osRenderCameraRendererIndex;

    private readonly List<VolumeWeightSnapshot> originalVolumeWeights = new List<VolumeWeightSnapshot>();
    private readonly MonitorCrtSignalScheduler crtSignalScheduler = new MonitorCrtSignalScheduler();

    private RenderTexture osRenderTexture;
    private Material monitorMaterialInstance;
    private Coroutine transitionRoutine;
    private bool initialized;
    private bool capturedMainCameraMask;
    private int originalMainCameraMask;
    private int monitorLayer = -1;
    private MonitorVisualState currentState;
    private MonitorCRTProfileSO runtimeCrtProfile;
    private bool runtimeCrtBypass;
    private bool screenEffectsEnabled = true;
    private bool forceScreenEffectsEnabled;
    private bool warnedMissingCrtProfile;
    private bool warnedMissingCrtMaterial;
    private bool crtSignalInitialized;
    private bool crtRandomEventsEnabled = true;
    private float crtSignalTime;
    private bool suppressGlobalVolumeDiscovery;
    private MonitorCRTProfileSO scheduledCrtProfile;
    private bool fullscreenCameraPresentation;
    private CameraLetterbox fullscreenLetterbox;
    private Rect fullscreenContentRect = new Rect(0f, 0f, 1f, 1f);
    private int fullscreenLayoutWidth = -1;
    private int fullscreenLayoutHeight = -1;

    public bool MonitorCrtEnabled => enableMonitorCrt;
    public MonitorCRTProfileSO MonitorCrtProfile => monitorCrtProfile;
    public bool CrtRandomEventsEnabled => crtRandomEventsEnabled;
    public RenderTexture OSRenderTexture
    {
        get
        {
            Initialize();
            return osRenderTexture;
        }
    }

    public RectTransform OSCanvasRect
    {
        get
        {
            Initialize();
            return osCanvas != null ? osCanvas.transform as RectTransform : null;
        }
    }

    public Transform ScreenAnchor
    {
        get
        {
            Initialize();
            return screenAnchor;
        }
    }

    public Camera MainCamera
    {
        get
        {
            Initialize();
            return mainCamera;
        }
    }

    public Camera FullscreenUICamera =>
        fullscreenCameraPresentation ? osRenderCamera : null;

    public bool ConfigureFullscreenCrtPresentation(
        Canvas targetCanvas,
        Camera targetMainCamera,
        MonitorCRTProfileSO profile,
        Material materialTemplate,
        int rendererIndex = 0,
        bool forceScreenEffects = false)
    {
        if (initialized || targetCanvas == null || targetMainCamera == null)
            return false;

        mainCamera = targetMainCamera;
        fullscreenLetterbox = targetMainCamera.GetComponent<CameraLetterbox>();
        osCanvas = targetCanvas;
        screenAnchor = transform;
        enableMonitorCrt = true;
        monitorCrtProfile = profile;
        monitorCrtMaterialTemplate = materialTemplate;
        osRenderCameraRendererIndex = rendererIndex;
        forceScreenEffectsEnabled = forceScreenEffects;
        suppressGlobalVolumeDiscovery = true;
        globalVolumes = System.Array.Empty<Volume>();
        return true;
    }

    public bool TryUseFullscreenCameraPresentation(Canvas targetCanvas)
    {
        Initialize();

        if (targetCanvas == null || osRenderCamera == null || monitorOutput == null)
            return false;

        fullscreenCameraPresentation = true;
        RefreshFullscreenPresentation(true);
        ConfigureFullscreenCanvas(targetCanvas, targetCanvas.sortingOrder);
        ApplyMonitorOutputMaterial();
        return true;
    }

    public bool TryConfigureFullscreenCanvas(Canvas targetCanvas, int sortingOrder)
    {
        Initialize();

        if (!fullscreenCameraPresentation || targetCanvas == null || osRenderCamera == null)
            return false;

        ConfigureFullscreenCanvas(targetCanvas, sortingOrder);
        return true;
    }

    public bool PromoteFullscreenPresentationAcrossSceneLoad()
    {
        Initialize();

        if (!fullscreenCameraPresentation
            || osRenderCamera == null
            || monitorOutput == null)
        {
            return false;
        }

        // Keep the already visible CRT render camera, output texture and shader
        // alive until the destination scene has configured its own presenter.
        // This prevents a handoff canvas from appearing unfiltered for one frame.
        transform.SetParent(null, true);
        DontDestroyOnLoad(gameObject);
        return true;
    }

    public void PrepareFullscreenPresentationForReplacement()
    {
        if (!fullscreenCameraPresentation || monitorOutput == null)
            return;

        Canvas outputCanvas = monitorOutput.canvas;
        if (outputCanvas != null)
            outputCanvas.sortingOrder = FullscreenOutputSortingOrder - 1;
    }

    public bool TryRenderIsolatedUI(RectTransform target, RenderTexture destination)
    {
        Initialize();

        if (target == null
            || destination == null
            || osCanvas == null
            || osRenderCamera == null)
        {
            return false;
        }

        Graphic[] graphics = osCanvas.GetComponentsInChildren<Graphic>(true);
        bool[] originalEnabledStates = new bool[graphics.Length];
        RenderTexture originalTarget = osRenderCamera.targetTexture;
        CameraClearFlags originalClearFlags = osRenderCamera.clearFlags;
        Color originalBackgroundColor = osRenderCamera.backgroundColor;
        Vector3 originalCameraPosition = osRenderCamera.transform.position;
        Quaternion originalCameraRotation = osRenderCamera.transform.rotation;
        float originalOrthographicSize = osRenderCamera.orthographicSize;
        float originalAspect = osRenderCamera.aspect;

        try
        {
            Canvas.ForceUpdateCanvases();

            for (int i = 0; i < graphics.Length; i++)
            {
                Graphic graphic = graphics[i];
                if (graphic == null)
                    continue;

                originalEnabledStates[i] = graphic.enabled;
                Transform graphicTransform = graphic.transform;
                bool belongsToTarget =
                    graphicTransform == target
                    || graphicTransform.IsChildOf(target);
                if (!belongsToTarget)
                    graphic.enabled = false;
            }

            Canvas.ForceUpdateCanvases();

            Vector3[] targetCorners = new Vector3[4];
            target.GetWorldCorners(targetCorners);
            Vector3 targetCenter = (targetCorners[0] + targetCorners[2]) * 0.5f;
            float targetWorldHeight =
                Vector3.Distance(targetCorners[0], targetCorners[1]);
            float targetWorldWidth =
                Vector3.Distance(targetCorners[0], targetCorners[3]);
            float destinationAspect =
                destination.width / (float)Mathf.Max(1, destination.height);
            float halfHeightForWidth =
                targetWorldWidth / Mathf.Max(0.001f, destinationAspect) * 0.5f;

            osRenderCamera.transform.SetPositionAndRotation(
                targetCenter
                    - osCanvas.transform.forward
                    * Mathf.Max(0.01f, renderCameraDistance),
                Quaternion.LookRotation(
                    osCanvas.transform.forward,
                    osCanvas.transform.up));
            osRenderCamera.orthographicSize = Mathf.Max(
                0.01f,
                targetWorldHeight * 0.5f,
                halfHeightForWidth);
            osRenderCamera.aspect = destinationAspect;
            osRenderCamera.targetTexture = destination;
            osRenderCamera.clearFlags = CameraClearFlags.SolidColor;
            osRenderCamera.backgroundColor = Color.clear;
            osRenderCamera.Render();
            return true;
        }
        finally
        {
            osRenderCamera.targetTexture = originalTarget;
            osRenderCamera.clearFlags = originalClearFlags;
            osRenderCamera.backgroundColor = originalBackgroundColor;
            osRenderCamera.transform.SetPositionAndRotation(
                originalCameraPosition,
                originalCameraRotation);
            osRenderCamera.orthographicSize = originalOrthographicSize;
            osRenderCamera.aspect = originalAspect;

            for (int i = 0; i < graphics.Length; i++)
            {
                if (graphics[i] != null)
                    graphics[i].enabled = originalEnabledStates[i];
            }

            Canvas.ForceUpdateCanvases();
        }
    }

    private void Awake()
    {
        screenEffectsEnabled = SettingsRuntimeState.ScreenEffectsEnabled;
        Initialize();
        ApplyState(CreateNormalState());
    }

    private void OnEnable()
    {
        SettingsRuntimeState.SettingsApplied -= HandleSettingsApplied;
        SettingsRuntimeState.SettingsApplied += HandleSettingsApplied;
        screenEffectsEnabled = SettingsRuntimeState.ScreenEffectsEnabled;

        if (initialized)
        {
            ApplyState(currentState);
            ApplyMonitorOutputMaterial();
        }
    }

    private void Update()
    {
        if (fullscreenCameraPresentation)
            RefreshFullscreenPresentation(false);
        else
            UpdateRenderCameraFrame();

        UpdateCrtSignal(Time.unscaledDeltaTime);
    }

    private void OnDisable()
    {
        SettingsRuntimeState.SettingsApplied -= HandleSettingsApplied;
        StopTransition();
        ApplyState(CreateNormalState());
        RestoreOriginalVolumeWeights();

        if (monitorOutput != null)
            monitorOutput.material = null;

        ResetCrtSignalScheduler();
    }

    private void OnDestroy()
    {
        StopTransition();
        RestoreOriginalVolumeWeights();
        RestoreMainCameraMasks();
        ReleaseRenderTexture();

        if (monitorMaterialInstance != null)
        {
            Destroy(monitorMaterialInstance);
            monitorMaterialInstance = null;
        }
    }

    public void TransitionToFocused(float duration)
    {
        Initialize();
        StartTransition(CreateFocusedState(), duration);
    }

    public void TransitionToNormal(float duration)
    {
        Initialize();
        StartTransition(CreateNormalState(), duration);
    }

    public void RestoreImmediate()
    {
        Initialize();
        StopTransition();
        ApplyState(CreateNormalState());
        RestoreOriginalVolumeWeights();
    }

    public void SetRuntimeCrtProfile(MonitorCRTProfileSO profile)
    {
        bool profileChanged = runtimeCrtProfile != profile;
        runtimeCrtProfile = profile;
        if (profileChanged)
            ResetCrtSignalScheduler();
        ApplyMonitorOutputMaterial();
    }

    public void ClearRuntimeCrtProfile()
    {
        runtimeCrtProfile = null;
        runtimeCrtBypass = false;
        ResetCrtSignalScheduler();
        ApplyMonitorOutputMaterial();
    }

    public void SetRuntimeCrtBypass(bool bypass)
    {
        runtimeCrtBypass = bypass;
        ApplyMonitorOutputMaterial();
    }

    public bool TriggerCrtWave(float strengthMultiplier = 1f)
    {
        MonitorCRTProfileSO profile = GetActiveCrtProfile();
        if (!CanRunCrtSignal(profile))
            return false;

        EnsureCrtSignalScheduler(profile);
        bool triggered = crtSignalScheduler.TriggerWave(
            profile,
            Mathf.Clamp(strengthMultiplier, 0f, 2f));
        if (triggered)
            ApplyDynamicCrtProperties(monitorMaterialInstance);

        return triggered;
    }

    public bool TriggerCrtGlitch(float strengthMultiplier = 1f)
    {
        MonitorCRTProfileSO profile = GetActiveCrtProfile();
        if (!CanRunCrtSignal(profile))
            return false;

        EnsureCrtSignalScheduler(profile);
        bool triggered = crtSignalScheduler.TriggerGlitch(
            profile,
            Mathf.Clamp(strengthMultiplier, 0f, 2f));
        if (triggered)
            ApplyDynamicCrtProperties(monitorMaterialInstance);

        return triggered;
    }

    public void SetCrtRandomEventsEnabled(bool enabled)
    {
        crtRandomEventsEnabled = enabled;
        crtSignalScheduler.RandomEventsEnabled = enabled;
    }

    private void Initialize()
    {
        if (initialized)
            return;

        ResolveReferences();
        ResolveMonitorLayers();
        SetupRenderTexture();
        SetupOSLayer();
        SetupMainCameraMasks();
        SetupRenderCamera();
        SetupOutputImage();
        CaptureOriginalVolumeWeights();
        initialized = true;
    }

    private void ResolveReferences()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;

        if (screenAnchor == null)
            screenAnchor = transform.Find("ScreenAnchor");

        if (osCanvas == null)
            osCanvas = transform.Find("ScreenAnchor/OSWorldCanvas")?.GetComponent<Canvas>();

        if (screenAnchor == null && osCanvas != null)
            screenAnchor = osCanvas.transform.parent;

        if (!suppressGlobalVolumeDiscovery
            && (globalVolumes == null || globalVolumes.Length == 0))
        {
            globalVolumes = FindSceneGlobalVolumes();
        }
    }

    private Volume[] FindSceneGlobalVolumes()
    {
        Volume[] volumes = FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        List<Volume> sceneVolumes = new List<Volume>();

        for (int i = 0; i < volumes.Length; i++)
        {
            Volume volume = volumes[i];
            if (volume == null || !volume.isGlobal)
                continue;

            if (volume.transform.IsChildOf(transform))
                continue;

            sceneVolumes.Add(volume);
        }

        return sceneVolumes.ToArray();
    }

    private void ResolveMonitorLayers()
    {
        monitorLayer = ResolveLayer(monitorLayerName, DefaultMonitorLayerName, "UI");
    }

    private int ResolveLayer(string configuredName, string defaultName, string fallbackName)
    {
        string layerName = string.IsNullOrWhiteSpace(configuredName) ? defaultName : configuredName;
        int layer = LayerMask.NameToLayer(layerName);
        if (layer >= 0)
            return layer;

        int fallbackLayer = LayerMask.NameToLayer(fallbackName);
        if (fallbackLayer >= 0)
        {
            Debug.LogWarning($"{nameof(MonitorVisualTransitionController)} could not find layer '{layerName}'. Falling back to '{fallbackName}'.", this);
            return fallbackLayer;
        }

        Debug.LogWarning($"{nameof(MonitorVisualTransitionController)} could not find layer '{layerName}' or fallback '{fallbackName}'.", this);
        return -1;
    }

    private void SetupRenderTexture()
    {
        renderWidth = Mathf.Max(16, renderWidth);
        renderHeight = Mathf.Max(16, renderHeight);
        renderDepth = Mathf.Max(0, renderDepth);
        int targetWidth = fullscreenCameraPresentation
            ? Mathf.Max(16, Screen.width)
            : renderWidth;
        int targetHeight = fullscreenCameraPresentation
            ? Mathf.Max(16, Screen.height)
            : renderHeight;

        if (osRenderTexture != null
            && osRenderTexture.width == targetWidth
            && osRenderTexture.height == targetHeight
            && osRenderTexture.depth == renderDepth)
        {
            return;
        }

        ReleaseRenderTexture();

        osRenderTexture = new RenderTexture(targetWidth, targetHeight, renderDepth, RenderTextureFormat.ARGB32)
        {
            name = $"{name}_OSRenderTexture",
            filterMode = renderFilterMode,
            wrapMode = TextureWrapMode.Clamp,
            useMipMap = false,
            autoGenerateMips = false
        };
        osRenderTexture.Create();

        if (osRenderCamera != null)
            osRenderCamera.targetTexture = osRenderTexture;

        if (monitorOutput != null)
            monitorOutput.texture = osRenderTexture;
    }

    private void SetupOSLayer()
    {
        if (osCanvas == null || monitorLayer < 0)
            return;

        SetLayerRecursively(osCanvas.transform, monitorLayer);

        if (mainCamera != null)
            osCanvas.worldCamera = mainCamera;
    }

    private void SetupMainCameraMasks()
    {
        if (mainCamera == null)
            return;

        if (monitorLayer >= 0)
        {
            if (!capturedMainCameraMask)
            {
                originalMainCameraMask = mainCamera.cullingMask;
                capturedMainCameraMask = true;
            }

            mainCamera.cullingMask &= ~(1 << monitorLayer);
        }
    }

    private void SetupRenderCamera()
    {
        if (osRenderCamera == null)
        {
            Transform existing = transform.Find(RenderCameraName);
            if (existing != null)
                osRenderCamera = existing.GetComponent<Camera>();
        }

        if (osRenderCamera == null)
        {
            GameObject cameraObject = new GameObject(RenderCameraName, typeof(Camera));
            cameraObject.transform.SetParent(transform, false);
            osRenderCamera = cameraObject.GetComponent<Camera>();
        }

        osRenderCamera.enabled = true;
        osRenderCamera.clearFlags = CameraClearFlags.SolidColor;
        osRenderCamera.backgroundColor = renderBackgroundColor;
        osRenderCamera.orthographic = true;
        osRenderCamera.nearClipPlane = 0.01f;
        osRenderCamera.farClipPlane = Mathf.Max(0.1f, renderCameraDistance + 2f);
        osRenderCamera.cullingMask = monitorLayer >= 0 ? 1 << monitorLayer : 0;
        osRenderCamera.targetTexture = osRenderTexture;
        osRenderCamera.allowHDR = false;
        osRenderCamera.allowMSAA = false;

        UniversalAdditionalCameraData cameraData = osRenderCamera.GetComponent<UniversalAdditionalCameraData>();
        if (cameraData == null)
            cameraData = osRenderCamera.gameObject.AddComponent<UniversalAdditionalCameraData>();

        cameraData.SetRenderer(osRenderCameraRendererIndex);
        cameraData.renderPostProcessing = false;
        cameraData.volumeLayerMask = 0;
        cameraData.volumeTrigger = osRenderCamera.transform;

        UpdateRenderCameraFrame();
    }

    private void UpdateRenderCameraFrame()
    {
        if (osRenderCamera == null || osCanvas == null)
            return;

        if (fullscreenCameraPresentation)
        {
            ConfigureFullscreenRenderCamera();
            return;
        }

        RectTransform osRect = osCanvas.transform as RectTransform;
        if (osRect == null)
            return;

        Vector3 center = osRect.TransformPoint(osRect.rect.center);
        Vector3 forward = osRect.forward;
        Vector3 up = osRect.up;
        float worldHeight = Mathf.Abs(osRect.rect.height * osRect.lossyScale.y);

        osRenderCamera.transform.SetPositionAndRotation(
            center - forward * Mathf.Max(0.01f, renderCameraDistance),
            Quaternion.LookRotation(forward, up));
        osRenderCamera.orthographicSize = Mathf.Max(0.01f, worldHeight * 0.5f);
        osRenderCamera.aspect = renderWidth / (float)renderHeight;
    }

    private void ConfigureFullscreenRenderCamera()
    {
        if (osRenderCamera == null)
            return;

        Rect contentRect = ResolveFullscreenContentRect();

        osRenderCamera.enabled = true;
        osRenderCamera.clearFlags = CameraClearFlags.SolidColor;
        osRenderCamera.backgroundColor = renderBackgroundColor;
        osRenderCamera.orthographic = true;
        osRenderCamera.nearClipPlane = 0.01f;
        osRenderCamera.farClipPlane = 10f;
        osRenderCamera.cullingMask = monitorLayer >= 0 ? 1 << monitorLayer : 0;
        osRenderCamera.targetTexture = osRenderTexture;
        osRenderCamera.rect = contentRect;

        float pixelWidth = Mathf.Max(1f, Screen.width * contentRect.width);
        float pixelHeight = Mathf.Max(1f, Screen.height * contentRect.height);
        osRenderCamera.aspect = pixelWidth / pixelHeight;
        osRenderCamera.transform.SetLocalPositionAndRotation(
            Vector3.zero,
            Quaternion.identity);
    }

    private void ConfigureFullscreenCanvas(Canvas targetCanvas, int sortingOrder)
    {
        if (targetCanvas == null || osRenderCamera == null)
            return;

        SetLayerRecursively(targetCanvas.transform, monitorLayer);
        targetCanvas.renderMode = RenderMode.ScreenSpaceCamera;
        targetCanvas.worldCamera = osRenderCamera;
        targetCanvas.planeDistance = Mathf.Max(0.1f, renderCameraDistance);
        targetCanvas.targetDisplay = 0;
        targetCanvas.overrideSorting = true;
        targetCanvas.sortingOrder = sortingOrder;
        targetCanvas.gameObject.SetActive(true);
        targetCanvas.enabled = true;

        RectTransform rect = targetCanvas.transform as RectTransform;
        if (rect != null)
        {
            rect.localPosition = Vector3.zero;
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one;
        }
    }

    private void ConfigureFullscreenOutput()
    {
        if (monitorOutput == null)
            return;

        Canvas outputCanvas = monitorOutput.canvas;
        if (outputCanvas == null)
            return;

        outputCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        outputCanvas.worldCamera = null;
        outputCanvas.overrideSorting = true;
        outputCanvas.sortingOrder = FullscreenOutputSortingOrder;
        outputCanvas.targetDisplay = 0;
        outputCanvas.gameObject.SetActive(true);
        outputCanvas.enabled = true;

        RectTransform canvasRect = outputCanvas.transform as RectTransform;
        if (canvasRect != null)
        {
            canvasRect.localPosition = Vector3.zero;
            canvasRect.localRotation = Quaternion.identity;
            canvasRect.localScale = Vector3.one;
            canvasRect.anchorMin = Vector2.zero;
            canvasRect.anchorMax = Vector2.one;
            canvasRect.offsetMin = Vector2.zero;
            canvasRect.offsetMax = Vector2.zero;
        }

        RectTransform imageRect = monitorOutput.rectTransform;
        Rect contentRect = ResolveFullscreenContentRect();
        imageRect.anchorMin = contentRect.min;
        imageRect.anchorMax = contentRect.max;
        imageRect.offsetMin = Vector2.zero;
        imageRect.offsetMax = Vector2.zero;
        imageRect.localScale = Vector3.one;
        monitorOutput.uvRect = contentRect;
        monitorOutput.texture = osRenderTexture;
        monitorOutput.raycastTarget = false;
        monitorOutput.color = Color.white;
    }

    private void RefreshFullscreenPresentation(bool force)
    {
        SetupRenderTexture();

        int screenWidth = Mathf.Max(1, Screen.width);
        int screenHeight = Mathf.Max(1, Screen.height);
        Rect contentRect = ResolveFullscreenContentRect();
        bool layoutChanged = force
            || screenWidth != fullscreenLayoutWidth
            || screenHeight != fullscreenLayoutHeight
            || !Approximately(fullscreenContentRect, contentRect);

        if (!layoutChanged)
            return;

        fullscreenLayoutWidth = screenWidth;
        fullscreenLayoutHeight = screenHeight;
        fullscreenContentRect = contentRect;

        ConfigureFullscreenRenderCamera();
        ConfigureFullscreenOutput();
        ApplySourceUvRect(monitorMaterialInstance);
    }

    private Rect ResolveFullscreenContentRect()
    {
        if (fullscreenLetterbox == null && mainCamera != null)
            fullscreenLetterbox = mainCamera.GetComponent<CameraLetterbox>();

        if (fullscreenLetterbox == null || !fullscreenLetterbox.isActiveAndEnabled)
            return new Rect(0f, 0f, 1f, 1f);

        float windowAspect = Mathf.Max(1, Screen.width)
            / (float)Mathf.Max(1, Screen.height);
        return CameraLetterbox.CalculateContentRect(
            windowAspect,
            fullscreenLetterbox.TargetAspect);
    }

    private static bool Approximately(Rect left, Rect right)
    {
        const float epsilon = 0.00001f;
        return Mathf.Abs(left.x - right.x) <= epsilon
            && Mathf.Abs(left.y - right.y) <= epsilon
            && Mathf.Abs(left.width - right.width) <= epsilon
            && Mathf.Abs(left.height - right.height) <= epsilon;
    }

    private void SetupOutputImage()
    {
        if (monitorOutput == null)
            monitorOutput = ResolveOrCreateOutputImage();

        if (monitorOutput == null)
            return;

        monitorOutput.texture = osRenderTexture;
        monitorOutput.raycastTarget = false;
        monitorOutput.color = Color.white;
        ApplyMonitorOutputMaterial();
    }

    private RawImage ResolveOrCreateOutputImage()
    {
        if (screenAnchor == null || osCanvas == null)
            return null;

        Transform existingCanvas = screenAnchor.Find(OutputCanvasName);
        if (existingCanvas != null)
        {
            RawImage existingImage = existingCanvas.GetComponentInChildren<RawImage>(true);
            if (existingImage != null)
                return existingImage;
        }

        RectTransform osRect = osCanvas.transform as RectTransform;
        if (osRect == null)
            return null;

        GameObject canvasObject = new GameObject(
            OutputCanvasName,
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(FixedAspectRatioExclusion));
        canvasObject.transform.SetParent(screenAnchor, false);
        canvasObject.layer = gameObject.layer;

        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
        CopyRectTransform(osRect, canvasRect);

        Canvas outputCanvas = canvasObject.GetComponent<Canvas>();
        outputCanvas.renderMode = RenderMode.WorldSpace;
        outputCanvas.worldCamera = mainCamera;
        outputCanvas.overrideSorting = false;

        CanvasScaler sourceScaler = osCanvas.GetComponent<CanvasScaler>();
        CanvasScaler outputScaler = canvasObject.GetComponent<CanvasScaler>();
        if (sourceScaler != null)
        {
            outputScaler.uiScaleMode = sourceScaler.uiScaleMode;
            outputScaler.referenceResolution = sourceScaler.referenceResolution;
            outputScaler.screenMatchMode = sourceScaler.screenMatchMode;
            outputScaler.matchWidthOrHeight = sourceScaler.matchWidthOrHeight;
            outputScaler.referencePixelsPerUnit = sourceScaler.referencePixelsPerUnit;
            outputScaler.dynamicPixelsPerUnit = sourceScaler.dynamicPixelsPerUnit;
        }

        GameObject imageObject = new GameObject(OutputImageName, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        imageObject.transform.SetParent(canvasObject.transform, false);
        imageObject.layer = canvasObject.layer;

        RectTransform imageRect = imageObject.GetComponent<RectTransform>();
        imageRect.anchorMin = Vector2.zero;
        imageRect.anchorMax = Vector2.one;
        imageRect.offsetMin = Vector2.zero;
        imageRect.offsetMax = Vector2.zero;
        imageRect.pivot = new Vector2(0.5f, 0.5f);

        return imageObject.GetComponent<RawImage>();
    }

    private static void CopyRectTransform(RectTransform source, RectTransform target)
    {
        target.localPosition = source.localPosition;
        target.localRotation = source.localRotation;
        target.localScale = source.localScale;
        target.anchorMin = source.anchorMin;
        target.anchorMax = source.anchorMax;
        target.anchoredPosition = source.anchoredPosition;
        target.sizeDelta = source.sizeDelta;
        target.pivot = source.pivot;
    }

    private Material ResolveMonitorMaterial()
    {
        if (monitorMaterialInstance != null)
            return monitorMaterialInstance;

        if (monitorCrtMaterialTemplate != null
            && monitorCrtMaterialTemplate.shader != null
            && monitorCrtMaterialTemplate.shader.isSupported)
        {
            monitorMaterialInstance = Instantiate(monitorCrtMaterialTemplate);
            monitorMaterialInstance.name = $"{monitorCrtMaterialTemplate.name} (Runtime)";
            return monitorMaterialInstance;
        }

        Shader shader = Shader.Find("Darkweb/UI/MonitorCRTDisplay");
        if (shader == null || !shader.isSupported)
        {
            WarnMissingCrtMaterial();
            return null;
        }

        monitorMaterialInstance = new Material(shader)
        {
            name = "MonitorCRTDisplay (Runtime)"
        };
        return monitorMaterialInstance;
    }

    private void ApplyCrtProfile(Material material, MonitorCRTProfileSO profile)
    {
        profile.ClampValues();
        material.SetFloat(ImpactId, profile.Impact);
        material.SetFloat(BrightnessId, profile.Brightness);
        material.SetFloat(RgbSplitEnabledId, profile.RgbSplitEnabled ? 1f : 0f);
        material.SetFloat(RgbSplitPixelsId, profile.RgbSplitPixels);
        material.SetFloat(RgbEdgeStartId, profile.RgbEdgeStart);
        material.SetFloat(RgbEdgeSoftnessId, profile.RgbEdgeSoftness);
        material.SetFloat(PhosphorEnabledId, profile.PhosphorEnabled ? 1f : 0f);
        material.SetFloat(PhosphorCenterStrengthId, profile.PhosphorCenterStrength);
        material.SetFloat(PhosphorEdgeStrengthId, profile.PhosphorEdgeStrength);
        material.SetFloat(PhosphorPixelSizeId, profile.PhosphorPixelSize);
        material.SetFloat(VignetteEnabledId, profile.VignetteEnabled ? 1f : 0f);
        material.SetFloat(VignetteStrengthId, profile.VignetteStrength);
        material.SetFloat(VignetteStartId, profile.VignetteStart);
        material.SetFloat(VignetteSoftnessId, profile.VignetteSoftness);
        material.SetFloat(VignetteRoundnessId, profile.VignetteRoundness);
        material.SetFloat(CurvatureEnabledId, profile.CurvatureEnabled ? 1f : 0f);
        material.SetFloat(CurvatureId, profile.Curvature);
        material.SetFloat(ScanlinesEnabledId, profile.ScanlinesEnabled ? 1f : 0f);
        material.SetFloat(ScanlineStrengthId, profile.ScanlineStrength);
        material.SetFloat(ScanlineSpacingId, profile.ScanlineSpacing);
        material.SetFloat(DynamicSignalEnabledId, profile.DynamicSignalEnabled ? 1f : 0f);
        material.SetFloat(DynamicSignalImpactId, profile.DynamicSignalImpact);
        material.SetFloat(NoiseEnabledId, profile.NoiseEnabled ? 1f : 0f);
        material.SetFloat(NoiseStrengthId, profile.NoiseStrength);
        material.SetFloat(NoiseFpsId, profile.NoiseFps);
        material.SetFloat(ScanlineDriftSpeedId, profile.ScanlineDriftSpeed);
        material.SetFloat(WaveEnabledId, profile.SyncWaveEnabled ? 1f : 0f);
        material.SetFloat(WaveWidthId, profile.WaveWidth);
        material.SetFloat(WaveStrengthPixelsId, profile.WaveStrengthPixels);
        material.SetFloat(WaveFrequencyId, profile.WaveFrequency);
        material.SetFloat(WaveRgbBoostPixelsId, profile.WaveRgbBoostPixels);
        material.SetFloat(GlitchEnabledId, profile.GlitchEnabled ? 1f : 0f);
        material.SetFloat(GlitchSliceHeightId, profile.GlitchSliceHeight);
        material.SetFloat(GlitchNoiseBoostId, profile.GlitchNoiseBoost);
        material.SetFloat(GlitchRgbBoostPixelsId, profile.GlitchRgbBoostPixels);

        if (!profile.DynamicSignalEnabled)
        {
            crtSignalScheduler.CancelActiveEvents();
            ApplyDynamicCrtProperties(material);
        }
    }

    private void WarnMissingCrtMaterial()
    {
        if (warnedMissingCrtMaterial)
            return;

        warnedMissingCrtMaterial = true;
        Debug.LogWarning(
            "Monitor CRT material or shader is missing/unsupported. The monitor will display the original image.",
            this);
    }

    private void WarnMissingCrtProfile()
    {
        if (warnedMissingCrtProfile)
            return;

        warnedMissingCrtProfile = true;
        Debug.LogWarning(
            "Monitor CRT is enabled without a profile. The monitor will display the original image.",
            this);
    }

    private void CaptureOriginalVolumeWeights()
    {
        originalVolumeWeights.Clear();

        if (globalVolumes == null)
            return;

        for (int i = 0; i < globalVolumes.Length; i++)
        {
            if (globalVolumes[i] != null)
                originalVolumeWeights.Add(new VolumeWeightSnapshot(globalVolumes[i], globalVolumes[i].weight));
        }
    }

    private void StartTransition(MonitorVisualState targetState, float duration)
    {
        StopTransition();

        if (!isActiveAndEnabled || duration <= MinTransitionDuration)
        {
            ApplyState(targetState);
            return;
        }

        transitionRoutine = StartCoroutine(TransitionRoutine(targetState, duration));
    }

    private IEnumerator TransitionRoutine(MonitorVisualState targetState, float duration)
    {
        MonitorVisualState start = currentState;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            ApplyState(MonitorVisualState.Lerp(start, targetState, t));
            yield return null;
        }

        ApplyState(targetState);
        transitionRoutine = null;
    }

    private void StopTransition()
    {
        if (transitionRoutine == null)
            return;

        StopCoroutine(transitionRoutine);
        transitionRoutine = null;
    }

    private void ApplyState(MonitorVisualState state)
    {
        currentState = state;

        if (globalVolumes != null)
        {
            for (int i = 0; i < globalVolumes.Length; i++)
            {
                if (globalVolumes[i] != null)
                    globalVolumes[i].weight = Mathf.Clamp01(state.GlobalVolumeWeight);
            }
        }

    }

    private void HandleSettingsApplied(SettingsWindowController.SettingsSnapshot settings)
    {
        screenEffectsEnabled = settings.screenEffects;
        ApplyState(currentState);
        ApplyMonitorOutputMaterial();
    }

    private void ApplyMonitorOutputMaterial()
    {
        if (monitorOutput == null)
            return;

        MonitorCRTProfileSO profile = GetActiveCrtProfile();
        if (!enableMonitorCrt || !AreScreenEffectsEnabled())
        {
            ResetCrtSignalScheduler();
            monitorOutput.material = null;
            return;
        }

        if (runtimeCrtBypass)
        {
            monitorOutput.material = null;
            return;
        }

        if (profile == null)
        {
            ResetCrtSignalScheduler();
            WarnMissingCrtProfile();
            monitorOutput.material = null;
            return;
        }

        if (!profile.EffectEnabled)
        {
            ResetCrtSignalScheduler();
            monitorOutput.material = null;
            return;
        }

        Material material = ResolveMonitorMaterial();
        if (material == null)
        {
            monitorOutput.material = null;
            return;
        }

        ApplyCrtProfile(material, profile);
        ApplySourceUvRect(material);
        EnsureCrtSignalScheduler(profile);
        ApplyDynamicCrtProperties(material);
        monitorOutput.material = material;
    }

    private void ApplySourceUvRect(Material material)
    {
        if (material == null || !material.HasProperty(SourceUvRectId))
            return;

        Rect rect = fullscreenCameraPresentation
            ? ResolveFullscreenContentRect()
            : new Rect(0f, 0f, 1f, 1f);
        material.SetVector(
            SourceUvRectId,
            new Vector4(rect.x, rect.y, rect.width, rect.height));
    }

    private void UpdateCrtSignal(float unscaledDeltaTime)
    {
        MonitorCRTProfileSO profile = GetActiveCrtProfile();
        if (!CanRunCrtSignal(profile))
            return;

        EnsureCrtSignalScheduler(profile);
        crtSignalTime += Mathf.Max(0f, unscaledDeltaTime);
        crtSignalScheduler.Update(profile, unscaledDeltaTime);
        ApplyDynamicCrtProperties(monitorMaterialInstance);
    }

    private bool CanRunCrtSignal(MonitorCRTProfileSO profile)
    {
        return isActiveAndEnabled
            && enableMonitorCrt
            && AreScreenEffectsEnabled()
            && !runtimeCrtBypass
            && profile != null
            && profile.EffectEnabled
            && profile.DynamicSignalEnabled
            && monitorOutput != null
            && monitorMaterialInstance != null
            && monitorOutput.material == monitorMaterialInstance;
    }

    private MonitorCRTProfileSO GetActiveCrtProfile()
    {
        return runtimeCrtProfile != null ? runtimeCrtProfile : monitorCrtProfile;
    }

    private bool AreScreenEffectsEnabled()
    {
        return screenEffectsEnabled || forceScreenEffectsEnabled;
    }

    private void EnsureCrtSignalScheduler(MonitorCRTProfileSO profile)
    {
        if (crtSignalInitialized && scheduledCrtProfile == profile)
            return;

        int seed = ResolveCrtSignalSeed(profile);
        scheduledCrtProfile = profile;
        crtSignalTime = 0f;
        crtSignalScheduler.RandomEventsEnabled = crtRandomEventsEnabled;
        crtSignalScheduler.Reset(profile, seed);
        crtSignalInitialized = true;
    }

    private int ResolveCrtSignalSeed(MonitorCRTProfileSO profile)
    {
        if (profile != null && profile.UseFixedSignalSeed)
            return profile.SignalSeed;

        long timeSeed = System.DateTime.UtcNow.Ticks;
        return unchecked((int)(timeSeed ^ (timeSeed >> 32) ^ GetInstanceID() ^ System.Environment.TickCount));
    }

    private void ResetCrtSignalScheduler()
    {
        crtSignalScheduler.CancelActiveEvents();
        crtSignalInitialized = false;
        scheduledCrtProfile = null;
        crtSignalTime = 0f;
        ApplyDynamicCrtProperties(monitorMaterialInstance);
    }

    private void ApplyDynamicCrtProperties(Material material)
    {
        if (material == null)
            return;

        material.SetFloat(CrtTimeId, crtSignalTime);
        material.SetFloat(WavePulseId, crtSignalScheduler.WavePulse);
        material.SetFloat(WavePositionId, crtSignalScheduler.WavePosition);
        material.SetFloat(GlitchPulseId, crtSignalScheduler.GlitchPulse);
        material.SetFloat(GlitchSeedId, crtSignalScheduler.GlitchSeed);
        material.SetFloat(GlitchFrameId, crtSignalScheduler.GlitchFrame);
        material.SetFloat(GlitchSliceCountId, crtSignalScheduler.GlitchSliceCount);
        material.SetFloat(GlitchShiftPixelsId, crtSignalScheduler.GlitchShiftPixels);
    }

    private MonitorVisualState CreateNormalState()
    {
        return new MonitorVisualState(normalPreset != null ? normalPreset.GlobalVolumeWeight : 1f);
    }

    private MonitorVisualState CreateFocusedState()
    {
        return new MonitorVisualState(focusedPreset != null ? focusedPreset.GlobalVolumeWeight : 0f);
    }

    private void RestoreOriginalVolumeWeights()
    {
        for (int i = 0; i < originalVolumeWeights.Count; i++)
        {
            VolumeWeightSnapshot snapshot = originalVolumeWeights[i];
            if (snapshot.Volume != null)
                snapshot.Volume.weight = snapshot.Weight;
        }
    }

    private void RestoreMainCameraMasks()
    {
        if (mainCamera != null && capturedMainCameraMask)
            mainCamera.cullingMask = originalMainCameraMask;

        capturedMainCameraMask = false;
    }

    private void ReleaseRenderTexture()
    {
        if (osRenderCamera != null)
            osRenderCamera.targetTexture = null;

        if (osRenderTexture == null)
            return;

        osRenderTexture.Release();
        Destroy(osRenderTexture);
        osRenderTexture = null;
    }

    private static void SetLayerRecursively(Transform root, int layer)
    {
        if (root == null || layer < 0)
            return;

        root.gameObject.layer = layer;

        for (int i = 0; i < root.childCount; i++)
            SetLayerRecursively(root.GetChild(i), layer);
    }

    private readonly struct VolumeWeightSnapshot
    {
        public VolumeWeightSnapshot(Volume volume, float weight)
        {
            Volume = volume;
            Weight = weight;
        }

        public Volume Volume { get; }
        public float Weight { get; }
    }

    private readonly struct MonitorVisualState
    {
        public MonitorVisualState(float globalVolumeWeight)
        {
            GlobalVolumeWeight = globalVolumeWeight;
        }

        public float GlobalVolumeWeight { get; }

        public static MonitorVisualState Lerp(MonitorVisualState from, MonitorVisualState to, float t)
        {
            return new MonitorVisualState(Mathf.Lerp(from.GlobalVolumeWeight, to.GlobalVolumeWeight, t));
        }
    }
}
