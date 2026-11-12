using System.Text;
using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(TMP_InputField))]
public sealed class TMPPinSlotDisplay : MonoBehaviour
{
    [SerializeField, Min(1)] private int slotCount = 4;
    [SerializeField] private string emptySlot = "_";
    [SerializeField] private string separator = " ";

    private TMP_InputField inputField;
    private TMP_Text sourceText;
    private TMP_Text slotText;
    private string displayedValue = string.Empty;

    public void Configure(int count)
    {
        slotCount = Mathf.Max(1, count);
        Initialize();
        Refresh();
    }

    private void Awake()
    {
        Initialize();
    }

    private void OnEnable()
    {
        Initialize();
        inputField.onValueChanged.RemoveListener(HandleValueChanged);
        inputField.onValueChanged.AddListener(HandleValueChanged);
        Refresh();
    }

    private void OnDisable()
    {
        if (inputField != null)
            inputField.onValueChanged.RemoveListener(HandleValueChanged);
    }

    private void LateUpdate()
    {
        if (inputField != null
            && !string.Equals(displayedValue, inputField.text))
        {
            Refresh();
        }

        if (slotText != null && sourceText != null && slotText.font != sourceText.font)
            slotText.font = sourceText.font;
    }

    private void Initialize()
    {
        inputField ??= GetComponent<TMP_InputField>();
        sourceText = inputField.textComponent;
        EnsureSlotText();

        if (sourceText != null)
        {
            Color hidden = sourceText.color;
            hidden.a = 0f;
            sourceText.color = hidden;
        }

        if (inputField.placeholder is TMP_Text placeholderText)
        {
            Color hidden = placeholderText.color;
            hidden.a = 0f;
            placeholderText.color = hidden;
        }
    }

    private void EnsureSlotText()
    {
        if (slotText != null)
            return;

        Transform viewport = inputField.textViewport != null
            ? inputField.textViewport
            : inputField.transform;
        Transform existing = viewport.Find("Pin Slot Display");
        if (existing != null)
            slotText = existing.GetComponent<TMP_Text>();

        if (slotText == null)
        {
            GameObject displayObject = new GameObject(
                "Pin Slot Display",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
            displayObject.transform.SetParent(viewport, false);
            slotText = displayObject.GetComponent<TextMeshProUGUI>();

            RectTransform rect = displayObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        slotText.transform.SetAsLastSibling();
        slotText.raycastTarget = false;
        slotText.textWrappingMode = TextWrappingModes.NoWrap;

        if (sourceText == null)
            return;

        slotText.font = sourceText.font;
        slotText.fontSize = sourceText.fontSize;
        slotText.fontStyle = sourceText.fontStyle;
        slotText.color = sourceText.color;
        slotText.alignment = sourceText.alignment;
        slotText.margin = sourceText.margin;
    }

    private void HandleValueChanged(string _)
    {
        Refresh();
    }

    private void Refresh()
    {
        if (inputField == null || slotText == null)
            return;

        displayedValue = inputField.text ?? string.Empty;
        StringBuilder builder = new StringBuilder(slotCount * 2);
        for (int i = 0; i < slotCount; i++)
        {
            if (i > 0)
                builder.Append(separator);

            builder.Append(i < displayedValue.Length
                ? displayedValue[i].ToString()
                : emptySlot);
        }

        slotText.text = builder.ToString();
    }
}
