using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Serialization;
using UnityEngine.UI;

public sealed class FinaleDialogueUI : MonoBehaviour
{
    private const float MaximumPresentationDeltaTime = 0.05f;

    [Header("Subtitle")]
    [SerializeField] private CanvasGroup subtitleGroup;
    [SerializeField] private TMP_Text speakerText;
    [SerializeField] private TMP_Text subtitleText;
    [SerializeField] private string kimSpeakerName = "김성현";
    [SerializeField] private string playerSpeakerName = "나";
    [SerializeField] private Color kimSubtitleColor = new Color32(232, 211, 158, 255);
    [SerializeField] private Color playerSubtitleColor = new Color32(220, 235, 240, 255);

    [Header("Kim Typing")]
    [SerializeField, Min(0f)] private float kimCharacterInterval = 0.045f;

    [Header("Subtitle Stack")]
    [SerializeField, Min(1)] private int maximumVisibleEntries = 4;
    [SerializeField, Min(0.1f)] private float subtitleLifetime = 8f;
    [SerializeField, Min(0f)] private float stackMoveDuration = 0.22f;
    [SerializeField, Min(0f)] private float entryFadeDuration = 0.18f;
    [SerializeField, Min(0f)] private float entrySpacing = 10f;
    [SerializeField, Min(0f)] private float entryHorizontalPadding = 24f;
    [SerializeField, Min(0f)] private float entryVerticalPadding = 12f;
    [SerializeField, Min(0f)] private float speakerBodySpacing = 2f;
    [SerializeField, Min(0f)] private float entrySlideDistance = 20f;
    [SerializeField, Min(0f)] private float backgroundResizeDuration = 0.22f;
    [FormerlySerializedAs("entryBackgroundColor")]
    [SerializeField] private Color stackBackgroundColor = new Color(0f, 0f, 0f, 0.72f);

    [Header("Input")]
    [SerializeField] private CanvasGroup inputGroup;
    [SerializeField] private TMP_InputField inputField;
    [SerializeField] private TMP_Text inputStateText;
    [SerializeField] private string typingStateLabel = "입력";
    [SerializeField] private string readyStateLabel = "전송";

    [Header("Fade")]
    [SerializeField] private CanvasGroup fadeGroup;

    private readonly List<string> scriptedTextElements = new List<string>();
    private readonly List<SubtitleEntry> subtitleEntries = new List<SubtitleEntry>();
    private Action scriptedSubmitCallback;
    private Action<string> freeSubmitCallback;
    private int scriptedVisibleElementCount;
    private bool scriptedInputActive;
    private bool freeInputActive;
    private bool suppressSubmitCallback;
    private RectTransform stackBackgroundRect;
    private CanvasGroup stackBackgroundGroup;
    private float targetBackgroundHeight;
    private float backgroundHeightVelocity;
    private float targetBackgroundAlpha;
    private bool pauseMenuPaused;
    private float pauseStartedAt;
    private bool restoreFreeInputFocus;
    private string pausedInputText = string.Empty;
    private int pausedCaretPosition;
    private int pausedSelectionAnchorPosition;
    private int pausedSelectionFocusPosition;

    private sealed class SubtitleEntry
    {
        public RectTransform Root;
        public CanvasGroup CanvasGroup;
        public TMP_Text BodyText;
        public float TargetY;
        public float VerticalVelocity;
        public float TargetAlpha = 1f;
        public float ExpiresAt = float.PositiveInfinity;
        public bool Removing;
    }

    public CanvasGroup FadeGroup => fadeGroup;
    public bool IsPauseMenuPaused => pauseMenuPaused;

    private void Awake()
    {
        PrepareSubtitleStack();

        if (inputField != null)
            inputField.onSubmit.AddListener(HandleFreeInputSubmitted);

        InitializeHidden();
    }

    private void OnDestroy()
    {
        if (inputField != null)
            inputField.onSubmit.RemoveListener(HandleFreeInputSubmitted);
    }

    private void Update()
    {
        if (pauseMenuPaused)
            return;

        UpdateSubtitleStack();

        if (scriptedInputActive)
            UpdateScriptedInput();
    }

    private void LateUpdate()
    {
        if (pauseMenuPaused)
            return;

        // The shared pause menu handles Escape later in the same frame. Do not
        // immediately reclaim focus and move the caret before it can snapshot it.
        if (Input.GetKeyDown(KeyCode.Escape))
            return;

        if (!freeInputActive || inputField == null || inputField.isFocused)
            return;

        FocusFreeInput();
    }

