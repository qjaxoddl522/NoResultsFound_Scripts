using System;
using System.Collections.Generic;

public enum WebSearchField
{
    Content = 0,
    Author = 1
}

public static class WebSearchService
{
    private const int PreviewSnippetMaxLength = 96;
    private const int QuerySnippetLeadContextLength = 18;
    private const int QuerySnippetLineContextLimit = 32;
    private const int ExactMatchScoreMultiplier = 2;
    private const int FallbackMatchScore = 1;

    public static List<WebSearchHit> Search(WebSearchDatabase database, string query)
    {
        return Search(database, query, WebSearchField.Content);
    }

    public static List<WebSearchHit> Search(WebSearchDatabase database, string query, WebSearchField searchField)
    {
        List<WebSearchHit> hits = new List<WebSearchHit>();
        string normalizedQuery = WebSearchEntryTextReader.NormalizeWhitespace(query);

        if (database == null || string.IsNullOrWhiteSpace(normalizedQuery))
        {
            AddAllPosts(database != null ? database.Posts : null, normalizedQuery, hits);
            hits.Sort(CompareHits);
            return hits;
        }

        if (searchField == WebSearchField.Author)
            AddAuthorHits(database.Posts, normalizedQuery, hits);
        else
            AddPostHits(database.Posts, normalizedQuery, hits);

        hits.Sort(CompareHits);
        return hits;
    }

    private static void AddAllPosts(PostDataSO[] posts, string query, List<WebSearchHit> hits)
    {
        if (posts == null)
            return;

        for (int i = 0; i < posts.Length; i++)
        {
            PostDataSO post = posts[i];
            if (!IsUsableCommunityPost(post))
                continue;

            int sortKey = GetPostShuffleKey(post, query, i);
            hits.Add(WebSearchHit.FromCommunityPost(post, 0, i, sortKey, CreateCommunityPostPreview(post)));
        }
    }

    private static void AddPostHits(PostDataSO[] posts, string query, List<WebSearchHit> hits)
    {
        if (posts == null)
            return;

        for (int i = 0; i < posts.Length; i++)
        {
            PostDataSO post = posts[i];
            if (!IsUsableCommunityPost(post))
                continue;

            string plainContent = CommunityPostLocalization.GetPlainContent(post);
            SearchMatch titleMatch = FindBestSearchMatch(CommunityPostLocalization.GetTitle(post), query);
            SearchMatch contentMatch = FindBestSearchMatch(plainContent, query);
            int titleScore = titleMatch.Score;
            int contentScore = contentMatch.Score;
            int score = titleScore + contentScore;

            if (score <= 0)
                continue;

            string previewSnippet = contentMatch.Success
                ? CreateQuerySnippet(plainContent, contentMatch)
                : CreateCommunityPostPreview(post);

            int sortKey = GetPostShuffleKey(post, query, i);
            hits.Add(WebSearchHit.FromCommunityPost(post, score, i, sortKey, previewSnippet));
        }
    }

    private static void AddAuthorHits(PostDataSO[] posts, string query, List<WebSearchHit> hits)
    {
        if (posts == null)
            return;

        for (int i = 0; i < posts.Length; i++)
        {
            PostDataSO post = posts[i];
            if (!IsUsableCommunityPost(post))
                continue;

            SearchMatch authorMatch = FindBestSearchMatch(post.AuthorId, query);
            if (!authorMatch.Success)
                continue;

            int sortKey = GetPostShuffleKey(post, query, i);
            hits.Add(WebSearchHit.FromCommunityPost(
                post,
                authorMatch.Score,
                i,
                sortKey,
                CreateCommunityPostPreview(post)));
        }
    }

    private static bool IsUsableCommunityPost(PostDataSO post)
    {
        return post != null
            && post.PostNumber > 0
            && !string.IsNullOrWhiteSpace(post.Content)
            && CommunityPostLocalization.IsAvailable(post);
    }

    private static string CreateCommunityPostPreview(PostDataSO post)
    {
        if (post == null)
            return string.Empty;

        return WebSearchEntryTextReader.Shorten(
            WebSearchEntryTextReader.NormalizePreviewText(CommunityPostLocalization.GetPlainContent(post)),
            PreviewSnippetMaxLength);
    }

