using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public sealed class SettingsOverlayTransitionController : MonoBehaviour
{
    private const string OverlayObjectName = "SettingsGlitchOverlay";
    private const string SnapshotObjectName = "SettingsWindowSnapshot";
    private const string OverlayShaderResourcePath = "SettingsGlitchOverlay";
    private const string OverlayShaderName = "UI/SettingsGlitchOverlay";

    private static readonly int ProgressId = Shader.PropertyToID("_Progress");
    private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
    private static readonly int BlockScaleId = Shader.PropertyToID("_BlockScale");
    private static readonly int LineDensityId = Shader.PropertyToID("_LineDensity");
    private static readonly int RevealDirectionId = Shader.PropertyToID("_RevealDirection");
    private static readonly int TintId = Shader.PropertyToID("_Tint");
    private static readonly int ObscureColorId = Shader.PropertyToID("_ObscureColor");
    private static readonly int ObscureStrengthId = Shader.PropertyToID("_ObscureStrength");
    private static readonly int UseSnapshotId = Shader.PropertyToID("_UseSnapshot");
    private static readonly int SeedId = Shader.PropertyToID("_Seed");

    [Header("Targets")]
    [SerializeField] private RectTransform targetRoot;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private Material overlayMaterial;

    [Header("Timing")]
    [SerializeField, Min(0.01f)] private float openDuration = 0.22f;

    [Header("Motion")]
    [SerializeField, Min(0f)] private float openShakePixels = 4f;

    [Header("Open Glitch")]
    [FormerlySerializedAs("intensity")]
    [SerializeField, Range(0f, 2f)] private float openIntensity = 1f;
    [FormerlySerializedAs("blockScale")]
    [SerializeField, Min(1f)] private float openBlockScale = 26f;
    [FormerlySerializedAs("lineDensity")]
    [SerializeField, Min(1f)] private float openLineDensity = 95f;
    [FormerlySerializedAs("tint")]
    [SerializeField] private Color openTint = new Color(0.22f, 1f, 0.72f, 0.72f);

    [Header("Close")]
    [FormerlySerializedAs("cancelCloseDuration")]
    [SerializeField, Min(0.01f)] private float closeDuration = 0.55f;
    [FormerlySerializedAs("cancelCloseShakePixels")]
    [SerializeField, Min(0f)] private float closeShakePixels = 7f;
    [FormerlySerializedAs("cancelCloseIntensity")]
    [SerializeField, Range(0f, 2f)] private float closeIntensity = 1.25f;
    [FormerlySerializedAs("cancelCloseBlockScale")]
    [SerializeField, Min(1f)] private float closeBlockScale = 26f;
    [FormerlySerializedAs("cancelCloseLineDensity")]
    [SerializeField, Min(1f)] private float closeLineDensity = 110f;
    [FormerlySerializedAs("cancelCloseTint")]
    [SerializeField] private Color closeTint = new Color(0.28f, 1f, 0.55f, 0.82f);
    [FormerlySerializedAs("cancelCloseObscureColor")]
    [SerializeField] private Color closeObscureColor = new Color(0.018f, 0.024f, 0.03f, 0.96f);
    [FormerlySerializedAs("cancelCloseObscureStrength")]
    [SerializeField, Range(0f, 1f)] private float closeObscureStrength = 0.94f;

    private Image overlayImage;
    private RawImage snapshotImage;
    private Material runtimeMaterial;
    private Coroutine transitionRoutine;
    private RenderTexture snapshotTexture;
    private Vector2 defaultAnchoredPosition;
    private Vector2 snapshotDefaultAnchoredPosition;
    private bool hasDefaultAnchoredPosition;

    private void Awake()
    {
        ResolveReferences();
        CaptureDefaultPosition();
        HideTransitionVisuals();
    }

    private void OnDisable()
    {
        StopTransition();
        RestorePosition();
        HideTransitionVisuals();
        ReleaseSnapshotTexture();
    }

    private void OnDestroy()
    {
        ReleaseSnapshotTexture();

        if (runtimeMaterial != null)
            Destroy(runtimeMaterial);
    }

    public void PlayOpen()
    {
        ResolveReferences();
        CaptureDefaultPosition();

        if (!gameObject.activeInHierarchy)
        {
            SetVisibleInstant(true);
            return;
        }

        StopTransition();
        RestorePosition();
        HideSnapshot();
        transitionRoutine = StartCoroutine(PlayOpenTransition());
    }

    public void PlayClose(Action completed)
    {
        ResolveReferences();
        CaptureDefaultPosition();

        if (!gameObject.activeInHierarchy)
        {
            SetVisibleInstant(false);
            completed?.Invoke();
            return;
        }

        StopTransition();
        HideOverlay();
        transitionRoutine = StartCoroutine(PlayCloseTransition(completed));
    }

    public void SetVisibleInstant(bool visible)
    {
        ResolveReferences();
        StopTransition();
        RestorePosition();
        HideTransitionVisuals();
        ReleaseSnapshotTexture();

        if (canvasGroup == null)
            return;

        canvasGroup.alpha = visible ? 1f : 0f;
        SetInteraction(visible);
    }

    private IEnumerator PlayOpenTransition()
    {
        EnsureOverlay();
        SetInteraction(false);

        float duration = Mathf.Max(0.01f, openDuration);
        float elapsed = 0f;
        float seed = Time.unscaledTime * 37.31f + GetInstanceID() * 0.013f;

        if (canvasGroup != null)
            canvasGroup.alpha = 0f;

        if (overlayImage != null)
            overlayImage.gameObject.SetActive(true);

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            float easedProgress = Smooth01(progress);

            UpdateCanvasAlpha(true, easedProgress);
            UpdateTransitionMaterial(true, progress, seed);
            UpdateShake(targetRoot, true, progress, seed);

            yield return null;
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            SetInteraction(true);
        }

        RestorePosition();
        HideOverlay();

        transitionRoutine = null;
    }

    private IEnumerator PlayCloseTransition(Action completed)
    {
        SetInteraction(false);

        if (canvasGroup != null)
            canvasGroup.alpha = 1f;

        yield return new WaitForEndOfFrame();

        bool captured = CaptureSnapshotToRenderTexture();
        if (!captured)
        {
            if (canvasGroup != null)
                canvasGroup.alpha = 0f;

            RestorePosition();
            HideTransitionVisuals();
            transitionRoutine = null;
            completed?.Invoke();
            yield break;
        }

        float duration = Mathf.Max(0.01f, closeDuration);
        float elapsed = 0f;
        float seed = Time.unscaledTime * 37.31f + GetInstanceID() * 0.013f;

        if (canvasGroup != null)
            canvasGroup.alpha = 0f;

        if (snapshotImage != null)
        {
            snapshotImage.texture = snapshotTexture;
            snapshotImage.material = GetRuntimeMaterial();
            snapshotImage.gameObject.SetActive(true);
            snapshotImage.transform.SetAsLastSibling();
        }

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);

            UpdateTransitionMaterial(false, progress, seed);
            UpdateShake(snapshotImage != null ? snapshotImage.rectTransform : null, false, progress, seed);

            yield return null;
        }

        if (canvasGroup != null)
            canvasGroup.alpha = 0f;

        RestorePosition();
        HideTransitionVisuals();
        ReleaseSnapshotTexture();

        transitionRoutine = null;
        completed?.Invoke();
    }

    private void ResolveReferences()
    {
        if (targetRoot == null)
            targetRoot = transform as RectTransform;

        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();

        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();
    }

    private void EnsureOverlay()
    {
        if (overlayImage != null)
        {
            overlayImage.transform.SetAsLastSibling();
            overlayImage.material = GetRuntimeMaterial();
            return;
        }

        if (targetRoot == null)
            return;

        Transform existing = targetRoot.Find(OverlayObjectName);
        if (existing != null)
            overlayImage = existing.GetComponent<Image>();

        if (overlayImage == null)
        {
            GameObject overlayObject = new GameObject(OverlayObjectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            overlayObject.transform.SetParent(targetRoot, false);
            overlayImage = overlayObject.GetComponent<Image>();
        }

        RectTransform overlayRect = overlayImage.transform as RectTransform;
        if (overlayRect != null)
        {
            overlayRect.anchorMin = Vector2.zero;
            overlayRect.anchorMax = Vector2.one;
            overlayRect.offsetMin = Vector2.zero;
            overlayRect.offsetMax = Vector2.zero;
            overlayRect.pivot = new Vector2(0.5f, 0.5f);
            overlayRect.localRotation = Quaternion.identity;
            overlayRect.localScale = Vector3.one;
        }

        overlayImage.name = OverlayObjectName;
        overlayImage.raycastTarget = false;
        overlayImage.color = Color.white;
        overlayImage.material = GetRuntimeMaterial();
        overlayImage.transform.SetAsLastSibling();
        overlayImage.gameObject.SetActive(false);
    }

    private void EnsureSnapshotImage()
    {
        if (snapshotImage != null)
        {
            CopyTargetRectToSnapshot();
            return;
        }

        if (targetRoot == null || targetRoot.parent == null)
            return;

        Transform existing = targetRoot.parent.Find(SnapshotObjectName);
        if (existing != null)
            snapshotImage = existing.GetComponent<RawImage>();

        if (snapshotImage == null)
        {
            GameObject snapshotObject = new GameObject(SnapshotObjectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            snapshotObject.transform.SetParent(targetRoot.parent, false);
            snapshotImage = snapshotObject.GetComponent<RawImage>();
        }

        snapshotImage.name = SnapshotObjectName;
        snapshotImage.raycastTarget = false;
        snapshotImage.color = Color.white;
        snapshotImage.material = GetRuntimeMaterial();
        snapshotImage.gameObject.SetActive(false);
        CopyTargetRectToSnapshot();
    }

    private void CopyTargetRectToSnapshot()
    {
        if (targetRoot == null || snapshotImage == null)
            return;

        RectTransform snapshotRect = snapshotImage.rectTransform;
        snapshotRect.anchorMin = targetRoot.anchorMin;
        snapshotRect.anchorMax = targetRoot.anchorMax;
        snapshotRect.anchoredPosition = targetRoot.anchoredPosition;
        snapshotRect.sizeDelta = targetRoot.sizeDelta;
        snapshotRect.pivot = targetRoot.pivot;
        snapshotRect.localRotation = targetRoot.localRotation;
        snapshotRect.localScale = targetRoot.localScale;

        snapshotDefaultAnchoredPosition = snapshotRect.anchoredPosition;
    }

    private Material GetRuntimeMaterial()
    {
        if (runtimeMaterial != null)
            return runtimeMaterial;

        if (overlayMaterial != null)
        {
            runtimeMaterial = new Material(overlayMaterial);
        }
        else
        {
            Shader shader = Resources.Load<Shader>(OverlayShaderResourcePath);
            if (shader == null)
                shader = Shader.Find(OverlayShaderName);

            if (shader != null)
                runtimeMaterial = new Material(shader);
        }

        if (runtimeMaterial != null)
        {
            runtimeMaterial.name = $"{OverlayObjectName} (Runtime)";
            runtimeMaterial.hideFlags = HideFlags.DontSave;
        }

        return runtimeMaterial;
    }

    private bool CaptureSnapshotToRenderTexture()
    {
        EnsureSnapshotImage();

        if (snapshotImage == null || targetRoot == null)
            return false;

        if (!TryGetTargetScreenRect(out Rect screenRect))
            return false;

        int width = Mathf.Max(1, Mathf.RoundToInt(screenRect.width));
        int height = Mathf.Max(1, Mathf.RoundToInt(screenRect.height));

        Texture2D capturedTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        Rect readRect = new Rect(Mathf.Round(screenRect.x), Mathf.Round(screenRect.y), width, height);
        capturedTexture.ReadPixels(readRect, 0, 0, false);
        capturedTexture.Apply(false, false);

        EnsureSnapshotTexture(width, height);
        Graphics.Blit(capturedTexture, snapshotTexture);
        Destroy(capturedTexture);

        snapshotImage.texture = snapshotTexture;
        snapshotImage.uvRect = new Rect(0f, 0f, 1f, 1f);
        return true;
    }

    private bool TryGetTargetScreenRect(out Rect screenRect)
    {
        screenRect = default;

        if (targetRoot == null || Screen.width <= 0 || Screen.height <= 0)
            return false;

        Canvas canvas = targetRoot.GetComponentInParent<Canvas>();
        Camera camera = null;
        if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            camera = canvas.worldCamera != null ? canvas.worldCamera : Camera.main;

        Vector3[] corners = new Vector3[4];
        targetRoot.GetWorldCorners(corners);

        Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);

        for (int i = 0; i < corners.Length; i++)
        {
            Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(camera, corners[i]);
            min = Vector2.Min(min, screenPoint);
            max = Vector2.Max(max, screenPoint);
        }

        float xMin = Mathf.Clamp(Mathf.Floor(min.x), 0f, Screen.width);
        float yMin = Mathf.Clamp(Mathf.Floor(min.y), 0f, Screen.height);
        float xMax = Mathf.Clamp(Mathf.Ceil(max.x), 0f, Screen.width);
        float yMax = Mathf.Clamp(Mathf.Ceil(max.y), 0f, Screen.height);

        if (xMax <= xMin || yMax <= yMin)
            return false;

        screenRect = Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        return true;
    }

    private void EnsureSnapshotTexture(int width, int height)
    {
        if (snapshotTexture != null
            && snapshotTexture.width == width
            && snapshotTexture.height == height)
        {
            return;
        }

        ReleaseSnapshotTexture();

        snapshotTexture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
        {
            name = $"{SnapshotObjectName}RT",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            useMipMap = false,
            autoGenerateMips = false
        };
        snapshotTexture.Create();
    }

    private void ReleaseSnapshotTexture()
    {
        if (snapshotImage != null)
            snapshotImage.texture = null;

        if (snapshotTexture == null)
            return;

        snapshotTexture.Release();
        Destroy(snapshotTexture);
        snapshotTexture = null;
    }

    private void UpdateCanvasAlpha(bool opening, float easedProgress)
    {
        if (canvasGroup == null)
            return;

        if (opening)
            canvasGroup.alpha = Mathf.Clamp01(easedProgress * 1.08f);
    }

    private void UpdateTransitionMaterial(bool opening, float progress, float seed)
    {
        if (runtimeMaterial == null)
            return;

        float transitionIntensity;
        float transitionBlockScale;
        float transitionLineDensity;
        float seedFrames;
        Color transitionTint;
        Color obscureColor;
        float obscureStrength;
        Vector4 revealDirection;

        if (opening)
        {
            float vanish = 1f - Mathf.SmoothStep(0.72f, 1f, progress);
            transitionIntensity = openIntensity * Mathf.Lerp(1.15f, 0.2f, progress) * vanish;
            transitionBlockScale = openBlockScale;
            transitionLineDensity = openLineDensity;
            transitionTint = openTint;
            obscureColor = Color.clear;
            obscureStrength = 0f;
            revealDirection = new Vector4(0f, 1f, 0f, 0f);
            seedFrames = 28f;
        }
        else
        {
            transitionIntensity = closeIntensity * Mathf.Lerp(0.65f, 1.55f, progress);
            transitionBlockScale = closeBlockScale;
            transitionLineDensity = closeLineDensity;
            transitionTint = closeTint;
            obscureColor = closeObscureColor;
            obscureStrength = closeObscureStrength * Mathf.SmoothStep(0.04f, 0.82f, progress);
            revealDirection = new Vector4(-1f, 0f, 0f, 0f);
            seedFrames = 38f;
        }

        runtimeMaterial.SetFloat(ProgressId, progress);
        runtimeMaterial.SetFloat(IntensityId, transitionIntensity);
        runtimeMaterial.SetFloat(BlockScaleId, transitionBlockScale);
        runtimeMaterial.SetFloat(LineDensityId, transitionLineDensity);
        runtimeMaterial.SetVector(RevealDirectionId, revealDirection);
        runtimeMaterial.SetColor(TintId, transitionTint);
        runtimeMaterial.SetColor(ObscureColorId, obscureColor);
        runtimeMaterial.SetFloat(ObscureStrengthId, obscureStrength);
        runtimeMaterial.SetFloat(UseSnapshotId, opening ? 0f : 1f);
        runtimeMaterial.SetFloat(SeedId, seed + Mathf.Floor(progress * seedFrames));
    }

    private void UpdateShake(RectTransform shakeTarget, bool opening, float progress, float seed)
    {
        if (shakeTarget == null)
            return;

        float shakeAmount;
        float verticalWeight;
        Vector2 basePosition;

        if (opening)
        {
            shakeAmount = openShakePixels * (1f - progress);
            verticalWeight = 0.45f;
            basePosition = defaultAnchoredPosition;
        }
        else
        {
            shakeAmount = closeShakePixels
                * Mathf.SmoothStep(0f, 0.25f, progress)
                * Mathf.Lerp(0.55f, 1f, progress);
            verticalWeight = 0.45f;
            basePosition = snapshotDefaultAnchoredPosition;
        }

        if (shakeAmount <= 0f)
        {
            shakeTarget.anchoredPosition = basePosition;
            return;
        }

        float frame = Mathf.Floor(progress * 26f);
        float x = (Hash01(seed + frame * 2.17f) - 0.5f) * shakeAmount;
        float y = (Hash01(seed + frame * 5.91f) - 0.5f) * shakeAmount * verticalWeight;
        shakeTarget.anchoredPosition = basePosition + new Vector2(x, y);
    }

    private void CaptureDefaultPosition()
    {
        if (targetRoot == null)
            return;

        if (hasDefaultAnchoredPosition)
            return;

        defaultAnchoredPosition = targetRoot.anchoredPosition;
        hasDefaultAnchoredPosition = true;
    }

    private void RestorePosition()
    {
        if (hasDefaultAnchoredPosition && targetRoot != null)
            targetRoot.anchoredPosition = defaultAnchoredPosition;

        if (snapshotImage != null)
            snapshotImage.rectTransform.anchoredPosition = snapshotDefaultAnchoredPosition;
    }

    private void StopTransition()
    {
        if (transitionRoutine == null)
            return;

        StopCoroutine(transitionRoutine);
        transitionRoutine = null;
    }

    private void HideTransitionVisuals()
    {
        HideOverlay();
        HideSnapshot();
    }

    private void HideOverlay()
    {
        if (overlayImage != null)
            overlayImage.gameObject.SetActive(false);
    }

    private void HideSnapshot()
    {
        if (snapshotImage != null)
            snapshotImage.gameObject.SetActive(false);
    }

    private void SetInteraction(bool enabled)
    {
        if (canvasGroup == null)
            return;

        canvasGroup.interactable = enabled;
        canvasGroup.blocksRaycasts = enabled;
    }

    private static float Smooth01(float value)
    {
        value = Mathf.Clamp01(value);
        return value * value * (3f - 2f * value);
    }

    private static float Hash01(float value)
    {
        return Mathf.Repeat(Mathf.Sin(value * 12.9898f) * 43758.5453f, 1f);
    }
}