    public void SetPauseMenuPaused(bool paused)
    {
        if (pauseMenuPaused == paused)
            return;

        if (paused)
        {
            pauseMenuPaused = true;
            pauseStartedAt = Time.unscaledTime;
            CaptureInputStateForPause();

            bool inputVisible = scriptedInputActive || freeInputActive;
            SetCanvasGroupVisible(inputGroup, inputVisible, false);
            return;
        }

        float pausedDuration = Mathf.Max(0f, Time.unscaledTime - pauseStartedAt);
        for (int i = 0; i < subtitleEntries.Count; i++)
        {
            SubtitleEntry entry = subtitleEntries[i];
            if (entry != null && !float.IsPositiveInfinity(entry.ExpiresAt))
                entry.ExpiresAt += pausedDuration;
        }

        pauseMenuPaused = false;

        bool inputActive = scriptedInputActive || freeInputActive;
        SetCanvasGroupVisible(inputGroup, inputActive, inputActive);
        RestoreInputStateAfterPause();
    }

    public void InitializeHidden()
    {
        scriptedInputActive = false;
        freeInputActive = false;
        scriptedSubmitCallback = null;
        freeSubmitCallback = null;
        ClearSubtitleEntries();
        SetCanvasGroupVisible(subtitleGroup, false, false);
        SetCanvasGroupVisible(inputGroup, false, false);

        if (speakerText != null)
            speakerText.text = string.Empty;
        if (subtitleText != null)
            subtitleText.text = string.Empty;
        if (inputField != null)
            inputField.SetTextWithoutNotify(string.Empty);
    }

    public void ShowSubtitle(FinaleSpeaker speaker, string text)
    {
        ShowSubtitle(speaker, text, subtitleLifetime);
    }

    public void ShowSubtitle(FinaleSpeaker speaker, string text, float lifetime)
    {
        SubtitleEntry entry = CreateSubtitleEntry(speaker, text);
        if (entry == null)
            return;

        entry.BodyText.maxVisibleCharacters = int.MaxValue;
        entry.ExpiresAt = Time.unscaledTime + Mathf.Max(0.1f, lifetime);
    }

    public IEnumerator ShowKimSubtitleTyped(string text)
    {
        yield return ShowSubtitleTyped(
            FinaleSpeaker.KimSeonghyeon,
            text,
            kimCharacterInterval,
            subtitleLifetime);
    }

    public IEnumerator ShowSubtitleTyped(
        FinaleSpeaker speaker,
        string text,
        float characterInterval,
        float lifetime)
    {
        SubtitleEntry entry = CreateSubtitleEntry(speaker, text);
        if (entry == null)
            yield break;

        entry.BodyText.maxVisibleCharacters = 0;
        entry.BodyText.ForceMeshUpdate();

        int characterCount = entry.BodyText.textInfo.characterCount;
        float interval = Mathf.Max(0f, characterInterval);
        if (interval <= 0f || characterCount <= 0)
        {
            entry.BodyText.maxVisibleCharacters = int.MaxValue;
            entry.ExpiresAt = Time.unscaledTime + Mathf.Max(0.1f, lifetime);
            yield break;
        }

        for (int visibleCount = 1; visibleCount <= characterCount; visibleCount++)
        {
            entry.BodyText.maxVisibleCharacters = visibleCount;

            if (visibleCount < characterCount)
                yield return WaitPresentationSeconds(interval);
        }

        entry.ExpiresAt = Time.unscaledTime + Mathf.Max(0.1f, lifetime);
    }

    public void HideSubtitle()
    {
        // Entries manage their own lifetime so previous lines can remain in the stack.
    }