    private static string CreateQuerySnippet(string text, SearchMatch match)
    {
        text = WebSearchEntryTextReader.NormalizePreviewText(text);

        if (string.IsNullOrEmpty(text) || !match.Success)
            return string.Empty;

        const string ellipsis = "...";
        int lineStart = FindLineStart(text, match.Start);
        int lineEnd = FindLineEnd(text, match.Start);
        bool omittedBeforeLine = lineStart > 0;
        bool omittedAfterLine = lineEnd < text.Length;
        int markerLength = 0;

        if (omittedBeforeLine)
            markerLength += ellipsis.Length;

        if (omittedAfterLine)
            markerLength += ellipsis.Length;

        int bodyLength = Math.Max(0, PreviewSnippetMaxLength - markerLength);
        int start = GetLineSnippetStart(text, lineStart, lineEnd, match.Start, bodyLength);
        int end = Math.Min(lineEnd, start + bodyLength);

        string snippet = TrimSnippet(text, ref start, ref end);
        bool needsPrefix = start > 0;
        bool needsSuffix = end < text.Length;
        snippet = BoldMatches(snippet, match.HighlightTerms);

        if (needsPrefix)
            snippet = ellipsis + snippet;

        if (needsSuffix)
            snippet += ellipsis;

        return snippet;
    }

    private static int GetLineSnippetStart(string text, int lineStart, int lineEnd, int found, int bodyLength)
    {
        if (bodyLength <= 0)
            return found;

        while (lineStart < found && char.IsWhiteSpace(text[lineStart]) && text[lineStart] != '\n')
            lineStart++;

        if (found - lineStart <= QuerySnippetLineContextLimit)
            return lineStart;

        int leadContext = Math.Min(QuerySnippetLeadContextLength, Math.Max(0, bodyLength / 3));
        int start = found - leadContext;
        int maxStart = Math.Max(lineStart, lineEnd - bodyLength);
        return Clamp(start, lineStart, maxStart);
    }

    private static int FindLineStart(string text, int index)
    {
        int lineBreak = text.LastIndexOf('\n', Math.Max(0, index - 1));
        return lineBreak >= 0 ? lineBreak + 1 : 0;
    }

    private static int FindLineEnd(string text, int index)
    {
        int lineBreak = text.IndexOf('\n', Clamp(index, 0, Math.Max(0, text.Length - 1)));
        return lineBreak >= 0 ? lineBreak : text.Length;
    }

    private static SearchMatch FindBestSearchMatch(string text, string query)
    {
        string previewText = WebSearchEntryTextReader.NormalizePreviewText(text);
        string normalizedQuery = WebSearchEntryTextReader.NormalizeWhitespace(query);

        if (string.IsNullOrEmpty(previewText) || string.IsNullOrEmpty(normalizedQuery))
            return SearchMatch.None;

        string[] highlightTerms = SplitSearchTokens(normalizedQuery);
        SearchMatch bestExactMatch = SearchMatch.None;
        int exactScore = 0;

        foreach (LineSlice line in EnumerateLines(previewText))
        {
            string normalizedLine = NormalizeLineForMatch(line.Text, line.Start, out int[] indexMap);
            if (string.IsNullOrEmpty(normalizedLine))
                continue;

            int searchIndex = 0;
            while (searchIndex < normalizedLine.Length)
            {
                int found = normalizedLine.IndexOf(normalizedQuery, searchIndex, StringComparison.OrdinalIgnoreCase);
                if (found < 0)
                    break;

                SearchMatch match = CreateMappedMatch(found, normalizedQuery.Length, indexMap, highlightTerms);
                if (match.Success)
                {
                    exactScore++;
                    bestExactMatch = ChooseBetterMatch(bestExactMatch, match);
                }

                searchIndex = found + Math.Max(1, normalizedQuery.Length);
            }
        }

        if (bestExactMatch.Success)
            return bestExactMatch.WithScore(exactScore * ExactMatchScoreMultiplier);

        SearchMatch whitespaceInsensitiveMatch = FindWhitespaceInsensitiveCjkMatch(
            previewText,
            normalizedQuery);
        if (whitespaceInsensitiveMatch.Success)
            return whitespaceInsensitiveMatch.WithScore(FallbackMatchScore);

        if (highlightTerms.Length < 2)
            return SearchMatch.None;

        SearchMatch bestTokenMatch = SearchMatch.None;

        foreach (LineSlice line in EnumerateLines(previewText))
        {
            SearchMatch lineMatch = FindLineTokenMatch(line, highlightTerms, out int tokenCount);
            if (!lineMatch.Success || tokenCount != highlightTerms.Length)
                continue;

            bestTokenMatch = ChooseBetterMatch(bestTokenMatch, lineMatch);
        }

        return bestTokenMatch.Success
            ? bestTokenMatch.WithScore(FallbackMatchScore)
            : SearchMatch.None;
    }

