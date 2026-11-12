using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class EmailMailRowView : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private RectTransform rowRect;
    [SerializeField] private Image background;
    [SerializeField] private Button rowButton;
    [SerializeField] private Image bottomLine;
    [SerializeField] private TMP_Text senderLabel;
    [SerializeField] private TMP_Text subjectLabel;
    [SerializeField] private TMP_Text dateLabel;
    [SerializeField] private TMP_Text sizeLabel;

    private Action clicked;

    public RectTransform RowRect => rowRect != null ? rowRect : transform as RectTransform;
    public float PreferredHeight
    {
        get
        {
            RectTransform rect = RowRect;
            return rect != null ? Mathf.Max(1f, rect.sizeDelta.y) : 52f;
        }
    }

    private void Awake()
    {
        CacheMissingReferences();
        BindButton();
    }

    private void OnDestroy()
    {
        if (rowButton != null)
            rowButton.onClick.RemoveListener(HandleClicked);
    }

    public void Configure(
        string sender,
        string subject,
        string date,
        string size,
        bool bold,
        Color textColor,
        Color secondaryTextColor,
        Color lineColor,
        Action clickAction)
    {
        CacheMissingReferences();
        clicked = clickAction;
        BindButton();

        ConfigureLabel(senderLabel, sender, textColor, bold);
        ConfigureLabel(subjectLabel, subject, textColor, bold);
        ConfigureLabel(dateLabel, date, secondaryTextColor, false);
        ConfigureLabel(sizeLabel, size, secondaryTextColor, false);

        if (bottomLine != null)
            bottomLine.color = lineColor;
    }

    public void SetLayout(float x, float y, float width, float height)
    {
        RectTransform rect = RowRect;
        if (rect == null)
            return;

        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private void CacheMissingReferences()
    {
        if (rowRect == null)
            rowRect = transform as RectTransform;
        if (background == null)
            background = GetComponent<Image>();
        if (rowButton == null)
            rowButton = GetComponent<Button>();

        if (bottomLine == null)
            bottomLine = FindComponent<Image>("BottomLine");
        if (senderLabel == null)
            senderLabel = FindComponent<TMP_Text>("Sender");
        if (subjectLabel == null)
            subjectLabel = FindComponent<TMP_Text>("Subject");
        if (dateLabel == null)
            dateLabel = FindComponent<TMP_Text>("Date");
        if (sizeLabel == null)
            sizeLabel = FindComponent<TMP_Text>("Size");
    }

    private T FindComponent<T>(string childName) where T : Component
    {
        Transform child = transform.Find(childName);
        return child != null ? child.GetComponent<T>() : null;
    }

    private void BindButton()
    {
        if (rowButton == null)
            return;

        rowButton.onClick.RemoveListener(HandleClicked);
        rowButton.onClick.AddListener(HandleClicked);
        if (background != null)
            rowButton.targetGraphic = background;
    }

    private void HandleClicked()
    {
        clicked?.Invoke();
    }

    private static void ConfigureLabel(
        TMP_Text label,
        string value,
        Color color,
        bool bold)
    {
        if (label == null)
            return;

        label.text = value ?? string.Empty;
        label.color = color;
        label.fontStyle = bold
            ? label.fontStyle | FontStyles.Bold
            : label.fontStyle & ~FontStyles.Bold;
        label.raycastTarget = false;
    }
}
