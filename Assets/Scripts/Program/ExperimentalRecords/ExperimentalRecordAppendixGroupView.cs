using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class ExperimentalRecordAppendixGroupView : MonoBehaviour
{
    [SerializeField] private TMP_Text supplementText = null;
    [SerializeField] private TMP_Text interviewText = null;
    [SerializeField] private RectTransform footerLine = null;
    [SerializeField] private bool autoFindByName = true;

    private void Awake()
    {
        CacheReferences();
    }

    private void OnEnable()
    {
        CacheReferences();
    }

    public void Bind(ExperimentalRecordAppendixData appendix, bool showFooterLine)
    {
        CacheReferences();

        string supplement = appendix != null ? appendix.SupplementText : string.Empty;
        string interview = appendix != null ? appendix.BuildInterviewBlockText() : string.Empty;

        if (supplementText != null)
            supplementText.richText = true;
        SetOptionalText(supplementText, !string.IsNullOrWhiteSpace(supplement) ? $"<b>{EscapeRichTextAllowBold(supplement)}</b>" : string.Empty);

        if (interviewText != null)
            interviewText.richText = true;
        SetOptionalText(interviewText, FormatInterviewText(interview));
        SetActive(footerLine, showFooterLine);
        RefreshLayout();
    }

    public void RefreshLayout()
    {
        CacheReferences();
        FitTextHeight(supplementText);
        FitTextHeight(interviewText);

        RectTransform root = transform as RectTransform;
        if (root != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(root);

        Canvas.ForceUpdateCanvases();

        if (root != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(root);
            float height = CalculateDirectChildrenHeight(root);
            if (height > 0f)
                root.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        }
    }

    public static bool HasBindableContent(ExperimentalRecordAppendixData appendix)
    {
        return appendix != null && appendix.HasContent;
    }

    private void CacheReferences()
    {
        if (!autoFindByName)
            return;

        if (supplementText == null)
            supplementText = FindChildText(transform, "SupplementText");

        if (interviewText == null)
            interviewText = FindChildText(transform, "InterviewText", "Interview");

        if (footerLine == null)
            footerLine = FindChildRect(transform, "FooterLine");
    }

    private static TMP_Text FindChildText(Transform root, params string[] childNames)
    {
        for (int i = 0; i < childNames.Length; i++)
        {
            Transform child = FindChild(root, childNames[i]);
            TMP_Text text = child != null ? child.GetComponent<TMP_Text>() : null;
            if (text != null)
                return text;
        }

        return null;
    }

    private static RectTransform FindChildRect(Transform root, string childName)
    {
        return FindChild(root, childName) as RectTransform;
    }

    private static Transform FindChild(Transform root, string childName)
    {
        if (root == null)
            return null;

        if (root.name == childName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform result = FindChild(root.GetChild(i), childName);
            if (result != null)
                return result;
        }

        return null;
    }

    private static void SetOptionalText(TMP_Text text, string value)
    {
        if (text == null)
            return;

        string normalized = value ?? string.Empty;
        text.text = normalized;
        SetActive(text, !string.IsNullOrWhiteSpace(normalized));
    }

    private static string FormatInterviewText(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        string normalized = value.Replace("\r\n", "\n").Replace('\r', '\n');
        string[] lines = normalized.Split('\n');
        System.Text.StringBuilder builder = new System.Text.StringBuilder(normalized.Length + 64);

        for (int i = 0; i < lines.Length; i++)
        {
            if (i > 0)
                builder.AppendLine();

            AppendFormattedInterviewLine(builder, lines[i]);
        }

        return builder.ToString();
    }

    private static void AppendFormattedInterviewLine(System.Text.StringBuilder builder, string line)
    {
        if (builder == null)
            return;

        if (string.IsNullOrEmpty(line))
            return;

        int contentStart = 0;
        while (contentStart < line.Length && char.IsWhiteSpace(line[contentStart]))
            contentStart++;

        int colonIndex = line.IndexOf(':', contentStart);
        if (colonIndex <= contentStart || !ShouldBoldPrefix(line, contentStart, colonIndex))
        {
            builder.Append(EscapeRichTextAllowBold(line));
            return;
        }

        builder.Append(EscapeRichTextAllowBold(line.Substring(0, contentStart)));
        builder.Append("<b>");
        builder.Append(EscapeRichTextAllowBold(line.Substring(contentStart, colonIndex - contentStart)));
        builder.Append("</b>");
        builder.Append(EscapeRichTextAllowBold(line.Substring(colonIndex)));
    }

    private static bool ShouldBoldPrefix(string line, int startIndex, int colonIndex)
    {
        int length = colonIndex - startIndex;
        if (length <= 0 || length > 48)
            return false;

        bool hasLetter = false;
        for (int i = startIndex; i < colonIndex; i++)
        {
            char c = line[i];
            if (char.IsLetter(c) || c == '\u2588')
                hasLetter = true;

            if (c == '/' || c == '\\' || c == '<' || c == '>')
                return false;
        }

        return hasLetter;
    }

    private static string EscapeRichTextAllowBold(string value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        System.Text.StringBuilder builder = new System.Text.StringBuilder(value.Length);
        for (int i = 0; i < value.Length; i++)
        {
            if (value[i] == '<' && TryReadBoldTag(value, i, out string tag, out int tagLength))
            {
                builder.Append(tag);
                i += tagLength - 1;
                continue;
            }

            if (value[i] == '<')
            {
                builder.Append("<noparse><</noparse>");
                continue;
            }

            builder.Append(value[i]);
        }

        return builder.ToString();
    }

    private static bool TryReadBoldTag(string value, int startIndex, out string tag, out int tagLength)
    {
        tag = string.Empty;
        tagLength = 0;

        if (string.IsNullOrEmpty(value) || startIndex < 0 || startIndex >= value.Length || value[startIndex] != '<')
            return false;

        if (startIndex + 2 < value.Length
            && (value[startIndex + 1] == 'b' || value[startIndex + 1] == 'B')
            && value[startIndex + 2] == '>')
        {
            tag = "<b>";
            tagLength = 3;
            return true;
        }

        if (startIndex + 3 < value.Length
            && value[startIndex + 1] == '/'
            && (value[startIndex + 2] == 'b' || value[startIndex + 2] == 'B')
            && value[startIndex + 3] == '>')
        {
            tag = "</b>";
            tagLength = 4;
            return true;
        }

        return false;
    }

    private static void FitTextHeight(TMP_Text text)
    {
        if (text == null || !text.gameObject.activeInHierarchy)
            return;

        RectTransform rectTransform = text.rectTransform;
        if (rectTransform == null)
            return;

        float width = Mathf.Max(0f, rectTransform.rect.width);
        if (width <= 0f)
            width = Mathf.Max(0f, rectTransform.sizeDelta.x);

        if (width <= 0f)
            return;

        Vector2 preferred = text.GetPreferredValues(text.text, width, 0f);
        rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Ceil(Mathf.Max(0f, preferred.y)));
    }

    private static float CalculateDirectChildrenHeight(RectTransform parent)
    {
        if (parent == null)
            return 0f;

        float parentTop = parent.rect.yMax;
        float height = 0f;
        for (int i = 0; i < parent.childCount; i++)
        {
            RectTransform child = parent.GetChild(i) as RectTransform;
            if (child == null || !child.gameObject.activeSelf)
                continue;

            LayoutElement layoutElement = child.GetComponent<LayoutElement>();
            if (layoutElement != null && layoutElement.ignoreLayout)
                continue;

            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(parent, child);
            height = Mathf.Max(height, parentTop - bounds.min.y);
        }

        return height;
    }

    private static void SetActive(TMP_Text text, bool active)
    {
        if (text != null)
            SetActive(text.gameObject, active);
    }

    private static void SetActive(RectTransform rectTransform, bool active)
    {
        if (rectTransform != null)
            SetActive(rectTransform.gameObject, active);
    }

    private static void SetActive(GameObject target, bool active)
    {
        if (target != null && target.activeSelf != active)
            target.SetActive(active);
    }
}