    private static SearchMatch FindWhitespaceInsensitiveCjkMatch(string text, string query)
    {
        if (!ContainsCjkCharacter(query))
            return SearchMatch.None;

        string compactQuery = RemoveWhitespace(query);
        if (compactQuery.Length == 0)
            return SearchMatch.None;

        SearchMatch best = SearchMatch.None;
        foreach (LineSlice line in EnumerateLines(text))
        {
            string compactLine = RemoveWhitespaceForMatch(line.Text, line.Start, out int[] indexMap);
            int found = compactLine.IndexOf(compactQuery, StringComparison.OrdinalIgnoreCase);
            if (found < 0)
                continue;

            SearchMatch mapped = CreateMappedMatch(
                found,
                compactQuery.Length,
                indexMap,
                Array.Empty<string>());
            if (!mapped.Success)
                continue;

            int localStart = mapped.Start - line.Start;
            string matchedText = line.Text.Substring(localStart, mapped.Length);
            mapped = new SearchMatch(
                mapped.Start,
                mapped.Length,
                FallbackMatchScore,
                SplitSearchTokens(matchedText));
            best = ChooseBetterMatch(best, mapped);
        }

        return best;
    }

    private static bool ContainsCjkCharacter(string text)
    {
        if (string.IsNullOrEmpty(text))
            return false;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if ((c >= '\u1100' && c <= '\u11FF')
                || (c >= '\u3040' && c <= '\u30FF')
                || (c >= '\u3130' && c <= '\u318F')
                || (c >= '\u31F0' && c <= '\u31FF')
                || (c >= '\u3400' && c <= '\u4DBF')
                || (c >= '\u4E00' && c <= '\u9FFF')
                || (c >= '\uA960' && c <= '\uA97F')
                || (c >= '\uAC00' && c <= '\uD7FF')
                || (c >= '\uF900' && c <= '\uFAFF')
                || (c >= '\uFF66' && c <= '\uFF9D'))
            {
                return true;
            }
        }

