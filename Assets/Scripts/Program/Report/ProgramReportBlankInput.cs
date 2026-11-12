using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class ProgramReportBlankInput : MonoBehaviour
{
    private const float ExpandedHeightSafetyPadding = 4f;
    private TMP_InputField inputField;
    private TMP_Text textComponent;
    private LayoutElement layoutElement;
    private RectTransform layoutRoot;
    private Image backgroundImage;
    private Image underlineImage;
    private string blankId = string.Empty;
    private float minimumWidth = 104f;
    private float maximumWidth = 320f;
    private float caretSafetyPadding = 4f;
    private Color normalBackgroundColor;
    private Color normalUnderlineColor;
    private Color incorrectBackgroundColor;
    private Color incorrectUnderlineColor;
    private float normalUnderlineThickness = 2f;
    private float incorrectUnderlineThickness = 4f;
    private bool isIncorrect;
    private bool widthRefreshPending;
    private bool expandToAvailableWidth;
    private float minimumHeight;
    private float measuredAvailableWidth;
    private TMP_FontAsset measuredFont;
    private float measuredFontSize;

    public string BlankId => blankId;
    public string Value => inputField != null ? inputField.text ?? string.Empty : string.Empty;
    public TMP_InputField InputField => inputField;
    public bool IsIncorrect => isIncorrect;

    public event Action<ProgramReportBlankInput, string> ValueChanged;
    public event Action<ProgramReportBlankInput> PreferredWidthChanged;

    public void Initialize(
        string id,
        TMP_InputField field,
        LayoutElement element,
        RectTransform rebuildRoot,
        float minWidth,
        float maxWidth,
        float caretPadding,
        Image background,
        Image underline,
        Color errorBackgroundColor,
        Color errorUnderlineColor,
        float errorUnderlineThickness,
        bool expandToAvailableWidth = false)
    {
        blankId = id ?? string.Empty;
        inputField = field;
        textComponent = inputField != null ? inputField.textComponent : null;
        layoutElement = element;
        layoutRoot = rebuildRoot;
        backgroundImage = background;
        underlineImage = underline;
        minimumWidth = Mathf.Max(1f, minWidth);
        maximumWidth = Mathf.Max(minimumWidth, maxWidth);
        caretSafetyPadding = Mathf.Max(0f, caretPadding);
        this.expandToAvailableWidth = expandToAvailableWidth;
        minimumHeight = layoutElement != null ? Mathf.Max(1f, layoutElement.minHeight) : 34f;
        if (expandToAvailableWidth && inputField != null)
        {
            inputField.lineType = TMP_InputField.LineType.MultiLineSubmit;
            inputField.onValidateInput += ValidateExpandedCharacter;
        }
        normalBackgroundColor = backgroundImage != null
            ? backgroundImage.color
            : Color.clear;
        normalUnderlineColor = underlineImage != null
            ? underlineImage.color
            : Color.clear;
        incorrectBackgroundColor = errorBackgroundColor;
        incorrectUnderlineColor = errorUnderlineColor;
        normalUnderlineThickness = underlineImage != null
            ? Mathf.Max(0f, underlineImage.rectTransform.sizeDelta.y)
            : 2f;
        incorrectUnderlineThickness = Mathf.Max(
            normalUnderlineThickness,
            errorUnderlineThickness);
        isIncorrect = false;

        if (inputField != null)
        {
            inputField.onValueChanged.RemoveListener(HandleValueChanged);
            inputField.onValueChanged.AddListener(HandleValueChanged);
        }

        widthRefreshPending = true;
        RefreshWidthFromDisplayedText();
    }

    public void SetIncorrect(bool incorrect)
    {
        isIncorrect = incorrect;

        if (backgroundImage != null)
        {
            backgroundImage.color = incorrect
                ? incorrectBackgroundColor
                : normalBackgroundColor;
        }

        if (underlineImage == null)
            return;

        underlineImage.color = incorrect
            ? incorrectUnderlineColor
            : normalUnderlineColor;

        RectTransform underlineRect = underlineImage.rectTransform;
        Vector2 sizeDelta = underlineRect.sizeDelta;
        sizeDelta.y = incorrect
            ? incorrectUnderlineThickness
            : normalUnderlineThickness;
        underlineRect.sizeDelta = sizeDelta;
    }

    public void SetValueWithoutNotify(string value)
    {
        if (inputField == null)
            return;

        inputField.SetTextWithoutNotify(value ?? string.Empty);
        widthRefreshPending = true;
        RefreshWidthFromDisplayedText();
    }

    public void Activate()
    {
        if (inputField == null || !inputField.isActiveAndEnabled)
            return;

        inputField.ActivateInputField();
        inputField.caretPosition = inputField.text?.Length ?? 0;
    }

    private void OnDestroy()
    {
        if (inputField != null)
            inputField.onValueChanged.RemoveListener(HandleValueChanged);
    }

    private void HandleValueChanged(string value)
    {
        widthRefreshPending = true;
        ValueChanged?.Invoke(this, value ?? string.Empty);
    }

    private void LateUpdate()
    {
        if (inputField == null
            || (!widthRefreshPending && !inputField.isFocused && !ExpandedLayoutChanged()))
        {
            return;
        }

        RefreshWidthFromDisplayedText();
    }

    private void RefreshWidthFromDisplayedText()
    {
        widthRefreshPending = false;
        if (layoutElement == null || inputField == null)
            return;

        if (expandToAvailableWidth && textComponent != null)
        {
            textComponent.textWrappingMode = TextWrappingModes.PreserveWhitespace;
            // Geometry alignment pins TMP's caret to the middle on every line.
            textComponent.verticalAlignment = VerticalAlignmentOptions.Middle;
        }

        // TMP_InputField.text can differ from the string currently displayed
        // while an IME composition is active. Force TMP to assemble that visual
        // string first, then use the input field's own preferred width so font
        // fallback metrics and viewport padding are included.
        inputField.ForceLabelUpdate();
        if (textComponent != null)
            textComponent.ForceMeshUpdate();

        float preferredWidth = inputField.preferredWidth + caretSafetyPadding;
        float widthLimit = expandToAvailableWidth ? GetAvailableWidth() : maximumWidth;
        float nextWidth = Mathf.Clamp(preferredWidth, Mathf.Min(minimumWidth, widthLimit), widthLimit);
        float nextHeight = layoutElement.preferredHeight;
        if (expandToAvailableWidth && textComponent != null)
        {
            measuredAvailableWidth = widthLimit;
            measuredFont = textComponent.font;
            measuredFontSize = textComponent.fontSize;
            RectTransform viewport = inputField.textViewport;
            float horizontalPadding = viewport != null ? viewport.offsetMin.x - viewport.offsetMax.x : 0f;
            float verticalPadding = viewport != null ? viewport.offsetMin.y - viewport.offsetMax.y : 0f;
            float textWidth = Mathf.Max(1f, nextWidth - horizontalPadding - caretSafetyPadding);
            float textHeight = textComponent.GetPreferredValues(
                textComponent.text, textWidth, float.PositiveInfinity).y;
            nextHeight = Mathf.Max(
                minimumHeight, Mathf.Ceil(textHeight + verticalPadding + ExpandedHeightSafetyPadding));
            textComponent.ForceMeshUpdate();
        }

        if (Mathf.Abs(layoutElement.preferredWidth - nextWidth) < 0.1f
            && (!expandToAvailableWidth || Mathf.Abs(layoutElement.preferredHeight - nextHeight) < 0.1f))
            return;

        layoutElement.minWidth = Mathf.Min(minimumWidth, widthLimit);
        layoutElement.preferredWidth = nextWidth;
        if (expandToAvailableWidth)
            layoutElement.preferredHeight = nextHeight;

        if (transform.parent is RectTransform wordRoot)
            LayoutRebuilder.MarkLayoutForRebuild(wordRoot);

        if (layoutRoot != null)
            LayoutRebuilder.MarkLayoutForRebuild(layoutRoot);

        PreferredWidthChanged?.Invoke(this);
    }

    private static char ValidateExpandedCharacter(string value, int index, char character)
    {
        // Wrapping is visual. Tab still navigates report fields, and pasted
        // line breaks must not become part of the answer.
        return character == '\t' || character == '\r' || character == '\n' ? '\0' : character;
    }

    private bool ExpandedLayoutChanged()
    {
        return expandToAvailableWidth
            && (Mathf.Abs(measuredAvailableWidth - GetAvailableWidth()) >= 0.1f
                || (textComponent != null
                    && (measuredFont != textComponent.font || measuredFontSize != textComponent.fontSize)));
    }

    private float GetAvailableWidth()
    {
        if (layoutRoot == null || layoutRoot.rect.width <= 0f)
            return maximumWidth;

        float availableWidth = layoutRoot.rect.width;
        ProgramReportFlowLayoutGroup flow = layoutRoot.GetComponent<ProgramReportFlowLayoutGroup>();
        if (flow != null)
            availableWidth -= flow.padding.horizontal;

        // An answer and its adjacent punctuation can share one flow word.
        // Reserve the siblings' widths so that the whole word fits the page.
        if (transform.parent is RectTransform wordRoot)
        {
            HorizontalLayoutGroup row = wordRoot.GetComponent<HorizontalLayoutGroup>();
            int siblingCount = 0;
            for (int i = 0; i < wordRoot.childCount; i++)
            {
                RectTransform sibling = wordRoot.GetChild(i) as RectTransform;
                if (sibling == null || sibling == transform || !sibling.gameObject.activeSelf)
                    continue;

                availableWidth -= LayoutUtility.GetPreferredWidth(sibling);
                siblingCount++;
            }
            if (row != null)
                availableWidth -= row.padding.horizontal + row.spacing * siblingCount;
        }

        return Mathf.Max(1f, availableWidth);
    }
}
