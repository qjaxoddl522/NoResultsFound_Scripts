using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class TitleSearchWindowView : MonoBehaviour
{
    private const int HangulBase = 0xAC00;
    private const int HangulLast = 0xD7A3;
    private const int MedialCount = 21;
    private const int FinalCount = 28;

    private static readonly char[] CompatibilityInitials =
    {
        'ㄱ', 'ㄲ', 'ㄴ', 'ㄷ', 'ㄸ', 'ㄹ', 'ㅁ', 'ㅂ', 'ㅃ', 'ㅅ',
        'ㅆ', 'ㅇ', 'ㅈ', 'ㅉ', 'ㅊ', 'ㅋ', 'ㅌ', 'ㅍ', 'ㅎ'
    };

    private static TitleSearchWindowView activeView;

    [Header("Text")]
    [SerializeField] private TMP_Text inputText;
    [SerializeField] private TMP_Text placeholderText;
    [SerializeField] private Image caretImage;
    [SerializeField] private RectTransform caretRect;
    [SerializeField, Min(0f)] private float textLeftPadding = 18f;
    [SerializeField, Min(0f)] private float textRightPadding = 18f;
    [SerializeField, Min(0f)] private float caretGap = 3f;

    [Header("Timing")]
    [SerializeField, Min(0.01f)] private float typingInterval = 0.09f;
    [SerializeField, Min(0.01f)] private float deletionInterval = 0.05f;
    [SerializeField, Min(0f)] private float whitespaceInterval = 0.12f;
    [SerializeField, Min(0.05f)] private float blinkInterval = 0.55f;

    [Header("Scope")]
    [SerializeField] private Transform mainButtonsRoot;

    private readonly List<string> activeStates = new List<string>();
    private Coroutine typingRoutine;
    private Component hoveredSource;
    private string requestedText = string.Empty;
    private string activeTargetText = string.Empty;
    private int activeStateCount;
    private float nextBlinkAt;
    private bool caretVisible = true;
    private bool deletionSoundPlayed;
    private CanvasGroup menuCanvasGroup;
    private bool menuWasVisible;

    private void Awake()
    {
        ResolveReferences();
        ClearImmediate();
    }

    private void OnEnable()
    {
        activeView = this;
        ResolveReferences();
        menuWasVisible = IsMenuVisible();
        ResetBlink();
    }

    private void OnDisable()
    {
        if (activeView == this)
            activeView = null;

        StopTypingRoutine();
        hoveredSource = null;
        requestedText = string.Empty;
        activeTargetText = string.Empty;
        activeStates.Clear();
        activeStateCount = 0;
        deletionSoundPlayed = false;
        SetInputText(string.Empty, false);
        SetPlaceholderVisible(true);
        SetCaretVisible(true);
    }

    private void Update()
    {
        bool menuVisible = IsMenuVisible();
        if (menuWasVisible && !menuVisible)
            ClearImmediate();
        menuWasVisible = menuVisible;

        if (caretImage == null || Time.unscaledTime < nextBlinkAt)
            return;

        SetCaretVisible(!caretVisible);
        nextBlinkAt = Time.unscaledTime + Mathf.Max(0.05f, blinkInterval);
    }

    public static void NotifyPointerEntered(Component source, TMP_Text label)
    {
        if (activeView == null || source == null || label == null)
            return;

        activeView.RequestText(source, label.text);
    }

    public static void NotifyPointerExited(Component source)
    {
        if (activeView == null || source == null)
            return;

        activeView.ReleaseText(source);
    }

    public static void ShowProgrammaticText(Component source, string text)
    {
        if (activeView == null || source == null)
            return;

        activeView.RequestProgrammaticText(source, text);
    }

    public static void ClearProgrammaticText(Component source)
    {
        if (activeView == null || source == null)
            return;

        activeView.ReleaseText(source);
    }

    private void RequestText(Component source, string text)
    {
        ResolveReferences();
        if (!IsAcceptedSource(source.transform))
            return;

        SetPlaceholderVisible(false);
        hoveredSource = source;
        requestedText = text ?? string.Empty;
        EnsureTypingRoutine();
    }

    private void RequestProgrammaticText(Component source, string text)
    {
        ResolveReferences();
        SetPlaceholderVisible(false);
        hoveredSource = source;
        requestedText = text ?? string.Empty;
        EnsureTypingRoutine();
    }

    private void ReleaseText(Component source)
    {
        if (hoveredSource != source)
            return;

        hoveredSource = null;
        requestedText = string.Empty;
        EnsureTypingRoutine();
    }

    private void EnsureTypingRoutine()
    {
        if (!isActiveAndEnabled || typingRoutine != null)
            return;

        typingRoutine = StartCoroutine(RunTypingStateMachine());
    }

    private IEnumerator RunTypingStateMachine()
    {
        while (true)
        {
            string desired = requestedText ?? string.Empty;
            if (!string.Equals(activeTargetText, desired, System.StringComparison.Ordinal))
            {
                if (activeStateCount > 0)
                {
                    ApplyState(activeStateCount - 1, !deletionSoundPlayed);
                    deletionSoundPlayed = true;
                    yield return WaitRealtime(deletionInterval);
                    continue;
                }

                deletionSoundPlayed = false;
                activeTargetText = desired;
                RebuildActiveStates(activeTargetText);
            }

            if (activeStateCount < activeStates.Count)
            {
                deletionSoundPlayed = false;
                string previous = activeStateCount > 0
                    ? activeStates[activeStateCount - 1]
                    : string.Empty;
                ApplyState(activeStateCount + 1, true);
                float delay = EndsWithNewWhitespace(previous, CurrentDisplayText)
                    ? Mathf.Max(typingInterval, whitespaceInterval)
                    : typingInterval;
                yield return WaitRealtime(delay);
                continue;
            }

            if (string.Equals(activeTargetText, requestedText, System.StringComparison.Ordinal))
            {
                if (hoveredSource == null && string.IsNullOrEmpty(requestedText))
                    SetPlaceholderVisible(true);
                break;
            }
        }

        typingRoutine = null;
    }

    private void RebuildActiveStates(string target)
    {
        activeStates.Clear();
        activeStateCount = 0;

        if (string.IsNullOrEmpty(target))
            return;

        string completed = string.Empty;
        for (int i = 0; i < target.Length; i++)
        {
            char character = target[i];
            if (character >= HangulBase && character <= HangulLast)
            {
                int syllableIndex = character - HangulBase;
                int initialIndex = syllableIndex / (MedialCount * FinalCount);
                int medialIndex = syllableIndex % (MedialCount * FinalCount) / FinalCount;
                int finalIndex = syllableIndex % FinalCount;

                activeStates.Add(completed + CompatibilityInitials[initialIndex]);

                char openSyllable = (char)(
                    HangulBase
                    + (initialIndex * MedialCount + medialIndex) * FinalCount);
                activeStates.Add(completed + openSyllable);

                if (finalIndex != 0)
                    activeStates.Add(completed + character);
            }
            else
            {
                activeStates.Add(completed + character);
            }

            completed += character;
        }
    }

    private void ApplyState(int stateCount, bool playSound)
    {
        activeStateCount = Mathf.Clamp(stateCount, 0, activeStates.Count);
        string value = CurrentDisplayText;
        SetInputText(value, true);

        if (playSound)
            SoundEventRouter.PlayTypingKeyOnce();
    }

    private string CurrentDisplayText =>
        activeStateCount > 0 && activeStateCount <= activeStates.Count
            ? activeStates[activeStateCount - 1]
            : string.Empty;

    private void ClearImmediate()
    {
        StopTypingRoutine();
        hoveredSource = null;
        requestedText = string.Empty;
        activeTargetText = string.Empty;
        activeStates.Clear();
        activeStateCount = 0;
        deletionSoundPlayed = false;
        SetInputText(string.Empty, true);
        SetPlaceholderVisible(true);
    }

    private void StopTypingRoutine()
    {
        if (typingRoutine == null)
            return;

        StopCoroutine(typingRoutine);
        typingRoutine = null;
    }

    private void SetInputText(string value, bool resetBlink)
    {
        ResolveReferences();
        if (inputText != null)
        {
            inputText.text = value ?? string.Empty;
            inputText.ForceMeshUpdate();
        }

        UpdateCaretPosition();
        if (resetBlink)
            ResetBlink();
    }

    private void UpdateCaretPosition()
    {
        if (caretRect == null)
            return;

        bool showingPlaceholder = placeholderText != null && placeholderText.gameObject.activeSelf;
        float textWidth = 0f;
        if (!showingPlaceholder && inputText != null && !string.IsNullOrEmpty(inputText.text))
            textWidth = inputText.preferredWidth;

        RectTransform fieldRect = caretRect.parent as RectTransform;
        float maxX = fieldRect != null
            ? Mathf.Max(textLeftPadding, fieldRect.rect.width - textRightPadding)
            : textLeftPadding + textWidth + caretGap;
        float x = showingPlaceholder
            ? textLeftPadding
            : Mathf.Min(maxX, textLeftPadding + textWidth + caretGap);
        caretRect.anchoredPosition = new Vector2(x, caretRect.anchoredPosition.y);
    }

    private bool IsAcceptedSource(Transform source)
    {
        if (source == null)
            return false;

        ResolveMainButtonsRoot();
        return mainButtonsRoot != null && source.IsChildOf(mainButtonsRoot);
    }

    private bool IsMenuVisible()
    {
        ResolveMenuCanvasGroup();
        return menuCanvasGroup == null || menuCanvasGroup.alpha > 0.001f;
    }

    private void ResolveReferences()
    {
        if (inputText == null)
        {
            Transform input = FindDescendant(transform, "InputText");
            if (input != null)
                inputText = input.GetComponent<TMP_Text>();
        }

        if (placeholderText == null)
        {
            Transform placeholder = FindDescendant(transform, "PlaceholderText");
            if (placeholder != null)
                placeholderText = placeholder.GetComponent<TMP_Text>();
        }

        if (caretImage == null)
        {
            Transform caret = FindDescendant(transform, "Caret");
            if (caret != null)
                caretImage = caret.GetComponent<Image>();
        }

        if (caretRect == null && caretImage != null)
            caretRect = caretImage.rectTransform;

        ResolveMainButtonsRoot();
        ResolveMenuCanvasGroup();
    }

    private void SetPlaceholderVisible(bool visible)
    {
        ResolveReferences();
        if (placeholderText == null)
            return;

        placeholderText.gameObject.SetActive(visible);
        if (visible)
            placeholderText.ForceMeshUpdate();

        UpdateCaretPosition();
    }

    private void ResolveMainButtonsRoot()
    {
        if (mainButtonsRoot != null)
            return;

        Transform scope = transform.parent;
        if (scope != null)
            mainButtonsRoot = FindDescendant(scope, "MainButtons");
    }

    private void ResolveMenuCanvasGroup()
    {
        if (menuCanvasGroup != null)
            return;

        Transform current = transform.parent;
        while (current != null)
        {
            CanvasGroup candidate = current.GetComponent<CanvasGroup>();
            if (candidate != null)
            {
                menuCanvasGroup = candidate;
                return;
            }

            current = current.parent;
        }
    }

    private void ResetBlink()
    {
        SetCaretVisible(true);
        nextBlinkAt = Time.unscaledTime + Mathf.Max(0.05f, blinkInterval);
    }

    private void SetCaretVisible(bool visible)
    {
        caretVisible = visible;
        if (caretImage != null)
            caretImage.enabled = visible;
    }

    private static bool EndsWithNewWhitespace(string previous, string current)
    {
        return current.Length > previous.Length
               && current.Length > 0
               && char.IsWhiteSpace(current[current.Length - 1]);
    }

    private static WaitForSecondsRealtime WaitRealtime(float seconds)
    {
        return new WaitForSecondsRealtime(Mathf.Max(0.01f, seconds));
    }

    private static Transform FindDescendant(Transform root, string childName)
    {
        if (root == null)
            return null;

        if (root.name == childName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindDescendant(root.GetChild(i), childName);
            if (found != null)
                return found;
        }

        return null;
    }
}
