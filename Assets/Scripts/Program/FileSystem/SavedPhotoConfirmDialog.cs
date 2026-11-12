using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class SavedPhotoConfirmDialog : MonoBehaviour
{
    private const string ConfirmButtonLabel = "\uC0AD\uC81C";
    private const string CancelButtonLabel = "\uCDE8\uC18C";

    private const string ConfirmLabel = "삭제";
    private const string CancelLabel = "취소";

    private static SavedPhotoConfirmDialog activeDialog;

    private Action confirmed;
    private TMP_FontAsset dialogFont;
    private Sprite panelSprite, buttonSprite;

    public static SavedPhotoConfirmDialog Show(Component context, string message, Action onConfirmed,
        string confirmLabel = ConfirmButtonLabel, string cancelLabel = CancelButtonLabel,
        TMP_FontAsset font = null, Sprite panel = null, Sprite button = null)
    {
        HideActive();

        if (context == null)
            return null;

        RectTransform parent = ResolveParent(context);
        if (parent == null)
            return null;

        GameObject overlayObject = new GameObject(
            "SavedPhotoConfirmDialogOverlay",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(SavedPhotoConfirmDialog));
        overlayObject.layer = parent.gameObject.layer;
        overlayObject.transform.SetParent(parent, false);
        overlayObject.transform.SetAsLastSibling();

        SavedPhotoConfirmDialog dialog = overlayObject.GetComponent<SavedPhotoConfirmDialog>();
        dialog.confirmed = onConfirmed;
        dialog.dialogFont = font;
        dialog.panelSprite = panel;
        dialog.buttonSprite = button;

        RectTransform overlayRect = overlayObject.GetComponent<RectTransform>();
        StretchToParent(overlayRect);

        Image overlayImage = overlayObject.GetComponent<Image>();
        overlayImage.color = new Color(0f, 0f, 0f, 0.18f);
        overlayImage.raycastTarget = true;

        dialog.CreatePanel(overlayRect, message, confirmLabel, cancelLabel);
        activeDialog = dialog;
        return dialog;
    }

    public static void HideActive()
    {
        if (activeDialog == null)
            return;

        activeDialog.Close();
    }

    public void Close()
    {
        confirmed = null;
        if (activeDialog == this) activeDialog = null;
        gameObject.SetActive(false);
        if (Application.isPlaying) Destroy(gameObject);
        else DestroyImmediate(gameObject);
    }

    public void AddTitleBar(string title, Sprite backgroundSprite, Sprite closeSprite, TMP_FontAsset titleFont)
    {
        var panel = (RectTransform)transform.Find("SavedPhotoConfirmDialog");
        if (panel == null || panel.Find("TitleBar") != null) return;
        // Match Program.prefab's 30px title bar and 20px close control, while
        // retaining the existing body spacing and confirmation button positions.
        panel.sizeDelta += new Vector2(0, 30);
        ((RectTransform)panel.Find("Message")).anchoredPosition += new Vector2(0, -30);
        var barObject = new GameObject("TitleBar", typeof(RectTransform), typeof(Image));
        barObject.layer = gameObject.layer;
        var bar = (RectTransform)barObject.transform;
        bar.SetParent(panel, false);
        bar.anchorMin = new Vector2(0, 1);
        bar.anchorMax = bar.pivot = Vector2.one;
        bar.anchoredPosition = new Vector2(-2, -2);
        bar.sizeDelta = new Vector2(-4, 30);
        var background = barObject.GetComponent<Image>();
        background.sprite = backgroundSprite;
        background.color = backgroundSprite != null ? Color.white : new Color32(14, 45, 112, 255);

        var titleObject = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleObject.layer = gameObject.layer;
        titleObject.transform.SetParent(bar, false);
        var titleRect = (RectTransform)titleObject.transform;
        StretchToParent(titleRect);
        titleRect.offsetMin = new Vector2(8, 0);
        titleRect.offsetMax = new Vector2(-32, 0);
        var label = titleObject.GetComponent<TextMeshProUGUI>();
        label.font = titleFont != null ? titleFont : dialogFont;
        if (Application.isPlaying && label.font != null) LocalizedFontManager.SetBaseFont(label, label.font);
        label.text = title;
        label.fontSize = 14;
        label.color = Color.white;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.raycastTarget = false;

        var close = CreateButton(bar, "CloseButton", "", Vector2.zero, Close);
        var closeRect = (RectTransform)close.transform;
        closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = Vector2.one;
        closeRect.anchoredPosition = new Vector2(-5, -5);
        closeRect.sizeDelta = new Vector2(20, 20);
        var closeImage = close.GetComponent<Image>();
        closeImage.sprite = closeSprite;
        closeImage.type = Image.Type.Simple;
        closeImage.color = Color.white;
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

    private void CreatePanel(RectTransform overlayRect, string message, string confirmLabel, string cancelLabel)
    {
        GameObject panelObject = new GameObject(
            "SavedPhotoConfirmDialog",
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
        panelRect.sizeDelta = new Vector2(320f, 148f);

        Image panelImage = panelObject.GetComponent<Image>();
        panelImage.color = new Color(0.92f, 0.92f, 0.86f, 1f);
        panelImage.raycastTarget = true;
        if (panelSprite != null)
        {
            panelImage.sprite = panelSprite;
            panelImage.type = Image.Type.Sliced;
            panelImage.color = Color.white;
        }

        CreateMessage(panelRect, message);
        CreateButton(panelRect, "ConfirmButton", confirmLabel, new Vector2(-52f, 24f), Confirm);
        CreateButton(panelRect, "CancelButton", cancelLabel, new Vector2(52f, 24f), Close);
    }

    private void CreateMessage(RectTransform parent, string message)
    {
        GameObject textObject = new GameObject(
            "Message",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        textObject.layer = gameObject.layer;
        textObject.transform.SetParent(parent, false);

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0f, 1f);
        textRect.anchorMax = new Vector2(1f, 1f);
        textRect.pivot = new Vector2(0.5f, 1f);
        textRect.offsetMin = new Vector2(18f, -72f);
        textRect.offsetMax = new Vector2(-18f, -18f);

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        if (dialogFont != null) text.font = dialogFont;
        if (Application.isPlaying && dialogFont != null) LocalizedFontManager.SetBaseFont(text, dialogFont);
        text.text = message ?? string.Empty;
        text.fontSize = 19f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.black;
        text.raycastTarget = false;
    }

    private Button CreateButton(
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
        if (buttonSprite != null)
        {
            background.sprite = buttonSprite;
            background.type = Image.Type.Sliced;
            background.color = Color.white;
        }

        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = background;
        button.transition = Selectable.Transition.ColorTint;
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(.95f, .95f, .95f, 1f);
        colors.pressedColor = new Color(.7f, .7f, .7f, 1f);
        colors.selectedColor = Color.white;
        colors.fadeDuration = .05f;
        button.colors = colors;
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
        if (dialogFont != null) text.font = dialogFont;
        if (Application.isPlaying && dialogFont != null) LocalizedFontManager.SetBaseFont(text, dialogFont);
        text.text = label;
        text.fontSize = 17f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.black;
        text.raycastTarget = false;
        return button;
    }

    private void Confirm()
    {
        Action callback = confirmed;
        Close();
        callback?.Invoke();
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
