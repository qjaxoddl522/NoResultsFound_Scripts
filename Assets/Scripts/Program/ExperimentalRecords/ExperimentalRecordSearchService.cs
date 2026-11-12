using System;
using System.Collections.Generic;

public enum ExperimentalRecordAgeBandFilter
{
    All,
    TeenOrYounger,
    Twenties,
    Thirties,
    Forties,
    Fifties,
    SixtiesOrOlder
}

public enum ExperimentalRecordGenderFilter
{
    All,
    Male,
    Female
}

public readonly struct ExperimentalRecordSearchHit
{
    public ExperimentalRecordSearchHit(
        ExperimentalRecordSO record,
        int score,
        int index,
        string previewSnippet)
    {
        Record = record;
        Score = score;
        Index = index;
        PreviewSnippet = previewSnippet ?? string.Empty;
    }

    public ExperimentalRecordSO Record { get; }
    public int Score { get; }
    public int Index { get; }
    public string PreviewSnippet { get; }
}

public static class ExperimentalRecordSearchService
{
    private const int PreviewSnippetMaxLength = 120;
    private const int QuerySnippetLeadContextLength = 18;
    private const int QuerySnippetLineContextLimit = 34;

    public static List<ExperimentalRecordSearchHit> Search(
        ExperimentalRecordDatabaseSO database,
        string query,
        ExperimentalRecordAgeBandFilter ageFilter,
        ExperimentalRecordGenderFilter genderFilter)
    {
        List<ExperimentalRecordSearchHit> hits = new List<ExperimentalRecordSearchHit>();
        string normalizedQuery = WebSearchEntryTextReader.NormalizeWhitespace(query);
        if (string.IsNullOrWhiteSpace(normalizedQuery))
            return hits;

        ExperimentalRecordSO[] records = database != null ? database.Records : Array.Empty<ExperimentalRecordSO>();

        for (int i = 0; i < records.Length; i++)
        {
            ExperimentalRecordSO record = records[i];
            if (!IsUsableRecord(record) || !MatchesFilters(record, ageFilter, genderFilter))
                continue;

            if (!TryCreateQueryHit(record, normalizedQuery, i, out ExperimentalRecordSearchHit hit))
                continue;

            hits.Add(hit);
        }

        hits.Sort(CompareHits);
        return hits;
    }

    public static string GetAgeBandLabel(ExperimentalRecordAgeBandFilter value)
    {
        switch (value)
        {
            case ExperimentalRecordAgeBandFilter.TeenOrYounger:
                return "10대 이하";
            case ExperimentalRecordAgeBandFilter.Twenties:
                return "20대";
            case ExperimentalRecordAgeBandFilter.Thirties:
                return "30대";
            case ExperimentalRecordAgeBandFilter.Forties:
                return "40대";
            case ExperimentalRecordAgeBandFilter.Fifties:
                return "50대";
            case ExperimentalRecordAgeBandFilter.SixtiesOrOlder:
                return "60대 이상";
            default:
                return "전체";
        }
    }

    public static bool MatchesAgeBand(int age, ExperimentalRecordAgeBandFilter filter)
    {
        if (filter == ExperimentalRecordAgeBandFilter.All)
            return true;

        if (age <= 0)
            return false;

        switch (filter)
        {
            case ExperimentalRecordAgeBandFilter.TeenOrYounger:
                return age <= 19;
            case ExperimentalRecordAgeBandFilter.Twenties:
                return age >= 20 && age <= 29;
            case ExperimentalRecordAgeBandFilter.Thirties:
                return age >= 30 && age <= 39;
            case ExperimentalRecordAgeBandFilter.Forties:
                return age >= 40 && age <= 49;
            case ExperimentalRecordAgeBandFilter.Fifties:
                return age >= 50 && age <= 59;
            case ExperimentalRecordAgeBandFilter.SixtiesOrOlder:
                return age >= 60;
            default:
                return true;
        }
    }

    public static bool MatchesGender(ExperimentalSubjectGender gender, ExperimentalRecordGenderFilter filter)
    {
        switch (filter)
        {
            case ExperimentalRecordGenderFilter.Male:
                return gender == ExperimentalSubjectGender.Male;
            case ExperimentalRecordGenderFilter.Female:
                return gender == ExperimentalSubjectGender.Female;
            default:
                return true;
        }
    }

    private static bool IsUsableRecord(ExperimentalRecordSO record)
    {
        return record != null;
    }

    private static bool MatchesFilters(
        ExperimentalRecordSO record,
        ExperimentalRecordAgeBandFilter ageFilter,
        ExperimentalRecordGenderFilter genderFilter)
    {
        ExperimentalSubjectSO subject = record.Subject;
        int age = subject != null ? subject.Age : 0;
        ExperimentalSubjectGender gender = subject != null ? subject.Gender : ExperimentalSubjectGender.Unknown;
        return MatchesAgeBand(age, ageFilter) && MatchesGender(gender, genderFilter);
    }