        return false;
    }

    private static string RemoveWhitespace(string text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        System.Text.StringBuilder builder = new System.Text.StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            if (!char.IsWhiteSpace(text[i]))
                builder.Append(text[i]);
        }

        return builder.ToString();
    }

    private static IEnumerable<LineSlice> EnumerateLines(string text)
    {
        int lineStart = 0;
        for (int i = 0; i <= text.Length; i++)
        {
            if (i < text.Length && text[i] != '\n')
                continue;

            yield return new LineSlice(text.Substring(lineStart, i - lineStart), lineStart);
            lineStart = i + 1;
        }
    }

    private static string NormalizeLineForMatch(string line, int lineStart, out int[] indexMap)
    {
        List<char> chars = new List<char>();
        List<int> map = new List<int>();
        bool pendingWhitespace = false;
        int pendingWhitespaceIndex = 0;

        if (!string.IsNullOrEmpty(line))
        {
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (char.IsWhiteSpace(c))
                {
                    if (chars.Count > 0 && !pendingWhitespace)
                    {
                        pendingWhitespace = true;
                        pendingWhitespaceIndex = lineStart + i;
                    }

                    continue;
                }

                if (pendingWhitespace)
                {
                    chars.Add(' ');
                    map.Add(pendingWhitespaceIndex);
                    pendingWhitespace = false;
                }

                chars.Add(c);
                map.Add(lineStart + i);
            }
        }

        indexMap = map.ToArray();
        return new string(chars.ToArray());
    }

    private static string RemoveWhitespaceForMatch(string line, int lineStart, out int[] indexMap)
    {
        List<char> chars = new List<char>();
        List<int> map = new List<int>();

        if (!string.IsNullOrEmpty(line))
        {
            for (int i = 0; i < line.Length; i++)
            {
                if (char.IsWhiteSpace(line[i]))
                    continue;

                chars.Add(line[i]);
                map.Add(lineStart + i);
            }
        }

        indexMap = map.ToArray();
        return new string(chars.ToArray());
    }

    private static SearchMatch CreateMappedMatch(int matchStart, int matchLength, int[] indexMap, string[] highlightTerms)
    {
        if (indexMap == null || indexMap.Length <= 0)
            return SearchMatch.None;

        int safeStart = Clamp(matchStart, 0, indexMap.Length - 1);
        int safeEnd = Clamp(matchStart + Math.Max(1, matchLength) - 1, 0, indexMap.Length - 1);
        int originalStart = indexMap[safeStart];
        int originalEnd = indexMap[safeEnd] + 1;
        return new SearchMatch(originalStart, Math.Max(1, originalEnd - originalStart), 1, highlightTerms);
    }

    private static SearchMatch FindLineTokenMatch(LineSlice line, string[] terms, out int tokenCount)
    {
        SearchMatch best = SearchMatch.None;
        tokenCount = 0;

        for (int i = 0; i < terms.Length; i++)
        {
            string term = terms[i];
            if (string.IsNullOrWhiteSpace(term))
                continue;

            int found = line.Text.IndexOf(term, StringComparison.OrdinalIgnoreCase);
            if (found < 0)
                continue;

            tokenCount++;
            SearchMatch match = new SearchMatch(line.Start + found, term.Length, 1, terms);
            best = ChooseBetterMatch(best, match);
        }

        return best;
    }

    private static SearchMatch ChooseBetterMatch(SearchMatch current, SearchMatch candidate)
    {
        if (!candidate.Success)
            return current;

        if (!current.Success)
            return candidate;

        return candidate.Start < current.Start ? candidate : current;
    }

    private static string BoldMatches(string text, string[] terms)
    {
        if (string.IsNullOrEmpty(text) || terms == null || terms.Length <= 0)
            return text;

        List<TextRange> ranges = new List<TextRange>();

        for (int i = 0; i < terms.Length; i++)
        {
            string term = terms[i];
            if (string.IsNullOrWhiteSpace(term))
                continue;

            int index = 0;
            while (index < text.Length)
            {
                int found = text.IndexOf(term, index, StringComparison.OrdinalIgnoreCase);
                if (found < 0)
                    break;

                AddRangeIfAvailable(ranges, found, term.Length);
                index = found + term.Length;
            }
        }

        if (ranges.Count <= 0)
            return text;

        ranges.Sort((a, b) => a.Start.CompareTo(b.Start));

        System.Text.StringBuilder builder = new System.Text.StringBuilder(text.Length + ranges.Count * 7);
        int cursor = 0;
        for (int i = 0; i < ranges.Count; i++)
        {
            TextRange range = ranges[i];
            builder.Append(text, cursor, range.Start - cursor);
            builder.Append("<b>");
            builder.Append(text, range.Start, range.Length);
            builder.Append("</b>");
            cursor = range.End;
        }

        builder.Append(text, cursor, text.Length - cursor);
        return builder.ToString();
    }

    private static void AddRangeIfAvailable(List<TextRange> ranges, int start, int length)
    {
        if (length <= 0)
            return;

        int end = start + length;
        for (int i = 0; i < ranges.Count; i++)
        {
            if (start < ranges[i].End && end > ranges[i].Start)
                return;
        }

        ranges.Add(new TextRange(start, length));
    }

    private static string TrimSnippet(string text, ref int start, ref int end)
    {
        while (start < end && char.IsWhiteSpace(text[start]))
            start++;

        while (end > start && char.IsWhiteSpace(text[end - 1]))
            end--;

        return start < end ? text.Substring(start, end - start) : string.Empty;
    }

    private static string[] SplitSearchTokens(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return Array.Empty<string>();

        return query.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
    }

    private static int CompareHits(WebSearchHit a, WebSearchHit b)
    {
        int scoreComparison = b.Score.CompareTo(a.Score);
        if (scoreComparison != 0)
            return scoreComparison;

        int shuffleComparison = a.SortKey.CompareTo(b.SortKey);
        return shuffleComparison != 0 ? shuffleComparison : a.Index.CompareTo(b.Index);
    }

    private static int GetPostShuffleKey(PostDataSO post, string query, int fallbackIndex)
    {
        int postNumber = post != null && post.PostNumber > 0 ? post.PostNumber : fallbackIndex + 1;
        string salt = string.IsNullOrWhiteSpace(query) ? "all" : query;
        return StableHash($"{salt}:{postNumber}");
    }

    private static int StableHash(string value)
    {
        unchecked
        {
            uint hash = 2166136261u;
            if (!string.IsNullOrEmpty(value))
            {
                for (int i = 0; i < value.Length; i++)
                {
                    hash ^= value[i];
                    hash *= 16777619u;
                }
            }

            return (int)(hash & 0x7FFFFFFF);
        }
    }

    private static int Clamp(int value, int min, int max)
    {
        if (value < min)
            return min;

        return value > max ? max : value;
    }

    private readonly struct TextRange
    {
        public TextRange(int start, int length)
        {
            Start = start;
            Length = length;
        }

        public int Start { get; }
        public int Length { get; }
        public int End => Start + Length;
    }

    private readonly struct LineSlice
    {
        public LineSlice(string text, int start)
        {
            Text = text ?? string.Empty;
            Start = start;
        }

        public string Text { get; }
        public int Start { get; }
    }

    private readonly struct SearchMatch
    {
        public static readonly SearchMatch None = new SearchMatch(-1, 0, 0, Array.Empty<string>());

        public SearchMatch(int start, int length, int score, string[] highlightTerms)
        {
            Start = start;
            Length = length;
            Score = score;
            HighlightTerms = highlightTerms ?? Array.Empty<string>();
        }

        public bool Success => Start >= 0 && Length > 0;
        public int Start { get; }
        public int Length { get; }
        public int Score { get; }
        public string[] HighlightTerms { get; }

        public SearchMatch WithScore(int score)
        {
            return new SearchMatch(Start, Length, score, HighlightTerms);
        }
    }
}

