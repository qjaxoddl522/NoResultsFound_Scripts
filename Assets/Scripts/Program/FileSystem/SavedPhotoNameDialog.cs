using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class SavedPhotoNameDialog : MonoBehaviour
{
    private const string ConfirmLabel = "\uD655\uC778";
    private const string CancelLabel = "\uCDE8\uC18C";
    private const string PlaceholderLabel = "\uD30C\uC77C\uBA85";
    private const string EmptyFileNameMessage = "\uD30C\uC77C\uBA85\uC744 \uC785\uB825\uD558\uC138\uC694.";

    private static SavedPhotoNameDialog activeDialog;

    private Action<string> confirmed;
    private TMP_InputField inputField;
    private TMP_Text errorText;

    public static void Show(Component context, string title, string initialValue, Action<string> onConfirmed)
    {
        HideActive();

        if (context == null)
            return;

        RectTransform parent = ResolveParent(context);
        if (parent == null)
            return;

        GameObject overlayObject = new GameObject(
            "SavedPhotoNameDialogOverlay",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(SavedPhotoNameDialog));
        overlayObject.layer = parent.gameObject.layer;
        overlayObject.transform.SetParent(parent, false);
        overlayObject.transform.SetAsLastSibling();

        SavedPhotoNameDialog dialog = overlayObject.GetComponent<SavedPhotoNameDialog>();
        dialog.confirmed = onConfirmed;

        RectTransform overlayRect = overlayObject.GetComponent<RectTransform>();
        StretchToParent(overlayRect);

        Image overlayImage = overlayObject.GetComponent<Image>();
        overlayImage.color = new Color(0f, 0f, 0f, 0.18f);
        overlayImage.raycastTarget = true;

        dialog.CreatePanel(overlayRect, title, initialValue);
        activeDialog = dialog;
    }

    public static void HideActive()
    {
        if (activeDialog == null)
            return;

        SavedPhotoNameDialog dialog = activeDialog;
        activeDialog = null;

        if (dialog != null)
            Destroy(dialog.gameObject);
    }

    private static RectTransform ResolveParent(Component context)
    {
        OSProgramWindow window = context.GetComponentInParent<OSProgramWindow>(true);
        if (window != null && window.transform is RectTransform windowRect)
            return windowRect;

        Canvas canvas = context.GetComponentInParent<Canvas>();
        if (canvas != null && canvas.transform is RectTransform canvasRect)
            return canvasRect;

        return context.transform as RectTransform;
    }

    private void CreatePanel(RectTransform overlayRect, string title, string initialValue)
    {
        GameObject panelObject = new GameObject(
            "SavedPhotoNameDialog",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        panelObject.layer = gameObject.layer;
        panelObject.transform.SetParent(overlayRect, false);

        RectTransform panelRect = panelObject.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.anchoredPosition = Vector2.zero;
        panelRect.sizeDelta = new Vector2(360f, 176f);

        Image panelImage = panelObject.GetComponent<Image>();
        panelImage.color = new Color(0.92f, 0.92f, 0.86f, 1f);
        panelImage.raycastTarget = true;

        CreateTitle(panelRect, title);
        CreateInput(panelRect, initialValue);
        CreateErrorText(panelRect);
        CreateButton(panelRect, "ConfirmButton", ConfirmLabel, new Vector2(-52f, 24f), Confirm);
        CreateButton(panelRect, "CancelButton", CancelLabel, new Vector2(52f, 24f), HideActive);

        StartCoroutine(FocusInputNextFrame());
    }

    private void CreateTitle(RectTransform parent, string title)
    {
        GameObject textObject = new GameObject(
            "Title",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        textObject.layer = gameObject.layer;
        textObject.transform.SetParent(parent, false);

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0f, 1f);
        textRect.anchorMax = new Vector2(1f, 1f);
        textRect.pivot = new Vector2(0.5f, 1f);
        textRect.offsetMin = new Vector2(18f, -48f);
        textRect.offsetMax = new Vector2(-18f, -14f);

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.text = title ?? string.Empty;
        text.fontSize = 20f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.black;
        text.raycastTarget = false;
    }

    private void CreateInput(RectTransform parent, string initialValue)
    {
        GameObject inputObject = new GameObject(
            "FileNameInput",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(TMP_InputField));
        inputObject.layer = gameObject.layer;
        inputObject.transform.SetParent(parent, false);

        RectTransform inputRect = inputObject.GetComponent<RectTransform>();
        inputRect.anchorMin = new Vector2(0f, 1f);
        inputRect.anchorMax = new Vector2(1f, 1f);
        inputRect.pivot = new Vector2(0.5f, 1f);
        inputRect.offsetMin = new Vector2(24f, -94f);
        inputRect.offsetMax = new Vector2(-24f, -58f);

        Image background = inputObject.GetComponent<Image>();
        background.color = Color.white;
        background.raycastTarget = true;

        inputField = inputObject.GetComponent<TMP_InputField>();
        inputField.transition = Selectable.Transition.None;
        inputField.textViewport = CreateInputTextViewport(inputRect);
        inputField.textComponent = CreateInputText(inputField.textViewport, "Text", string.Empty, false);
        inputField.placeholder = CreateInputText(inputField.textViewport, "Placeholder", PlaceholderLabel, true);
        inputField.text = initialValue ?? string.Empty;
        inputField.lineType = TMP_InputField.LineType.SingleLine;
        inputField.onSubmit.AddListener(_ => Confirm());
    }

    private RectTransform CreateInputTextViewport(RectTransform parent)
    {
        GameObject viewportObject = new GameObject("TextViewport", typeof(RectTransform), typeof(RectMask2D));
        viewportObject.layer = gameObject.layer;
        viewportObject.transform.SetParent(parent, false);

        RectTransform viewportRect = viewportObject.GetComponent<RectTransform>();
        viewportRect.anchorMin = Vector2.zero;
        viewportRect.anchorMax = Vector2.one;
        viewportRect.offsetMin = new Vector2(8f, 2f);
        viewportRect.offsetMax = new Vector2(-8f, -2f);
        return viewportRect;
    }

    private TextMeshProUGUI CreateInputText(RectTransform parent, string objectName, string textValue, bool placeholder)
    {
        GameObject textObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        textObject.layer = gameObject.layer;
        textObject.transform.SetParent(parent, false);

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.text = textValue;
        text.fontSize = 18f;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.color = placeholder ? new Color(0.45f, 0.45f, 0.45f, 0.8f) : Color.black;
        text.raycastTarget = false;
        return text;
    }

    private void CreateErrorText(RectTransform parent)
    {
        GameObject textObject = new GameObject(
            "ErrorText",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        textObject.layer = gameObject.layer;
        textObject.transform.SetParent(parent, false);

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0f, 1f);
        textRect.anchorMax = new Vector2(1f, 1f);
        textRect.pivot = new Vector2(0.5f, 1f);
        textRect.offsetMin = new Vector2(24f, -122f);
        textRect.offsetMax = new Vector2(-24f, -98f);

        errorText = textObject.GetComponent<TextMeshProUGUI>();
        errorText.text = string.Empty;
        errorText.fontSize = 15f;
        errorText.alignment = TextAlignmentOptions.Left;
        errorText.color = new Color(0.65f, 0f, 0f, 1f);
        errorText.raycastTarget = false;
    }

    private void CreateButton(
        RectTransform parent,
        string objectName,
        string label,
        Vector2 anchoredPosition,
        UnityEngine.Events.UnityAction clicked)
    {
        GameObject buttonObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button));
        buttonObject.layer = gameObject.layer;
        buttonObject.transform.SetParent(parent, false);

        RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
        buttonRect.anchorMin = new Vector2(0.5f, 0f);
        buttonRect.anchorMax = new Vector2(0.5f, 0f);
        buttonRect.pivot = new Vector2(0.5f, 0f);
        buttonRect.anchoredPosition = anchoredPosition;
        buttonRect.sizeDelta = new Vector2(86f, 30f);

        Image background = buttonObject.GetComponent<Image>();
        background.color = new Color(0.82f, 0.82f, 0.76f, 1f);
        background.raycastTarget = true;

        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = background;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(clicked);

        GameObject textObject = new GameObject(
            "Label",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        textObject.layer = gameObject.layer;
        textObject.transform.SetParent(buttonRect, false);

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.text = label;
        text.fontSize = 17f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.black;
        text.raycastTarget = false;
    }

    private IEnumerator FocusInputNextFrame()
    {
        yield return null;

        if (inputField == null)
            yield break;

        inputField.ActivateInputField();
        inputField.Select();
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(inputField.gameObject);
    }

    private void Confirm()
    {
        string value = inputField != null ? inputField.text : string.Empty;
        if (string.IsNullOrWhiteSpace(value))
        {
            if (errorText != null)
                errorText.text = EmptyFileNameMessage;

            inputField?.ActivateInputField();
            return;
        }

        Action<string> callback = confirmed;
        HideActive();
        callback?.Invoke(value);
    }

    private static void StretchToParent(RectTransform rectTransform)
    {
        rectTransform.anchorMin = Vector2.zero;
        rectTransform.anchorMax = Vector2.one;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;
        rectTransform.localScale = Vector3.one;
    }
}
