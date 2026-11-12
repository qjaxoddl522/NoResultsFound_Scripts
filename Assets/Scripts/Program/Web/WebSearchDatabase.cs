using System;
using TMPro;
using UnityEngine;

[CreateAssetMenu(menuName = "Program/Web/Search Database")]
public class WebSearchDatabase : ScriptableObject
{
    [SerializeField] private PostDataSO[] posts = Array.Empty<PostDataSO>();

    public PostDataSO[] Posts => posts;
}

[Serializable]
public class WebSearchEntry
{
    [SerializeField] private GameObject detailPrefab;

    public string Title => WebSearchEntryTextReader.ReadTitle(detailPrefab);
    public string Category => WebSearchEntryTextReader.ReadCategory(detailPrefab);
    public string Nickname => WebSearchEntryTextReader.ReadNickname(detailPrefab);
    public string PreviewText => WebSearchEntryTextReader.ReadPreview(detailPrefab);
    public string[] SearchableTexts => WebSearchEntryTextReader.ReadSearchableTexts(detailPrefab);
    public GameObject DetailPrefab => detailPrefab;
}

public static class WebSearchEntryTextReader
{
    private const int PreviewMaxLength = 96;

    public static string ReadTitle(GameObject detailPrefab)
    {
        WebArticlePage page = GetArticlePage(detailPrefab);
        if (page != null && !string.IsNullOrEmpty(page.Title))
            return page.Title;

        string title = ReadNamedText(detailPrefab, "Title", "Text_Title");
        return !string.IsNullOrEmpty(title) ? title : GetFallbackTitle(detailPrefab);
    }

    public static string ReadCategory(GameObject detailPrefab)
    {
        WebArticlePage page = GetArticlePage(detailPrefab);
        if (page != null && !string.IsNullOrEmpty(page.Category))
            return page.Category;

        return ReadNamedText(detailPrefab, "Category", "Text_Category");
    }

    public static string ReadNickname(GameObject detailPrefab)
    {
        WebArticlePage page = GetArticlePage(detailPrefab);
        if (page != null && !string.IsNullOrEmpty(page.Nickname))
            return page.Nickname;

        return ReadNamedText(detailPrefab, "Nickname", "Text_Nickname");
    }

    public static string ReadPreview(GameObject detailPrefab)
    {
        string[] searchableTexts = ReadSearchableTexts(detailPrefab);
        if (searchableTexts.Length <= 0)
            return string.Empty;

        return Shorten(NormalizePreviewText(searchableTexts[0]), PreviewMaxLength);
    }

    public static string[] ReadSearchableTexts(GameObject detailPrefab)
    {
        WebArticlePage page = GetArticlePage(detailPrefab);
        if (page != null)
            return page.GetSearchableTexts();

        string body = ReadNamedText(detailPrefab, "Body", "Text_Body", "Content", "Text_Content");
        if (string.IsNullOrWhiteSpace(body))
            return Array.Empty<string>();

        return new[] { body };
    }

    private static string ReadNamedText(GameObject root, params string[] names)
    {
        if (root == null)
            return string.Empty;

        TMP_Text[] tmpTexts = root.GetComponentsInChildren<TMP_Text>(false);
        for (int i = 0; i < tmpTexts.Length; i++)
        {
            if (HasName(tmpTexts[i].transform, names))
                return tmpTexts[i].text;
        }

        UnityEngine.UI.Text[] legacyTexts = root.GetComponentsInChildren<UnityEngine.UI.Text>(false);
        for (int i = 0; i < legacyTexts.Length; i++)
        {
            if (HasName(legacyTexts[i].transform, names))
                return legacyTexts[i].text;
        }

        return string.Empty;
    }

    private static bool HasName(Transform transform, string[] names)
    {
        if (transform == null)
            return false;

        for (int i = 0; i < names.Length; i++)
        {
            if (string.Equals(transform.name, names[i], StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public static string NormalizeWhitespace(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        string[] parts = text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        return string.Join(" ", parts);
    }

    public static string NormalizePreviewText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        text = text.Replace("\r\n", "\n").Replace('\r', '\n');
        string[] lines = text.Split('\n');

        for (int i = 0; i < lines.Length; i++)
            lines[i] = NormalizeWhitespace(lines[i]);

        return string.Join("\n", lines).Trim();
    }

    public static string Shorten(string text, int maxLength)
    {
        if (string.IsNullOrEmpty(text) || text.Length <= maxLength)
            return text;

        return text.Substring(0, maxLength).TrimEnd() + "...";
    }

    private static string GetFallbackTitle(GameObject detailPrefab)
    {
        return detailPrefab != null ? detailPrefab.name : string.Empty;
    }

    private static WebArticlePage GetArticlePage(GameObject detailPrefab)
    {
        return detailPrefab != null ? detailPrefab.GetComponent<WebArticlePage>() : null;
    }
}
