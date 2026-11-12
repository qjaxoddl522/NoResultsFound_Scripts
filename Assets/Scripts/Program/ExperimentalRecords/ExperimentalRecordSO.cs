using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Video;

public enum ExperimentalRecordFormat
{
    Form1,
    Form2
}

[Serializable]
public sealed class ExperimentalRecordAppendixData
{
    [SerializeField] private string supplementText = string.Empty;
    [SerializeField, TextArea(4, 14)] private string interviewText = string.Empty;
    [SerializeField, TextArea(2, 6)] private string specialNoteText = string.Empty;

    public string SupplementText => Normalize(supplementText);
    public string InterviewText => Normalize(interviewText);
    public string SpecialNoteText => Normalize(specialNoteText);

    public bool HasContent =>
        !string.IsNullOrEmpty(SupplementText)
        || !string.IsNullOrEmpty(InterviewText)
        || !string.IsNullOrEmpty(SpecialNoteText);

    public string BuildInterviewBlockText()
    {
        StringBuilder builder = new StringBuilder();
        AppendBlock(builder, InterviewText);
        AppendBlock(builder, BuildSpecialNoteText());
        return builder.ToString();
    }

    public string BuildSpecialNoteText()
    {
        string note = SpecialNoteText;
        if (string.IsNullOrEmpty(note) || note.StartsWith("특이사항", StringComparison.Ordinal))
            return note;

        return "특이사항: " + note;
    }

    public void AddSearchTexts(List<string> texts)
    {
        AddSearchText(texts, SupplementText);
        AddSearchText(texts, BuildSpecialNoteText());
    }

    private static void AppendBlock(StringBuilder builder, string value)
    {
        if (builder == null || string.IsNullOrWhiteSpace(value))
            return;

        if (builder.Length > 0)
            builder.AppendLine().AppendLine();

        builder.Append(value.Trim());
    }

    private static void AddSearchText(List<string> texts, string value)
    {
        if (texts != null && !string.IsNullOrWhiteSpace(value))
            texts.Add(value.Trim());
    }

    private static string Normalize(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }
}

[CreateAssetMenu(menuName = "Program/Experimental Records/Record", fileName = "ExperimentalRecord")]
public sealed class ExperimentalRecordSO : ScriptableObject
{
    [SerializeField] private ExperimentalRecordFormat recordFormat = ExperimentalRecordFormat.Form1;
    [SerializeField] private string recordId = string.Empty;
    [SerializeField] private string title = string.Empty;
    [SerializeField] private string researcherName = string.Empty;
    [SerializeField] private string registeredAtText = string.Empty;
    [SerializeField] private int viewCount;
    [SerializeField] private ExperimentalSubjectSO subject = null;
    [SerializeField] private int sortOrder;
    [SerializeField] private string evaluationText = string.Empty;
    [SerializeField] private string subjectNumber = string.Empty;
    [SerializeField] private Sprite recordImage = null;
    [SerializeField] private VideoClip recordVideo = null;
    [SerializeField, TextArea(2, 8)] private string metadataBlockOverrideText = string.Empty;
    [SerializeField, TextArea(2, 6)] private string bodyConditionText = string.Empty;
    [SerializeField, TextArea(3, 10)] private string preStateText = string.Empty;
    [SerializeField, TextArea(3, 10)] private string procedureText = string.Empty;
    [SerializeField, TextArea(3, 10)] private string observationResultText = string.Empty;
    [SerializeField, TextArea(1, 4)] private string researcherNoteText = string.Empty;
    [SerializeField, TextArea(1, 4)] private string otherText = string.Empty;
    [SerializeField] private string dispositionText = string.Empty;
    [SerializeField] private ExperimentalRecordAppendixData[] appendices = Array.Empty<ExperimentalRecordAppendixData>();

