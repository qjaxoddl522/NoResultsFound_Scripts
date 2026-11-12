using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class ProgramInputFieldWindowSaveState : MonoBehaviour, IOSProgramWindowSaveState
{
    [SerializeField] private string saveStateKey = "program.inputField";
    [SerializeField] private TMP_InputField inputField;
    [SerializeField] private bool saveText = true;
    [SerializeField] private bool saveCaret = true;
    [SerializeField] private bool saveScroll = true;
    [SerializeField] private bool saveFontSize = true;

    public string SaveStateKey => string.IsNullOrWhiteSpace(saveStateKey)
        ? "program.inputField"
        : saveStateKey.Trim();

    private void Awake()
    {
        CacheReferences();
    }

    private void OnValidate()
    {
        CacheReferences();
    }

    public string CaptureWindowStateJson()
    {
        CacheReferences();

        if (inputField == null)
            return string.Empty;

        ProgramInputFieldWindowSnapshot snapshot = new ProgramInputFieldWindowSnapshot();

        if (saveText)
            snapshot.text = inputField.text ?? string.Empty;

        if (saveCaret)
        {
            snapshot.caretPosition = inputField.caretPosition;
            snapshot.selectionAnchorPosition = inputField.selectionAnchorPosition;
            snapshot.selectionFocusPosition = inputField.selectionFocusPosition;
        }

        if (saveScroll && inputField.verticalScrollbar != null)
            snapshot.verticalScrollbarValue = inputField.verticalScrollbar.value;

        if (saveFontSize)
            snapshot.fontSize = inputField.pointSize;

        return JsonUtility.ToJson(snapshot);
    }

    public void RestoreWindowStateJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return;

        ProgramInputFieldWindowSnapshot snapshot = JsonUtility.FromJson<ProgramInputFieldWindowSnapshot>(json);
        if (snapshot == null)
            return;

        CacheReferences();

        if (inputField == null)
            return;

        if (saveText)
        {
            inputField.SetTextWithoutNotify(snapshot.text ?? string.Empty);
            GetComponent<ProgramMemoFontZoom>()?.ReportCurrentTextForAchievement();
        }

        if (saveFontSize && snapshot.fontSize > 0f)
            ApplyFontSize(snapshot.fontSize);

        inputField.ForceLabelUpdate();

        if (saveCaret)
            RestoreCaret(snapshot);

        if (saveScroll && inputField.verticalScrollbar != null)
            inputField.verticalScrollbar.value = Mathf.Clamp01(snapshot.verticalScrollbarValue);
    }

    private void CacheReferences()
    {
        if (inputField == null)
            inputField = GetComponent<TMP_InputField>();

        if (inputField == null)
            inputField = GetComponentInChildren<TMP_InputField>(true);
    }

    private void ApplyFontSize(float fontSize)
    {
        inputField.pointSize = fontSize;

        if (inputField.textComponent != null)
            inputField.textComponent.fontSize = fontSize;
    }

    private void RestoreCaret(ProgramInputFieldWindowSnapshot snapshot)
    {
        int textLength = inputField.text != null ? inputField.text.Length : 0;
        inputField.caretPosition = Mathf.Clamp(snapshot.caretPosition, 0, textLength);
        inputField.selectionAnchorPosition = Mathf.Clamp(snapshot.selectionAnchorPosition, 0, textLength);
        inputField.selectionFocusPosition = Mathf.Clamp(snapshot.selectionFocusPosition, 0, textLength);
    }

    [Serializable]
    private sealed class ProgramInputFieldWindowSnapshot
    {
        public string text = string.Empty;
        public int caretPosition;
        public int selectionAnchorPosition;
        public int selectionFocusPosition;
        public float verticalScrollbarValue = 1f;
        public float fontSize;
    }
}
