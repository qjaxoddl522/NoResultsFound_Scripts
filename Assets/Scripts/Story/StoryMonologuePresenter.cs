using System.Collections;
using StarterAssets;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class StoryMonologuePresenter : MonoBehaviour
{
    private static readonly int RevealPropertyId = Shader.PropertyToID("_Reveal");
    private static readonly int SoftnessPropertyId = Shader.PropertyToID("_Softness");
    private static readonly int NoiseScalePropertyId = Shader.PropertyToID("_NoiseScale");
    private static readonly int EdgeWidthPropertyId = Shader.PropertyToID("_EdgeWidth");
    private static readonly int EdgeColorPropertyId = Shader.PropertyToID("_EdgeColor");
    private static readonly int AspectPropertyId = Shader.PropertyToID("_Aspect");
    private static readonly int SeedPropertyId = Shader.PropertyToID("_Seed");
    private static readonly int ImageEdgeFeatherPropertyId = Shader.PropertyToID("_ImageEdgeFeather");
    private static readonly int ImageEdgeRadiusPropertyId = Shader.PropertyToID("_ImageEdgeRadius");
    private static readonly int ImageMinimumEdgeFeatherPropertyId = Shader.PropertyToID("_ImageMinimumEdgeFeather");
    private static readonly int ImageEdgeNoiseStrengthPropertyId = Shader.PropertyToID("_ImageEdgeNoiseStrength");
    private static readonly int ImageEdgeAlphaPropertyId = Shader.PropertyToID("_ImageEdgeAlpha");
    private static readonly int ImageEdgeBlurPixelsPropertyId = Shader.PropertyToID("_ImageEdgeBlurPixels");

    [Header("UI")]
    [SerializeField] private CanvasGroup panelCanvasGroup;
    [SerializeField] private CanvasGroup textPanelCanvasGroup;
    [SerializeField] private Image memoryImage;
    [SerializeField, FormerlySerializedAs("messageLabel")] private TMP_Text monologueText;

    [Header("Timing")]
    [SerializeField, Min(0f)] private float defaultVisibleSeconds = 3f;
    [SerializeField, FormerlySerializedAs("fadeSeconds"), Min(0f)] private float fadeInSeconds = 0.3f;
    [SerializeField, Min(0f)] private float fadeOutSeconds = 0.3f;
    [SerializeField, Min(0f)] private float textFadeInSeconds = 0.3f;
    [SerializeField, Min(0f)] private float textFadeOutSeconds = 0.3f;
    [SerializeField] private bool useUnscaledTime;

    [Header("Text Panel Layout")]
    [SerializeField] private bool fitTextPanelToText = true;
    [SerializeField, Min(1f)] private float textPanelMinimumWidth = 160f;
    [SerializeField, Min(1f)] private float textPanelMaximumWidth = 860f;
    [SerializeField, Min(1f)] private float textPanelMinimumHeight = 64f;
    [SerializeField] private Vector2 textPanelPadding = new Vector2(56f, 32f);

    [Header("Memory Reveal")]
    [SerializeField] private Shader memoryRevealShader;
    [SerializeField] private RectTransform memoryRevealBounds;
    [SerializeField] private Graphic[] memoryRevealTargets;
    [SerializeField, Min(0.001f)] private float memoryRevealSoftness = 0.12f;
    [SerializeField, Min(1f)] private float memoryRevealNoiseScale = 9f;
    [SerializeField, Range(0f, 0.5f)] private float memoryRevealEdgeWidth = 0.08f;
    [SerializeField] private Color memoryRevealEdgeColor = new Color(0f, 0f, 0f, 0.68f);

    [Header("Memory Image Edge")]
    [SerializeField] private Graphic[] memoryImageEdgeTargets;
    [SerializeField, Range(0f, 0.5f)] private float memoryImageEdgeFeather = 0.08f;
    [SerializeField, Range(0.1f, 1.2f)] private float memoryImageEdgeRadius = 0.92f;
    [SerializeField, Range(0f, 0.5f)] private float memoryImageMinimumEdgeFeather = 0.16f;
    [SerializeField, Range(0f, 1f)] private float memoryImageEdgeNoiseStrength = 0.6f;
    [SerializeField, Range(0f, 1f)] private float memoryImageEdgeAlpha = 0f;
    [SerializeField, Range(0f, 12f)] private float memoryImageEdgeBlurPixels = 5f;

    private Coroutine displayRoutine;
    private bool warnedMissingUi;
    private bool warnedMissingImageUi;
    private bool warnedMissingTextUi;
    private bool warnedMissingRevealShader;
    private readonly Vector3[] memoryRevealCorners = new Vector3[4];
    private Material[] memoryRevealMaterials;
    private Material[] previousMemoryRevealMaterials;
    private bool[] memoryRevealTargetUsesImageEdge;
    private float memoryRevealSeed;
    private bool memoryRevealActive;
    private StarterAssetsInputs[] suspendedInputs;
    private bool[] previousCursorLookValues;
    private FirstPersonController[] suspendedControllers;
    private bool[] previousControllerEnabledValues;
    private PlayerZoomController[] suspendedZoomControllers;
    private bool[] previousZoomControllerEnabledValues;
    private RoomInteractionController[] suspendedInteractionControllers;
    private bool[] previousInteractionSuspendedValues;
    private bool memoryInputLockActive;

    public static StoryMonologuePresenter Instance { get; private set; }
    public bool IsDisplaying => isActiveAndEnabled && displayRoutine != null;

    private struct DisplayLine
    {
        public DisplayLine(string text, Sprite image, float visibleSeconds)
        {
            Text = text;
            Image = image;
            VisibleSeconds = visibleSeconds;
        }

        public string Text { get; }
        public Sprite Image { get; }
        public float VisibleSeconds { get; }
    }

    private void Awake()
    {
        FixedAspectRatioRuntime.ConfigureOverlayCanvas(GetComponentInParent<Canvas>());
        if (Instance != null && Instance != this)
            Debug.LogWarning("Multiple StoryMonologuePresenter instances exist. The latest instance will be used.", this);

        Instance = this;
        HideImmediate();
    }

    private void OnValidate()
    {
        defaultVisibleSeconds = Mathf.Max(0f, defaultVisibleSeconds);
        fadeInSeconds = Mathf.Max(0f, fadeInSeconds);
        fadeOutSeconds = Mathf.Max(0f, fadeOutSeconds);
        textFadeInSeconds = Mathf.Max(0f, textFadeInSeconds);
        textFadeOutSeconds = Mathf.Max(0f, textFadeOutSeconds);
        textPanelMinimumWidth = Mathf.Max(1f, textPanelMinimumWidth);
        textPanelMaximumWidth = Mathf.Max(textPanelMinimumWidth, textPanelMaximumWidth);
        textPanelMinimumHeight = Mathf.Max(1f, textPanelMinimumHeight);
        textPanelPadding.x = Mathf.Max(0f, textPanelPadding.x);
        textPanelPadding.y = Mathf.Max(0f, textPanelPadding.y);
        memoryImageEdgeFeather = Mathf.Clamp(memoryImageEdgeFeather, 0f, 0.5f);
        memoryImageEdgeRadius = Mathf.Clamp(memoryImageEdgeRadius, 0.1f, 1.2f);
        memoryImageMinimumEdgeFeather = Mathf.Clamp(memoryImageMinimumEdgeFeather, 0f, 0.5f);
        memoryImageEdgeNoiseStrength = Mathf.Clamp01(memoryImageEdgeNoiseStrength);
        memoryImageEdgeAlpha = Mathf.Clamp01(memoryImageEdgeAlpha);
        memoryImageEdgeBlurPixels = Mathf.Clamp(memoryImageEdgeBlurPixels, 0f, 12f);
    }

    private void OnDestroy()
    {
        RestoreMemoryRevealMaterials();
        RestoreMemoryInputLock();

        if (Instance == this)
            Instance = null;
    }

    private void OnDisable()
    {
        RestoreMemoryRevealMaterials();
        RestoreMemoryInputLock();
    }

    private void LateUpdate()
    {
        if (memoryInputLockActive)
            EnforceMemoryInputLock();
    }

    public void Show(string text)
    {
        Show(text, null, defaultVisibleSeconds);
    }

    public void Show(string text, float visibleSeconds)
    {
        Show(text, null, visibleSeconds);
    }

    public void Show(string text, Sprite image)
    {
        Show(text, image, defaultVisibleSeconds);
    }

    public void Show(string text, Sprite image, float visibleSeconds)
    {
        bool hasText = !string.IsNullOrWhiteSpace(text);
        bool hasImage = image != null;

        if (!hasText && !hasImage)
            return;

        if (hasText)
            text = text.Trim();
        else
            text = string.Empty;

        if (hasImage && memoryImage == null)
        {
            WarnMissingImageUi();
            if (!hasText)
                return;
        }

        InterruptCurrentDisplay();
        var line = new DisplayLine(
            text,
            image,
            visibleSeconds > 0f ? visibleSeconds : defaultVisibleSeconds);
        displayRoutine = StartCoroutine(ProcessLine(line));
    }

    public void Clear()
    {
        InterruptCurrentDisplay();
    }

    private void InterruptCurrentDisplay()
    {
        if (displayRoutine != null)
        {
            StopCoroutine(displayRoutine);
            displayRoutine = null;
        }

        RestoreMemoryRevealMaterials();
        RestoreMemoryInputLock();
        HideImmediate();
    }

    private IEnumerator ProcessLine(DisplayLine line)
    {
        if (!ShowImmediate(line))
        {
            displayRoutine = null;
            yield break;
        }

        if (line.Image != null)
        {
            ApplyMemoryInputLock();
            PrepareMemoryRevealMaterials();
            yield return FadeImagePanelTo(line, 1f, fadeInSeconds);
        }

        if (!string.IsNullOrWhiteSpace(line.Text))
            yield return FadeTextInAndWait(line);
        else
            yield return Wait(line.VisibleSeconds);

        if (!string.IsNullOrWhiteSpace(line.Text))
            yield return FadeTextPanelTo(line, 0f, textFadeOutSeconds);

        if (line.Image != null)
            yield return FadeImagePanelTo(line, 0f, fadeOutSeconds);

        HideImmediate();
        RestoreMemoryRevealMaterials();
        RestoreMemoryInputLock();
        displayRoutine = null;
    }

    private bool ShowImmediate(DisplayLine line)
    {
        bool hasText = !string.IsNullOrWhiteSpace(line.Text);
        bool hasImage = line.Image != null;
        CanvasGroup textCanvasGroup = GetTextPanelCanvasGroup();

        if (hasImage && panelCanvasGroup == null)
        {
            WarnMissingUi();
            if (!hasText)
                return false;
        }

        if (hasText && textCanvasGroup == null)
        {
            WarnMissingUi();
            if (!hasImage)
                return false;
        }

        if (hasText && monologueText == null)
        {
            WarnMissingTextUi();
            if (!hasImage)
                return false;
        }

        if (memoryImage == null && hasImage && !hasText)
        {
            WarnMissingImageUi();
            return false;
        }

        if (monologueText != null)
        {
            monologueText.text = hasText ? line.Text : string.Empty;
            monologueText.enabled = false;

            if (hasText)
                ResizeTextPanel(line.Text, hasImage);
        }

        if (memoryImage != null)
        {
            memoryImage.sprite = line.Image;
            memoryImage.enabled = hasImage;
            memoryImage.preserveAspect = true;
        }

        DisableCanvasGroupInput(panelCanvasGroup);
        DisableCanvasGroupInput(textPanelCanvasGroup);
        SetCanvasGroupAlpha(panelCanvasGroup, 0f);
        SetCanvasGroupAlpha(textCanvasGroup, 0f);
        return true;
    }

    private void ResizeTextPanel(string text, bool hasImage)
    {
        if (!fitTextPanelToText
            || monologueText == null
            || string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        CanvasGroup textCanvasGroup = GetTextPanelCanvasGroup();
        if (textCanvasGroup == null
            || (hasImage && textCanvasGroup == panelCanvasGroup)
            || !(textCanvasGroup.transform is RectTransform panelRect))
        {
            return;
        }

        float horizontalPadding = Mathf.Max(0f, textPanelPadding.x);
        float verticalPadding = Mathf.Max(0f, textPanelPadding.y);
        float minimumWidth = Mathf.Max(1f, textPanelMinimumWidth);
        float maximumWidth = Mathf.Max(minimumWidth, textPanelMaximumWidth);

        Vector2 unwrappedSize = monologueText.GetPreferredValues(
            text,
            Mathf.Infinity,
            Mathf.Infinity);
        float panelWidth = Mathf.Clamp(
            Mathf.Ceil(unwrappedSize.x + horizontalPadding),
            minimumWidth,
            maximumWidth);
        float contentWidth = Mathf.Max(1f, panelWidth - horizontalPadding);
        Vector2 wrappedSize = monologueText.GetPreferredValues(
            text,
            contentWidth,
            Mathf.Infinity);
        float panelHeight = Mathf.Max(
            Mathf.Max(1f, textPanelMinimumHeight),
            Mathf.Ceil(wrappedSize.y + verticalPadding));

        panelRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, panelWidth);
        panelRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, panelHeight);
        Canvas.ForceUpdateCanvases();
        monologueText.ForceMeshUpdate();
    }

    private void HideImmediate()
    {
        HideCanvasGroup(panelCanvasGroup);
        HideCanvasGroup(textPanelCanvasGroup);

        if (monologueText != null)
        {
            monologueText.text = string.Empty;
            monologueText.enabled = false;
        }

        if (memoryImage != null)
        {
            memoryImage.sprite = null;
            memoryImage.enabled = false;
        }
    }

    private IEnumerator FadeImagePanelTo(DisplayLine line, float targetAlpha, float seconds)
    {
        if (line.Image == null || panelCanvasGroup == null)
            yield break;

        yield return FadeCanvasGroupTo(panelCanvasGroup, targetAlpha, seconds, line, updateMemoryReveal: true);
    }

    private IEnumerator FadeTextInAndWait(DisplayLine line)
    {
        if (string.IsNullOrWhiteSpace(line.Text))
            yield break;

        if (monologueText != null)
            monologueText.enabled = true;

        CanvasGroup textCanvasGroup = GetTextPanelCanvasGroup();
        float visibleDuration = Mathf.Max(0f, line.VisibleSeconds);

        if (textCanvasGroup == null)
        {
            yield return Wait(visibleDuration);
            yield break;
        }

        if (textCanvasGroup == panelCanvasGroup && line.Image != null)
        {
            SetCanvasGroupAlpha(textCanvasGroup, 1f);
            yield return Wait(visibleDuration);
            yield break;
        }

        float duration = Mathf.Max(0f, textFadeInSeconds);
        if (duration <= 0f)
        {
            SetCanvasGroupAlpha(textCanvasGroup, 1f);
            yield return Wait(visibleDuration);
            yield break;
        }

        float startAlpha = textCanvasGroup.alpha;
        float elapsed = 0f;
        float totalDuration = Mathf.Max(duration, visibleDuration);
        while (elapsed < totalDuration)
        {
            elapsed += GetDeltaTime();
            float fadeProgress = Mathf.Clamp01(elapsed / duration);
            SetCanvasGroupAlpha(textCanvasGroup, Mathf.Lerp(startAlpha, 1f, fadeProgress));
            yield return null;
        }

        SetCanvasGroupAlpha(textCanvasGroup, 1f);
    }

    private IEnumerator FadeTextPanelTo(DisplayLine line, float targetAlpha, float seconds)
    {
        if (string.IsNullOrWhiteSpace(line.Text))
            yield break;

        CanvasGroup textCanvasGroup = GetTextPanelCanvasGroup();
        if (textCanvasGroup == null)
        {
            SetTextEnabled(targetAlpha > 0f);
            yield break;
        }

        if (textCanvasGroup == panelCanvasGroup && line.Image != null)
        {
            SetTextEnabled(targetAlpha > 0f);
            yield break;
        }

        if (targetAlpha > 0f)
            SetTextEnabled(true);

        yield return FadeCanvasGroupTo(textCanvasGroup, targetAlpha, seconds, line, updateMemoryReveal: false);

        if (targetAlpha <= 0f)
            SetTextEnabled(false);
    }

    private IEnumerator FadeCanvasGroupTo(
        CanvasGroup canvasGroup,
        float targetAlpha,
        float seconds,
        DisplayLine line,
        bool updateMemoryReveal)
    {
        if (canvasGroup == null)
            yield break;

        float duration = Mathf.Max(0f, seconds);
        if (duration <= 0f)
        {
            SetCanvasGroupAlpha(canvasGroup, targetAlpha);
            if (updateMemoryReveal)
                SetMemoryRevealForFade(line, targetAlpha, 1f);
            yield break;
        }

        float startAlpha = canvasGroup.alpha;
        bool useRevealFadeOut = updateMemoryReveal
            && line.Image != null
            && memoryRevealActive
            && targetAlpha <= 0f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += GetDeltaTime();
            float t = Mathf.Clamp01(elapsed / duration);
            SetCanvasGroupAlpha(canvasGroup, useRevealFadeOut ? startAlpha : Mathf.Lerp(startAlpha, targetAlpha, t));
            if (updateMemoryReveal)
                SetMemoryRevealForFade(line, targetAlpha, t);
            yield return null;
        }

        SetCanvasGroupAlpha(canvasGroup, targetAlpha);
        if (updateMemoryReveal)
            SetMemoryRevealForFade(line, targetAlpha, 1f);
    }

    private IEnumerator Wait(float seconds)
    {
        float duration = Mathf.Max(0f, seconds);
        if (duration <= 0f)
            yield break;

        if (useUnscaledTime)
            yield return new WaitForSecondsRealtime(duration);
        else
            yield return new WaitForSeconds(duration);
    }

    private float GetDeltaTime()
    {
        return useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
    }

    private void PrepareMemoryRevealMaterials()
    {
        if (memoryRevealTargets == null || memoryRevealTargets.Length == 0)
            return;

        if (memoryRevealShader == null)
        {
            WarnMissingRevealShader();
            return;
        }

        RestoreMemoryRevealMaterials();

        memoryRevealMaterials = new Material[memoryRevealTargets.Length];
        previousMemoryRevealMaterials = new Material[memoryRevealTargets.Length];
        memoryRevealTargetUsesImageEdge = new bool[memoryRevealTargets.Length];
        memoryRevealSeed = Random.Range(0f, 1000f);
        memoryRevealActive = true;

        for (int i = 0; i < memoryRevealTargets.Length; i++)
        {
            Graphic target = memoryRevealTargets[i];
            if (target == null)
                continue;

            Material revealMaterial = new Material(memoryRevealShader)
            {
                name = $"{nameof(StoryMonologuePresenter)} Memory Reveal",
                hideFlags = HideFlags.HideAndDontSave
            };
            memoryRevealMaterials[i] = revealMaterial;
            memoryRevealTargetUsesImageEdge[i] = IsMemoryImageEdgeTarget(target);
            SetMemoryRevealBaseProperties(revealMaterial, memoryRevealTargetUsesImageEdge[i]);
            revealMaterial.SetFloat(RevealPropertyId, 0f);

            previousMemoryRevealMaterials[i] = target.material;
            target.material = revealMaterial;
            target.SetMaterialDirty();
        }
    }

    private void SetMemoryRevealForFade(DisplayLine line, float targetAlpha, float fadeProgress)
    {
        if (line.Image == null || !memoryRevealActive)
            return;

        SetMemoryRevealProgress(targetAlpha > 0f ? fadeProgress : 1f - fadeProgress);
    }

    private void SetMemoryRevealProgress(float progress)
    {
        if (!memoryRevealActive || memoryRevealMaterials == null)
            return;

        float reveal = Mathf.Clamp01(progress);
        for (int i = 0; i < memoryRevealMaterials.Length; i++)
        {
            Material material = memoryRevealMaterials[i];
            if (material == null)
                continue;

            bool useImageEdge = memoryRevealTargetUsesImageEdge != null
                && i < memoryRevealTargetUsesImageEdge.Length
                && memoryRevealTargetUsesImageEdge[i];
            SetMemoryRevealBaseProperties(material, useImageEdge);
            material.SetFloat(RevealPropertyId, reveal);
        }
    }

    private void SetMemoryRevealBaseProperties(Material material, bool useImageEdge)
    {
        if (material == null)
            return;

        material.SetFloat(SoftnessPropertyId, Mathf.Max(0.001f, memoryRevealSoftness));
        material.SetFloat(NoiseScalePropertyId, Mathf.Max(1f, memoryRevealNoiseScale));
        material.SetFloat(EdgeWidthPropertyId, Mathf.Clamp(memoryRevealEdgeWidth, 0f, 0.5f));
        material.SetColor(EdgeColorPropertyId, memoryRevealEdgeColor);
        material.SetFloat(SeedPropertyId, memoryRevealSeed);
        material.SetFloat(ImageEdgeFeatherPropertyId, useImageEdge ? Mathf.Clamp(memoryImageEdgeFeather, 0f, 0.5f) : 0f);
        material.SetFloat(ImageEdgeRadiusPropertyId, useImageEdge ? Mathf.Clamp(memoryImageEdgeRadius, 0.1f, 1.2f) : 1.2f);
        material.SetFloat(ImageMinimumEdgeFeatherPropertyId, useImageEdge ? Mathf.Clamp(memoryImageMinimumEdgeFeather, 0f, 0.5f) : 0f);
        material.SetFloat(ImageEdgeNoiseStrengthPropertyId, useImageEdge ? Mathf.Clamp01(memoryImageEdgeNoiseStrength) : 0f);
        material.SetFloat(ImageEdgeAlphaPropertyId, useImageEdge ? Mathf.Clamp01(memoryImageEdgeAlpha) : 1f);
        material.SetFloat(ImageEdgeBlurPixelsPropertyId, useImageEdge ? Mathf.Clamp(memoryImageEdgeBlurPixels, 0f, 12f) : 0f);
        SetMemoryRevealAspectProperty(material);
    }

    private void SetMemoryRevealAspectProperty(Material material)
    {
        if (material == null)
            return;

        if (memoryRevealBounds == null)
        {
            material.SetFloat(AspectPropertyId, 1f);
            return;
        }

        memoryRevealBounds.GetWorldCorners(memoryRevealCorners);
        float width = Mathf.Max(0.001f, Vector3.Distance(memoryRevealCorners[0], memoryRevealCorners[3]));
        float height = Mathf.Max(0.001f, Vector3.Distance(memoryRevealCorners[0], memoryRevealCorners[1]));
        material.SetFloat(AspectPropertyId, width / height);
    }

    private void RestoreMemoryRevealMaterials()
    {
        if (!memoryRevealActive)
            return;

        if (memoryRevealTargets != null && previousMemoryRevealMaterials != null)
        {
            int count = Mathf.Min(memoryRevealTargets.Length, previousMemoryRevealMaterials.Length);
            for (int i = 0; i < count; i++)
            {
                Graphic target = memoryRevealTargets[i];
                if (target == null)
                    continue;

                target.material = previousMemoryRevealMaterials[i];
                target.SetMaterialDirty();
            }
        }

        if (memoryRevealMaterials != null)
        {
            for (int i = 0; i < memoryRevealMaterials.Length; i++)
            {
                Material material = memoryRevealMaterials[i];
                if (material == null)
                    continue;

                if (Application.isPlaying)
                    Destroy(material);
                else
                    DestroyImmediate(material);
            }
        }

        memoryRevealMaterials = null;
        previousMemoryRevealMaterials = null;
        memoryRevealTargetUsesImageEdge = null;
        memoryRevealActive = false;
    }

    private bool IsMemoryImageEdgeTarget(Graphic target)
    {
        if (target == null || memoryImageEdgeTargets == null)
            return false;

        for (int i = 0; i < memoryImageEdgeTargets.Length; i++)
        {
            if (memoryImageEdgeTargets[i] == target)
                return true;
        }

        return false;
    }

    private void ApplyMemoryInputLock()
    {
        if (memoryInputLockActive)
            return;

        memoryInputLockActive = true;

        suspendedInputs = FindObjectsByType<StarterAssetsInputs>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);
        previousCursorLookValues = new bool[suspendedInputs.Length];
        for (int i = 0; i < suspendedInputs.Length; i++)
        {
            StarterAssetsInputs input = suspendedInputs[i];
            if (input == null)
                continue;

            previousCursorLookValues[i] = input.cursorInputForLook;
            input.MoveInput(Vector2.zero);
            input.LookInput(Vector2.zero);
            input.JumpInput(false);
            input.SprintInput(false);
            input.CrouchInput(false);
            input.cursorInputForLook = false;
        }

        suspendedControllers = FindObjectsByType<FirstPersonController>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);
        previousControllerEnabledValues = new bool[suspendedControllers.Length];
        for (int i = 0; i < suspendedControllers.Length; i++)
        {
            FirstPersonController controller = suspendedControllers[i];
            if (controller == null)
                continue;

            previousControllerEnabledValues[i] = controller.enabled;
            controller.enabled = false;
        }

        suspendedZoomControllers = FindObjectsByType<PlayerZoomController>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);
        previousZoomControllerEnabledValues = new bool[suspendedZoomControllers.Length];
        for (int i = 0; i < suspendedZoomControllers.Length; i++)
        {
            PlayerZoomController zoomController = suspendedZoomControllers[i];
            if (zoomController == null)
                continue;

            previousZoomControllerEnabledValues[i] = zoomController.enabled;
            zoomController.enabled = false;
        }

        suspendedInteractionControllers = FindObjectsByType<RoomInteractionController>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);
        previousInteractionSuspendedValues = new bool[suspendedInteractionControllers.Length];
        for (int i = 0; i < suspendedInteractionControllers.Length; i++)
        {
            RoomInteractionController interactionController = suspendedInteractionControllers[i];
            if (interactionController == null)
                continue;

            previousInteractionSuspendedValues[i] = interactionController.IsSuspended;
            interactionController.SetSuspended(true);
        }

        EnforceMemoryInputLock();
    }

    private void EnforceMemoryInputLock()
    {
        if (!memoryInputLockActive)
            return;

        if (suspendedInputs != null)
        {
            for (int i = 0; i < suspendedInputs.Length; i++)
            {
                StarterAssetsInputs input = suspendedInputs[i];
                if (input == null)
                    continue;

                if (input.cursorInputForLook
                    && previousCursorLookValues != null
                    && i < previousCursorLookValues.Length)
                {
                    previousCursorLookValues[i] = true;
                }

                input.MoveInput(Vector2.zero);
                input.LookInput(Vector2.zero);
                input.JumpInput(false);
                input.SprintInput(false);
                input.CrouchInput(false);
                input.cursorInputForLook = false;
            }
        }

        if (suspendedControllers != null)
        {
            for (int i = 0; i < suspendedControllers.Length; i++)
            {
                FirstPersonController controller = suspendedControllers[i];
                if (controller == null)
                    continue;

                if (controller.enabled
                    && previousControllerEnabledValues != null
                    && i < previousControllerEnabledValues.Length)
                {
                    previousControllerEnabledValues[i] = true;
                }

                controller.enabled = false;
            }
        }

        if (suspendedZoomControllers != null)
        {
            for (int i = 0; i < suspendedZoomControllers.Length; i++)
            {
                PlayerZoomController zoomController = suspendedZoomControllers[i];
                if (zoomController == null)
                    continue;

                if (zoomController.enabled
                    && previousZoomControllerEnabledValues != null
                    && i < previousZoomControllerEnabledValues.Length)
                {
                    previousZoomControllerEnabledValues[i] = true;
                }

                zoomController.enabled = false;
            }
        }

        if (suspendedInteractionControllers != null)
        {
            for (int i = 0; i < suspendedInteractionControllers.Length; i++)
            {
                RoomInteractionController interactionController = suspendedInteractionControllers[i];
                if (interactionController == null)
                    continue;

                if (!interactionController.IsSuspended
                    && previousInteractionSuspendedValues != null
                    && i < previousInteractionSuspendedValues.Length)
                {
                    previousInteractionSuspendedValues[i] = false;
                }

                interactionController.SetSuspended(true);
            }
        }
    }

    private void RestoreMemoryInputLock()
    {
        if (!memoryInputLockActive)
            return;

        if (suspendedInputs != null)
        {
            for (int i = 0; i < suspendedInputs.Length; i++)
            {
                StarterAssetsInputs input = suspendedInputs[i];
                if (input == null)
                    continue;

                input.cursorInputForLook = previousCursorLookValues != null && i < previousCursorLookValues.Length
                    ? previousCursorLookValues[i]
                    : input.cursorInputForLook;
                input.MoveInput(Vector2.zero);
                input.LookInput(Vector2.zero);
                input.JumpInput(false);
                input.SprintInput(false);
                input.CrouchInput(false);
            }
        }

        if (suspendedControllers != null)
        {
            for (int i = 0; i < suspendedControllers.Length; i++)
            {
                FirstPersonController controller = suspendedControllers[i];
                if (controller == null)
                    continue;

                controller.enabled = previousControllerEnabledValues != null && i < previousControllerEnabledValues.Length
                    ? previousControllerEnabledValues[i]
                    : controller.enabled;
            }
        }

        if (suspendedZoomControllers != null)
        {
            for (int i = 0; i < suspendedZoomControllers.Length; i++)
            {
                PlayerZoomController zoomController = suspendedZoomControllers[i];
                if (zoomController == null)
                    continue;

                zoomController.enabled = previousZoomControllerEnabledValues != null && i < previousZoomControllerEnabledValues.Length
                    ? previousZoomControllerEnabledValues[i]
                    : zoomController.enabled;
            }
        }

        if (suspendedInteractionControllers != null)
        {
            for (int i = 0; i < suspendedInteractionControllers.Length; i++)
            {
                RoomInteractionController interactionController = suspendedInteractionControllers[i];
                if (interactionController == null)
                    continue;

                bool wasSuspended = previousInteractionSuspendedValues != null
                    && i < previousInteractionSuspendedValues.Length
                    && previousInteractionSuspendedValues[i];
                interactionController.SetSuspended(wasSuspended);
            }
        }

        memoryInputLockActive = false;
        suspendedInputs = null;
        previousCursorLookValues = null;
        suspendedControllers = null;
        previousControllerEnabledValues = null;
        suspendedZoomControllers = null;
        previousZoomControllerEnabledValues = null;
        suspendedInteractionControllers = null;
        previousInteractionSuspendedValues = null;
    }

    private void WarnMissingUi()
    {
        if (warnedMissingUi)
            return;

        warnedMissingUi = true;
        Debug.LogWarning($"{nameof(StoryMonologuePresenter)} has no panel CanvasGroup assigned.", this);
    }

    private CanvasGroup GetTextPanelCanvasGroup()
    {
        return textPanelCanvasGroup != null ? textPanelCanvasGroup : panelCanvasGroup;
    }

    private static void HideCanvasGroup(CanvasGroup canvasGroup)
    {
        if (canvasGroup == null)
            return;

        canvasGroup.alpha = 0f;
        DisableCanvasGroupInput(canvasGroup);
    }

    private static void DisableCanvasGroupInput(CanvasGroup canvasGroup)
    {
        if (canvasGroup == null)
            return;

        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
    }

    private static void SetCanvasGroupAlpha(CanvasGroup canvasGroup, float alpha)
    {
        if (canvasGroup != null)
            canvasGroup.alpha = alpha;
    }

    private void SetTextEnabled(bool enabled)
    {
        if (monologueText != null)
            monologueText.enabled = enabled;
    }

    private void WarnMissingImageUi()
    {
        if (warnedMissingImageUi)
            return;

        warnedMissingImageUi = true;
        Debug.LogWarning($"{nameof(StoryMonologuePresenter)} received a memory image but has no image UI assigned.", this);
    }

    private void WarnMissingRevealShader()
    {
        if (warnedMissingRevealShader)
            return;

        warnedMissingRevealShader = true;
        Debug.LogWarning($"{nameof(StoryMonologuePresenter)} has memory reveal targets but no reveal shader assigned.", this);
    }

    private void WarnMissingTextUi()
    {
        if (warnedMissingTextUi)
            return;

        warnedMissingTextUi = true;
        Debug.LogWarning($"{nameof(StoryMonologuePresenter)} has no monologue text assigned.", this);
    }
}