    public ExperimentalRecordFormat RecordFormat => recordFormat;
    public string RecordId => Normalize(recordId);
    public string Title => Normalize(title);
    public string ResearcherName => Normalize(researcherName);
    public string RegisteredAtText => Normalize(registeredAtText);
    public int ViewCount => Mathf.Max(0, viewCount);
    public ExperimentalSubjectSO Subject => subject;
    public int SortOrder => sortOrder;
    public string EvaluationText => Normalize(evaluationText);
    public string SubjectNumber => Normalize(subjectNumber);
    public Sprite RecordImage => recordImage;
    public VideoClip RecordVideo => recordVideo;
    public string MetadataBlockOverrideText => Normalize(metadataBlockOverrideText);
    public string BodyConditionText => Normalize(bodyConditionText);
    public string PreStateText => Normalize(preStateText);
    public string ProcedureText => Normalize(procedureText);
    public string ObservationResultText => Normalize(observationResultText);
    public string ResearcherNoteText => Normalize(researcherNoteText);
    public string OtherText => Normalize(otherText);
    public string DispositionText => Normalize(dispositionText);
    public ExperimentalRecordAppendixData[] Appendices => appendices ?? Array.Empty<ExperimentalRecordAppendixData>();

    public string DisplayTitle
    {
        get
        {
            string normalizedTitle = Title;
            return !string.IsNullOrEmpty(normalizedTitle) ? normalizedTitle : RecordId;
        }
    }

    public string StableId
    {
        get
        {
            string normalizedId = RecordId;
            return !string.IsNullOrEmpty(normalizedId) ? normalizedId : name;
        }
    }

    public string[] ReadDetailSearchTexts()
    {
        return recordFormat == ExperimentalRecordFormat.Form2
            ? ReadFormTwoSearchTexts()
            : ReadFormOneSearchTexts();
    }

    public string BuildDetailTitle()
    {
        string normalizedId = RecordId;
        if (!string.IsNullOrEmpty(normalizedId))
            return $"실험 기록 {normalizedId}";

        return DisplayTitle;
    }

    public string BuildMainContentText()
    {
        StringBuilder builder = new StringBuilder();
        AppendSection(builder, "투입 전 상태", PreStateText);
        AppendSection(builder, "절차", ProcedureText);
        AppendSection(builder, "관찰 결과", ObservationResultText);
        return builder.ToString();
    }

    private void OnValidate()
    {
        viewCount = Mathf.Max(0, viewCount);
    }

    private string[] ReadFormOneSearchTexts()
    {
        List<string> texts = new List<string>();
        AddSearchText(texts, EvaluationText);
        AddSearchText(texts, MetadataBlockOverrideText);
        AddSearchText(texts, SubjectNumber);
        AddSearchText(texts, BodyConditionText);
        AddSearchText(texts, PreStateText);
        AddSearchText(texts, ProcedureText);
        AddSearchText(texts, ObservationResultText);
        AddSearchText(texts, ResearcherNoteText);
        AddSearchText(texts, DispositionText);
        return texts.ToArray();
    }

    private string[] ReadFormTwoSearchTexts()
    {
        List<string> texts = new List<string>();
        AddSearchText(texts, EvaluationText);
        AddSearchText(texts, SubjectNumber);
        AddSearchText(texts, BodyConditionText);
        AddSearchText(texts, ResearcherNoteText);
        AddSearchText(texts, OtherText);
        AddSearchText(texts, DispositionText);

        ExperimentalRecordAppendixData[] appendixItems = Appendices;
        for (int i = 0; i < appendixItems.Length; i++)
        {
            if (appendixItems[i] != null)
                appendixItems[i].AddSearchTexts(texts);
        }

        return texts.ToArray();
    }

    private static void AppendSection(StringBuilder builder, string heading, string body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return;

        if (builder.Length > 0)
            builder.AppendLine().AppendLine();

        builder.Append("<b>").Append(heading).Append("</b>").AppendLine();
        builder.Append(body.Trim());
    }

    private static void AddSearchText(List<string> texts, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            texts.Add(value.Trim());
    }

    private static string Normalize(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }
}
