using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class IntroScriptedCredentialField : MonoBehaviour
{
    private static readonly Color FocusedBackgroundColor =
        new Color32(251, 255, 201, 255);
    private static readonly Color InputTextColor = Color.black;

    public enum CredentialMode
    {
        FixedText,
        MaskedCount
    }

    [SerializeField] private CredentialMode mode;
    [SerializeField] private string targetText = string.Empty;
    [SerializeField, Min(1)] private int targetCharacterCount = 8;
    [SerializeField] private char maskCharacter = '*';
    [SerializeField] private TMP_Text valueText;
    [SerializeField] private Button selectionButton;
    [SerializeField] private Graphic fieldGraphic;
    [SerializeField] private Color normalColor =
        Color.white;
    [SerializeField] private Color selectedColor =
        new Color(251f / 255f, 1f, 201f / 255f, 1f);
    [SerializeField] private Color completeColor =
        new Color(0.045f, 0.17f, 0.21f, 0.98f);
    [SerializeField] private Color normalTextColor =
        new Color(0f, 0f, 0f, 1f);
    [SerializeField] private Color selectedTextColor =
        new Color(0f, 0f, 0f, 1f);

    [Header("Input Cursor")]
    [SerializeField] private string cursorText = "|";
    [SerializeField, Min(0.05f)] private float cursorBlinkInterval = 0.45f;

    private int revealedCharacterCount;
    private bool isSelected;
    private bool cursorVisible = true;
    private float cursorBlinkTimer;

    public Button SelectionButton => selectionButton;
    public int RevealedCharacterCount => revealedCharacterCount;
    public bool IsSelected => isSelected;
    public bool IsComplete => revealedCharacterCount >= RequiredCharacterCount;
    public string DisplayedValue => BuildDisplayedValue();

    private int RequiredCharacterCount => mode == CredentialMode.FixedText
        ? (targetText ?? string.Empty).Length
        : Mathf.Max(1, targetCharacterCount);

    private void Awake()
    {
        RefreshVisual();
    }

    private void Update()
    {
        if (!isSelected || valueText == null || string.IsNullOrEmpty(cursorText))
            return;

        cursorBlinkTimer += Time.unscaledDeltaTime;
        if (cursorBlinkTimer < Mathf.Max(0.05f, cursorBlinkInterval))
            return;

        cursorBlinkTimer = 0f;
        cursorVisible = !cursorVisible;
        ApplyCursorVisibility();
    }

    private void OnValidate()
    {
        targetCharacterCount = Mathf.Max(1, targetCharacterCount);
        cursorBlinkInterval = Mathf.Max(0.05f, cursorBlinkInterval);
        revealedCharacterCount = Mathf.Clamp(
            revealedCharacterCount,
            0,
            RequiredCharacterCount);
        RefreshVisual();
    }

    public void ConfigureFixedText(string value)
    {
        mode = CredentialMode.FixedText;
        targetText = value ?? string.Empty;
        revealedCharacterCount = Mathf.Clamp(
            revealedCharacterCount,
            0,
            RequiredCharacterCount);
        RefreshVisual();
    }

    public void ConfigureMaskedCount(int count, char character = '*')
    {
        mode = CredentialMode.MaskedCount;
        targetCharacterCount = Mathf.Max(1, count);
        maskCharacter = character;
        revealedCharacterCount = Mathf.Clamp(
            revealedCharacterCount,
            0,
            RequiredCharacterCount);
        RefreshVisual();
    }

    public bool RevealNext()
    {
        if (IsComplete)
            return false;

        revealedCharacterCount++;
        RefreshVisual();
        return true;
    }

    public bool RemoveLast()
    {
        if (revealedCharacterCount <= 0)
            return false;

        revealedCharacterCount--;
        RefreshVisual();
        return true;
    }

    public void ResetValue()
    {
        revealedCharacterCount = 0;
        RefreshVisual();
    }

    public void SetSelected(bool selected)
    {
        isSelected = selected;
        cursorBlinkTimer = 0f;
        cursorVisible = true;
        RefreshVisual();
    }

    private string BuildDisplayedValue()
    {
        if (revealedCharacterCount <= 0)
            return string.Empty;

        if (mode == CredentialMode.FixedText)
        {
            string safeTarget = targetText ?? string.Empty;
            int length = Mathf.Clamp(
                revealedCharacterCount,
                0,
                safeTarget.Length);
            return safeTarget.Substring(0, length);
        }

        return new string(
            maskCharacter,
            Mathf.Clamp(
                revealedCharacterCount,
                0,
                RequiredCharacterCount));
    }

    private void RefreshVisual()
    {
        // These colors communicate scripted input and must not drift through
        // scene-level prefab overrides.
        selectedColor = FocusedBackgroundColor;
        normalTextColor = InputTextColor;
        selectedTextColor = InputTextColor;

        RefreshText();

        if (fieldGraphic != null)
        {
            fieldGraphic.color = isSelected
                ? selectedColor
                : normalColor;
        }

        if (valueText != null)
        {
            valueText.color = isSelected
                ? selectedTextColor
                : normalTextColor;
        }
    }

    private void RefreshText()
    {
        if (valueText == null)
            return;

        valueText.text = BuildDisplayedValue()
            + (isSelected ? cursorText : string.Empty);
        valueText.ForceMeshUpdate();
        ApplyCursorVisibility();
    }

    private void ApplyCursorVisibility()
    {
        if (!isSelected
            || valueText == null
            || string.IsNullOrEmpty(cursorText))
        {
            return;
        }

        TMP_TextInfo textInfo = valueText.textInfo;
        if (textInfo == null || textInfo.characterCount <= 0)
            return;

        int cursorCharacterCount = Mathf.Min(
            cursorText.Length,
            textInfo.characterCount);
        int firstCursorIndex = textInfo.characterCount - cursorCharacterCount;
        byte alpha = cursorVisible
            ? (byte)Mathf.RoundToInt(Mathf.Clamp01(valueText.color.a) * 255f)
            : (byte)0;

        for (int index = firstCursorIndex;
             index < textInfo.characterCount;
             index++)
        {
            TMP_CharacterInfo character = textInfo.characterInfo[index];
            if (!character.isVisible)
                continue;

            Color32[] colors = textInfo.meshInfo[character.materialReferenceIndex]
                .colors32;
            int vertexIndex = character.vertexIndex;
            for (int corner = 0; corner < 4; corner++)
            {
                Color32 color = colors[vertexIndex + corner];
                color.a = alpha;
                colors[vertexIndex + corner] = color;
            }
        }

        valueText.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
    }
}
