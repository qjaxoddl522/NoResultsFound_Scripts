using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TodoListItemView : MonoBehaviour
{
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private TMP_Text timeText;
    [SerializeField] private TMP_InputField titleInput;
    [SerializeField] private TMP_InputField descriptionInput;
    [SerializeField] private Button openButton;
    [SerializeField] private Button deleteButton;
    [SerializeField] private Image background;
    [SerializeField] private Color completedTextColor = new Color(0.55f, 0.55f, 0.55f, 1f);
    [SerializeField] private float addedAnimationDuration = 0.25f;
    [SerializeField] private float addedStartScale = 0.5f;
    [SerializeField] private float completedAnimationDuration = 3.0f;
    [SerializeField] private float completedStrikeDelayRatio = 0.45f;
    [SerializeField] private string overflowSuffix = "...";

    private TodoTaskState task;
    private Action<TodoTaskState> clicked;
    private Action<TodoTaskState> deleteRequested;
    private Action<TodoTaskState, string, string> edited;
    private Color normalDescriptionColor = Color.white;
    private CanvasGroup canvasGroup;
    private Coroutine visualAnimation;
    private bool isPlayingVisualAnimation;
    private Vector3 defaultScale = Vector3.one;
    private Vector2 lastDescriptionTextSize = new Vector2(float.NaN, float.NaN);

    public string TaskId => task != null ? task.TaskId : string.Empty;
    public bool IsPlayingVisualAnimation => visualAnimation != null || isPlayingVisualAnimation;
    public float CompletedAnimationDuration => completedAnimationDuration;

    private void Awake()
    {
        ResolveReferences();
        CacheVisualState();
        CacheDefaultTextColors();
    }

    private void OnDisable()
    {
        StopVisualAnimation(true);
    }

    private void OnRectTransformDimensionsChange()
    {
        RefreshFittedTextIfSizeChanged();
    }

    private void OnDestroy()
    {
        Unbind();
    }

    public void Configure(
        TodoTaskState nextTask,
        Action<TodoTaskState> onClicked,
        Action<TodoTaskState> onDeleteRequested,
        Action<TodoTaskState, string, string> onEdited)
    {
        Unbind();
        CacheDefaultTextColors();

        task = nextTask;
        clicked = onClicked;
        deleteRequested = onDeleteRequested;
        edited = onEdited;

        Refresh();
        Bind();
    }

    public void Refresh()
    {
        if (task == null)
            return;

        bool editable = task.IsEditable;
        SetActive(descriptionText, !editable);
        SetActive(timeText, !editable);
        SetActive(titleInput, editable);
        SetActive(descriptionInput, editable);

        if (descriptionText != null)
            SetFittedText(descriptionText, task.Description);

        if (timeText != null)
            timeText.text = FormatCreatedDate(task.CreatedAt);

        if (titleInput != null)
            titleInput.SetTextWithoutNotify(task.Title);

        if (descriptionInput != null)
            descriptionInput.SetTextWithoutNotify(task.Description);

        if (background != null)
            background.color = task.NoteColor;

        if (deleteButton != null)
            deleteButton.gameObject.SetActive(task.IsDeletable);

        ApplyCompletedStyle(descriptionText, normalDescriptionColor);
    }

    private void RefreshFittedTextIfSizeChanged()
    {
        if (task == null || task.IsEditable)
            return;

        bool changed = false;

        if (HasTextRectSizeChanged(descriptionText, ref lastDescriptionTextSize))
        {
            SetFittedText(descriptionText, task.Description);
            changed = true;
        }

        if (!changed)
            return;

        ApplyCompletedStyle(descriptionText, normalDescriptionColor);
    }

    public void PlayAddedAnimation()
    {
        CacheVisualState();
        StopVisualAnimation(false);
        visualAnimation = StartCoroutine(PlayAddedTween());
    }

    public void PlayCompletedAnimation()
    {
        CacheVisualState();
        StopVisualAnimation(false);
        visualAnimation = StartCoroutine(PlayCompletedTween(true));
    }

    public IEnumerator PlayCompletedAnimationAndWait()
    {
        CacheVisualState();
        StopVisualAnimation(false);
        isPlayingVisualAnimation = true;

        yield return PlayCompletedTween(true);

        isPlayingVisualAnimation = false;
    }

    private void Bind()
    {
        if (openButton != null)
            openButton.onClick.AddListener(HandleOpenClicked);

        if (deleteButton != null)
            deleteButton.onClick.AddListener(HandleDeleteClicked);

        if (titleInput != null)
            titleInput.onEndEdit.AddListener(HandleInputEdited);

        if (descriptionInput != null)
            descriptionInput.onEndEdit.AddListener(HandleInputEdited);
    }

    private void Unbind()
    {
        if (openButton != null)
            openButton.onClick.RemoveListener(HandleOpenClicked);

        if (deleteButton != null)
            deleteButton.onClick.RemoveListener(HandleDeleteClicked);

        if (titleInput != null)
            titleInput.onEndEdit.RemoveListener(HandleInputEdited);

        if (descriptionInput != null)
            descriptionInput.onEndEdit.RemoveListener(HandleInputEdited);
    }

    private void HandleOpenClicked()
    {
        clicked?.Invoke(task);
    }

    private void HandleDeleteClicked()
    {
        deleteRequested?.Invoke(task);
    }

    private void HandleInputEdited(string _)
    {
        string title = titleInput != null ? titleInput.text : task.Title;
        string description = descriptionInput != null ? descriptionInput.text : task.Description;
        edited?.Invoke(task, title, description);
    }

    private void ResolveReferences()
    {
        if (timeText == null)
            timeText = FindChildTMPTextByName(transform, "TimeText");
    }

    private void CacheDefaultTextColors()
    {
        if (descriptionText != null)
            normalDescriptionColor = descriptionText.color;
    }

    private void CacheVisualState()
    {
        defaultScale = transform.localScale;

        if (canvasGroup == null)
        {
            canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null)
                canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }
    }

    private void ApplyCompletedStyle(TMP_Text target, Color normalColor, bool forceCompleted = false)
    {
        if (target == null)
            return;

        bool completed = forceCompleted || (task != null && task.IsCompleted);
        target.color = completed ? completedTextColor : normalColor;

        if (completed)
            target.fontStyle |= FontStyles.Strikethrough;
        else
            target.fontStyle &= ~FontStyles.Strikethrough;
    }

    private IEnumerator PlayAddedTween()
    {
        float duration = Mathf.Max(0.01f, addedAnimationDuration);
        float elapsed = 0f;

        transform.localScale = defaultScale * addedStartScale;
        canvasGroup.alpha = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = EaseOutCubic(t);

            transform.localScale = Vector3.LerpUnclamped(defaultScale * addedStartScale, defaultScale, eased);
            canvasGroup.alpha = t;
            yield return null;
        }

        transform.localScale = defaultScale;
        canvasGroup.alpha = 1f;
        visualAnimation = null;
    }

    private IEnumerator PlayCompletedTween(bool forceCompletedFinalStyle)
    {
        float duration = Mathf.Max(0.01f, completedAnimationDuration);
        float elapsed = 0f;
        bool appliedStrike = false;

        PrepareCompletedTweenText(descriptionText, normalDescriptionColor);

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = EaseOutCubic(t);

            SetCompletedTweenTextColor(descriptionText, normalDescriptionColor, eased);

            if (!appliedStrike && t >= completedStrikeDelayRatio)
            {
                SetStrike(descriptionText, true);
                appliedStrike = true;
            }

            yield return null;
        }

        ApplyCompletedStyle(descriptionText, normalDescriptionColor, forceCompletedFinalStyle);
        visualAnimation = null;
    }

    private void StopVisualAnimation(bool resetVisuals)
    {
        if (visualAnimation != null)
        {
            StopCoroutine(visualAnimation);
            visualAnimation = null;
        }

        isPlayingVisualAnimation = false;

        if (!resetVisuals)
            return;

        transform.localScale = defaultScale;

        if (canvasGroup != null)
            canvasGroup.alpha = 1f;
    }

    private void PrepareCompletedTweenText(TMP_Text target, Color normalColor)
    {
        if (target == null)
            return;

        target.color = normalColor;
        SetStrike(target, false);
    }

    private void SetCompletedTweenTextColor(TMP_Text target, Color normalColor, float t)
    {
        if (target != null)
            target.color = Color.Lerp(normalColor, completedTextColor, t);
    }

    private void SetFittedText(TMP_Text target, string source)
    {
        if (target == null)
            return;

        target.overflowMode = TextOverflowModes.Truncate;
        target.text = FitTextWithEllipsis(target, source);
        CacheTextRectSize(target);
    }

    private void CacheTextRectSize(TMP_Text target)
    {
        if (target == descriptionText)
            lastDescriptionTextSize = GetTextRectSize(target);
    }

    private string FitTextWithEllipsis(TMP_Text target, string source)
    {
        if (target == null)
            return string.Empty;

        string text = source ?? string.Empty;
        if (Fits(target, text))
            return text;

        string suffix = overflowSuffix ?? string.Empty;
        if (!Fits(target, suffix))
            return string.Empty;

        int low = 0;
        int high = text.Length;
        int bestLength = 0;

        while (low <= high)
        {
            int mid = (low + high) / 2;
            string candidate = TrimEndForDisplay(text.Substring(0, mid)) + suffix;

            if (Fits(target, candidate))
            {
                bestLength = mid;
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
            }
        }

        if (bestLength <= 0)
            return suffix;

        int wordSafeLength = FindPreviousWhitespace(text, bestLength);
        if (wordSafeLength > 0)
        {
            string wordSafeCandidate = TrimEndForDisplay(text.Substring(0, wordSafeLength)) + suffix;
            if (Fits(target, wordSafeCandidate))
                return wordSafeCandidate;
        }

        return TrimEndForDisplay(text.Substring(0, bestLength)) + suffix;
    }

    private static bool Fits(TMP_Text target, string text)
    {
        RectTransform rectTransform = target.transform as RectTransform;
        if (rectTransform == null)
            return true;

        float width = Mathf.Max(1f, rectTransform.rect.width);
        float height = Mathf.Max(1f, rectTransform.rect.height);
        Vector2 preferred = target.GetPreferredValues(text ?? string.Empty, width, height);
        return preferred.x <= width + 0.5f && preferred.y <= height + 0.5f;
    }

    private static bool HasTextRectSizeChanged(TMP_Text target, ref Vector2 lastSize)
    {
        if (target == null || !target.gameObject.activeInHierarchy)
            return false;

        Vector2 currentSize = GetTextRectSize(target);
        if (Approximately(currentSize, lastSize))
            return false;

        lastSize = currentSize;
        return true;
    }

    private static Vector2 GetTextRectSize(TMP_Text target)
    {
        RectTransform rectTransform = target != null ? target.transform as RectTransform : null;
        return rectTransform != null ? rectTransform.rect.size : Vector2.zero;
    }

    private static bool Approximately(Vector2 a, Vector2 b)
    {
        return Mathf.Approximately(a.x, b.x) && Mathf.Approximately(a.y, b.y);
    }

    private static int FindPreviousWhitespace(string text, int startIndex)
    {
        if (string.IsNullOrEmpty(text))
            return -1;

        int index = Mathf.Clamp(startIndex - 1, 0, text.Length - 1);
        for (int i = index; i >= 0; i--)
        {
            if (char.IsWhiteSpace(text[i]))
                return i;
        }

        return -1;
    }

    private static string TrimEndForDisplay(string text)
    {
        return string.IsNullOrEmpty(text) ? string.Empty : text.TrimEnd();
    }

    private static void SetStrike(TMP_Text target, bool active)
    {
        if (target == null)
            return;

        if (active)
            target.fontStyle |= FontStyles.Strikethrough;
        else
            target.fontStyle &= ~FontStyles.Strikethrough;
    }

    private static float EaseOutCubic(float t)
    {
        float x = 1f - t;
        return 1f - x * x * x;
    }

    private static void SetActive(Component component, bool active)
    {
        if (component != null)
            component.gameObject.SetActive(active);
    }

    private static string FormatCreatedDate(DateTime createdAt)
    {
        if (createdAt == default)
            return string.Empty;

        return $"{createdAt.Month}월 {createdAt.Day}일";
    }

    private static TMP_Text FindChildTMPTextByName(Transform root, string targetName)
    {
        if (root == null || string.IsNullOrWhiteSpace(targetName))
            return null;

        TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] != null && texts[i].name == targetName)
                return texts[i];
        }

        return null;
    }
}
