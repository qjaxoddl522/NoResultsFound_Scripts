using System;
using System.Collections.Generic;
using System.Text;

public static class ProgramReportAnswerMatcher
{
    public static string Normalize(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        string normalized = value.Normalize(NormalizationForm.FormKC);
        StringBuilder builder = new StringBuilder(normalized.Length);

        for (int i = 0; i < normalized.Length; i++)
        {
            char character = normalized[i];
            if (char.IsWhiteSpace(character))
                continue;

            builder.Append(character);
        }

        return builder.ToString();
    }

    public static bool Matches(
        string input,
        IReadOnlyList<string> answers)
    {
        string normalizedInput = Normalize(input);
        if (answers == null)
            return false;

        for (int i = 0; i < answers.Count; i++)
        {
            if (ContainsAnswer(normalizedInput, answers[i]))
                return true;
        }

        return false;
    }

    private static bool ContainsAnswer(string normalizedInput, string answer)
    {
        if (string.IsNullOrEmpty(normalizedInput)
            || string.IsNullOrWhiteSpace(answer))
        {
            return false;
        }

        string normalizedAnswer = Normalize(answer);
        if (normalizedAnswer.Length == 0)
            return false;

        if (IsNumericAnswer(normalizedAnswer))
        {
            return string.Equals(
                normalizedInput,
                normalizedAnswer,
                StringComparison.Ordinal);
        }

        return normalizedInput.IndexOf(
            normalizedAnswer,
            StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static bool IsNumericAnswer(string value)
    {
        bool hasDigit = false;
        bool hasDecimalSeparator = false;

        for (int i = 0; i < value.Length; i++)
        {
            if (char.IsDigit(value[i]))
            {
                hasDigit = true;
                continue;
            }

            if ((value[i] == '.' || value[i] == ',')
                && !hasDecimalSeparator
                && i > 0
                && i < value.Length - 1)
            {
                hasDecimalSeparator = true;
                continue;
            }

            return false;
        }

        return hasDigit;
    }
}
