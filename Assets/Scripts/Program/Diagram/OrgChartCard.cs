using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

public enum OrgChartFieldId
{
    Nickname = 0,
    Role = 1
}

[DisallowMultipleComponent]
public class OrgChartCard : MonoBehaviour
{
    private static readonly Guid LocalizationTableGuid = new Guid("76de58c53df97764f90e240aa55f9e59");
    private static readonly Color EditableCellColor = new Color32(255, 255, 255, 255);
    private static readonly Color EditableTextColor = new Color32(24, 24, 24, 255);
    private static readonly Color LockedTextColor = new Color32(70, 70, 70, 255);
    private const int InputCaretWidth = 1;
    private const float NicknameColumnWidth = 180f;
    private const float RoleColumnWidth = 258f;
    private const float RussianRoleFontSize = 16f;
    private const int RussianRoleLineLimit = 2;

    [Header("Data")]
    [SerializeField] private OrgChartCharacterDefinitionSO definition;
    [SerializeField] private Sprite portrait;

    [Header("Input Settings")]
    [SerializeField, Min(0.1f)] private float inputCaretBlinkRate = 2.2f;
    [SerializeField] private Color correctAnswerCellColor = new Color32(205, 205, 198, 255);

    [Header("UI References")]
    [SerializeField] private Image portraitImage;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text departmentText;
    [SerializeField] private TMP_InputField nicknameInput;
    [SerializeField] private TMP_InputField roleInput;

    private bool nicknameLocked;
    private bool roleLocked;
    private bool initialized;
    private bool russianRoleLayoutApplied;
    private bool originalRoleAutoSizing;
    private float originalRoleFontSize;
    private VerticalAlignmentOptions originalRoleVerticalAlignment;
    private int originalRoleLineLimit;
    private TMP_InputField.OnValidateInput originalRoleValidateInput;

    public OrgChartCharacterDefinitionSO Definition => definition;
    public string DefinitionId => definition != null ? definition.DefinitionId : string.Empty;
    public string Department => GetLocalizedCardValue("department", string.Empty);
    public string DisplayName => GetLocalizedCardValue("display_name", name);
    public string Nickname => GetCorrectValue(OrgChartFieldId.Nickname);
    public string Role => GetCorrectValue(OrgChartFieldId.Role);
    public Sprite Portrait => portrait;
    public bool AreAllFieldsLocked => nicknameLocked && roleLocked;
    public bool HasAnyUnlockedField => IsFieldUnlocked(OrgChartFieldId.Nickname) || IsFieldUnlocked(OrgChartFieldId.Role);

    private void Awake()
    {
        Initialize();
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;

        if (initialized)
            RefreshLocalizedData();
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
    }

    public void Initialize()
    {
        initialized = true;
        gameObject.SetActive(true);
        ApplyColumnLayout();
        ApplyStaticData();
        ApplyFieldState(OrgChartFieldId.Nickname);
        ApplyFieldState(OrgChartFieldId.Role);
    }

    public bool IsFieldUnlocked(OrgChartFieldId fieldId)
    {
        return GetInput(fieldId) != null && !IsFieldLocked(fieldId);
    }

    public bool IsFieldLocked(OrgChartFieldId fieldId)
    {
        switch (fieldId)
        {
            case OrgChartFieldId.Nickname:
                return nicknameLocked;
            case OrgChartFieldId.Role:
                return roleLocked;
            default:
                return true;
        }
    }

    public TMP_InputField GetInputField(OrgChartFieldId fieldId)
    {
        return GetInput(fieldId);
    }

    internal void ShowSubmissionPlaybackAsUnlocked()
    {
        ApplyFieldVisualState(OrgChartFieldId.Nickname, false);
        ApplyFieldVisualState(OrgChartFieldId.Role, false);
    }

    internal void RestoreSubmissionPlaybackVisuals()
    {
        ApplyFieldVisualState(
            OrgChartFieldId.Nickname,
            IsFieldLocked(OrgChartFieldId.Nickname));
        ApplyFieldVisualState(
            OrgChartFieldId.Role,
            IsFieldLocked(OrgChartFieldId.Role));
    }