    private static bool TryCreateQueryHit(
        ExperimentalRecordSO record,
        string query,
        int index,
        out ExperimentalRecordSearchHit hit)
    {
        SearchMatch titleMatch = FindBestSearchMatch(record.DisplayTitle, query);
        string metadataText = CreateRecordMetadata(record);
        SearchMatch metadataMatch = FindBestSearchMatch(metadataText, query);
        SearchMatch bestDetailMatch = SearchMatch.None;
        string bestDetailText = string.Empty;
        int detailScore = 0;

        string[] detailTexts = record.ReadDetailSearchTexts();
        for (int i = 0; i < detailTexts.Length; i++)
        {
            SearchMatch detailMatch = FindBestSearchMatch(detailTexts[i], query);
            if (!detailMatch.Success)
                continue;

            detailScore += detailMatch.Score;
            if (!bestDetailMatch.Success || detailMatch.Start < bestDetailMatch.Start)
            {
                bestDetailMatch = detailMatch;
                bestDetailText = detailTexts[i];
            }
        }

        int score = titleMatch.Score * 3 + metadataMatch.Score * 2 + detailScore;
        if (score <= 0)
        {
            hit = default;
            return false;
        }

        string preview = bestDetailMatch.Success
            ? CreateQuerySnippet(bestDetailText, bestDetailMatch)
            : metadataMatch.Success
                ? CreateQuerySnippet(metadataText, metadataMatch)
            : CreateRecordPreview(record);

        hit = new ExperimentalRecordSearchHit(record, score, index, preview);
        return true;
    }

    private static string CreateRecordMetadata(ExperimentalRecordSO record)
    {
        if (record == null)
            return string.Empty;

        ExperimentalSubjectSO subject = record.Subject;
        string subjectText = subject != null ? subject.DisplayName : string.Empty;
        string ageText = subject != null && subject.Age > 0 ? $"{subject.Age}세" : string.Empty;
        string genderText = subject != null ? ExperimentalSubjectSO.GetGenderLabel(subject.Gender) : string.Empty;
        return $"{record.RecordId} {record.StableId} {record.SubjectNumber} {record.ResearcherName} {record.RegisteredAtText} {record.EvaluationText} {subjectText} {ageText} {genderText}";
    }

    private static string CreateRecordPreview(ExperimentalRecordSO record)
    {
        if (record == null)
            return string.Empty;

        string[] detailTexts = record.ReadDetailSearchTexts();
        for (int i = 0; i < detailTexts.Length; i++)
        {
            string normalized = WebSearchEntryTextReader.NormalizePreviewText(detailTexts[i]);
            if (!string.IsNullOrWhiteSpace(normalized))
                return WebSearchEntryTextReader.Shorten(normalized, PreviewSnippetMaxLength);
        }

        return WebSearchEntryTextReader.Shorten(
            WebSearchEntryTextReader.NormalizePreviewText(CreateRecordMetadata(record)),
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
        int markerLength = 0;

        if (lineStart > 0)
            markerLength += ellipsis.Length;

        if (lineEnd < text.Length)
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
                int found = normalizedLine.IndexOf(normalizedQuery, searchIndex, StringComparison.CurrentCultureIgnoreCase);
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
            return bestExactMatch.WithScore(exactScore);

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

        return bestTokenMatch.Success ? bestTokenMatch.WithScore(1) : SearchMatch.None;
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

            int found = line.Text.IndexOf(term, StringComparison.CurrentCultureIgnoreCase);
            if (found < 0)
                continue;

            tokenCount++;
            best = ChooseBetterMatch(best, new SearchMatch(line.Start + found, term.Length, 1, terms));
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
                int found = text.IndexOf(term, index, StringComparison.CurrentCultureIgnoreCase);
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
        return string.IsNullOrWhiteSpace(query)
            ? Array.Empty<string>()
            : query.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
    }

    private static int CompareHits(ExperimentalRecordSearchHit a, ExperimentalRecordSearchHit b)
    {
        int scoreComparison = b.Score.CompareTo(a.Score);
        if (scoreComparison != 0)
            return scoreComparison;

        int sortComparison = GetSortOrder(a.Record, a.Index).CompareTo(GetSortOrder(b.Record, b.Index));
        if (sortComparison != 0)
            return sortComparison;

        return string.Compare(
            a.Record != null ? a.Record.DisplayTitle : string.Empty,
            b.Record != null ? b.Record.DisplayTitle : string.Empty,
            StringComparison.CurrentCulture);
    }

    private static int GetSortOrder(ExperimentalRecordSO record, int fallbackIndex)
    {
        return record != null && record.SortOrder != 0 ? record.SortOrder : fallbackIndex;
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
