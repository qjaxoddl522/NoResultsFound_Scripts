using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class FakebookUI
{
    internal static readonly Color Paper = new Color32(253, 253, 254, 255);
    internal static readonly Color Ink = new Color32(36, 37, 41, 255);
    internal static readonly Color Muted = new Color32(135, 137, 144, 255);
    internal static readonly Color Blue = new Color32(77, 91, 255, 255);
    internal static readonly Color Grey = new Color32(229, 229, 234, 255);
    private readonly TMP_FontAsset font;
    private readonly VolFxUIDitherEffect photoEffectTemplate;
    private readonly float fontScale;
    public FakebookUI(TMP_FontAsset font, VolFxUIDitherEffect photoEffectTemplate = null, float fontScale = 1f)
    {
        this.font = font;
        this.photoEffectTemplate = photoEffectTemplate;
        this.fontScale = fontScale;
    }

    internal void ApplyPhotoEffect(Image image)
    {
        if (image == null || image.sprite == null || photoEffectTemplate == null) return;
        var effect = image.GetComponent<VolFxUIDitherEffect>();
        if (effect == null) effect = image.gameObject.AddComponent<VolFxUIDitherEffect>();
        effect.CopySettingsFrom(photoEffectTemplate);
    }

    public RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        if (parent != null) rt.gameObject.layer = parent.gameObject.layer;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    internal static void Stretch(RectTransform rt, float left = 0, float top = 0, float right = 0, float bottom = 0)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }

    internal FakebookRoundedGraphic Fill(RectTransform rt, Color color, float radius = 14, bool raycast = true)
    {
        var graphic = rt.gameObject.AddComponent<FakebookRoundedGraphic>();
        graphic.color = color;
        graphic.radius = radius;
        graphic.raycastTarget = raycast;
        return graphic;
    }

    internal RectTransform Card(Transform parent, string name, float x, float y, float w, float h, Color color, float radius = 14)
    {
        var rt = Rect(parent, name, x, y, w, h);
        Fill(rt, color, radius);
        return rt;
    }

    internal void Elevation(RectTransform rect, float blur = 14, float opacity = .16f, float borderOpacity = .12f)
    {
        var surface = rect.GetComponent<FakebookRoundedGraphic>();
        surface.shadowBlur = blur;
        surface.shadowColor = new Color(.18f, .21f, .28f, opacity);
        surface.borderWidth = borderOpacity > 0 ? 1 : 0;
        surface.borderColor = new Color(.3f, .34f, .42f, borderOpacity);
        surface.SetVerticesDirty();
    }

    internal TMP_Text Text(Transform parent, string name, string value, float x, float y, float w,
        float size = 18, Color? color = null, bool bold = false, float height = 0)
    {
        var rt = Rect(parent, name, x, y, w, height > 0 ? height : 30);
        var text = rt.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = font;
        // Resolve the locale's mapped font before measuring lines and bubble heights.
        if (Application.isPlaying) LocalizedFontManager.SetBaseFont(text, font);
        text.fontSize = size * fontScale;
        text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        text.color = color ?? Ink;
        text.text = value ?? string.Empty;
        text.richText = false;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Overflow;
        text.margin = Vector4.zero;
        if (height <= 0) rt.sizeDelta = new Vector2(w, Mathf.Ceil(text.GetPreferredValues(value, w, 0).y) + 2);
        return text;
    }

    internal void SubtleOutline(RectTransform rect, float opacity = .10f)
    {
        var surface = rect.GetComponent<FakebookRoundedGraphic>();
        surface.borderWidth = 0;
        surface.SetVerticesDirty();
        // Draw after the contents so edge-to-edge photos cannot cover the stroke.
        var overlay = Rect(rect, "SubtleOutline", 0, 0, 1, 1);
        Stretch(overlay);
        var line = Fill(overlay, Color.clear, surface.radius, false);
        line.borderWidth = 1;
        line.borderColor = new Color(0, 0, 0, opacity);
        line.SetVerticesDirty();
    }

    internal Button Button(RectTransform rt, Action clicked, Graphic target = null)
    {
        var button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = target != null ? target : rt.GetComponent<Graphic>();
        var colors = button.colors;
        colors.highlightedColor = new Color(0.94f, 0.94f, 0.98f);
        colors.pressedColor = new Color(0.85f, 0.86f, 0.95f);
        button.colors = colors;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        if (clicked != null) button.onClick.AddListener(() => clicked());
        return button;
    }

    internal Button TextButton(Transform parent, string name, string value, float x, float y, float w, float h,
        Action clicked, Color? background = null, Color? foreground = null, float size = 17)
    {
        var rt = Card(parent, name, x, y, w, h, background ?? Color.clear);
        if (background.HasValue && background.Value.a > 0)
            Elevation(rt, 5, .07f, .08f);
        var label = Text(rt, "Label", value, 8, 0, w - 16, size, foreground, true, h);
        label.alignment = TextAlignmentOptions.Midline;
        return Button(rt, clicked);
    }

    internal Button IconButton(Transform parent, string name, FakebookIconGraphic.Symbol symbol,
        float x, float y, float w, float h, Action clicked, Color? background = null, Color? foreground = null)
    {
        var rt = Card(parent, name, x, y, w, h, background ?? Color.clear, Mathf.Min(w, h) / 2);
        var icon = Rect(rt, "Icon", 0, 0, w, h).gameObject.AddComponent<FakebookIconGraphic>();
        icon.symbol = symbol;
        icon.color = foreground ?? Ink;
        icon.raycastTarget = false;
        return Button(rt, clicked);
    }

    internal RectTransform Avatar(Transform parent, string name, string label, Sprite sprite, Color tint,
        float x, float y, float size, Action clicked = null)
    {
        var rt = Card(parent, name, x, y, size, size, sprite != null ? Color.white : tint, size / 2);
        if (size >= 100) Elevation(rt, 12, .14f, .08f);
        if (sprite != null)
        {
            // Keep the photo's stencil inside the circle; the outer shadow
            // must not enlarge the image mask.
            var crop = Card(rt, "PhotoCrop", 0, 0, size, size, Color.white, size / 2);
            crop.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var photo = Rect(crop, "Photo", 0, 0, size, size).gameObject.AddComponent<Image>();
            photo.sprite = sprite;
            // Square center crop; preserve aspect without stretching portraits.
            float aspect = sprite.rect.width / sprite.rect.height;
            photo.rectTransform.pivot = new Vector2(.5f, .5f);
            photo.rectTransform.anchorMin = photo.rectTransform.anchorMax = new Vector2(.5f, .5f);
            photo.rectTransform.anchoredPosition = Vector2.zero;
            photo.rectTransform.sizeDelta = aspect >= 1 ? new Vector2(size * aspect, size) : new Vector2(size, size / aspect);
            photo.raycastTarget = false;
        }
        else
        {
            string initials = string.IsNullOrWhiteSpace(label) ? "f" : StringInfo.GetNextTextElement(label);
            var text = Text(rt, "Initial", initials, 0, 0, size, size * .43f, Color.white, true, size);
            text.alignment = TextAlignmentOptions.Center;
        }
        if (clicked != null) Button(rt, clicked);
        return rt;
    }

    internal ScrollRect Scroll(Transform parent, string name, float x, float y, float w, float h)
    {
        var rt = Card(parent, name, x, y, w, h, Color.clear, 0);
        var scroll = rt.gameObject.AddComponent<ScrollRect>();
        var viewport = Rect(rt, "Viewport", 0, 0, w - 7, h);
        Stretch(viewport, 0, 0, 7);
        viewport.gameObject.AddComponent<RectMask2D>();
        scroll.viewport = viewport;
        scroll.content = Rect(viewport, "Content", 0, 0, w - 7, 1);
        scroll.content.anchorMax = new Vector2(1, 1);
        scroll.content.sizeDelta = new Vector2(0, 1);
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 28;
        var track = Card(rt, "Scrollbar", w - 5, 0, 4, h, Color.clear, 2);
        track.anchorMin = new Vector2(1, 0);
        track.anchorMax = new Vector2(1, 1);
        track.offsetMin = new Vector2(-5, 3);
        track.offsetMax = new Vector2(-1, -3);
        var handle = Card(track, "Handle", 0, 0, 4, h, new Color32(197, 198, 204, 255), 2);
        Stretch(handle);
        var scrollbar = track.gameObject.AddComponent<Scrollbar>();
        scrollbar.handleRect = handle;
        scrollbar.targetGraphic = handle.GetComponent<Graphic>();
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scroll.verticalScrollbar = scrollbar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        return scroll;
    }

    internal static void Clear(Transform root)
    {
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            var child = root.GetChild(i).gameObject;
            child.SetActive(false);
            if (Application.isPlaying) UnityEngine.Object.Destroy(child);
            else UnityEngine.Object.DestroyImmediate(child);
        }
    }
}
