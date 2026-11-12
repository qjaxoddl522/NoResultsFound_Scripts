using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

public enum ProgramReportPostTypingChatCompletion
{
    None = 0,
    ResumeGame = 1,
    EndingChoiceHandoff = 2
}

[Serializable]
public sealed class ProgramReportLocaleData
{
    [SerializeField] private Locale locale;
    [SerializeField] private string title = string.Empty;
    [SerializeField, TextArea(8, 30)] private string body = string.Empty;

    public Locale Locale => locale;
    public string Title => title ?? string.Empty;
    public string Body => body ?? string.Empty;
}

[Serializable]
public sealed class ProgramReportBlankLocaleData
{
    [SerializeField] private Locale locale;
    [SerializeField] private List<string> answers = new List<string>();

    public Locale Locale => locale;
    public IReadOnlyList<string> Answers => answers;
}

[CreateAssetMenu(fileName = "ProgramReportData", menuName = "Program/Report/Report")]
public sealed class ProgramReportData : ScriptableObject
{
    [SerializeField] private string reportId = string.Empty;
    [SerializeField] private string title = string.Empty;
    [SerializeField, TextArea(8, 30)] private string body = string.Empty;
    [SerializeField] private List<ProgramReportLocaleData> localizedReports =
        new List<ProgramReportLocaleData>();
    [SerializeField] private List<ProgramReportBlankData> blanks =
        new List<ProgramReportBlankData>();

    [Header("Post Typing Chat (Optional)")]
    [SerializeField] private ChatScenarioSO postTypingChatScenario;
    [SerializeField, Min(0f)] private float postTypingChatDelay = 1f;
    [SerializeField] private ProgramReportPostTypingChatCompletion postTypingChatCompletion;

    public string ReportId => reportId ?? string.Empty;
    public string Title
    {
        get
        {
            ProgramReportLocaleData localized = FindLocalizedReport();
            return localized != null && !string.IsNullOrWhiteSpace(localized.Title)
                ? localized.Title
                : title ?? string.Empty;
        }
    }

    public string Body
    {
        get
        {
            ProgramReportLocaleData localized = FindLocalizedReport();
            return localized != null && !string.IsNullOrWhiteSpace(localized.Body)
                ? localized.Body
                : body ?? string.Empty;
        }
    }
    public IReadOnlyList<ProgramReportBlankData> Blanks => blanks;
    public ChatScenarioSO PostTypingChatScenario => postTypingChatScenario;
    public float PostTypingChatDelay => Mathf.Max(0f, postTypingChatDelay);
    public ProgramReportPostTypingChatCompletion PostTypingChatCompletion =>
        postTypingChatCompletion;
    public bool HasPostTypingChat =>
        postTypingChatScenario != null
        && postTypingChatCompletion != ProgramReportPostTypingChatCompletion.None;

    public void Configure(
        string id,
        string reportTitle,
        string reportBody,
        IEnumerable<ProgramReportBlankData> reportBlanks)
    {
        reportId = id?.Trim() ?? string.Empty;
        title = reportTitle ?? string.Empty;
        body = reportBody ?? string.Empty;
        blanks = reportBlanks != null
            ? new List<ProgramReportBlankData>(reportBlanks)
            : new List<ProgramReportBlankData>();
    }

    public void ConfigurePostTypingChat(
        ChatScenarioSO scenario,
        float delay,
        ProgramReportPostTypingChatCompletion completion)
    {
        postTypingChatScenario = scenario;
        postTypingChatDelay = Mathf.Max(0f, delay);
        postTypingChatCompletion = scenario != null
            ? completion
            : ProgramReportPostTypingChatCompletion.None;
    }

    public bool TryGetBlank(string blankId, out ProgramReportBlankData blank)
    {
        for (int i = 0; i < blanks.Count; i++)
        {
            ProgramReportBlankData candidate = blanks[i];
            if (candidate != null
                && string.Equals(candidate.BlankId, blankId, StringComparison.Ordinal))
            {
                blank = candidate;
                return true;
            }
        }

        blank = null;
        return false;
    }

    private ProgramReportLocaleData FindLocalizedReport()
    {
        Locale selectedLocale = ProgramReportLocaleUtility.GetSelectedLocale();
        if (localizedReports == null || selectedLocale == null)
            return null;

        for (int i = 0; i < localizedReports.Count; i++)
        {
            ProgramReportLocaleData candidate = localizedReports[i];
            if (candidate != null
                && ProgramReportLocaleUtility.Matches(candidate.Locale, selectedLocale))
            {
                return candidate;
            }
        }

        return null;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        List<string> issues = ValidateData();
        for (int i = 0; i < issues.Count; i++)
            Debug.LogWarning($"[{nameof(ProgramReportData)}] {issues[i]}", this);
    }
#endif

