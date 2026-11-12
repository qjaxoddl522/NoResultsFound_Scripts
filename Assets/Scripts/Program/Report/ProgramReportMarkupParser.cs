using System;
using System.Collections.Generic;
using System.Text;

public enum ProgramReportMarkupPartKind
{
    Text,
    Blank
}

public readonly struct ProgramReportMarkupPart
{
    public ProgramReportMarkupPart(ProgramReportMarkupPartKind kind, string value)
    {
        Kind = kind;
        Value = value ?? string.Empty;
    }

    public ProgramReportMarkupPartKind Kind { get; }
    public string Value { get; }
}

public sealed class ProgramReportMarkupWord
{
    private readonly List<ProgramReportMarkupPart> parts = new List<ProgramReportMarkupPart>();

    public ProgramReportMarkupWord(int gapCount)
    {
        GapCount = Math.Max(0, gapCount);
    }

    public int GapCount { get; }
    public IReadOnlyList<ProgramReportMarkupPart> Parts => parts;

    public void Add(ProgramReportMarkupPartKind kind, string value)
    {
        if (!string.IsNullOrEmpty(value))
            parts.Add(new ProgramReportMarkupPart(kind, value));
    }
}

public sealed class ProgramReportMarkupDocument
{
    private readonly List<ProgramReportMarkupWord> words = new List<ProgramReportMarkupWord>();
    private readonly List<int> breaksBeforeWord = new List<int>();

    public IReadOnlyList<ProgramReportMarkupWord> Words => words;
    public IReadOnlyList<int> BreaksBeforeWord => breaksBeforeWord;

    internal void AddWord(ProgramReportMarkupWord word, int forcedBreakCount)
    {
        if (word == null || word.Parts.Count == 0)
            return;

        words.Add(word);
        breaksBeforeWord.Add(Math.Max(0, forcedBreakCount));
    }
}

public static class ProgramReportMarkupParser
{
    private const int CjkCharactersPerFlowWord = 2;

    public static ProgramReportMarkupDocument Parse(string body)
    {
        ProgramReportMarkupDocument document = new ProgramReportMarkupDocument();
        string source = body ?? string.Empty;
        int index = 0;
        int pendingSpaces = 0;
        int pendingBreaks = 0;
        int cjkCharacterCount = 0;
        ProgramReportMarkupWord currentWord = null;
        StringBuilder text = new StringBuilder();

        while (index < source.Length)
        {
            char character = source[index];
            if (character == '\r' || character == '\n')
            {
                FlushText(currentWord, text);
                FlushWord(document, ref currentWord, ref pendingSpaces, ref pendingBreaks);
                cjkCharacterCount = 0;

                if (character == '\r'
                    && index + 1 < source.Length
                    && source[index + 1] == '\n')
                {
                    index++;
                }

                pendingBreaks++;
                pendingSpaces = 0;
                index++;
                continue;
            }

            if (char.IsWhiteSpace(character))
            {
                FlushText(currentWord, text);
                FlushWord(document, ref currentWord, ref pendingSpaces, ref pendingBreaks);
                cjkCharacterCount = 0;
                pendingSpaces++;
                index++;
                continue;
            }

            if (TryReadBoldTag(source, index, out string boldTag, out bool closesBold))
            {
                currentWord ??= new ProgramReportMarkupWord(pendingSpaces);
                pendingSpaces = 0;
                text.Append(boldTag);
                index += boldTag.Length;

                if (closesBold && cjkCharacterCount >= CjkCharactersPerFlowWord)
                {
                    FlushText(currentWord, text);
                    FlushWord(document, ref currentWord, ref pendingSpaces, ref pendingBreaks);
                    cjkCharacterCount = 0;
                }

                continue;
            }

            if (character == '['
                && index + 1 < source.Length
                && source[index + 1] == '[')
            {
                int closeIndex = source.IndexOf("]]", index + 2, StringComparison.Ordinal);
                if (closeIndex >= 0)
                {
                    string blankId = source.Substring(index + 2, closeIndex - index - 2).Trim();
                    if (IsValidBlankId(blankId))
                    {
                        currentWord ??= new ProgramReportMarkupWord(pendingSpaces);
                        FlushText(currentWord, text);
                        currentWord.Add(ProgramReportMarkupPartKind.Blank, blankId);
                        pendingSpaces = 0;
                        index = closeIndex + 2;
                        continue;
                    }
                }
            }

            currentWord ??= new ProgramReportMarkupWord(pendingSpaces);
            pendingSpaces = 0;

            if (IsCjkOpeningPunctuation(character) && cjkCharacterCount > 0)
            {
                FlushText(currentWord, text);
                FlushWord(document, ref currentWord, ref pendingSpaces, ref pendingBreaks);
                currentWord = new ProgramReportMarkupWord(0);
                cjkCharacterCount = 0;
            }

            text.Append(character);
            index++;

            if (!IsCjkLineBreakCharacter(character))
                continue;

            cjkCharacterCount++;
            bool keepWithNext = IsCjkOpeningPunctuation(character)
                || IsNextCjkClosingPunctuation(source, index)
                || StartsWithClosingBoldTag(source, index);
            if (cjkCharacterCount < CjkCharactersPerFlowWord || keepWithNext)
                continue;

            FlushText(currentWord, text);
            FlushWord(document, ref currentWord, ref pendingSpaces, ref pendingBreaks);
            cjkCharacterCount = 0;
        }

        FlushText(currentWord, text);
        FlushWord(document, ref currentWord, ref pendingSpaces, ref pendingBreaks);
        return document;
    }

