using System.Collections;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class EndingPanelController : MonoBehaviour
{
    private static EndingPanelController activeController;

    [Header("Scene References")]
    [SerializeField] private CanvasGroup rootGroup;
    [SerializeField] private Image fadeBackground;
    [SerializeField] private CanvasGroup panelGroup;
    [SerializeField] private TMP_Text messageLabel;
    [SerializeField] private Image progressFill;

    [Header("Text")]
    [SerializeField] private LocalizedString localizedMessageFormat = new LocalizedString();
    [SerializeField] private string messageFormat = "당신은 진실의 {0}%까지 도달했습니다";

    [Header("Timing")]
    [SerializeField] private float progressFillDuration = 1.6f;
    [SerializeField] private float panelHoldDuration = 1.6f;
    [SerializeField] private float panelFadeDuration = 0.35f;

    private Coroutine playRoutine;

    public static bool TryPlayProgressPanel(
        float fadeInDuration,
        float fadeOutDuration,
        Color? fadeColor,
        Action completed)
    {
        if (activeController != null)
            return false;

        EndingPanelController controller = FindFirstObjectByType<EndingPanelController>(FindObjectsInactive.Include);
        if (controller == null)
        {
            Debug.LogWarning("EndingPanelController was not found in the scene. Skipping ending progress panel.");
            return false;
        }

        return controller.PlayProgressPanel(fadeInDuration, fadeOutDuration, fadeColor ?? Color.black, completed);
    }

    public static bool TryFadeLoadTitle(
        string titleSceneName,
        float fadeOutDuration,
        float fadeInDuration,
        Color? fadeColor,
        Action completed)
    {
        if (activeController != null)
            return false;

        EndingPanelController controller = FindFirstObjectByType<EndingPanelController>(FindObjectsInactive.Include);
        if (controller == null)
        {
            Debug.LogWarning("EndingPanelController was not found in the scene. Loading title scene without fade.");
            return false;
        }

        return controller.PlayTitleTransition(titleSceneName, fadeOutDuration, fadeInDuration, fadeColor ?? Color.black, completed);
    }

    public static void PlayThenLoadTitle(
        string titleSceneName,
        float fadeOutDuration = 1f,
        float fadeInDuration = 1f,
        Color? fadeColor = null)
    {
        if (activeController != null)
            return;

        EndingPanelController controller = FindFirstObjectByType<EndingPanelController>(FindObjectsInactive.Include);
        if (controller == null)
        {
            Debug.LogWarning("EndingPanelController was not found in the scene. Loading title scene without ending progress panel.");

            if (!string.IsNullOrWhiteSpace(titleSceneName))
                SceneManager.LoadScene(titleSceneName);

            return;
        }

        controller.Play(titleSceneName, fadeOutDuration, fadeInDuration, fadeColor ?? Color.black);
    }

    private bool PlayProgressPanel(float fadeInDuration, float fadeOutDuration, Color fadeColor, Action completed)
    {
        if (playRoutine != null)
            return false;

        ResolveReferences();

        if (rootGroup == null)
        {
            Debug.LogWarning("EndingPanelController has no root CanvasGroup. Skipping ending progress panel.", this);
            return false;
        }

        PrepareForPlayback(fadeColor);
        playRoutine = StartCoroutine(PlayProgressPanelSequence(fadeInDuration, fadeOutDuration, completed));
        return true;
    }

    private bool PlayTitleTransition(
        string titleSceneName,
        float fadeOutDuration,
        float fadeInDuration,
        Color fadeColor,
        Action completed)
    {
        if (playRoutine != null)
            return false;

        ResolveReferences();

        if (rootGroup == null)
        {
            Debug.LogWarning("EndingPanelController has no root CanvasGroup. Loading title scene without fade.", this);

            if (!string.IsNullOrWhiteSpace(titleSceneName))
                SceneManager.LoadScene(titleSceneName);

            completed?.Invoke();
            return false;
        }

        PrepareForPlayback(fadeColor);
        playRoutine = StartCoroutine(PlayTitleTransitionSequence(titleSceneName, fadeOutDuration, fadeInDuration, completed));
        return true;
    }

    private void Play(string titleSceneName, float fadeOutDuration, float fadeInDuration, Color fadeColor)
    {
        if (playRoutine != null)
            return;

        ResolveReferences();

        if (rootGroup == null)
        {
            Debug.LogWarning("EndingPanelController has no root CanvasGroup. Loading title scene without ending progress panel.", this);

            if (!string.IsNullOrWhiteSpace(titleSceneName))
                SceneManager.LoadScene(titleSceneName);

            return;
        }

        PrepareForPlayback(fadeColor);
        playRoutine = StartCoroutine(PlaySequence(titleSceneName, fadeOutDuration, fadeInDuration));
    }

    private void PrepareForPlayback(Color fadeColor)
    {
        activeController = this;
        gameObject.SetActive(true);
        DontDestroyOnLoad(gameObject);

        if (fadeBackground != null)
        {
            fadeBackground.color = fadeColor;
            fadeBackground.raycastTarget = true;
        }

        rootGroup.alpha = 0f;
        rootGroup.interactable = false;
        rootGroup.blocksRaycasts = true;
        SetPanelVisible(false);
    }

    private IEnumerator PlaySequence(string titleSceneName, float fadeOutDuration, float fadeInDuration)
    {
        int progress = TruthProgressRuntime.CurrentPercent;

        yield return FadeCanvasGroup(rootGroup, 1f, fadeOutDuration);

        SetPanelVisible(true);
        yield return FadeCanvasGroup(panelGroup, 1f, panelFadeDuration);
        yield return FillProgressTo(progress, progressFillDuration);

        if (panelHoldDuration > 0f)
            yield return new WaitForSeconds(panelHoldDuration);

        yield return FadeCanvasGroup(panelGroup, 0f, panelFadeDuration);
        SetPanelVisible(false);

        if (!string.IsNullOrWhiteSpace(titleSceneName))
        {
            SceneManager.LoadScene(titleSceneName);
            yield return null;
        }

        yield return FadeCanvasGroup(rootGroup, 0f, fadeInDuration);

        activeController = null;
        playRoutine = null;
        Destroy(gameObject);
    }

    private IEnumerator PlayProgressPanelSequence(float fadeInDuration, float fadeOutDuration, Action completed)
    {
        int progress = TruthProgressRuntime.CurrentPercent;

        yield return FadeCanvasGroup(rootGroup, 1f, fadeInDuration);

        SetPanelVisible(true);
        yield return FadeCanvasGroup(panelGroup, 1f, panelFadeDuration);
        yield return FillProgressTo(progress, progressFillDuration);

        if (panelHoldDuration > 0f)
            yield return new WaitForSeconds(panelHoldDuration);

        yield return FadeCanvasGroup(panelGroup, 0f, panelFadeDuration);
        SetPanelVisible(false);

        yield return FadeCanvasGroup(rootGroup, 0f, fadeOutDuration);

        activeController = null;
        playRoutine = null;
        completed?.Invoke();
    }

    private IEnumerator PlayTitleTransitionSequence(
        string titleSceneName,
        float fadeOutDuration,
        float fadeInDuration,
        Action completed)
    {
        yield return FadeCanvasGroup(rootGroup, 1f, fadeOutDuration);

        if (!string.IsNullOrWhiteSpace(titleSceneName))
        {
            SceneManager.LoadScene(titleSceneName);
            yield return null;
        }

        yield return FadeCanvasGroup(rootGroup, 0f, fadeInDuration);

        activeController = null;
        playRoutine = null;
        completed?.Invoke();
        Destroy(gameObject);
    }

    private IEnumerator FillProgressTo(int targetPercent, float duration)
    {
        if (messageLabel != null)
        {
            string format = EndingLocalizedStringUtility.Resolve(
                localizedMessageFormat,
                messageFormat);
            messageLabel.text = string.Format(format, targetPercent);
        }

        if (progressFill == null)
            yield break;

        progressFill.fillAmount = 0f;

        float targetFill = Mathf.Clamp01(targetPercent / 100f);
        float safeDuration = Mathf.Max(0f, duration);

        if (safeDuration <= 0f)
        {
            progressFill.fillAmount = targetFill;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < safeDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / safeDuration);
            progressFill.fillAmount = Mathf.Lerp(0f, targetFill, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }

        progressFill.fillAmount = targetFill;
    }

    private static IEnumerator FadeCanvasGroup(CanvasGroup canvasGroup, float targetAlpha, float duration)
    {
        if (canvasGroup == null)
            yield break;

        float startAlpha = canvasGroup.alpha;
        float safeDuration = Mathf.Max(0f, duration);

        if (safeDuration <= 0f)
        {
            canvasGroup.alpha = targetAlpha;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < safeDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / safeDuration);
            canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }

        canvasGroup.alpha = targetAlpha;
    }

    private void SetPanelVisible(bool visible)
    {
        if (panelGroup == null)
            return;

        panelGroup.gameObject.SetActive(visible);
        panelGroup.alpha = visible ? panelGroup.alpha : 0f;
    }

    private void ResolveReferences()
    {
        if (rootGroup == null)
            rootGroup = GetComponent<CanvasGroup>();

        if (fadeBackground == null)
            fadeBackground = GetChildComponent<Image>("FadeBackground");

        if (panelGroup == null)
            panelGroup = GetChildComponent<CanvasGroup>("EndingPanel");

        if (messageLabel == null)
            messageLabel = GetChildComponent<TMP_Text>("MessageText");

        if (progressFill == null)
            progressFill = GetChildComponent<Image>("ProgressBarFill");
    }

    private T GetChildComponent<T>(string childName) where T : Component
    {
        Transform child = FindChildRecursive(transform, childName);
        return child != null ? child.GetComponent<T>() : null;
    }

    private static Transform FindChildRecursive(Transform root, string childName)
    {
        if (root == null)
            return null;

        if (root.name == childName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildRecursive(root.GetChild(i), childName);
            if (found != null)
                return found;
        }

        return null;
    }

    private void OnValidate()
    {
        progressFillDuration = Mathf.Max(0f, progressFillDuration);
        panelHoldDuration = Mathf.Max(0f, panelHoldDuration);
        panelFadeDuration = Mathf.Max(0f, panelFadeDuration);
    }

#if UNITY_EDITOR
    public void Editor_ConfigureLocalization(Guid tableGuid, string key)
    {
        localizedMessageFormat = EndingLocalizedStringUtility.CreateReference(tableGuid, key);
    }
#endif
}