    public List<string> ValidateData()
    {
        List<string> issues = new List<string>();
        if (string.IsNullOrWhiteSpace(reportId))
            issues.Add("Report ID is empty.");

        if (postTypingChatScenario == null
            && postTypingChatCompletion != ProgramReportPostTypingChatCompletion.None)
        {
            issues.Add("Post-typing chat completion is set, but no chat scenario is assigned.");
        }

        if (postTypingChatScenario != null
            && postTypingChatCompletion == ProgramReportPostTypingChatCompletion.None)
        {
            issues.Add("A post-typing chat scenario is assigned, but its completion action is None.");
        }

        HashSet<string> definitions = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < blanks.Count; i++)
        {
            ProgramReportBlankData blank = blanks[i];
            if (blank == null)
            {
                issues.Add($"Blank at index {i} is null.");
                continue;
            }

            string blankId = blank.BlankId.Trim();
            if (string.IsNullOrEmpty(blankId))
                issues.Add($"Blank at index {i} has an empty ID.");
            else if (!definitions.Add(blankId))
                issues.Add($"Duplicate blank ID '{blankId}'.");

            if (!HasAnswer(blank.Answers))
                issues.Add($"Blank '{blankId}' has no answers.");
        }

        ProgramReportMarkupDocument document = ProgramReportMarkupParser.Parse(body);
        HashSet<string> usedIds = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < document.Words.Count; i++)
        {
            ProgramReportMarkupWord word = document.Words[i];
            for (int partIndex = 0; partIndex < word.Parts.Count; partIndex++)
            {
                ProgramReportMarkupPart part = word.Parts[partIndex];
                if (part.Kind != ProgramReportMarkupPartKind.Blank)
                    continue;

                usedIds.Add(part.Value);
                if (!definitions.Contains(part.Value))
                    issues.Add($"Report references undefined blank '{part.Value}'.");
            }
        }

        foreach (string blankId in definitions)
        {
            if (!usedIds.Contains(blankId))
                issues.Add($"Report defines unused blank '{blankId}'.");
        }

        return issues;
    }

    private static bool HasAnswer(IReadOnlyList<string> answers)
    {
        if (answers == null)
            return false;

        for (int i = 0; i < answers.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(answers[i]))
                return true;
        }

        return false;
    }
}

[Serializable]
public sealed class ProgramReportBlankData
{
    [SerializeField] private string blankId = string.Empty;
    [SerializeField] private List<string> answers = new List<string>();
    [SerializeField] private List<ProgramReportBlankLocaleData> localizedAnswers =
        new List<ProgramReportBlankLocaleData>();
    [Tooltip("같은 그룹의 빈칸은 정답 순서를 바꿀 수 있지만 동일한 답을 중복 사용할 수 없습니다.")]
    [SerializeField] private string interchangeableAnswerGroupId = string.Empty;

    public string BlankId => blankId ?? string.Empty;
    public IReadOnlyList<string> Answers
    {
        get
        {
            ProgramReportBlankLocaleData localized = FindLocalizedAnswer();
            return localized != null && HasAnswer(localized.Answers)
                ? localized.Answers
                : answers;
        }
    }
    public string InterchangeableAnswerGroupId =>
        interchangeableAnswerGroupId?.Trim() ?? string.Empty;

    public void Configure(
        string id,
        IEnumerable<string> validAnswers,
        string interchangeableGroupId = null)
    {
        blankId = id?.Trim() ?? string.Empty;
        answers = validAnswers != null
            ? new List<string>(validAnswers)
            : new List<string>();
        interchangeableAnswerGroupId = interchangeableGroupId?.Trim() ?? string.Empty;
    }

    private ProgramReportBlankLocaleData FindLocalizedAnswer()
    {
        Locale selectedLocale = ProgramReportLocaleUtility.GetSelectedLocale();
        if (localizedAnswers == null || selectedLocale == null)
            return null;

        for (int i = 0; i < localizedAnswers.Count; i++)
        {
            ProgramReportBlankLocaleData candidate = localizedAnswers[i];
            if (candidate != null
                && ProgramReportLocaleUtility.Matches(candidate.Locale, selectedLocale))
            {
                return candidate;
            }
        }

        return null;
    }

    private static bool HasAnswer(IReadOnlyList<string> candidates)
    {
        if (candidates == null)
            return false;

        for (int i = 0; i < candidates.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(candidates[i]))
                return true;
        }

        return false;
    }
}

internal static class ProgramReportLocaleUtility
{
    public static Locale GetSelectedLocale()
    {
        return LocalizationSettings.HasSettings
            ? LocalizationSettings.SelectedLocale
            : null;
    }

    public static bool Matches(Locale configured, Locale selected)
    {
        string configuredCode = GetLanguageCode(configured);
        string selectedCode = GetLanguageCode(selected);
        return configuredCode.Length > 0
            && string.Equals(configuredCode, selectedCode, StringComparison.OrdinalIgnoreCase);
    }

    private static string GetLanguageCode(Locale locale)
    {
        string code = locale != null ? locale.Identifier.Code : string.Empty;
        if (string.IsNullOrWhiteSpace(code))
            return string.Empty;

        string normalized = code.Trim().Replace('_', '-');
        int separatorIndex = normalized.IndexOf('-');
        string languageCode = separatorIndex > 0
            ? normalized.Substring(0, separatorIndex)
            : normalized;

        // Simplified and Traditional Chinese are separate report translations.
        // Collapsing both locale codes to "zh" makes whichever entry appears first
        // override the other one at runtime.
        return string.Equals(languageCode, "zh", StringComparison.OrdinalIgnoreCase)
            ? normalized
            : languageCode;
    }
}
