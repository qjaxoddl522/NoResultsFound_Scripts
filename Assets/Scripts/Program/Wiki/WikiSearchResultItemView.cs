using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class WikiSearchResultItemView : MonoBehaviour
{
    [SerializeField] private Button button = null;
    [SerializeField] private TMP_Text entryNameText = null;
    [SerializeField] private TMP_Text tagsText = null;

    private UnityAction clickHandler;

    private void OnDestroy()
    {
        ClearClickHandler();
    }

    public void Bind(WikiEntrySO entry, Action<WikiEntrySO> onSelected)
    {
        ClearClickHandler();

        if (entryNameText != null)
            entryNameText.text = entry != null ? entry.EntryName : string.Empty;

        if (tagsText != null)
        {
            string formattedTags = FormatTags(entry);
            tagsText.text = formattedTags;
            tagsText.gameObject.SetActive(!string.IsNullOrEmpty(formattedTags));
        }

        if (button == null || entry == null || onSelected == null)
            return;

        clickHandler = () => onSelected(entry);
        button.onClick.AddListener(clickHandler);
    }

    public static string FormatTags(WikiEntrySO entry)
    {
        if (entry == null || entry.Tags == null || entry.Tags.Count == 0)
            return string.Empty;

        var builder = new StringBuilder();
        for (int i = 0; i < entry.Tags.Count; i++)
        {
            string tag = WikiEntrySO.NormalizeSearchTerm(entry.Tags[i]);
            while (tag.StartsWith("#", StringComparison.Ordinal))
                tag = tag.Substring(1).TrimStart();
            if (tag.Length == 0)
                continue;

            if (builder.Length > 0)
                builder.Append("  ");

            builder.Append('#');
            builder.Append(tag);
        }

        return builder.ToString();
    }

    private void ClearClickHandler()
    {
        if (button != null && clickHandler != null)
            button.onClick.RemoveListener(clickHandler);

        clickHandler = null;
    }
}