    private void PrepareSubtitleStack()
    {
        if (subtitleGroup == null)
            return;

        Image panelImage = subtitleGroup.GetComponent<Image>();
        if (panelImage != null)
        {
            panelImage.color = Color.clear;
            panelImage.raycastTarget = false;
        }

        GameObject backgroundObject = new GameObject(
            "SubtitleStackBackground",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(CanvasGroup));
        backgroundObject.layer = subtitleGroup.gameObject.layer;
        backgroundObject.transform.SetParent(subtitleGroup.transform, false);
        backgroundObject.transform.SetAsFirstSibling();

        stackBackgroundRect = backgroundObject.GetComponent<RectTransform>();
        stackBackgroundRect.anchorMin = new Vector2(0f, 0f);
        stackBackgroundRect.anchorMax = new Vector2(1f, 0f);
        stackBackgroundRect.pivot = new Vector2(0.5f, 0f);
        stackBackgroundRect.anchoredPosition = Vector2.zero;
        stackBackgroundRect.sizeDelta = Vector2.zero;

        Image stackBackgroundImage = backgroundObject.GetComponent<Image>();
        stackBackgroundImage.color = stackBackgroundColor;
        stackBackgroundImage.raycastTarget = false;

        stackBackgroundGroup = backgroundObject.GetComponent<CanvasGroup>();
        stackBackgroundGroup.alpha = 0f;
        stackBackgroundGroup.interactable = false;
        stackBackgroundGroup.blocksRaycasts = false;
        targetBackgroundHeight = 0f;
        targetBackgroundAlpha = 0f;

        if (subtitleGroup.GetComponent<RectMask2D>() == null)
            subtitleGroup.gameObject.AddComponent<RectMask2D>();

        if (speakerText != null)
            speakerText.gameObject.SetActive(false);
        if (subtitleText != null)
            subtitleText.gameObject.SetActive(false);
    }

    private SubtitleEntry CreateSubtitleEntry(FinaleSpeaker speaker, string text)
    {
        if (subtitleGroup == null || speakerText == null || subtitleText == null)
            return null;

        Canvas.ForceUpdateCanvases();

        GameObject entryObject = new GameObject(
            $"SubtitleEntry_{subtitleEntries.Count + 1}",
            typeof(RectTransform),
            typeof(CanvasGroup));
        entryObject.layer = subtitleGroup.gameObject.layer;
        entryObject.transform.SetParent(subtitleGroup.transform, false);
        entryObject.transform.SetAsLastSibling();

        RectTransform entryRect = entryObject.GetComponent<RectTransform>();
        entryRect.anchorMin = new Vector2(0f, 0f);
        entryRect.anchorMax = new Vector2(1f, 0f);
        entryRect.pivot = new Vector2(0.5f, 0f);

        CanvasGroup entryGroup = entryObject.GetComponent<CanvasGroup>();
        entryGroup.alpha = 0f;
        entryGroup.interactable = false;
        entryGroup.blocksRaycasts = false;

        TMP_Text entrySpeaker = Instantiate(speakerText, entryRect);
        entrySpeaker.gameObject.name = "Speaker";
        entrySpeaker.gameObject.SetActive(true);
        entrySpeaker.raycastTarget = false;

        TMP_Text entryBody = Instantiate(subtitleText, entryRect);
        entryBody.gameObject.name = "Body";
        entryBody.gameObject.SetActive(true);
        entryBody.raycastTarget = false;

        Color color = speaker == FinaleSpeaker.KimSeonghyeon
            ? kimSubtitleColor
            : playerSubtitleColor;
        entrySpeaker.text = speaker == FinaleSpeaker.KimSeonghyeon
            ? kimSpeakerName
            : playerSpeakerName;
        entrySpeaker.color = color;
        entryBody.text = text ?? string.Empty;
        entryBody.color = color;
        entryBody.maxVisibleCharacters = int.MaxValue;

        float panelWidth = ((RectTransform)subtitleGroup.transform).rect.width;
        float contentWidth = Mathf.Max(100f, panelWidth - entryHorizontalPadding * 2f);
        float speakerHeight = Mathf.Ceil(Mathf.Max(
            entrySpeaker.fontSize * 1.2f,
            entrySpeaker.GetPreferredValues(entrySpeaker.text, contentWidth, Mathf.Infinity).y));
        float bodyHeight = Mathf.Ceil(Mathf.Max(
            entryBody.fontSize * 1.2f,
            entryBody.GetPreferredValues(entryBody.text, contentWidth, Mathf.Infinity).y));
        float totalHeight = entryVerticalPadding * 2f
            + speakerHeight
            + speakerBodySpacing
            + bodyHeight;

        entryRect.sizeDelta = new Vector2(0f, totalHeight);
        ConfigureEntryTextRect(
            entrySpeaker.rectTransform,
            entryHorizontalPadding,
            -entryVerticalPadding,
            speakerHeight);
        ConfigureEntryTextRect(
            entryBody.rectTransform,
            entryHorizontalPadding,
            -(entryVerticalPadding + speakerHeight + speakerBodySpacing),
            bodyHeight);

        SubtitleEntry entry = new SubtitleEntry
        {
            Root = entryRect,
            CanvasGroup = entryGroup,
            BodyText = entryBody,
            TargetAlpha = 1f
        };

        subtitleEntries.Add(entry);
        RecalculateSubtitleTargets();
        entryRect.anchoredPosition = new Vector2(0f, entry.TargetY - entrySlideDistance);
        SetCanvasGroupVisible(subtitleGroup, true, false);
        EnforceMaximumEntryCount();
        return entry;
    }

