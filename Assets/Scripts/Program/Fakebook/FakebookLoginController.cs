using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

// Scripted credentials only. No actual keyboard characters are retained.
public sealed class FakebookLoginController : MonoBehaviour
{
    public const string DraftKey = "fakebook.login.draft.v1";
    [Serializable] public sealed class Draft { public int username, password, field; }
    private FakebookLoginData data;
    private Draft draft;
    private TMP_Text username, password;
    private RectTransform usernameCaret, passwordCaret;
    private Button usernameButton, passwordButton, loginButton;
    private RectTransform layout;
    private Image background, nextBackground;
    private readonly List<FakebookLoginSlide> slides = new List<FakebookLoginSlide>();
    private float backgroundTime, backgroundDuration;
    private Action submit;
    private float blink;

    public static Draft ReadDraft() => FakebookProgress.Parse<Draft>(WebRuntime.Cookies.GetSetting(FakebookProgress.Site, DraftKey)) ?? new Draft();
    public static bool Complete(FakebookLoginData data, Draft value)
        => value.username >= data.accountId.Length && value.password >= data.passwordLength;
    public static bool Edit(FakebookLoginData data, Draft value, bool typingPressed, bool backspace = false)
    {
        int delta = backspace ? -1 : typingPressed ? 1 : 0;
        if (delta == 0) return false;
        if (value.field == 0) value.username = Mathf.Clamp(value.username + delta, 0, data.accountId.Length);
        else value.password = Mathf.Clamp(value.password + delta, 0, data.passwordLength);
        return true;
    }
    public void Build(FakebookUI ui, FakebookLoginData settings, Action onSubmit, Sprite logoSprite = null)
    {
        data = settings;
        submit = onSubmit;
        draft = ReadDraft();
        FakebookUI.Clear(transform);
        if (GetComponent<FakebookRoundedGraphic>() == null) ui.Fill((RectTransform)transform, new Color32(16, 20, 23, 255), 0);
        slides.Clear();
        backgroundTime = backgroundDuration = 0;
        if (data.backgrounds != null)
            foreach (var slide in data.backgrounds)
                if (slide != null && slide.image != null) slides.Add(slide);
        if (slides.Count == 0 && data.background != null)
            slides.Add(new FakebookLoginSlide { image = data.background });
        foreach (var slide in slides)
            backgroundDuration += Mathf.Max(0, slide.holdDuration) + Mathf.Max(.01f, slide.fadeDuration);
        background = nextBackground = null;
        if (slides.Count > 0)
        {
            background = ui.Rect(transform, "LoginBackground", 0, 0, 1, 1).gameObject.AddComponent<Image>();
            nextBackground = ui.Rect(transform, "NextLoginBackground", 0, 0, 1, 1).gameObject.AddComponent<Image>();
            background.raycastTarget = nextBackground.raycastTarget = false;
            RenderBackground(0);
            ui.ApplyPhotoEffect(background);
            ui.ApplyPhotoEffect(nextBackground);
        }
        var shade = ui.Card(transform, "Shade", 0, 0, 1, 1, new Color(0, 0, 0, Mathf.Clamp01(data.backgroundDim)), 0);
        FakebookUI.Stretch(shade);
        layout = ui.Rect(transform, "LoginForm", 0, 0, 640, 470);
        layout.anchorMin = layout.anchorMax = layout.pivot = new Vector2(.5f, .5f);
        layout.anchoredPosition = Vector2.zero;
        if (logoSprite != null)
        {
            var logo = ui.Rect(layout, "Logo", 40, 0, 560, 116).gameObject.AddComponent<Image>();
            logo.sprite = logoSprite;
            logo.preserveAspect = true;
            logo.raycastTarget = false;
            ui.ApplyPhotoEffect(logo);
        }
        else
        {
            var logo = ui.Text(layout, "Logo", "fakebook", 0, 0, 640, 88, Color.white, true, 116);
            logo.alignment = TextAlignmentOptions.Midline;
        }
        var tagline = ui.Text(layout, "Tagline", data.tagline.Resolve(), 0, 122, 640, 22, new Color(1, 1, 1, .8f));
        string localeCode = LocalizationSettings.SelectedLocale?.Identifier.Code ?? "ko";
        if (!localeCode.StartsWith("ko", StringComparison.OrdinalIgnoreCase))
            tagline.fontSize *= .9f;
        tagline.alignment = TextAlignmentOptions.Midline;
        tagline.textWrappingMode = TextWrappingModes.NoWrap;
        Vector2 taglineSize = tagline.GetPreferredValues(tagline.text, float.PositiveInfinity, 0);
        float taglineWidth = Mathf.Max(640, Mathf.Ceil(taglineSize.x) + 2);
        tagline.rectTransform.sizeDelta = new Vector2(taglineWidth, Mathf.Ceil(taglineSize.y) + 2);
        tagline.rectTransform.anchoredPosition = new Vector2((640 - taglineWidth) / 2, -122);
        float fieldTop = Mathf.Max(224, 134 + tagline.rectTransform.sizeDelta.y);
        layout.sizeDelta = new Vector2(640, fieldTop + 246);
        usernameButton = ui.TextButton(layout, "Username", "", 95, fieldTop, 450, 66, () => Select(0), new Color(1, 1, 1, .19f));
        passwordButton = ui.TextButton(layout, "Password", "", 95, fieldTop + 78, 450, 66, () => Select(1), new Color(1, 1, 1, .19f));
        username = usernameButton.GetComponentInChildren<TMP_Text>();
        password = passwordButton.GetComponentInChildren<TMP_Text>();
        foreach (var label in new[] { username, password })
        { label.color = Color.white; label.alignment = TextAlignmentOptions.Left; label.margin = new Vector4(8, 0, 8, 0); label.fontStyle = FontStyles.Normal; }
        usernameCaret = CreateCaret(ui, username);
        passwordCaret = CreateCaret(ui, password);
        loginButton = ui.TextButton(layout, "Login", data.loginLabel.Resolve(), 95, fieldTop + 156, 450, 78, TrySubmit, FakebookUI.Blue, Color.white, 20);
        Refresh(false);
    }
    public void Resize(RectTransform viewport)
    {
        var root = (RectTransform)transform;
        if (viewport != null)
        {
            var parent = (RectTransform)root.parent;
            Vector3 top = parent.InverseTransformPoint(viewport.TransformPoint(new Vector3(viewport.rect.xMin, viewport.rect.yMax)));
            Vector3 bottom = parent.InverseTransformPoint(viewport.TransformPoint(new Vector3(viewport.rect.xMax, viewport.rect.yMin)));
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0, 1);
            root.anchoredPosition = new Vector2(top.x - parent.rect.xMin, top.y - parent.rect.yMax);
            root.sizeDelta = new Vector2(bottom.x - top.x, top.y - bottom.y);
        }
        if (layout != null) layout.localScale = Vector3.one * (.8f * Mathf.Min(1, root.rect.width / 700, root.rect.height / Mathf.Max(470, layout.rect.height)));
        FitBackground(background);
        FitBackground(nextBackground);
    }

    private void FitBackground(Image image)
    {
        if (image == null || image.sprite == null) return;
        var root = (RectTransform)transform;
        float ratio = image.sprite.rect.width / Mathf.Max(1, image.sprite.rect.height);
        float height = Mathf.Max(root.rect.height, root.rect.width / ratio);
        var rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(height * ratio, height);
    }

    private void RenderBackground(float elapsed)
    {
        if (background == null || slides.Count == 0) return;
        float time = Mathf.Repeat(Mathf.Max(0, elapsed), backgroundDuration);
        int index = 0;
        for (; index < slides.Count - 1; index++)
        {
            float duration = Mathf.Max(0, slides[index].holdDuration) + Mathf.Max(.01f, slides[index].fadeDuration);
            if (time < duration) break;
            time -= duration;
        }
        var current = slides[index];
        var next = slides[(index + 1) % slides.Count];
        if (background.sprite != current.image) { background.sprite = current.image; FitBackground(background); }
        if (nextBackground.sprite != next.image) { nextBackground.sprite = next.image; FitBackground(nextBackground); }
        // The bottom image stays opaque, so the crossfade never exposes black.
        float fade = Mathf.Clamp01((time - Mathf.Max(0, current.holdDuration)) / Mathf.Max(.01f, current.fadeDuration));
        nextBackground.color = new Color(1, 1, 1, Mathf.SmoothStep(0, 1, fade));
        nextBackground.gameObject.SetActive(slides.Count > 1);
    }
    private void Select(int field)
    {
        draft.field = field;
        blink = Time.unscaledTime;
        Save();
    }
    private void Save() => WebRuntime.Cookies.SetSetting(FakebookProgress.Site, DraftKey, JsonUtility.ToJson(draft));
    public void ReloadDraft() { draft = ReadDraft(); if (username != null) Refresh(false); }
    public void Tick(bool focused)
    {
        if (draft == null) return;
        if (isActiveAndEnabled && slides.Count > 1)
        {
            backgroundTime = Mathf.Repeat(backgroundTime + Time.unscaledDeltaTime, backgroundDuration);
            RenderBackground(backgroundTime);
        }
        if (focused)
        {
            if (EventSystem.current != null && !EventSystem.current.alreadySelecting)
                EventSystem.current.SetSelectedGameObject((draft.field == 0 ? usernameButton : passwordButton).gameObject);
            if (ScriptedTypingInput.TabPressed) Select(1 - draft.field);
            else if (ScriptedTypingInput.SubmitPressed) TrySubmit();
            else if (Edit(data, draft, ScriptedTypingInput.CountPressedTypingKeys() > 0,
                ScriptedTypingInput.BackspacePressed))
            { blink = Time.unscaledTime; Save(); }
        }
        Refresh(focused);
    }
    private void Refresh(bool focused)
    {
        bool caret = focused && Mathf.Repeat(Time.unscaledTime - blink, 1) < .5f;
        string name = data.accountId.Substring(0, Mathf.Clamp(draft.username, 0, data.accountId.Length));
        string mask = new string('*', Mathf.Clamp(draft.password, 0, data.passwordLength));
        RefreshField(username, usernameCaret, name, caret && draft.field == 0);
        RefreshField(password, passwordCaret, mask, caret && draft.field == 1);
        loginButton.interactable = Complete(data, draft);
    }
    private static RectTransform CreateCaret(FakebookUI ui, TMP_Text label)
    {
        var cursor = ui.Card(label.transform, "Caret", 0, 0, 2, label.fontSize, Color.white, 0);
        cursor.anchorMin = cursor.anchorMax = cursor.pivot = new Vector2(0, .5f);
        cursor.GetComponent<Graphic>().raycastTarget = false;
        cursor.gameObject.SetActive(false);
        return cursor;
    }
    private static void RefreshField(TMP_Text label, RectTransform cursor, string value, bool visible)
    {
        // A '|' appended to Midline-aligned text changes its glyph bounds and
        // shifts every character when it blinks. Keep the caret out of the text.
        bool changed = label.text != value;
        if (changed) label.text = value;
        if (visible && (changed || label.havePropertiesChanged || !cursor.gameObject.activeSelf))
        {
            label.ForceMeshUpdate();
            Rect rect = label.rectTransform.rect;
            var info = label.textInfo;
            float x = rect.xMin + label.margin.x;
            if (info.characterCount > 0) x = info.characterInfo[info.characterCount - 1].xAdvance + 1;
            cursor.sizeDelta = new Vector2(2, label.fontSize);
            cursor.anchoredPosition = new Vector2(Mathf.Clamp(x - rect.xMin, label.margin.x, rect.width - label.margin.z - 2), 0);
        }
        if (cursor.gameObject.activeSelf != visible) cursor.gameObject.SetActive(visible);
    }
    private void TrySubmit() { if (Complete(data, draft)) submit?.Invoke(); }
}