public readonly struct WebSearchHit
{
    private WebSearchHit(
        WebSearchEntry entry,
        PostDataSO communityPost,
        int score,
        int index,
        int sortKey,
        string title,
        string category,
        string previewSnippet)
    {
        Entry = entry;
        CommunityPost = communityPost;
        Score = score;
        Index = index;
        SortKey = sortKey;
        Title = title ?? string.Empty;
        Category = category ?? string.Empty;
        PreviewSnippet = previewSnippet;
    }

    public static WebSearchHit FromArticle(WebSearchEntry entry, int score, int index, string previewSnippet)
    {
        return new WebSearchHit(
            entry,
            null,
            score,
            index,
            index,
            entry != null ? entry.Title : string.Empty,
            entry != null ? entry.Category : string.Empty,
            previewSnippet);
    }

    public static WebSearchHit FromCommunityPost(PostDataSO post, int score, int index, string previewSnippet)
    {
        return FromCommunityPost(post, score, index, index, previewSnippet);
    }

    public static WebSearchHit FromCommunityPost(PostDataSO post, int score, int index, int sortKey, string previewSnippet)
    {
        return new WebSearchHit(
            null,
            post,
            score,
            index,
            sortKey,
            post != null ? CommunityPostLocalization.GetTitle(post) : string.Empty,
            "\uAC8C\uC2DC\uAE00",
            previewSnippet);
    }

    public WebSearchEntry Entry { get; }
    public PostDataSO CommunityPost { get; }
    public int Score { get; }
    public int Index { get; }
    public int SortKey { get; }
    public string Title { get; }
    public string Category { get; }
    public string PreviewSnippet { get; }
}
