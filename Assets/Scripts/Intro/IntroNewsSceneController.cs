using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class IntroNewsSceneController : MonoBehaviour
{
    private const string CrtStaticLoopKey = "intro-news-crt-static";
    private const string CrtMumblingLoopKey = "intro-news-crt-mumbling";
    private const string CrtStaticHistoryKey = "intro-news-crt-static-history";
    private const string CrtMumblingHistoryKey = "intro-news-crt-mumbling-history";

    private static readonly int StaticStrengthId =
        Shader.PropertyToID("_StaticStrength");
    private static readonly int NoiseTimeId =
        Shader.PropertyToID("_NoiseTime");

    [Header("Flow")]
    [SerializeField] private string nextSceneName = "IntroSignatureScene";
    [SerializeField] private IntroNewsSequenceSO sequence;
    [SerializeField, Min(0.1f)]
    [Tooltip("Seconds Escape must be held to skip the news intro.")]
    private float escapeSkipHoldDuration = 1.25f;

    [Header("Skip To Game")]
    [SerializeField] private string playgroundSceneName = "OS";
    [SerializeField] private OSProgramDefinition skipIntroChatProgram;
    [SerializeField] private ChatScenarioSO skipIntroChatScenario;
    [SerializeField] private Color skipIntroBackgroundColor = Color.black;
    [SerializeField, Min(0f)] private float skipIntroAppearDelay;
    [SerializeField, Min(0f)] private float fallbackComputerIntroBlackHoldDuration = 0.2f;

    [Header("Source Render")]
    [SerializeField] private Camera sourceCamera;
    [SerializeField] private Image photoImage;
    [SerializeField] private RectTransform photoTransform;
    [SerializeField] private RawImage staticOverlay;
    [SerializeField] private Material staticMaterialTemplate;
    [SerializeField, Min(64)] private int renderTextureWidth = 1200;
    [SerializeField, Min(64)] private int renderTextureHeight = 900;

    [Header("CRT Audio")]
    [SerializeField] private GameObject soundEssentialsPrefab;
    [SerializeField, Min(0f)] private float crtStaticFadeDuration = 0.03f;
    [SerializeField, Min(0f)] private float crtMumblingFadeDuration = 0.12f;
    [SerializeField] private bool crtMumblingFilterEnabled = true;
    [SerializeField, Range(10f, 22000f)]
    private float crtMumblingHighPassCutoff = 350f;
    [SerializeField, Range(10f, 22000f)]
    private float crtMumblingLowPassCutoff = 1100f;
    [SerializeField, Range(0f, 1f)]
    private float crtMumblingDistortion = 0.25f;
    [SerializeField, Min(0f)] private float crtMumblingExcludedTailDuration = 3f;
    [Header("BGM")]
    [SerializeField, Min(0f)] private float introBgmFadeInDuration = 2f;
    [SerializeField, Min(0f)] private float introBgmFadeOutDuration = 2f;

    [Header("CRT Presentation")]
    [SerializeField] private IntroNewsCrtPresenter crtPresenter;
    [SerializeField] private RectTransform crtScreenRoot;
    [SerializeField] private CanvasGroup crtScreenCanvasGroup;
    [SerializeField] private RectTransform powerLine;
    [SerializeField] private CanvasGroup powerLineCanvasGroup;
    [SerializeField] private AnimationCurve powerCurve =
        AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    private readonly List<IntroNewsSlide> validSlides = new();
    private RenderTexture sourceRenderTexture;
    private Material staticMaterialInstance;
    private AspectRatioFitter photoAspectFitter;
    private Coroutine presentationRoutine;
    private Coroutine screenPushRoutine;
    private AsyncOperation nextSceneLoad;
    private bool isLoadingNextScene;
    private bool skipRequested;
    private bool bgmFadeOutStarted;
    private float escapeHeldDuration;
    private float screenPushScale = 1f;
    private float screenPowerScaleX = 1f;
    private float screenPowerScaleY = 1f;
    private float powerLineBaseScaleX = 1f;

    private void Awake()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        EnsureAudioRuntime();
        ResetCrtAudioRandomHistory();
        PreparePhotoLayout();
        PrepareRenderTexture();
        PrepareStaticMaterial();
        CollectValidSlides();
        ResetPresentation();
    }

    private void Start()
    {
        StartIntroBgm();
        presentationRoutine = StartCoroutine(PresentationSequence());
    }

    private void Update()
    {
        if (staticMaterialInstance != null)
            staticMaterialInstance.SetFloat(NoiseTimeId, Time.unscaledTime);

        HandleEscapeSkipInput();
    }

    private void HandleEscapeSkipInput()
    {
        if (skipRequested)
            return;

        if (!Input.GetKey(KeyCode.Escape))
        {
            escapeHeldDuration = 0f;
            return;
        }

        escapeHeldDuration += Time.unscaledDeltaTime;
        if (escapeHeldDuration < Mathf.Max(0.1f, escapeSkipHoldDuration))
            return;

        SkipNewsIntro();
    }

    private void SkipNewsIntro()
    {
        skipRequested = true;
        escapeHeldDuration = 0f;
        StopCrtStaticSound(immediate: true);
        StopCrtMumblingSound(immediate: true);
        ResetCrtAudioRandomHistory();
        BeginIntroBgmFadeOut();

        if (presentationRoutine != null)
        {
            StopCoroutine(presentationRoutine);
            presentationRoutine = null;
        }

        FinishScreenPush();
        if (!IntroSceneController.TrySkipAllIntroToPlayground(
                playgroundSceneName,
                fallbackComputerIntroBlackHoldDuration,
                skipIntroChatProgram,
                skipIntroChatScenario,
                skipIntroBackgroundColor,
                skipIntroAppearDelay,
                this))
        {
            skipRequested = false;
        }
    }

    private void OnDestroy()
    {
        StopCrtStaticSound(immediate: true);
        StopCrtMumblingSound(immediate: true);
        ResetCrtAudioRandomHistory();
        if (!bgmFadeOutStarted)
            BeginIntroBgmFadeOut();

        if (sourceCamera != null
            && sourceCamera.targetTexture == sourceRenderTexture)
        {
            sourceCamera.targetTexture = null;
        }

        if (crtPresenter != null)
            crtPresenter.SetOutputTexture(null);

        if (sourceRenderTexture != null)
        {
            if (sourceRenderTexture.IsCreated())
                sourceRenderTexture.Release();
            Destroy(sourceRenderTexture);
        }

        if (staticOverlay != null
            && staticOverlay.material == staticMaterialInstance)
        {
            staticOverlay.material = null;
        }

        if (staticMaterialInstance != null)
            Destroy(staticMaterialInstance);
    }

    private IEnumerator PresentationSequence()
    {
        float initialBlack = sequence != null
            ? sequence.InitialBlackDuration
            : 0.35f;
        yield return WaitRealtime(initialBlack);

        if (validSlides.Count == 0)
        {
            Debug.LogWarning(
                "Intro news sequence contains no valid image slides. "
                + "Continuing to the signature scene.",
                this);
            BeginLoadingNextScene();
            BeginIntroBgmFadeOut();
            yield return WaitRealtime(
                sequence != null ? sequence.FinalBlackDuration : 1.5f);
            yield return ActivateNextSceneWhenReady();
            yield break;
        }

        ApplySlide(validSlides[0]);
        StartScreenPush();
        yield return RunPowerOn();

        for (int index = 0; index < validSlides.Count; index++)
        {
            IntroNewsSlide slide = validSlides[index];
            if (index > 0)
                ApplySlide(slide);

            yield return HoldSlide(slide);

            bool hasNext = index + 1 < validSlides.Count;
            if (hasNext)
                yield return RunStaticTransition(validSlides[index + 1]);
        }

        BeginIntroBgmFadeOut();
        yield return RunFinalStatic();
        FinishScreenPush();
        BeginLoadingNextScene();
        yield return RunPowerOff();
        yield return WaitRealtime(
            sequence != null ? sequence.FinalBlackDuration : 1.5f);
        yield return ActivateNextSceneWhenReady();
    }

    private void PrepareRenderTexture()
    {
        int width = Mathf.Max(64, renderTextureWidth);
        int height = Mathf.Max(64, renderTextureHeight);
        sourceRenderTexture = new RenderTexture(
            width,
            height,
            24,
            RenderTextureFormat.ARGB32)
        {
            name = "IntroNewsSource (Runtime)",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            useMipMap = false,
            autoGenerateMips = false
        };
        sourceRenderTexture.Create();

        if (sourceCamera != null)
            sourceCamera.targetTexture = sourceRenderTexture;

        if (crtPresenter != null)
            crtPresenter.SetOutputTexture(sourceRenderTexture);
    }

    private void PrepareStaticMaterial()
    {
        if (staticOverlay == null)
            return;

        staticOverlay.texture = Texture2D.whiteTexture;
        if (staticMaterialTemplate != null)
        {
            staticMaterialInstance = Instantiate(staticMaterialTemplate);
        }
        else
        {
            Shader shader = Shader.Find("Darkweb/Intro/NewsStatic");
            if (shader != null && shader.isSupported)
                staticMaterialInstance = new Material(shader);
        }

        if (staticMaterialInstance == null)
            return;

        staticMaterialInstance.name = "IntroNewsStatic (Runtime)";
        staticOverlay.material = staticMaterialInstance;
    }

    private void CollectValidSlides()
    {
        validSlides.Clear();
        if (sequence == null || sequence.Slides == null)
            return;

        for (int index = 0; index < sequence.Slides.Count; index++)
        {
            IntroNewsSlide slide = sequence.Slides[index];
            if (slide == null || slide.Image == null)
            {
                Debug.LogWarning(
                    $"Skipping empty intro news slide at index {index}.",
                    sequence);
                continue;
            }

            validSlides.Add(slide);
        }
    }

    private void ResetPresentation()
    {
        if (photoImage != null)
        {
            photoImage.sprite = null;
            photoImage.enabled = false;
            // Aspect is maintained by EnvelopeParent while overflow is
            // cropped by PhotoViewport's RectMask2D.
            photoImage.preserveAspect = false;
        }

        if (photoTransform != null)
            photoTransform.localScale = Vector3.one;

        screenPushScale = sequence != null
            ? sequence.ScreenPushStart
            : 1f;

        SetStaticStrength(0f);

        SetScreenScale(0.01f, 0.008f);
        if (crtScreenCanvasGroup != null)
            crtScreenCanvasGroup.alpha = 0f;

        if (powerLine != null)
        {
            powerLine.gameObject.SetActive(false);
            powerLine.localScale = new Vector3(0.01f, 1f, 1f);
        }
        if (powerLineCanvasGroup != null)
            powerLineCanvasGroup.alpha = 0f;
    }

    private void ApplySlide(IntroNewsSlide slide)
    {
        if (photoImage == null || slide == null || slide.Image == null)
            return;

        photoImage.sprite = slide.Image;
        photoImage.preserveAspect = false;
        if (photoAspectFitter != null)
        {
            Rect spriteRect = slide.Image.rect;
            photoAspectFitter.aspectRatio = spriteRect.height > 0f
                ? spriteRect.width / spriteRect.height
                : 4f / 3f;
        }
        photoImage.enabled = true;

        if (photoTransform != null)
            photoTransform.localScale = Vector3.one;
    }

    private void PreparePhotoLayout()
    {
        if (photoImage == null)
            return;

        photoAspectFitter = photoImage.GetComponent<AspectRatioFitter>();
        if (photoAspectFitter == null)
            photoAspectFitter = photoImage.gameObject.AddComponent<AspectRatioFitter>();

        // Equivalent to object-fit: cover: fill the 4:3 CRT without
        // distorting the photo, cropping only the axis that overflows.
        photoAspectFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        photoAspectFitter.aspectRatio = 4f / 3f;
        photoImage.preserveAspect = false;
    }

    private IEnumerator HoldSlide(IntroNewsSlide slide)
    {
        float duration = sequence != null
            ? sequence.ResolveHoldDuration(slide)
            : 3f;
        StartCrtMumblingSound(duration);
        yield return WaitRealtime(duration);
        StopCrtMumblingSound();
    }

    private void StartScreenPush()
    {
        if (screenPushRoutine != null)
            StopCoroutine(screenPushRoutine);

        float startScale = sequence != null
            ? sequence.ScreenPushStart
            : 1f;
        SetScreenPushScale(startScale);

        float duration = ResolveScreenPushDuration();
        if (duration <= 0f)
        {
            FinishScreenPush();
            return;
        }

        screenPushRoutine = StartCoroutine(RunScreenPush(duration));
    }

    private IEnumerator RunScreenPush(float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            float scale = sequence != null
                ? sequence.EvaluateScreenPush(progress)
                : Mathf.Lerp(
                    1f,
                    1.07f,
                    Mathf.SmoothStep(0f, 1f, progress));
            SetScreenPushScale(scale);
            yield return null;
        }

        SetScreenPushScale(sequence != null ? sequence.ScreenPushEnd : 1.07f);
        screenPushRoutine = null;
    }

    private float ResolveScreenPushDuration()
    {
        float duration = 0f;
        for (int index = 0; index < validSlides.Count; index++)
        {
            duration += sequence != null
                ? sequence.ResolveHoldDuration(validSlides[index])
                : 3f;
        }

        float transitionDuration = sequence != null
            ? sequence.StaticTransitionDuration
            : 0.35f;
        int betweenSlideTransitionCount = Mathf.Max(0, validSlides.Count - 1);
        duration += transitionDuration * betweenSlideTransitionCount;
        duration += sequence != null
            ? sequence.FinalStaticDuration
            : 0.35f;
        duration += sequence != null ? sequence.PowerOnDuration : 0.45f;
        return Mathf.Max(0f, duration);
    }

    private void FinishScreenPush()
    {
        if (screenPushRoutine != null)
        {
            StopCoroutine(screenPushRoutine);
            screenPushRoutine = null;
        }

        SetScreenPushScale(sequence != null ? sequence.ScreenPushEnd : 1.07f);
    }

    private void SetScreenPushScale(float scale)
    {
        screenPushScale = Mathf.Max(0.01f, scale);
        ApplyCombinedScreenScale();
        ApplyPowerLineScale();
    }

    private IEnumerator RunStaticTransition(IntroNewsSlide nextSlide)
    {
        float duration = sequence != null
            ? sequence.StaticTransitionDuration
            : 0.35f;
        StartCrtStaticSound(duration);
        ResolveStaticDurations(
            duration,
            out float attackDuration,
            out float holdDuration,
            out float releaseDuration);

        yield return AnimateStatic(0f, 1f, attackDuration);
        ApplySlide(nextSlide);
        yield return WaitRealtime(holdDuration);
        yield return AnimateStatic(1f, 0f, releaseDuration);
        StopCrtStaticSound();
    }

    private IEnumerator RunFinalStatic()
    {
        float duration = sequence != null
            ? sequence.FinalStaticDuration
            : 0.35f;
        float powerOffDuration = sequence != null
            ? sequence.PowerOffDuration
            : 0.35f;
        StartCrtStaticSound(duration + powerOffDuration);
        ResolveStaticDurations(
            duration,
            out float attackDuration,
            out float holdDuration,
            out float releaseDuration);

        yield return AnimateStatic(0f, 1f, attackDuration);
        yield return WaitRealtime(holdDuration + releaseDuration);
        SetStaticStrength(1f);
    }

    private void ResolveStaticDurations(
        float totalDuration,
        out float attackDuration,
        out float holdDuration,
        out float releaseDuration)
    {
        float total = Mathf.Max(0f, totalDuration);
        float attackRatio = sequence != null
            ? sequence.StaticAttackRatio
            : 0.25f;
        float holdRatio = sequence != null
            ? sequence.StaticHoldRatio
            : 0.5f;
        attackDuration = total * attackRatio;
        holdDuration = total * holdRatio;
        releaseDuration = Mathf.Max(0f, total - attackDuration - holdDuration);
    }

    private IEnumerator AnimateStatic(float from, float to, float duration)
    {
        if (duration <= 0f)
        {
            SetStaticStrength(to);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            SetStaticStrength(Mathf.Lerp(from, to, progress));
            yield return null;
        }

        SetStaticStrength(to);
    }

    private void SetStaticStrength(float strength)
    {
        float value = Mathf.Clamp01(strength);
        if (staticOverlay != null)
        {
            Color color = staticOverlay.color;
            color.a = value;
            staticOverlay.color = color;
            staticOverlay.enabled = value > 0.001f;
        }

        if (staticMaterialInstance != null)
            staticMaterialInstance.SetFloat(StaticStrengthId, value);
    }

    private IEnumerator RunPowerOn()
    {
        float duration = sequence != null ? sequence.PowerOnDuration : 0.45f;
        if (crtScreenCanvasGroup != null)
            crtScreenCanvasGroup.alpha = 1f;
        SetScreenScale(1f, 1f);
        HidePowerLine();
        SetStaticStrength(1f);
        StartCrtStaticSound(duration);
        yield return AnimateStatic(1f, 0f, duration);
        StopCrtStaticSound();
    }

    private IEnumerator RunPowerOff()
    {
        float duration = sequence != null ? sequence.PowerOffDuration : 0.35f;
        SetScreenScale(1f, 1f);
        HidePowerLine();
        SetStaticStrength(1f);
        yield return WaitRealtime(duration);
        FinishPowerOff();
    }

    private void FinishPowerOff()
    {
        SetScreenScale(0.01f, 0.008f);
        if (crtScreenCanvasGroup != null)
            crtScreenCanvasGroup.alpha = 0f;
        SetStaticStrength(0f);
        StopCrtStaticSound();
        HidePowerLine();
    }

    private void EnsureAudioRuntime()
    {
        if (SoundManager.Instance == null && soundEssentialsPrefab != null)
            Instantiate(soundEssentialsPrefab);

        if (FindFirstObjectByType<AudioListener>() != null)
            return;

        Camera listenerCamera = Camera.main;
        if (listenerCamera != null)
            listenerCamera.gameObject.AddComponent<AudioListener>();
    }

    private void StartCrtStaticSound(float expectedDuration)
    {
        SoundManager.Instance?.StartSfxLoop(
            CrtStaticLoopKey,
            SoundIds.CrtTransition,
            crtStaticFadeDuration,
            randomizeStartTime: true,
            requiredPlaybackDuration: expectedDuration + crtStaticFadeDuration,
            randomHistoryKey: CrtStaticHistoryKey);
    }

    private void StopCrtStaticSound(bool immediate = false)
    {
        SoundManager.Instance?.StopSfxLoop(
            CrtStaticLoopKey,
            immediate ? 0f : crtStaticFadeDuration);
    }

    private void StartCrtMumblingSound(float expectedDuration)
    {
        SoundManager soundManager = SoundManager.Instance;
        if (soundManager == null)
            return;

        soundManager.StartSfxLoop(
            CrtMumblingLoopKey,
            SoundIds.CrtMumbling,
            crtMumblingFadeDuration,
            randomizeStartTime: true,
            requiredPlaybackDuration: expectedDuration + crtMumblingFadeDuration,
            excludedTailDuration: crtMumblingExcludedTailDuration,
            randomHistoryKey: CrtMumblingHistoryKey);
        soundManager.ConfigureSfxLoopFilters(
            CrtMumblingLoopKey,
            crtMumblingFilterEnabled,
            crtMumblingHighPassCutoff,
            crtMumblingLowPassCutoff,
            crtMumblingDistortion);
    }

    private void StopCrtMumblingSound(bool immediate = false)
    {
        SoundManager.Instance?.StopSfxLoop(
            CrtMumblingLoopKey,
            immediate ? 0f : crtMumblingFadeDuration);
    }

    private void ResetCrtAudioRandomHistory()
    {
        SoundManager soundManager = SoundManager.Instance;
        soundManager?.ResetSfxRandomHistory(CrtStaticHistoryKey);
        soundManager?.ResetSfxRandomHistory(CrtMumblingHistoryKey);
    }

    private void StartIntroBgm()
    {
        bgmFadeOutStarted = false;
        SoundManager.Instance?.PlayBgmWithFade(
            SoundIds.BgmIntroEpilogue,
            introBgmFadeInDuration,
            loop: true);
    }

    private void BeginIntroBgmFadeOut()
    {
        if (bgmFadeOutStarted)
            return;

        bgmFadeOutStarted = true;
        SoundManager.Instance?.FadeOutBgm(introBgmFadeOutDuration);
    }

    private void SetScreenScale(float x, float y)
    {
        screenPowerScaleX = x;
        screenPowerScaleY = y;
        ApplyCombinedScreenScale();
    }

    private void SetPowerLineScale(float x)
    {
        powerLineBaseScaleX = x;
        ApplyPowerLineScale();
    }

    private void ApplyCombinedScreenScale()
    {
        if (crtScreenRoot == null)
            return;

        crtScreenRoot.localScale = new Vector3(
            screenPowerScaleX * screenPushScale,
            screenPowerScaleY * screenPushScale,
            1f);
    }

    private void ApplyPowerLineScale()
    {
        if (powerLine != null)
        {
            powerLine.localScale = new Vector3(
                powerLineBaseScaleX * screenPushScale,
                1f,
                1f);
        }
    }

    private void HidePowerLine()
    {
        if (powerLineCanvasGroup != null)
            powerLineCanvasGroup.alpha = 0f;
        if (powerLine != null)
            powerLine.gameObject.SetActive(false);
    }

    private float EvaluatePowerCurve(float progress)
    {
        float normalized = Mathf.Clamp01(progress);
        return powerCurve != null && powerCurve.length > 0
            ? powerCurve.Evaluate(normalized)
            : Mathf.SmoothStep(0f, 1f, normalized);
    }

    private void BeginLoadingNextScene()
    {
        if (isLoadingNextScene)
            return;

        if (string.IsNullOrWhiteSpace(nextSceneName)
            || !Application.CanStreamedLevelBeLoaded(nextSceneName))
        {
            Debug.LogError(
                $"Intro news cannot load scene '{nextSceneName}'.",
                this);
            return;
        }

        isLoadingNextScene = true;
        nextSceneLoad = SceneManager.LoadSceneAsync(nextSceneName);
        if (nextSceneLoad != null)
        {
            nextSceneLoad.allowSceneActivation = false;
        }
        else
        {
            isLoadingNextScene = false;
        }
    }

    private IEnumerator ActivateNextSceneWhenReady()
    {
        if (nextSceneLoad == null)
            yield break;

        while (nextSceneLoad.progress < 0.9f)
            yield return null;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        nextSceneLoad.allowSceneActivation = true;
    }

    private static IEnumerator WaitRealtime(float duration)
    {
        float elapsed = 0f;
        float target = Mathf.Max(0f, duration);
        while (elapsed < target)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }
}
