using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TodoStickyNoteView : MonoBehaviour
{
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private TMP_InputField titleInput;
    [SerializeField] private TMP_InputField descriptionInput;
    [SerializeField] private Button closeButton;
    [SerializeField] private Image background;
    [SerializeField] private Color completedTextColor = new Color(0.55f, 0.55f, 0.55f, 1f);
    [Header("Story Presentation")]
    [SerializeField, Min(0f)] private float eraseSecondsPerCharacter = 0.05f;
    [SerializeField, Min(0f)] private float typeSecondsPerCharacter = 0.08f;
    [SerializeField, Min(0f)] private float completionPresentationDuration = 0.6f;
    [SerializeField, Min(0f)] private float completionHoldDuration = 0.35f;
    [Header("Auto Size")]
    [SerializeField] private bool autoResizeToText = true;
    [SerializeField] private float minimumHeight = 180f;
    [SerializeField] private float topPadding = 42f;
    [SerializeField] private float bottomPadding = 24f;
    [SerializeField] private float titleDescriptionSpacing = 8f;

    private TodoTaskState task;
    private Action<TodoStickyNoteView> closed;
    private Action<TodoTaskState, string, string> edited;
    private Color normalTitleColor = Color.white;
    private Color normalDescriptionColor = Color.white;
    private RectTransform rectTransform;

    public string TaskId => task != null ? task.TaskId : string.Empty;
    public RectTransform RectTransform
    {
        get
        {
            CacheRectTransform();
            return rectTransform;
        }
    }

    private void Awake()
    {
        CacheRectTransform();
        CacheDefaultTextColors();
    }

    private void OnDestroy()
    {
        Unbind();
    }

    public void Configure(
        TodoTaskState nextTask,
        Action<TodoStickyNoteView> onClosed,
        Action<TodoTaskState, string, string> onEdited)
    {
        Unbind();
        CacheDefaultTextColors();

        task = nextTask;
        closed = onClosed;
        edited = onEdited;

        Refresh(task);
        Bind();
    }

    public void ConfigurePresentation(Action<TodoStickyNoteView> onClosed)
    {
        Unbind();
        CacheDefaultTextColors();

        task = null;
        closed = onClosed;
        edited = null;

        PrepareReadOnlyPresentation();
        Bind();
    }

    public void ConfigurePresentationTiming(
        float eraseSecondsPerCharacter,
        float typeSecondsPerCharacter,
        float completionPresentationDuration,
        float completionHoldDuration)
    {
        this.eraseSecondsPerCharacter = Mathf.Max(0f, eraseSecondsPerCharacter);
        this.typeSecondsPerCharacter = Mathf.Max(0f, typeSecondsPerCharacter);
        this.completionPresentationDuration = Mathf.Max(0f, completionPresentationDuration);
        this.completionHoldDuration = Mathf.Max(0f, completionHoldDuration);
    }

    public void Refresh(TodoTaskState nextTask)
    {
        task = nextTask;

        if (task == null)
            return;

        bool editable = task.IsEditable;
        SetActive(titleText, !editable);
        SetActive(descriptionText, !editable);
        SetActive(titleInput, editable);
        SetActive(descriptionInput, editable);

        if (titleText != null)
            titleText.text = task.Title;

        if (descriptionText != null)
            descriptionText.text = task.Description;

        if (titleInput != null)
            titleInput.SetTextWithoutNotify(task.Title);

        if (descriptionInput != null)
            descriptionInput.SetTextWithoutNotify(task.Description);

        if (background != null)
            background.color = task.NoteColor;

        ApplyCompletedStyle(titleText, normalTitleColor);
        ApplyCompletedStyle(descriptionText, normalDescriptionColor);
        ResizeToText();
    }

    private void Bind()
    {
        if (closeButton != null && closed != null)
            closeButton.onClick.AddListener(HandleCloseClicked);

        if (titleInput != null)
            titleInput.onEndEdit.AddListener(HandleInputEdited);

        if (descriptionInput != null)
            descriptionInput.onEndEdit.AddListener(HandleInputEdited);
    }

    private void Unbind()
    {
        if (closeButton != null)
            closeButton.onClick.RemoveListener(HandleCloseClicked);

        if (titleInput != null)
            titleInput.onEndEdit.RemoveListener(HandleInputEdited);

        if (descriptionInput != null)
            descriptionInput.onEndEdit.RemoveListener(HandleInputEdited);
    }

    private void HandleCloseClicked()
    {
        closed?.Invoke(this);
    }

    private void HandleInputEdited(string _)
    {
        if (task == null)
            return;

        string title = titleInput != null ? titleInput.text : task.Title;
        string description = descriptionInput != null ? descriptionInput.text : task.Description;
        edited?.Invoke(task, title, description);
        ResizeToText();
    }

    public void SetPresentation(string title, string description, Color noteColor, bool completed)
    {
        PrepareReadOnlyPresentation();
        SetText(titleText, title);
        SetText(descriptionText, description);
        ResetVisibleCharacters();

        if (background != null)
            background.color = noteColor;

        ApplyCompletedStyle(titleText, normalTitleColor, completed);
        ApplyCompletedStyle(descriptionText, normalDescriptionColor, completed);
        ResizeToText();
    }

    public IEnumerator PlayCompletedPresentation(string title, string description, Color noteColor)
    {
        SetPresentation(title, description, noteColor, false);

        float duration = Mathf.Max(0f, completionPresentationDuration);
        if (duration <= 0f)
        {
            SetPresentation(title, description, noteColor, true);
            yield return WaitForCompletionHold();
            yield break;
        }

        float elapsed = 0f;
        bool appliedStrike = false;
        SetStrike(titleText, false);
        SetStrike(descriptionText, false);

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = EaseOutCubic(t);

            SetTweenTextColor(titleText, normalTitleColor, completedTextColor, eased);
            SetTweenTextColor(descriptionText, normalDescriptionColor, completedTextColor, eased);

            if (!appliedStrike && t >= 0.45f)
            {
                SetStrike(titleText, true);
                SetStrike(descriptionText, true);
                appliedStrike = true;
            }

            yield return null;
        }

        ApplyCompletedStyle(titleText, normalTitleColor, true);
        ApplyCompletedStyle(descriptionText, normalDescriptionColor, true);
        yield return WaitForCompletionHold();
    }

    public IEnumerator PlayEraseAndTypePresentation(string title, string description, Color noteColor)
    {
        PrepareReadOnlyPresentation();
        ResetVisibleCharacters();
        ResizeToText();

        int oldTitleCharacters = GetVisibleCharacterCount(titleText);
        int oldDescriptionCharacters = GetVisibleCharacterCount(descriptionText);
        int oldTotalCharacters = oldTitleCharacters + oldDescriptionCharacters;

        if (oldTotalCharacters > 0)
        {
            yield return PlayCombinedVisibleCount(
                oldTotalCharacters,
                0,
                oldTitleCharacters,
                eraseSecondsPerCharacter);
        }

        SetPresentation(title, description, noteColor, false);
        SetVisibleCharacters(titleText, 0);
        SetVisibleCharacters(descriptionText, 0);
        ResizeToText();

        int newTitleCharacters = GetVisibleCharacterCount(titleText);
        int newDescriptionCharacters = GetVisibleCharacterCount(descriptionText);
        int newTotalCharacters = newTitleCharacters + newDescriptionCharacters;

        if (newTotalCharacters > 0)
        {
            yield return PlayCombinedVisibleCount(
                0,
                newTotalCharacters,
                newTitleCharacters,
                typeSecondsPerCharacter);
        }

        ResetVisibleCharacters();
        ApplyCompletedStyle(titleText, normalTitleColor, false);
        ApplyCompletedStyle(descriptionText, normalDescriptionColor, false);
        ResizeToText();
    }

    private void CacheDefaultTextColors()
    {
        if (titleText != null)
            normalTitleColor = titleText.color;

        if (descriptionText != null)
            normalDescriptionColor = descriptionText.color;
    }

    private void CacheRectTransform()
    {
        if (rectTransform == null)
            rectTransform = GetComponent<RectTransform>();
    }

    private void PrepareReadOnlyPresentation()
    {
        SetActive(titleText, true);
        SetActive(descriptionText, true);
        SetActive(titleInput, false);
        SetActive(descriptionInput, false);
    }

    private void ApplyCompletedStyle(TMP_Text target, Color normalColor)
    {
        ApplyCompletedStyle(target, normalColor, task != null && task.IsCompleted);
    }

    private void ApplyCompletedStyle(TMP_Text target, Color normalColor, bool completed)
    {
        if (target == null)
            return;

        target.color = completed ? completedTextColor : normalColor;

        if (completed)
            target.fontStyle |= FontStyles.Strikethrough;
        else
            target.fontStyle &= ~FontStyles.Strikethrough;
    }

    private IEnumerator WaitForCompletionHold()
    {
        if (completionHoldDuration > 0f)
            yield return new WaitForSecondsRealtime(completionHoldDuration);
    }

    private IEnumerator PlayCombinedVisibleCount(
        int fromTotalVisible,
        int toTotalVisible,
        int titleCharacterCount,
        float secondsPerCharacter)
    {
        fromTotalVisible = Mathf.Max(0, fromTotalVisible);
        toTotalVisible = Mathf.Max(0, toTotalVisible);
        int step = toTotalVisible >= fromTotalVisible ? 1 : -1;
        float delay = Mathf.Max(0f, secondsPerCharacter);

        SetCombinedVisibleCount(fromTotalVisible, titleCharacterCount);
        if (fromTotalVisible == toTotalVisible)
            yield break;

        int visible = fromTotalVisible;
        while (visible != toTotalVisible)
        {
            visible += step;
            SetCombinedVisibleCount(visible, titleCharacterCount);

            if (delay > 0f)
                yield return new WaitForSecondsRealtime(delay);
            else
                yield return null;
        }
    }

    private void SetCombinedVisibleCount(int totalVisible, int titleCharacterCount)
    {
        int safeTitleCount = Mathf.Max(0, titleCharacterCount);
        int titleVisible = Mathf.Clamp(totalVisible, 0, safeTitleCount);
        int descriptionVisible = Mathf.Max(0, totalVisible - safeTitleCount);
        SetVisibleCharacters(titleText, titleVisible);
        SetVisibleCharacters(descriptionText, descriptionVisible);
    }

    private static int GetVisibleCharacterCount(TMP_Text target)
    {
        if (target == null)
            return 0;

        target.ForceMeshUpdate();
        return target.textInfo != null ? Mathf.Max(0, target.textInfo.characterCount) : 0;
    }

    private static void SetVisibleCharacters(TMP_Text target, int characterCount)
    {
        if (target != null)
            target.maxVisibleCharacters = Mathf.Max(0, characterCount);
    }

    private void ResetVisibleCharacters()
    {
        SetVisibleCharacters(titleText, int.MaxValue);
        SetVisibleCharacters(descriptionText, int.MaxValue);
    }

    private static void SetText(TMP_Text target, string text)
    {
        if (target != null)
            target.text = text ?? string.Empty;
    }

    private static void SetTweenTextColor(TMP_Text target, Color from, Color to, float t)
    {
        if (target != null)
            target.color = Color.Lerp(from, to, t);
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

    private void ResizeToText()
    {
        if (!autoResizeToText)
            return;

        CacheRectTransform();
        if (rectTransform == null)
            return;

        RectTransform titleRect = ResolveRectTransform(titleText, titleInput);
        RectTransform descriptionRect = ResolveRectTransform(descriptionText, descriptionInput);
        TMP_Text titleLabel = ResolveText(titleText, titleInput);
        TMP_Text descriptionLabel = ResolveText(descriptionText, descriptionInput);

        if (titleRect == null && descriptionRect == null)
            return;

        if (titleRect == null)
        {
            float singleDescriptionHeight = GetPreferredHeight(descriptionLabel, descriptionRect, descriptionRect.rect.height);
            float singleDescriptionTargetHeight = Mathf.Max(minimumHeight, topPadding + singleDescriptionHeight + bottomPadding);

            SetTopAnchoredRect(descriptionRect, topPadding, singleDescriptionHeight);
            ResizeRootKeepingTop(singleDescriptionTargetHeight);
            return;
        }

        if (descriptionRect == null)
        {
            float singleTitleHeight = GetPreferredHeight(titleLabel, titleRect, titleRect.rect.height);
            float singleTitleTargetHeight = Mathf.Max(minimumHeight, topPadding + singleTitleHeight + bottomPadding);

            SetTopAnchoredRect(titleRect, topPadding, singleTitleHeight);
            ResizeRootKeepingTop(singleTitleTargetHeight);
            return;
        }

        float titleHeight = GetPreferredHeight(titleLabel, titleRect, titleRect.rect.height);
        float descriptionHeight = GetPreferredHeight(descriptionLabel, descriptionRect, descriptionRect.rect.height);
        float targetHeight = Mathf.Max(
            minimumHeight,
            topPadding + titleHeight + titleDescriptionSpacing + descriptionHeight + bottomPadding);

        SetTopAnchoredRect(titleRect, topPadding, titleHeight);
        SetTopAnchoredRect(descriptionRect, topPadding + titleHeight + titleDescriptionSpacing, descriptionHeight);
        ResizeRootKeepingTop(targetHeight);
    }

    private void ResizeRootKeepingTop(float targetHeight)
    {
        Vector2 size = rectTransform.sizeDelta;
        float currentHeight = rectTransform.rect.height;
        if (Mathf.Approximately(currentHeight, targetHeight))
            return;

        float top = rectTransform.anchoredPosition.y + (1f - rectTransform.pivot.y) * currentHeight;
        size.y = targetHeight;
        rectTransform.sizeDelta = size;

        Vector2 position = rectTransform.anchoredPosition;
        position.y = top - (1f - rectTransform.pivot.y) * targetHeight;
        rectTransform.anchoredPosition = position;
    }

    private static void SetTopAnchoredRect(RectTransform target, float top, float height)
    {
        if (target == null)
            return;

        target.anchorMin = new Vector2(target.anchorMin.x, 1f);
        target.anchorMax = new Vector2(target.anchorMax.x, 1f);
        target.pivot = new Vector2(target.pivot.x, 1f);

        Vector2 position = target.anchoredPosition;
        position.y = -top;
        target.anchoredPosition = position;

        Vector2 size = target.sizeDelta;
        size.y = height;
        target.sizeDelta = size;
    }

    private static float GetPreferredHeight(TMP_Text text, RectTransform target, float fallbackHeight)
    {
        if (text == null || target == null)
            return Mathf.Max(1f, fallbackHeight);

        float width = Mathf.Max(1f, target.rect.width);
        text.ForceMeshUpdate();
        return Mathf.Max(1f, text.GetPreferredValues(text.text, width, 0f).y);
    }

    private static RectTransform ResolveRectTransform(Component text, TMP_InputField input)
    {
        if (input != null && input.gameObject.activeSelf)
            return input.transform as RectTransform;

        return text != null ? text.transform as RectTransform : null;
    }

    private static TMP_Text ResolveText(TMP_Text text, TMP_InputField input)
    {
        if (input != null && input.gameObject.activeSelf && input.textComponent != null)
            return input.textComponent;

        return text;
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
}
