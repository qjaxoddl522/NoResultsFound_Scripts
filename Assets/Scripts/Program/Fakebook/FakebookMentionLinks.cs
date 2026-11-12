using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

// TMP computes hit boxes per rendered character, including links across line wraps.
public sealed class FakebookMentionLinks : MonoBehaviour, IPointerDownHandler, IPointerClickHandler, IPointerMoveHandler, IPointerExitHandler
{
    private static readonly Regex Token = new Regex(@"\[\[profile:([^\]\r\n]+)\]\]", RegexOptions.Compiled);
    private TMP_Text label;
    private Action<string> navigate;
    private string normal, highlighted;
    private int hovered = -1;
    private Vector2 pressed;
    public static IEnumerable<string> Targets(string text)
    { foreach (Match match in Token.Matches(text ?? "")) yield return match.Groups[1].Value; }
    private static string Escape(string text) => (text ?? "").Replace("<", "<noparse><</noparse>");
    public static string Format(string value, FakebookContent content)
    {
        string result = "";
        int start = 0;
        foreach (Match match in Token.Matches(value ?? ""))
        {
            result += Escape(value.Substring(start, match.Index - start));
            string id = match.Groups[1].Value;
            var profile = content.FindProfile(id);
            result += profile != null ? "<link=\"" + id + "\"><color=#4D5BFF>@" + Escape(profile.displayName.Resolve()) + "</color></link>" : "@" + Escape(id);
            start = match.Index + match.Length;
        }
        return result + Escape((value ?? "").Substring(start));
    }
    public void Bind(TMP_Text text, FakebookContent content, string value, Action<string> onNavigate)
        => BindFormatted(text, Format(value, content), onNavigate);

    public void BindStoreLink(TMP_Text text, string value, string linkLabel, Action onNavigate)
        => BindFormatted(text, Escape(value).Replace("[[steam]]",
            // Offer wrapping points inside the address so TMP can use the space
            // after the caption instead of moving the entire URL to a new line.
            "<link=\"steam\"><color=#4D5BFF>" + Escape(linkLabel).Replace("/", "/<zwsp>").Replace(".", ".<zwsp>")
            + "</color></link>"), _ => onNavigate());

    private void BindFormatted(TMP_Text text, string formatted, Action<string> onNavigate)
    {
        label = text;
        navigate = onNavigate;
        normal = formatted;
        label.richText = true;
        label.text = normal;
        label.raycastTarget = true;
        label.rectTransform.sizeDelta = new Vector2(label.rectTransform.sizeDelta.x,
            Mathf.Ceil(label.GetPreferredValues(normal, label.rectTransform.sizeDelta.x, 0).y) + 2);
    }
    public void OnPointerDown(PointerEventData e) { pressed = e.position; }
    public bool IsPointerOverLink(Vector2 screenPosition, Camera eventCamera)
        => isActiveAndEnabled && label != null
            && TMP_TextUtilities.FindIntersectingLink(label, screenPosition, eventCamera) >= 0;
    public void OnPointerClick(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left || e.dragging || Vector2.Distance(pressed, e.position) > (EventSystem.current?.pixelDragThreshold ?? 5)) return;
        int index = TMP_TextUtilities.FindIntersectingLink(label, e.position, e.pressEventCamera);
        if (index >= 0) navigate?.Invoke(label.textInfo.linkInfo[index].GetLinkID());
    }
    public void OnPointerMove(PointerEventData e)
    {
        int index = TMP_TextUtilities.FindIntersectingLink(label, e.position, e.enterEventCamera);
        if (hovered == index) return;
        hovered = index;
        // Underline only the hovered link; typography and line lengths stay unchanged.
        highlighted = normal;
        if (index >= 0)
        {
            string prefix = "<link=\"" + label.textInfo.linkInfo[index].GetLinkID() + "\">";
            int at = normal.IndexOf(prefix, StringComparison.Ordinal);
            int end = normal.IndexOf("</link>", at, StringComparison.Ordinal);
            if (at >= 0 && end >= 0) highlighted = normal.Insert(end, "</u>").Insert(at + prefix.Length, "<u>");
        }
        label.text = highlighted;
    }
    public void OnPointerExit(PointerEventData e) { hovered = -1; label.text = normal; }
}