    public bool IsFieldCorrect(OrgChartFieldId fieldId)
    {
        if (IsFieldLocked(fieldId))
            return true;

        TMP_InputField input = GetInput(fieldId);
        if (input == null)
            return false;

        string enteredValue = NormalizeInput(input.text);
        IReadOnlyList<string> acceptedAnswers = GetCurrentLocaleAnswers(fieldId);
        for (int i = 0; i < acceptedAnswers.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(acceptedAnswers[i]))
                continue;

            if (string.Equals(
                enteredValue,
                NormalizeInput(acceptedAnswers[i]),
                StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public string GetEnteredValue(OrgChartFieldId fieldId)
    {
        TMP_InputField input = GetInput(fieldId);
        return input != null ? input.text ?? string.Empty : string.Empty;
    }

    public bool LockFieldAsAnswer(OrgChartFieldId fieldId)
    {
        if (IsFieldLocked(fieldId) || GetInput(fieldId) == null)
            return false;

        switch (fieldId)
        {
            case OrgChartFieldId.Nickname:
                nicknameLocked = true;
                break;
            case OrgChartFieldId.Role:
                roleLocked = true;
                break;
            default:
                return false;
        }

        ApplyFieldState(fieldId);
        return true;
    }

    public OrgChartCardSnapshot ExportSnapshot()
    {
        if (!initialized)
            Initialize();

        return new OrgChartCardSnapshot
        {
            definitionId = GetSaveId(),
            nicknameValue = GetEnteredValue(OrgChartFieldId.Nickname),
            roleValue = GetEnteredValue(OrgChartFieldId.Role),
            nicknameLocked = nicknameLocked,
            roleLocked = roleLocked
        };
    }

    public void ImportSnapshot(OrgChartCardSnapshot snapshot)
    {
        if (snapshot == null)
            return;

        initialized = true;
        nicknameLocked = snapshot.nicknameLocked;
        roleLocked = snapshot.roleLocked;

        SetInputText(
            OrgChartFieldId.Nickname,
            nicknameLocked ? GetCorrectValue(OrgChartFieldId.Nickname) : snapshot.nicknameValue);
        SetInputText(
            OrgChartFieldId.Role,
            roleLocked ? GetCorrectValue(OrgChartFieldId.Role) : snapshot.roleValue);

        ApplyStaticData();
        ApplyFieldState(OrgChartFieldId.Nickname);
        ApplyFieldState(OrgChartFieldId.Role);
    }

    public int FillCorrectAnswersForDebug()
    {
        if (!initialized)
            Initialize();

        int filledFieldCount = 0;
        filledFieldCount += FillCorrectAnswerForDebug(OrgChartFieldId.Nickname);
        filledFieldCount += FillCorrectAnswerForDebug(OrgChartFieldId.Role);
        return filledFieldCount;
    }

    public int CompleteCorrectAnswersForDebug()
    {
        if (!initialized)
            Initialize();

        int completedFieldCount = 0;
        completedFieldCount += CompleteCorrectAnswerForDebug(OrgChartFieldId.Nickname);
        completedFieldCount += CompleteCorrectAnswerForDebug(OrgChartFieldId.Role);
        return completedFieldCount;
    }

    public bool HasUnavailableCorrectAnswerForDebug()
    {
        if (!initialized)
            Initialize();

        return HasUnavailableCorrectAnswerForDebug(OrgChartFieldId.Nickname) ||
               HasUnavailableCorrectAnswerForDebug(OrgChartFieldId.Role);
    }

    public string GetSaveId()
    {
        return string.IsNullOrWhiteSpace(DefinitionId) ? name : DefinitionId.Trim();
    }

    public IEnumerable<string> GetValidationMessages()
    {
        if (definition == null)
            yield return "Character Definition is missing.";
        else if (string.IsNullOrWhiteSpace(definition.DefinitionId))
            yield return "Character Definition ID is empty.";
        if (portrait == null)
            yield return "Portrait is missing.";
        if (portraitImage == null)
            yield return "Portrait Image reference is missing.";
        if (nameText == null)
            yield return "Name Text reference is missing.";
        if (departmentText == null)
            yield return "Department Text reference is missing.";
        if (nicknameInput == null)
            yield return "Nickname Input reference is missing.";
        if (roleInput == null)
            yield return "Role Input reference is missing.";
    }

    private void ApplyStaticData()
    {
        if (portraitImage != null)
        {
            portraitImage.sprite = portrait;
            portraitImage.gameObject.SetActive(portrait != null);
            portraitImage.preserveAspect = true;
            ConfigurePortraitInteraction();
        }

        SetLabel(nameText, DisplayName);
        SetLabel(departmentText, Department);
    }

    private void ApplyColumnLayout()
    {
        SetInputColumnWidth(nicknameInput, NicknameColumnWidth);
        SetInputColumnWidth(roleInput, RoleColumnWidth);
    }

    private static void SetInputColumnWidth(TMP_InputField input, float width)
    {
        if (input == null)
            return;

        RectTransform rect = input.transform as RectTransform;
        if (rect != null)
        {
            Vector2 size = rect.sizeDelta;
            size.x = width;
            rect.sizeDelta = size;
        }

        LayoutElement layout = input.GetComponent<LayoutElement>();
        if (layout == null)
            return;

        layout.minWidth = width;
        layout.preferredWidth = width;
        layout.flexibleWidth = 0f;
    }

    private void ConfigurePortraitInteraction()
    {
        if (portraitImage == null)
            return;

        SaveableBrowserImage saveableImage = portraitImage.GetComponent<SaveableBrowserImage>();

        if (portrait == null)
        {
            if (saveableImage != null)
                saveableImage.ClearRuntimeConfiguration();

            return;
        }

        if (saveableImage == null)
            saveableImage = portraitImage.gameObject.AddComponent<SaveableBrowserImage>();

        saveableImage.Configure(portrait, GetPortraitSourceId(), true);
    }

    private string GetPortraitSourceId()
    {
        string id = GetSaveId().ToLowerInvariant();
        char[] characters = id.ToCharArray();

        for (int i = 0; i < characters.Length; i++)
        {
            if (!char.IsLetterOrDigit(characters[i]))
                characters[i] = '_';
        }

        return $"orgchart_portrait_{new string(characters).Trim('_')}";
    }

    private void ApplyFieldState(OrgChartFieldId fieldId)
    {
        TMP_InputField input = GetInput(fieldId);
        if (input == null)
            return;

        bool locked = IsFieldLocked(fieldId);

        if (fieldId == OrgChartFieldId.Role)
            ApplyRoleInputLayout();
        else
            input.lineType = TMP_InputField.LineType.SingleLine;

        if (locked)
            input.SetTextWithoutNotify(GetCorrectValue(fieldId));

        input.readOnly = locked;
        input.interactable = !locked;
        input.contentType = TMP_InputField.ContentType.Standard;
        input.inputType = TMP_InputField.InputType.Standard;
        input.characterValidation = TMP_InputField.CharacterValidation.None;
        input.customCaretColor = true;
        input.caretColor = EditableTextColor;
        input.caretBlinkRate = Mathf.Max(0.1f, inputCaretBlinkRate);
        input.caretWidth = InputCaretWidth;

        OSCursorHint cursorHint = input.GetComponent<OSCursorHint>();
        if (cursorHint == null)
            cursorHint = input.gameObject.AddComponent<OSCursorHint>();

        cursorHint.SetCursorType(OSCursorType.Text);

        ColorBlock colors = input.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = Color.white;
        colors.pressedColor = Color.white;
        colors.selectedColor = Color.white;
        colors.disabledColor = Color.white;
        colors.colorMultiplier = 1f;
        input.colors = colors;

        ApplyFieldVisualState(fieldId, locked);
    }

    private void ApplyRoleInputLayout()
    {
        if (roleInput == null || roleInput.textComponent == null)
            return;

        TMP_Text text = roleInput.textComponent;
        string localeCode = GetCurrentLocale()?.Identifier.Code;
        bool russian = string.Equals(localeCode, "ru", StringComparison.OrdinalIgnoreCase)
            || (localeCode != null && localeCode.StartsWith("ru-", StringComparison.OrdinalIgnoreCase));

        if (!russian)
        {
            if (russianRoleLayoutApplied)
            {
                // Restore the saved limit while still multiline: TMP forces a
                // limit of one when this property is set in single-line mode.
                roleInput.lineLimit = originalRoleLineLimit;
                text.enableAutoSizing = originalRoleAutoSizing;
                text.fontSize = originalRoleFontSize;
                text.verticalAlignment = originalRoleVerticalAlignment;
                roleInput.onValidateInput = originalRoleValidateInput;
                russianRoleLayoutApplied = false;
            }

            roleInput.lineType = TMP_InputField.LineType.SingleLine;
            return;
        }

        if (!russianRoleLayoutApplied)
        {
            originalRoleAutoSizing = text.enableAutoSizing;
            originalRoleFontSize = text.fontSize;
            originalRoleVerticalAlignment = text.verticalAlignment;
            originalRoleLineLimit = roleInput.lineLimit;
            originalRoleValidateInput = roleInput.onValidateInput;
            russianRoleLayoutApplied = true;
        }

        // Apply the Cyrillic font before TMP enforces the two-line limit, so a
        // locale change or saved answer cannot be cut using the previous font.
        LocalizedFontManager.RegisterHierarchy(roleInput.transform);
        roleInput.lineType = TMP_InputField.LineType.MultiLineSubmit;
        text.enableAutoSizing = false;
        text.fontSize = RussianRoleFontSize;
        // TMP pins the caret to y=0 with Geometry alignment, even on wrapped
        // lines. Middle alignment follows each character's actual baseline.
        text.verticalAlignment = VerticalAlignmentOptions.Middle;
        text.textWrappingMode = TextWrappingModes.PreserveWhitespace;
        roleInput.lineLimit = RussianRoleLineLimit;
        roleInput.onValidateInput = ValidateRussianRoleInput;
    }

    private char ValidateRussianRoleInput(string value, int insertionIndex, char character)
    {
        if (originalRoleValidateInput != null)
            character = originalRoleValidateInput(value, insertionIndex, character);

        if (character == '\0')
            return '\0';

        value ??= string.Empty;
        string candidate = value.Insert(Mathf.Clamp(insertionIndex, 0, value.Length), character.ToString());
        TMP_Text label = roleInput.textComponent;
        label.textWrappingMode = TextWrappingModes.PreserveWhitespace;
        float availableWidth = Mathf.Min(label.rectTransform.rect.width, roleInput.textViewport.rect.width)
            - label.margin.x - label.margin.z - InputCaretWidth;
        if (availableWidth <= 0f)
            return '\0';

        string displayedText = label.text;
        try
        {
            // Measure the entire candidate, including trailing spaces and the
            // caret marker, before TMP inserts it or advances the caret. Truncate
            // mode can otherwise hide overflow while reporting only visible lines.
            float maximumHeight = label.GetPreferredValues("\u0410\n\u0410", availableWidth, float.PositiveInfinity).y;
            Vector2 size = label.GetPreferredValues(candidate + "\u200B", availableWidth, float.PositiveInfinity);
            return size.x <= availableWidth + 0.01f && size.y <= maximumHeight + 0.01f
                ? character
                : '\0';
        }
        finally
        {
            // Restore the current mesh and character indices before TMP handles
            // insertion or selection replacement using the existing text.
            label.SetText(displayedText);
            label.ForceMeshUpdate();
        }
    }

    private void ApplyFieldVisualState(OrgChartFieldId fieldId, bool locked)
    {
        TMP_InputField input = GetInput(fieldId);
        if (input == null)
            return;

        if (input.targetGraphic != null)
            input.targetGraphic.color = locked ? correctAnswerCellColor : EditableCellColor;

        if (input.textComponent == null)
            return;

        input.textComponent.color = locked ? LockedTextColor : EditableTextColor;
        input.textComponent.fontStyle = locked
            ? FontStyles.Bold | FontStyles.Underline
            : FontStyles.Normal;
    }

    private TMP_InputField GetInput(OrgChartFieldId fieldId)
    {
        switch (fieldId)
        {
            case OrgChartFieldId.Nickname:
                return nicknameInput;
            case OrgChartFieldId.Role:
                return roleInput;
            default:
                return null;
        }
    }

    private string GetCorrectValue(OrgChartFieldId fieldId)
    {
        IReadOnlyList<string> answers = GetCurrentLocaleAnswers(fieldId);
        for (int i = 0; i < answers.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(answers[i]))
                return answers[i].Trim();
        }

        return string.Empty;
    }

    private IReadOnlyList<string> GetCurrentLocaleAnswers(OrgChartFieldId fieldId)
    {
        return definition != null
            ? definition.GetAnswers(GetCurrentLocale(), fieldId)
            : Array.Empty<string>();
    }

    private static Locale GetCurrentLocale()
    {
        try
        {
            return LocalizationSettings.SelectedLocale;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private void SetInputText(OrgChartFieldId fieldId, string value)
    {
        TMP_InputField input = GetInput(fieldId);
        if (fieldId == OrgChartFieldId.Role)
            ApplyRoleInputLayout();
        if (input != null)
            input.SetTextWithoutNotify(value ?? string.Empty);
    }

    private int FillCorrectAnswerForDebug(OrgChartFieldId fieldId)
    {
        if (!IsFieldUnlocked(fieldId))
            return 0;

        string correctValue = GetCorrectValue(fieldId);
        if (string.IsNullOrEmpty(correctValue))
        {
            LogUnavailableCorrectAnswer(fieldId);
            return 0;
        }

        if (string.Equals(GetEnteredValue(fieldId), correctValue, StringComparison.Ordinal))
            return 0;

        SetInputText(fieldId, correctValue);
        return 1;
    }

    private int CompleteCorrectAnswerForDebug(OrgChartFieldId fieldId)
    {
        if (!IsFieldUnlocked(fieldId))
            return 0;

        string correctValue = GetCorrectValue(fieldId);
        if (string.IsNullOrEmpty(correctValue))
        {
            LogUnavailableCorrectAnswer(fieldId);
            return 0;
        }

        SetInputText(fieldId, correctValue);
        return LockFieldAsAnswer(fieldId) ? 1 : 0;
    }

    private bool HasUnavailableCorrectAnswerForDebug(OrgChartFieldId fieldId)
    {
        return IsFieldUnlocked(fieldId) && string.IsNullOrEmpty(GetCorrectValue(fieldId));
    }

    private void LogUnavailableCorrectAnswer(OrgChartFieldId fieldId)
    {
        Locale locale = GetCurrentLocale();
        string localeCode = locale != null ? locale.Identifier.Code : "<null>";
        Debug.LogError(
            $"[ProgramDiagram] No debug answer is available for definition '{DefinitionId}', " +
            $"field '{fieldId}', locale '{localeCode}'.",
            this);
    }

    private static void SetLabel(TMP_Text label, string value)
    {
        if (label == null)
            return;

        label.gameObject.SetActive(true);
        label.text = value ?? string.Empty;
        SelectableTMPText.Ensure(label);
    }

    private static string NormalizeInput(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }

    private void HandleSelectedLocaleChanged(Locale _)
    {
        if (initialized)
            RefreshLocalizedData();
    }

    private void RefreshLocalizedData()
    {
        ApplyStaticData();
        ApplyFieldState(OrgChartFieldId.Nickname);
        ApplyFieldState(OrgChartFieldId.Role);
    }

    private string GetLocalizedCardValue(string fieldName, string fallback)
    {
        if (string.IsNullOrWhiteSpace(DefinitionId))
            return fallback ?? string.Empty;

        string key = $"document.diagram.card.{DefinitionId.Trim()}.{fieldName}";

        try
        {
            if (LocalizationSettings.HasSettings &&
                LocalizationSettings.StringDatabase != null)
            {
                string localized = LocalizationSettings.StringDatabase.GetLocalizedString(
                    LocalizationTableGuid,
                    key);
                if (!string.IsNullOrWhiteSpace(localized) &&
                    !string.Equals(localized, key, StringComparison.Ordinal))
                {
                    return localized;
                }
            }
        }
        catch (Exception)
        {
            // Prefab previews and early scene initialization can run before
            // LocalizationSettings is ready, so keep the serialized fallback.
        }

        return fallback ?? string.Empty;
    }
}