    private static bool TryReadBoldTag(
        string source,
        int index,
        out string tag,
        out bool closesBold)
    {
        tag = string.Empty;
        closesBold = false;
        if (string.IsNullOrEmpty(source) || index < 0 || index >= source.Length)
            return false;

        if (StartsWith(source, index, "<b>"))
        {
            tag = source.Substring(index, 3);
            return true;
        }

        if (!StartsWith(source, index, "</b>"))
            return false;

        tag = source.Substring(index, 4);
        closesBold = true;
        return true;
    }

    private static bool StartsWithClosingBoldTag(string source, int index)
    {
        return StartsWith(source, index, "</b>");
    }

    private static bool StartsWith(string source, int index, string value)
    {
        return !string.IsNullOrEmpty(source)
            && !string.IsNullOrEmpty(value)
            && index >= 0
            && index + value.Length <= source.Length
            && string.Compare(
                source,
                index,
                value,
                0,
                value.Length,
                StringComparison.OrdinalIgnoreCase) == 0;
    }

    private static bool IsNextCjkClosingPunctuation(string source, int index)
    {
        return !string.IsNullOrEmpty(source)
            && index >= 0
            && index < source.Length
            && IsCjkClosingPunctuation(source[index]);
    }

    private static bool IsCjkLineBreakCharacter(char character)
    {
        return (character >= '\u3040' && character <= '\u30ff')
            || (character >= '\u3400' && character <= '\u4dbf')
            || (character >= '\u4e00' && character <= '\u9fff')
            || (character >= '\uf900' && character <= '\ufaff')
            || (character >= '\uff65' && character <= '\uff9f')
            || IsCjkOpeningPunctuation(character)
            || IsCjkClosingPunctuation(character);
    }

    private static bool IsCjkOpeningPunctuation(char character)
    {
        return "「『（［｛〈《【〔〖〘〚".IndexOf(character) >= 0;
    }

    private static bool IsCjkClosingPunctuation(char character)
    {
        return "、。，．・：；？！ー〜々）」』］｝〉》】〕〗〙〛".IndexOf(character) >= 0;
    }

    private static bool IsValidBlankId(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        for (int i = 0; i < value.Length; i++)
        {
            char character = value[i];
            if (!char.IsLetterOrDigit(character)
                && character != '_'
                && character != '-'
                && character != '.')
            {
                return false;
            }
        }

        return true;
    }

    private static void FlushText(ProgramReportMarkupWord word, StringBuilder text)
    {
        if (text.Length == 0)
            return;

        word?.Add(ProgramReportMarkupPartKind.Text, text.ToString());
        text.Clear();
    }

    private static void FlushWord(
        ProgramReportMarkupDocument document,
        ref ProgramReportMarkupWord word,
        ref int pendingSpaces,
        ref int pendingBreaks)
    {
        if (word != null && word.Parts.Count > 0)
        {
            document.AddWord(word, pendingBreaks);
            pendingBreaks = 0;
        }

        word = null;
        pendingSpaces = Math.Max(0, pendingSpaces);
    }
}