    private static void ConfigureEntryTextRect(
        RectTransform rect,
        float horizontalPadding,
        float anchoredY,
        float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, anchoredY);
        rect.sizeDelta = new Vector2(-horizontalPadding * 2f, height);
        rect.localScale = Vector3.one;
    }

    private void UpdateSubtitleStack()
    {
        float deltaTime = Mathf.Clamp(Time.unscaledDeltaTime, 0.0001f, 0.05f);
        bool removedAny = false;

        for (int i = subtitleEntries.Count - 1; i >= 0; i--)
        {
            SubtitleEntry entry = subtitleEntries[i];
            if (entry == null || entry.Root == null)
            {
                subtitleEntries.RemoveAt(i);
                removedAny = true;
                continue;
            }

            if (!entry.Removing && Time.unscaledTime >= entry.ExpiresAt)
                BeginRemovingEntry(entry);

            Vector2 position = entry.Root.anchoredPosition;
            if (stackMoveDuration <= 0f)
            {
                position.y = entry.TargetY;
            }
            else
            {
                position.y = Mathf.SmoothDamp(
                    position.y,
                    entry.TargetY,
                    ref entry.VerticalVelocity,
                    stackMoveDuration,
                    Mathf.Infinity,
                    deltaTime);
            }

            entry.Root.anchoredPosition = position;

            if (entryFadeDuration <= 0f)
            {
                entry.CanvasGroup.alpha = entry.TargetAlpha;
            }
            else
            {
                entry.CanvasGroup.alpha = Mathf.MoveTowards(
                    entry.CanvasGroup.alpha,
                    entry.TargetAlpha,
                    deltaTime / entryFadeDuration);
            }

            if (!entry.Removing || entry.CanvasGroup.alpha > 0.001f)
                continue;

            Destroy(entry.Root.gameObject);
            subtitleEntries.RemoveAt(i);
            removedAny = true;
        }

        if (removedAny)
            RecalculateSubtitleTargets();

        UpdateStackBackground(deltaTime);
    }

    private void RecalculateSubtitleTargets()
    {
        float y = 0f;
        for (int i = subtitleEntries.Count - 1; i >= 0; i--)
        {
            SubtitleEntry entry = subtitleEntries[i];
            if (entry == null || entry.Root == null || entry.Removing)
                continue;

            entry.TargetY = y;
            y += entry.Root.rect.height + entrySpacing;
        }

        float highestEdge = 0f;
        for (int i = 0; i < subtitleEntries.Count; i++)
        {
            SubtitleEntry entry = subtitleEntries[i];
            if (entry == null || entry.Root == null)
                continue;

            highestEdge = Mathf.Max(highestEdge, entry.TargetY + entry.Root.rect.height);
        }

        targetBackgroundHeight = highestEdge;
        targetBackgroundAlpha = highestEdge > 0.01f ? 1f : 0f;
    }

    private void UpdateStackBackground(float deltaTime)
    {
        if (stackBackgroundRect == null || stackBackgroundGroup == null)
        {
            if (subtitleEntries.Count == 0)
                SetCanvasGroupVisible(subtitleGroup, false, false);
            return;
        }

        Vector2 size = stackBackgroundRect.sizeDelta;
        if (backgroundResizeDuration <= 0f)
        {
            size.y = targetBackgroundHeight;
        }
        else
        {
            size.y = Mathf.SmoothDamp(
                size.y,
                targetBackgroundHeight,
                ref backgroundHeightVelocity,
                backgroundResizeDuration,
                Mathf.Infinity,
                deltaTime);
        }

        stackBackgroundRect.sizeDelta = size;

        if (entryFadeDuration <= 0f)
        {
            stackBackgroundGroup.alpha = targetBackgroundAlpha;
        }
        else
        {
            stackBackgroundGroup.alpha = Mathf.MoveTowards(
                stackBackgroundGroup.alpha,
                targetBackgroundAlpha,
                deltaTime / entryFadeDuration);
        }

        if (subtitleEntries.Count == 0
            && stackBackgroundGroup.alpha <= 0.001f
            && size.y <= 0.1f)
        {
            SetCanvasGroupVisible(subtitleGroup, false, false);
        }
    }

    private void EnforceMaximumEntryCount()
    {
        int activeCount = 0;
        for (int i = 0; i < subtitleEntries.Count; i++)
        {
            if (!subtitleEntries[i].Removing)
                activeCount++;
        }

        int allowedCount = Mathf.Max(1, maximumVisibleEntries);
        for (int i = 0; i < subtitleEntries.Count && activeCount > allowedCount; i++)
        {
            SubtitleEntry entry = subtitleEntries[i];
            if (entry.Removing)
                continue;

            BeginRemovingEntry(entry);
            activeCount--;
        }
    }

    private static void BeginRemovingEntry(SubtitleEntry entry)
    {
        if (entry == null || entry.Removing)
            return;

        entry.Removing = true;
        entry.TargetAlpha = 0f;
    }

    private void ClearSubtitleEntries()
    {
        for (int i = 0; i < subtitleEntries.Count; i++)
        {
            SubtitleEntry entry = subtitleEntries[i];
            if (entry != null && entry.Root != null)
                Destroy(entry.Root.gameObject);
        }

        subtitleEntries.Clear();
        targetBackgroundHeight = 0f;
        targetBackgroundAlpha = 0f;
        backgroundHeightVelocity = 0f;

        if (stackBackgroundRect != null)
            stackBackgroundRect.sizeDelta = Vector2.zero;
        if (stackBackgroundGroup != null)
            stackBackgroundGroup.alpha = 0f;
    }

    public void BeginScriptedInput(string targetText, Action submitted)
    {
        EndInputInternal();
        BuildTextElements(targetText ?? string.Empty, scriptedTextElements);
        scriptedVisibleElementCount = 0;
        scriptedSubmitCallback = submitted;
        scriptedInputActive = true;

        if (inputField != null)
        {
            inputField.readOnly = true;
            inputField.SetTextWithoutNotify(string.Empty);
        }

        RefreshScriptedInputState();
        SetCanvasGroupVisible(inputGroup, true, !pauseMenuPaused);
    }

    public void BeginFreeInput(Action<string> submitted)
    {
        EndInputInternal();
        freeSubmitCallback = submitted;
        freeInputActive = true;

        if (inputField != null)
        {
            inputField.readOnly = false;
            inputField.lineType = TMP_InputField.LineType.SingleLine;
            inputField.restoreOriginalTextOnEscape = false;
            inputField.SetTextWithoutNotify(string.Empty);
        }

        if (inputStateText != null)
            inputStateText.text = typingStateLabel;

        SetCanvasGroupVisible(inputGroup, true, !pauseMenuPaused);
        if (!pauseMenuPaused)
            FocusFreeInput();
    }

    public void EndInput()
    {
        EndInputInternal();
        SetCanvasGroupVisible(inputGroup, false, false);
    }

    public void SetFadeAlpha(float alpha)
    {
        if (fadeGroup == null)
            return;

        fadeGroup.alpha = Mathf.Clamp01(alpha);
        fadeGroup.interactable = false;
        fadeGroup.blocksRaycasts = alpha > 0.001f;
    }

    private void UpdateScriptedInput()
    {
        if (pauseMenuPaused)
            return;

        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            if (scriptedVisibleElementCount >= scriptedTextElements.Count)
            {
                Action callback = scriptedSubmitCallback;
                EndInput();
                callback?.Invoke();
            }

            return;
        }

        string input = Input.inputString;
        if (string.IsNullOrEmpty(input) || CountPrintableCharacters(input) <= 0)
            return;

        if (scriptedVisibleElementCount < scriptedTextElements.Count)
            scriptedVisibleElementCount++;

        RefreshScriptedInputState();
    }

    private void RefreshScriptedInputState()
    {
        if (inputField != null)
        {
            string displayed = string.Concat(
                scriptedTextElements.GetRange(0, Mathf.Min(scriptedVisibleElementCount, scriptedTextElements.Count)));
            inputField.SetTextWithoutNotify(displayed);
            inputField.MoveTextEnd(false);
        }

        if (inputStateText != null)
        {
            inputStateText.text = scriptedVisibleElementCount >= scriptedTextElements.Count
                ? readyStateLabel
                : typingStateLabel;
        }
    }

    private void HandleFreeInputSubmitted(string value)
    {
        if (pauseMenuPaused || !freeInputActive || suppressSubmitCallback)
            return;

        string trimmed = value != null ? value.Trim() : string.Empty;
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            if (inputField != null)
                inputField.SetTextWithoutNotify(string.Empty);
            FocusFreeInput();
            return;
        }

        Action<string> callback = freeSubmitCallback;
        EndInput();
        callback?.Invoke(trimmed);
    }

    private void FocusFreeInput(bool moveToEnd = true)
    {
        if (pauseMenuPaused || !freeInputActive || inputField == null)
            return;

        inputField.ActivateInputField();
        inputField.Select();
        if (moveToEnd)
            inputField.MoveTextEnd(false);

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(inputField.gameObject);
    }

    private void CaptureInputStateForPause()
    {
        restoreFreeInputFocus = freeInputActive;
        if (inputField == null)
            return;

        pausedInputText = inputField.text ?? string.Empty;
        pausedCaretPosition = inputField.caretPosition;
        pausedSelectionAnchorPosition = inputField.selectionAnchorPosition;
        pausedSelectionFocusPosition = inputField.selectionFocusPosition;

        suppressSubmitCallback = true;
        inputField.DeactivateInputField();
        suppressSubmitCallback = false;

        if (EventSystem.current == null)
            return;

        GameObject selected = EventSystem.current.currentSelectedGameObject;
        if (selected != null && selected.transform.IsChildOf(inputField.transform))
            EventSystem.current.SetSelectedGameObject(null);
    }

    private void RestoreInputStateAfterPause()
    {
        if (inputField == null)
            return;

        inputField.SetTextWithoutNotify(pausedInputText ?? string.Empty);
        if (!restoreFreeInputFocus || !freeInputActive)
            return;

        FocusFreeInput(false);

        int textLength = inputField.text != null ? inputField.text.Length : 0;
        inputField.caretPosition = Mathf.Clamp(pausedCaretPosition, 0, textLength);
        inputField.selectionAnchorPosition = Mathf.Clamp(
            pausedSelectionAnchorPosition,
            0,
            textLength);
        inputField.selectionFocusPosition = Mathf.Clamp(
            pausedSelectionFocusPosition,
            0,
            textLength);
    }

    private IEnumerator WaitPresentationSeconds(float duration)
    {
        if (duration <= 0f)
            yield break;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (!pauseMenuPaused)
            {
                elapsed += Mathf.Clamp(
                    Time.unscaledDeltaTime,
                    0.0001f,
                    MaximumPresentationDeltaTime);
            }

            yield return null;
        }
    }

    private void EndInputInternal()
    {
        scriptedInputActive = false;
        freeInputActive = false;
        scriptedSubmitCallback = null;
        freeSubmitCallback = null;

        if (inputField == null)
            return;

        suppressSubmitCallback = true;
        inputField.DeactivateInputField();
        inputField.SetTextWithoutNotify(string.Empty);
        suppressSubmitCallback = false;
    }

    private static void SetCanvasGroupVisible(CanvasGroup group, bool visible, bool interactable)
    {
        if (group == null)
            return;

        group.alpha = visible ? 1f : 0f;
        group.interactable = visible && interactable;
        group.blocksRaycasts = visible && interactable;
    }

    private static int CountPrintableCharacters(string input)
    {
        int count = 0;
        for (int i = 0; i < input.Length; i++)
        {
            if (!char.IsControl(input[i]))
                count++;
        }

        return count;
    }

    private static void BuildTextElements(string text, List<string> destination)
    {
        destination.Clear();
        TextElementEnumerator enumerator = StringInfo.GetTextElementEnumerator(text ?? string.Empty);
        while (enumerator.MoveNext())
            destination.Add(enumerator.GetTextElement());
    }
}
