using System;
using System.Text.RegularExpressions;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

public static class CommunityPostContentFormatter
{
    private const string LinkColorHex = "9BA0D2";
    private const string CopyLinkPrefix = "copy:";

    private static readonly Regex LinkTagRegex = new Regex(
        @"\[\[link:(?<url>[^\]\|]+)(?:\|(?<label>[^\]]+))?\]\]",
        RegexOptions.IgnoreCase | RegexOptions.Singleline);

    private static readonly Regex CopyTagRegex = new Regex(
        @"\[\[copy:(?<value>[^\]\|]+)(?:\|(?<label>[^\]]+))?\]\]",
        RegexOptions.IgnoreCase | RegexOptions.Singleline);

    private static readonly Regex AnchorTagRegex = new Regex(
        @"<a\s+[^>]*href\s*=\s*([""'])(?<url>.*?)\1[^>]*>(?<label>.*?)</a>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline);

    private static readonly Regex TmpLinkTagRegex = new Regex(
        @"<link\s*=\s*([""'])(?<url>.*?)\1[^>]*>(?<label>.*?)</link>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline);

    private static readonly Regex RichTextTagRegex = new Regex(
        @"<[^>]+>",
        RegexOptions.Singleline);

    public static string ToRichText(string content)
    {
        if (string.IsNullOrEmpty(content))
            return string.Empty;

        string withoutLegacyLinks = StripLegacyLinksToLabels(content);

        string withCopyTags = CopyTagRegex.Replace(withoutLegacyLinks, match =>
        {
            string value = match.Groups["value"].Value.Trim();
            string label = match.Groups["label"].Success
                ? match.Groups["label"].Value.Trim()
                : value;
            return FormatCopyLink(value, label);
        });

        return LinkTagRegex.Replace(withCopyTags, match =>
        {
            string url = match.Groups["url"].Value.Trim();
            string label = match.Groups["label"].Success
                ? match.Groups["label"].Value.Trim()
                : url;
            return FormatLink(url, label);
        });
    }

    public static string ToPlainText(string content)
    {
        if (string.IsNullOrEmpty(content))
            return string.Empty;

        string withoutLegacyLinks = StripLegacyLinksToLabels(content);
        string withoutCopyTags = CopyTagRegex.Replace(withoutLegacyLinks, match =>
        {
            string value = match.Groups["value"].Value.Trim();
            return match.Groups["label"].Success
                ? match.Groups["label"].Value.Trim()
                : value;
        });

        string withoutLinkTags = LinkTagRegex.Replace(withoutCopyTags, match =>
        {
            string url = match.Groups["url"].Value.Trim();
            return match.Groups["label"].Success
                ? match.Groups["label"].Value.Trim()
                : url;
        });

        return RichTextTagRegex.Replace(withoutLinkTags, string.Empty);
    }

    public static bool TryGetCopyValueFromLinkId(string linkId, out string value)
    {
        value = string.Empty;

        if (string.IsNullOrWhiteSpace(linkId) || !linkId.StartsWith(CopyLinkPrefix, StringComparison.OrdinalIgnoreCase))
            return false;

        string encodedValue = linkId.Substring(CopyLinkPrefix.Length);
        value = Uri.UnescapeDataString(encodedValue);
        return !string.IsNullOrEmpty(value);
    }

    private static string FormatLink(string url, string label)
    {
        return $"<link=\"{url}\"><color=#{LinkColorHex}><u>{label}</u></color></link>";
    }

    private static string FormatCopyLink(string value, string label)
    {
        string encodedValue = Uri.EscapeDataString(value);
        return $"<link=\"{CopyLinkPrefix}{encodedValue}\"><color=#{LinkColorHex}><u>{label}</u></color></link>";
    }

    private static string StripLegacyLinksToLabels(string content)
    {
        string withoutAnchors = AnchorTagRegex.Replace(content, match => match.Groups["label"].Value);
        return TmpLinkTagRegex.Replace(withoutAnchors, match => match.Groups["label"].Value);
    }
}

public static class CommunityPostLocalization
{
    public const string TableName = "NineoctoCommunityContent";

    private const int PreviewSnippetMaxLength = 96;

    public static bool IsAvailable(PostDataSO post)
    {
        if (post == null)
            return false;

        if (!TryGetSelectedLocaleCode(out string localeCode))
            return true;

        if (IsKoreanLocale(localeCode))
            return true;

        return HasLocalizedValue(BuildTitleKey(post))
            || HasLocalizedValue(BuildContentKey(post));
    }

    public static string GetTitle(PostDataSO post)
    {
        if (post == null)
            return string.Empty;

        return Resolve(BuildTitleKey(post), post.Title);
    }

    public static string GetContent(PostDataSO post)
    {
        if (post == null)
            return string.Empty;

        return Resolve(BuildContentKey(post), post.Content);
    }

    public static string GetComment(PostDataSO post, int index)
    {
        if (post == null || index < 0 || index >= post.Comments.Length)
            return string.Empty;

        if (TryGetLocalizedCommentCount(post, out int localizedCommentCount))
        {
            if (index >= localizedCommentCount
                || !TryGetLocalizedValue(BuildCommentKey(post, index), out string localizedComment))
            {
                return string.Empty;
            }

            return StripLeadingReplyMarker(localizedComment);
        }

        string[] comments = post.Comments;
        string fallback = index >= 0 && index < comments.Length ? comments[index] : string.Empty;
        return Resolve(BuildCommentKey(post, index), fallback);
    }

    public static int GetCommentCount(PostDataSO post)
    {
        if (post == null)
            return 0;

        return TryGetLocalizedCommentCount(post, out int localizedCommentCount)
            ? Math.Min(localizedCommentCount, post.Comments.Length)
            : post.Comments.Length;
    }

    public static bool IsReplyComment(PostDataSO post, int index)
    {
        if (post == null || index < 0 || index >= post.Comments.Length)
            return false;

        if (!TryGetLocalizedCommentCount(post, out int localizedCommentCount))
            return post.IsReplyComment(index);

        return index < localizedCommentCount
            && TryGetLocalizedValue(BuildCommentKey(post, index), out string localizedComment)
            && HasLeadingReplyMarker(localizedComment);
    }

    public static string GetPlainContent(PostDataSO post)
    {
        return CommunityPostContentFormatter.ToPlainText(GetContent(post));
    }

    public static string GetPreview(PostDataSO post)
    {
        string plainContent = GetPlainContent(post);
        return WebSearchEntryTextReader.Shorten(
            WebSearchEntryTextReader.NormalizePreviewText(plainContent),
            PreviewSnippetMaxLength);
    }

    public static string Resolve(string localizationKey, string fallback)
    {
        fallback ??= string.Empty;

        if (string.IsNullOrWhiteSpace(localizationKey))
            return fallback;

        try
        {
            if (!LocalizationSettings.HasSettings
                || LocalizationSettings.StringDatabase == null
                || !LocalizationSettings.InitializationOperation.IsDone
                || LocalizationSettings.SelectedLocale == null)
            {
                return fallback;
            }

            var result = LocalizationSettings.StringDatabase.GetTableEntry(
                TableName,
                localizationKey,
                LocalizationSettings.SelectedLocale,
                FallbackBehavior.DontUseFallback);
            StringTableEntry entry = result.Entry;

            if (entry == null || string.IsNullOrWhiteSpace(entry.LocalizedValue))
                return fallback;

            string localized = entry.GetLocalizedString();
            return string.IsNullOrWhiteSpace(localized) ? fallback : localized;
        }
        catch
        {
            return fallback;
        }
    }

    private static bool HasLocalizedValue(string localizationKey)
    {
        return TryGetLocalizedValue(localizationKey, out _);
    }

    private static bool TryGetLocalizedCommentCount(PostDataSO post, out int commentCount)
    {
        commentCount = 0;
        return post != null
            && TryGetLocalizedValue(BuildCommentCountKey(post), out string value)
            && int.TryParse(value, out commentCount)
            && commentCount >= 0;
    }

    private static bool TryGetLocalizedValue(string localizationKey, out string localized)
    {
        localized = string.Empty;
        if (string.IsNullOrWhiteSpace(localizationKey))
            return false;

        try
        {
            if (!LocalizationSettings.HasSettings
                || LocalizationSettings.StringDatabase == null
                || !LocalizationSettings.InitializationOperation.IsDone
                || LocalizationSettings.SelectedLocale == null)
            {
                return false;
            }

            var result = LocalizationSettings.StringDatabase.GetTableEntry(
                TableName,
                localizationKey,
                LocalizationSettings.SelectedLocale,
                FallbackBehavior.DontUseFallback);
            StringTableEntry entry = result.Entry;
            if (entry == null || string.IsNullOrWhiteSpace(entry.LocalizedValue))
                return false;

            localized = entry.GetLocalizedString();
            return !string.IsNullOrWhiteSpace(localized);
        }
        catch
        {
            return false;
        }
    }

    private static bool TryGetSelectedLocaleCode(out string localeCode)
    {
        localeCode = string.Empty;

        try
        {
            if (!LocalizationSettings.HasSettings
                || LocalizationSettings.StringDatabase == null
                || !LocalizationSettings.InitializationOperation.IsDone
                || LocalizationSettings.SelectedLocale == null)
            {
                return false;
            }

            localeCode = LocalizationSettings.SelectedLocale.Identifier.Code;
            return !string.IsNullOrWhiteSpace(localeCode);
        }
        catch
        {
            return false;
        }
    }

    private static bool IsKoreanLocale(string localeCode)
    {
        return string.Equals(localeCode, "ko", StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrEmpty(localeCode)
                && localeCode.StartsWith("ko-", StringComparison.OrdinalIgnoreCase));
    }

    public static string BuildTitleKey(PostDataSO post)
    {
        return BuildPostKey(post, "title");
    }

    public static string BuildContentKey(PostDataSO post)
    {
        return BuildPostKey(post, "content");
    }

    public static string BuildCommentCountKey(PostDataSO post)
    {
        return BuildPostKey(post, "commentCount");
    }

    public static string BuildCommentKey(PostDataSO post, int index)
    {
        string postId = GetPostLocalizationId(post);
        return string.IsNullOrEmpty(postId) || index < 0
            ? string.Empty
            : $"community.post.{postId}.comment.{index}";
    }

    private static string BuildPostKey(PostDataSO post, string role)
    {
        string postId = GetPostLocalizationId(post);
        return string.IsNullOrEmpty(postId) ? string.Empty : $"community.post.{postId}.{role}";
    }

    private static string GetPostLocalizationId(PostDataSO post)
    {
        return post != null ? post.PostId : string.Empty;
    }

    private static bool HasLeadingReplyMarker(string value)
    {
        return !string.IsNullOrWhiteSpace(value)
            && value.TrimStart().StartsWith("@", StringComparison.Ordinal);
    }

    private static string StripLeadingReplyMarker(string value)
    {
        if (!HasLeadingReplyMarker(value))
            return value ?? string.Empty;

        return value.TrimStart().Substring(1).TrimStart();
    }
}
