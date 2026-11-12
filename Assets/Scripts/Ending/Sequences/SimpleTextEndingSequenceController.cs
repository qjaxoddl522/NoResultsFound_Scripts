using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.UI;

[DefaultExecutionOrder(10000)]
public sealed class SimpleTextEndingSequenceController : EndingSequenceBehaviour
{
    [Header("Text")]
    [SerializeField] private LocalizedString localizedEndingMessage = new LocalizedString();
    [SerializeField] private string endingMessage = "The end.";
    [SerializeField] private int fontSize = 36;
    [SerializeField] private Color textColor = Color.white;
    [SerializeField] private Color backgroundColor = Color.black;

    [Header("Timing")]
    [SerializeField] private float fadeInDuration = 1f;
    [SerializeField] private float holdDuration = 2.5f;
    [SerializeField] private float fadeOutDuration = 0f;
    [SerializeField] private string titleSceneName = "TitleScene";

    private Coroutine sequenceRoutine;
    private GameObject runtimeCanvasObject;
    private CanvasGroup canvasGroup;
    private TextMeshProUGUI messageLabel;

    protected override void OnPlay()
    {
        EnsureRuntimeUi();
        sequenceRoutine = StartCoroutine(PlaySequence());
    }

    protected override void OnStop()
    {
        if (sequenceRoutine != null)
        {
            StopCoroutine(sequenceRoutine);
            sequenceRoutine = null;
        }

        ClearRuntimeUi();
    }

    private IEnumerator PlaySequence()
    {
        SetAlpha(0f);

        if (messageLabel != null)
        {
            messageLabel.text = ResolveEndingMessage();
        }

        yield return FadeTo(1f, fadeInDuration);

        if (holdDuration > 0f)
        {
            yield return new WaitForSeconds(holdDuration);
        }

        if (fadeOutDuration > 0f)
        {
            yield return FadeTo(0f, fadeOutDuration);
        }

        sequenceRoutine = null;

        if (!string.IsNullOrWhiteSpace(titleSceneName))
        {
            if (Controller != null)
                Controller.PlayEndingPanelThenLoadTitle(titleSceneName);
            else
                EndingPanelController.PlayThenLoadTitle(titleSceneName);
        }
    }

    private IEnumerator FadeTo(float targetAlpha, float duration)
    {
        if (canvasGroup == null)
        {
            yield break;
        }

        float startAlpha = canvasGroup.alpha;
        if (duration <= 0f)
        {
            SetAlpha(targetAlpha);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            SetAlpha(Mathf.Lerp(startAlpha, targetAlpha, Mathf.SmoothStep(0f, 1f, t)));
            yield return null;
        }

        SetAlpha(targetAlpha);
    }

    private void EnsureRuntimeUi()
    {
        if (runtimeCanvasObject != null)
        {
            return;
        }

        runtimeCanvasObject = new GameObject(
            "Simple Text Ending Canvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasGroup),
            typeof(Image));
        runtimeCanvasObject.transform.SetParent(transform, false);

        Canvas canvas = runtimeCanvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = short.MaxValue;
        FixedAspectRatioRuntime.ConfigureOverlayCanvas(canvas);

        RectTransform rootRect = runtimeCanvasObject.GetComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        Image background = runtimeCanvasObject.GetComponent<Image>();
        background.color = backgroundColor;
        background.raycastTarget = false;

        canvasGroup = runtimeCanvasObject.GetComponent<CanvasGroup>();
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = true;

        GameObject textObject = new GameObject("Message", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(runtimeCanvasObject.transform, false);

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(96f, 96f);
        textRect.offsetMax = new Vector2(-96f, -96f);

        messageLabel = textObject.GetComponent<TextMeshProUGUI>();
        messageLabel.alignment = TextAlignmentOptions.Center;
        messageLabel.textWrappingMode = TextWrappingModes.Normal;
        messageLabel.fontSize = Mathf.Max(1, fontSize);
        messageLabel.color = textColor;
        messageLabel.text = ResolveEndingMessage();
    }

    private void ClearRuntimeUi()
    {
        if (runtimeCanvasObject == null)
        {
            return;
        }

        Destroy(runtimeCanvasObject);
        runtimeCanvasObject = null;
        canvasGroup = null;
        messageLabel = null;
    }

    private void SetAlpha(float alpha)
    {
        if (canvasGroup == null)
        {
            return;
        }

        canvasGroup.alpha = Mathf.Clamp01(alpha);
    }

    private string ResolveEndingMessage()
    {
        return EndingLocalizedStringUtility.Resolve(localizedEndingMessage, endingMessage);
    }

#if UNITY_EDITOR
    public string Editor_LegacyEndingMessage => endingMessage ?? string.Empty;

    public void Editor_ConfigureLocalization(Guid tableGuid, string key)
    {
        localizedEndingMessage = EndingLocalizedStringUtility.CreateReference(tableGuid, key);
    }
#endif

    private void OnValidate()
    {
        fontSize = Mathf.Max(1, fontSize);
        fadeInDuration = Mathf.Max(0f, fadeInDuration);
        holdDuration = Mathf.Max(0f, holdDuration);
        fadeOutDuration = Mathf.Max(0f, fadeOutDuration);
    }
}
