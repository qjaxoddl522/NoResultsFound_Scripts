using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class StandaloneOSCrtPresentation : MonoBehaviour
{
    private const int BlackoutSortingOrder = 30000;

    [SerializeField] private Canvas targetCanvas;
    [SerializeField] private Camera targetCamera;
    [SerializeField] private MonitorCRTProfileSO crtProfile;
    [SerializeField] private Material crtMaterialTemplate;
    [SerializeField] private int rendererIndex;
    [SerializeField] private bool forceScreenEffects;
    [SerializeField] private bool startEnabled = true;

    [Header("Startup Blackout")]
    [SerializeField] private bool startupBlackoutEnabled = true;
    [SerializeField, Min(0f)] private float blackoutHoldDuration;
    [SerializeField, Min(0f)] private float blackoutFadeDuration = 3f;
    [SerializeField, Min(0f)] private float saveLoadBlackoutFadeDuration = 0.2f;
    [SerializeField] private Color blackoutColor = Color.black;

    private MonitorVisualTransitionController presenter;
    private Canvas blackoutCanvas;
    private CanvasGroup blackoutCanvasGroup;

    public bool IsEffectEnabled { get; private set; }
    public Canvas TargetCanvas => targetCanvas;

    private IEnumerator Start()
    {
        if (!startEnabled || !SetEffectEnabled(true))
            yield break;

        if (!startupBlackoutEnabled)
            yield break;

        if (PlaygroundComputerIntroController.IsIntroActive)
            yield break;

        CreateBlackoutOverlay();
        if (presenter != null && blackoutCanvas != null)
        {
            presenter.TryConfigureFullscreenCanvas(
                blackoutCanvas,
                BlackoutSortingOrder);
        }

        // Keep the first rendered frame fully black while the CRT render path
        // finishes configuring its camera and output texture.
        yield return null;

        if (blackoutHoldDuration > 0f)
            yield return new WaitForSecondsRealtime(blackoutHoldDuration);

        bool isSaveLoad =
            PlaygroundStartupRequest.IsComputerIntroRequested
            && PlaygroundStartupRequest.ComputerIntroWaitsForSaveLoad;
        float fadeDuration = isSaveLoad
            ? saveLoadBlackoutFadeDuration
            : blackoutFadeDuration;
        yield return FadeOutBlackout(fadeDuration);
        DestroyBlackoutOverlay();
    }

    public bool ToggleEffect()
    {
        return SetEffectEnabled(!IsEffectEnabled);
    }

    public bool SetEffectEnabled(bool enabled)
    {
        if (presenter == null && !TryCreatePresenter())
            return false;

        presenter.SetRuntimeCrtBypass(!enabled);
        IsEffectEnabled = enabled;
        return true;
    }

    public bool TryConfigureFullscreenCanvas(Canvas canvas, int sortingOrder)
    {
        return canvas != null
            && (presenter != null || TryCreatePresenter())
            && presenter.TryConfigureFullscreenCanvas(canvas, sortingOrder);
    }

    public bool TryPromoteTransitionCanvas(
        Canvas canvas,
        int sortingOrder,
        out MonitorVisualTransitionController transitionPresenter)
    {
        transitionPresenter = null;
        if (canvas == null
            || (presenter == null && !TryCreatePresenter())
            || !presenter.TryConfigureFullscreenCanvas(canvas, sortingOrder)
            || !presenter.PromoteFullscreenPresentationAcrossSceneLoad())
        {
            return false;
        }

        transitionPresenter = presenter;
        return true;
    }

    private bool TryCreatePresenter()
    {
        if (targetCanvas == null
            || targetCamera == null
            || crtProfile == null
            || crtMaterialTemplate == null)
        {
            Debug.LogWarning(
                $"{nameof(StandaloneOSCrtPresentation)} references are incomplete.",
                this);
            return false;
        }

        GameObject presenterObject = new GameObject("OS CRT Presentation");
        presenterObject.SetActive(false);
        Scene targetScene = gameObject.scene;
        if (targetScene.IsValid())
            SceneManager.MoveGameObjectToScene(presenterObject, targetScene);

        MonitorVisualTransitionController candidate =
            presenterObject.AddComponent<MonitorVisualTransitionController>();
        bool configured = candidate.ConfigureFullscreenCrtPresentation(
            targetCanvas,
            targetCamera,
            crtProfile,
            crtMaterialTemplate,
            rendererIndex,
            forceScreenEffects);

        presenterObject.SetActive(true);
        if (!configured
            || !candidate.TryUseFullscreenCameraPresentation(targetCanvas))
        {
            Destroy(presenterObject);
            Debug.LogWarning(
                $"{nameof(StandaloneOSCrtPresentation)} could not initialize the OS CRT presentation.",
                this);
            return false;
        }

        presenter = candidate;
        return true;
    }

    private void CreateBlackoutOverlay()
    {
        GameObject canvasObject = new GameObject(
            "OS Startup Blackout",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster),
            typeof(CanvasGroup));
        canvasObject.transform.SetParent(transform, false);

        blackoutCanvas = canvasObject.GetComponent<Canvas>();
        blackoutCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        blackoutCanvas.overrideSorting = true;
        blackoutCanvas.sortingOrder = BlackoutSortingOrder;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        FixedAspectRatioRuntime.ConfigureOverlayCanvas(blackoutCanvas);

        blackoutCanvasGroup = canvasObject.GetComponent<CanvasGroup>();
        blackoutCanvasGroup.alpha = 1f;
        blackoutCanvasGroup.interactable = true;
        blackoutCanvasGroup.blocksRaycasts = true;

        GameObject backgroundObject = new GameObject(
            "BlackBackground",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        backgroundObject.transform.SetParent(canvasObject.transform, false);

        Image background = backgroundObject.GetComponent<Image>();
        background.color = blackoutColor;
        background.raycastTarget = true;

        RectTransform rect = background.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private IEnumerator FadeOutBlackout(float duration)
    {
        if (blackoutCanvasGroup == null)
            yield break;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = duration <= 0f
                ? 1f
                : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            blackoutCanvasGroup.alpha = 1f - t;
            yield return null;
        }

        blackoutCanvasGroup.alpha = 0f;
        blackoutCanvasGroup.interactable = false;
        blackoutCanvasGroup.blocksRaycasts = false;
    }

    private void DestroyBlackoutOverlay()
    {
        if (blackoutCanvas != null)
            Destroy(blackoutCanvas.gameObject);

        blackoutCanvas = null;
        blackoutCanvasGroup = null;
    }
}
