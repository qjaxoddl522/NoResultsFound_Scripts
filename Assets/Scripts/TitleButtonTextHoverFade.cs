using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public sealed class TitleButtonTextHoverFade : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private TMP_Text targetText;
    [SerializeField, Range(0, 255)] private int normalAlpha = 128;
    [SerializeField, Range(0, 255)] private int hoverAlpha = 255;
    [SerializeField, Min(0f)] private float fadeDuration = 0.18f;
    [SerializeField, Min(1f)] private float hoverScale = 1.035f;

    private Button button;
    private int fadeVersion;
    private Vector3 normalScale;
    private bool hasNormalScale;
    private bool isPointerHovered;
    private bool exitTransitionLocked;
    private bool hasExternalTextColors;
    private Color externalNormalTextColor;
    private Color externalHoverTextColor;

    private void Awake()
    {
        exitTransitionLocked = false;
        CacheReferences();
        CaptureNormalScale();
        SetNormalColorImmediate();
        SetScale(normalScale);
    }

    private void OnEnable()
    {
        exitTransitionLocked = false;
        isPointerHovered = false;
        CacheReferences();
        CaptureNormalScale();
        SetNormalColorImmediate();
        SetScale(normalScale);
    }

    private void OnDisable()
    {
        exitTransitionLocked = false;
        isPointerHovered = false;

        StopColorTransition();

        SetNormalColorImmediate();
        SetScale(normalScale);
        TitleSearchWindowView.NotifyPointerExited(this);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (exitTransitionLocked)
            return;

        CacheReferences();
        if (button != null && !button.IsInteractable())
            return;

        if (isPointerHovered)
            return;

        isPointerHovered = true;

        FadeToHoverColor();
        SetScale(normalScale * Mathf.Max(1f, hoverScale));
        TitleSearchWindowView.NotifyPointerEntered(this, targetText);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (exitTransitionLocked)
            return;

        if (!isPointerHovered)
            return;

        isPointerHovered = false;
        FadeToNormalColor();
        SetScale(normalScale);
        TitleSearchWindowView.NotifyPointerExited(this);
    }

    public void LockHighlightedForExit()
    {
        CacheReferences();
        CaptureNormalScale();
        StopColorTransition();

        exitTransitionLocked = true;
        isPointerHovered = false;
        SetHoverColorImmediate();
        SetScale(normalScale);
    }

    public void LockHoveredImmediate()
    {
        CacheReferences();
        CaptureNormalScale();
        StopColorTransition();

        exitTransitionLocked = true;
        isPointerHovered = false;
        SetHoverColorImmediate();
        SetScale(normalScale * Mathf.Max(1f, hoverScale));
    }

    public void UnlockHoveredImmediate()
    {
        ResetVisualImmediate();
    }

    public void ResetVisualImmediate()
    {
        CacheReferences();
        CaptureNormalScale();
        StopColorTransition();

        exitTransitionLocked = false;
        isPointerHovered = false;
        SetNormalColorImmediate();
        SetScale(normalScale);
        TitleSearchWindowView.NotifyPointerExited(this);
    }

    public void ApplyTextColors(Color normalColor, Color hoverColor)
    {
        CacheReferences();
        hasExternalTextColors = true;
        externalNormalTextColor = normalColor;
        externalHoverTextColor = hoverColor;

        fadeVersion++;

        if (exitTransitionLocked || isPointerHovered)
            SetHoverColorImmediate();
        else
            SetNormalColorImmediate();
    }

    public void ApplyScaleStyle(float scaleMultiplier)
    {
        CaptureNormalScale();
        hoverScale = Mathf.Max(1f, scaleMultiplier);
        SetScale(isPointerHovered
            ? normalScale * hoverScale
            : normalScale);
    }

    private void CacheReferences()
    {
        if (targetText == null)
            targetText = GetComponentInChildren<TMP_Text>(true);

        if (button == null)
            button = GetComponent<Button>();
    }

    private void CaptureNormalScale()
    {
        if (hasNormalScale)
            return;

        normalScale = transform.localScale;
        hasNormalScale = true;
    }

    private void StopColorTransition()
    {
        // 이전 색상 작업은 다음 프레임에 번호를 확인하고 UI를 건드리지 않고 종료한다.
        fadeVersion++;
    }

    private void FadeTo(int alpha255)
    {
        CacheReferences();
        if (targetText == null)
            return;

        fadeVersion++;

        float targetAlpha = Mathf.Clamp(alpha255, 0, 255) / 255f;
        if (!isActiveAndEnabled || fadeDuration <= 0f)
        {
            SetAlpha01(targetAlpha);
            return;
        }

        FadeAlphaAsync(targetAlpha, fadeVersion).Forget();
    }

    private void FadeToNormalColor()
    {
        if (hasExternalTextColors)
            FadeToColor(externalNormalTextColor);
        else
            FadeTo(normalAlpha);
    }

    private void FadeToHoverColor()
    {
        if (hasExternalTextColors)
            FadeToColor(externalHoverTextColor);
        else
            FadeTo(hoverAlpha);
    }

    private void FadeToColor(Color targetColor)
    {
        CacheReferences();
        if (targetText == null)
            return;

        fadeVersion++;

        if (!isActiveAndEnabled || fadeDuration <= 0f)
        {
            SetTextColor(targetColor);
            return;
        }

        FadeColorAsync(targetColor, fadeVersion).Forget();
    }

    private async UniTask FadeColorAsync(Color targetColor, int version)
    {
        Color startColor = targetText.color;
        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / fadeDuration));
            SetTextColor(Color.LerpUnclamped(startColor, targetColor, t));
            await UniTask.NextFrame(PlayerLoopTiming.LastUpdate);
            if (this == null || version != fadeVersion)
                return;
        }

        SetTextColor(targetColor);
    }

    private async UniTask FadeAlphaAsync(float targetAlpha, int version)
    {
        float startAlpha = targetText.color.a;
        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / fadeDuration));
            SetAlpha01(Mathf.Lerp(startAlpha, targetAlpha, t));
            await UniTask.NextFrame(PlayerLoopTiming.LastUpdate);
            if (this == null || version != fadeVersion)
                return;
        }

        SetAlpha01(targetAlpha);
    }

    private void SetAlpha(int alpha255)
    {
        SetAlpha01(Mathf.Clamp(alpha255, 0, 255) / 255f);
    }

    private void SetAlpha01(float alpha)
    {
        if (targetText == null)
            return;

        Color color = targetText.color;
        color.a = Mathf.Clamp01(alpha);
        targetText.color = color;
    }

    private void SetNormalColorImmediate()
    {
        if (hasExternalTextColors)
            SetTextColor(externalNormalTextColor);
        else
            SetAlpha(normalAlpha);
    }

    private void SetHoverColorImmediate()
    {
        if (hasExternalTextColors)
            SetTextColor(externalHoverTextColor);
        else
            SetAlpha(hoverAlpha);
    }

    private void SetTextColor(Color color)
    {
        if (targetText != null)
            targetText.color = color;
    }

    private void SetScale(Vector3 scale)
    {
        if (hasNormalScale)
            transform.localScale = scale;
    }
}
