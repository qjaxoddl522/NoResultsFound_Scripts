using System;
using System.Collections.Generic;
using System.Text;

public enum WikiContentBlockType
{
    Text,
    Callout
}

public readonly struct WikiContentBlock
{
    public WikiContentBlock(WikiContentBlockType type, string content)
    {
        Type = type;
        Content = content ?? string.Empty;
    }

    public WikiContentBlockType Type { get; }
    public string Content { get; }
}

public static class WikiContentParser
{
    public const string CalloutOpeningMarker = ":::callout";
    public const string CalloutClosingMarker = ":::";

    public static IReadOnlyList<WikiContentBlock> Parse(string content)
    {
        string normalized = NormalizeLineEndings(content);
        if (normalized.Length == 0)
            return Array.Empty<WikiContentBlock>();

        string[] lines = normalized.Split('\n');
        var blocks = new List<WikiContentBlock>();
        var buffer = new StringBuilder(normalized.Length);
        bool insideCallout = false;

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            string markerCandidate = line.Trim();

            if (!insideCallout
                && string.Equals(markerCandidate, CalloutOpeningMarker, StringComparison.Ordinal))
            {
                AddBlock(blocks, WikiContentBlockType.Text, buffer);
                insideCallout = true;
                continue;
            }

            if (insideCallout
                && string.Equals(markerCandidate, CalloutClosingMarker, StringComparison.Ordinal))
            {
                AddBlock(blocks, WikiContentBlockType.Callout, buffer);
                insideCallout = false;
                continue;
            }

            AppendLine(buffer, line);
        }

        if (insideCallout)
        {
            return new[]
            {
                new WikiContentBlock(WikiContentBlockType.Text, normalized)
            };
        }

        AddBlock(blocks, WikiContentBlockType.Text, buffer);
        return blocks;
    }

    private static string NormalizeLineEndings(string content)
    {
        return (content ?? string.Empty)
            .Replace("\r\n", "\n")
            .Replace('\r', '\n');
    }

    private static void AppendLine(StringBuilder buffer, string line)
    {
        if (buffer.Length > 0)
            buffer.Append('\n');

        buffer.Append(line);
    }

    private static void AddBlock(
        ICollection<WikiContentBlock> blocks,
        WikiContentBlockType type,
        StringBuilder buffer)
    {
        string value = buffer.ToString().Trim();
        buffer.Clear();
        if (value.Length == 0)
            return;

        blocks.Add(new WikiContentBlock(type, value));
    }
}

public static class WikiReferenceHighlighter
{
    private const string BoldOpeningTag = "<b>";
    private const string BoldClosingTag = "</b>";

    public static string Apply(string content, IReadOnlyList<string> references)
    {
        string source = content ?? string.Empty;
        if (source.Length == 0 || references == null || references.Count == 0)
            return source;

        List<string> terms = BuildTerms(references);
        if (terms.Count == 0)
            return source;

        var result = new StringBuilder(source.Length);
        int index = 0;
        int boldDepth = 0;

        while (index < source.Length)
        {
            if (TryAppendRichTextTag(source, result, ref index, ref boldDepth))
                continue;

            if (boldDepth > 0)
            {
                result.Append(source[index]);
                index++;
                continue;
            }

            string matchingTerm = FindMatchingTerm(source, index, terms);
            if (matchingTerm == null)
            {
                result.Append(source[index]);
                index++;
                continue;
            }

            result.Append(BoldOpeningTag);
            result.Append(source, index, matchingTerm.Length);
            result.Append(BoldClosingTag);
            index += matchingTerm.Length;
        }

        return result.ToString();
    }

    private static List<string> BuildTerms(IReadOnlyList<string> references)
    {
        var terms = new List<string>(references.Count);
        var uniqueTerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < references.Count; i++)
        {
            string term = references[i]?.Trim() ?? string.Empty;
            if (term.StartsWith("•", StringComparison.Ordinal))
                term = term.Substring(1).TrimStart();
            if (term.Length >= 2 && term[0] == '<' && term[term.Length - 1] == '>')
                term = term.Substring(1, term.Length - 2).Trim();

            if (term.Length > 0 && uniqueTerms.Add(term))
                terms.Add(term);
        }

        terms.Sort((left, right) => right.Length.CompareTo(left.Length));
        return terms;
    }

    private static string FindMatchingTerm(string source, int startIndex, IReadOnlyList<string> terms)
    {
        for (int i = 0; i < terms.Count; i++)
        {
            string term = terms[i];
            if (startIndex + term.Length <= source.Length
                && string.Compare(
                    source,
                    startIndex,
                    term,
                    0,
                    term.Length,
                    StringComparison.OrdinalIgnoreCase) == 0)
            {
                return term;
            }
        }

        return null;
    }

    private static bool TryAppendRichTextTag(
        string source,
        StringBuilder result,
        ref int index,
        ref int boldDepth)
    {
        if (source[index] != '<')
            return false;

        int closingBracketIndex = source.IndexOf('>', index + 1);
        if (closingBracketIndex < 0)
            return false;

        string tag = source.Substring(index + 1, closingBracketIndex - index - 1).Trim();
        if (string.Equals(tag, "b", StringComparison.OrdinalIgnoreCase))
            boldDepth++;
        else if (string.Equals(tag, "/b", StringComparison.OrdinalIgnoreCase))
            boldDepth = Math.Max(0, boldDepth - 1);

        result.Append(source, index, closingBracketIndex - index + 1);
        index = closingBracketIndex + 1;
        return true;
    }
}
