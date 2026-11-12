using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public sealed class SaveDataItem : MonoBehaviour
{
    [Serializable]
    public sealed class SelectedEvent : UnityEvent<SaveDataItem>
    {
    }

    [Header("References")]
    [SerializeField] private TMP_Text saveText;
    [SerializeField] private TMP_Text timeText;
    [SerializeField] private Button selectButton;
    [SerializeField] private Button deleteButton;

    [Header("Display")]
    [SerializeField] private string saveTextFormat = "Day {0} {1:00}:{2:00}";
    [SerializeField] private string beforeEndingSuffixFormat = " / Ending {0}";
    [SerializeField] private string unknownSaveText = "Save Data";
    [SerializeField] private string missingTimeText = "--";
    [SerializeField] private string playtimeFormat = "{0:00}:{1:00}:{2:00}";

    [Header("Events")]
    [SerializeField] private UnityEvent onSelected;
    [SerializeField] private SelectedEvent onSelectedItem;
    [SerializeField] private UnityEvent onDeleteRequested;
    [SerializeField] private SelectedEvent onDeleteItem;

    private string savePath = string.Empty;
    private GameSaveData saveData;

    public string SavePath => savePath;
    public GameSaveData SaveData => saveData;

    public event Action<SaveDataItem> Selected;
    public event Action<SaveDataItem> DeleteRequested;

    private void Awake()
    {
        BindButton();
    }

    private void OnDestroy()
    {
        if (selectButton != null)
            selectButton.onClick.RemoveListener(Select);

        if (deleteButton != null)
            deleteButton.onClick.RemoveListener(RequestDelete);
    }

    public void BindAutosave()
    {
        if (GameSaveService.TryReadAutosave(out GameSaveData loadedSaveData))
            Bind(GameSaveService.AutosavePath, loadedSaveData);
        else
            Clear();
    }

    public void Bind(string path, GameSaveData data)
    {
        savePath = path ?? string.Empty;
        saveData = data;

        if (saveText != null)
            saveText.text = BuildSaveText(data);

        if (timeText != null)
            timeText.text = BuildTimeText(data);

        SetInteractable(data != null);
    }

    public void Clear()
    {
        savePath = string.Empty;
        saveData = null;

        if (saveText != null)
            saveText.text = unknownSaveText;

        if (timeText != null)
            timeText.text = missingTimeText;

        SetInteractable(false);
    }

    public void PrepareAsEmptyVisual()
    {
        savePath = string.Empty;
        saveData = null;
        SetInteractable(false);
    }

    public void Select()
    {
        if (saveData == null)
            return;

        onSelected?.Invoke();
        onSelectedItem?.Invoke(this);
        Selected?.Invoke(this);
    }

    public void RequestDelete()
    {
        if (saveData == null)
            return;

        onDeleteRequested?.Invoke();
        onDeleteItem?.Invoke(this);
        DeleteRequested?.Invoke(this);
    }

    private void BindButton()
    {
        if (selectButton != null)
        {
            selectButton.onClick.RemoveListener(Select);
            selectButton.onClick.AddListener(Select);
        }

        if (deleteButton != null)
        {
            deleteButton.onClick.RemoveListener(RequestDelete);
            deleteButton.onClick.AddListener(RequestDelete);
        }
    }

    private void SetInteractable(bool interactable)
    {
        if (selectButton != null)
            selectButton.interactable = interactable;

        if (deleteButton != null)
            deleteButton.interactable = interactable;
    }

    private string BuildSaveText(GameSaveData data)
    {
        if (data == null)
            return unknownSaveText;

        int day = Mathf.Max(1, data.roomTime != null ? data.roomTime.currentDay : 1);
        int totalMinutes = Mathf.Max(0, data.roomTime != null ? data.roomTime.currentMinutes : 0);
        int hour = (totalMinutes / 60) % 24;
        int minute = totalMinutes % 60;

        string text = string.Format(saveTextFormat, day, hour, minute);
        if (data.beforeEndingNumber >= 0)
            text += string.Format(beforeEndingSuffixFormat, data.beforeEndingNumber);

        return text;
    }

    private string BuildTimeText(GameSaveData data)
    {
        if (data == null)
            return missingTimeText;

        float elapsedSeconds = Mathf.Max(0f, data.playtime != null ? data.playtime.elapsedSeconds : 0f);
        int totalSeconds = Mathf.FloorToInt(elapsedSeconds);
        int hours = totalSeconds / 3600;
        int minutes = (totalSeconds / 60) % 60;
        int seconds = totalSeconds % 60;

        return string.Format(playtimeFormat, hours, minutes, seconds);
    }
}
