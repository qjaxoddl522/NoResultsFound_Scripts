using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(
    fileName = "ProgramReportDatabase",
    menuName = "Program/Report/Database")]
public sealed class ProgramReportDatabaseSO : ScriptableObject
{
    [SerializeField] private List<ProgramReportDatabaseEntry> reports =
        new List<ProgramReportDatabaseEntry>();

    public IReadOnlyList<ProgramReportDatabaseEntry> Reports => reports;

    public ProgramReportData ResolveCurrentReport(StoryFlagStore flagStore)
    {
        ProgramReportData resolved = null;
        for (int i = 0; i < reports.Count; i++)
        {
            ProgramReportDatabaseEntry entry = reports[i];
            if (entry == null || entry.Report == null)
                continue;

            if (entry.RequiredProgressFlag == null)
            {
                if (resolved == null)
                    resolved = entry.Report;

                continue;
            }

            if (flagStore != null && flagStore.IsFlagSet(entry.RequiredProgressFlag))
                resolved = entry.Report;
        }

        return resolved;
    }

    public bool TryFindReport(string reportId, out ProgramReportData report)
    {
        string normalizedId = reportId?.Trim() ?? string.Empty;
        for (int i = 0; i < reports.Count; i++)
        {
            ProgramReportData candidate = reports[i]?.Report;
            if (candidate != null
                && string.Equals(candidate.ReportId, normalizedId, StringComparison.Ordinal))
            {
                report = candidate;
                return true;
            }
        }

        report = null;
        return false;
    }

#if UNITY_EDITOR
    public void EditorConfigure(IEnumerable<ProgramReportDatabaseEntry> entries)
    {
        reports = entries != null
            ? new List<ProgramReportDatabaseEntry>(entries)
            : new List<ProgramReportDatabaseEntry>();
    }
#endif
}

[Serializable]
public sealed class ProgramReportDatabaseEntry
{
    [SerializeField] private ProgramReportData report;
    [Tooltip("비어 있으면 조건 없는 보고서입니다. 조건 없는 보고서 중 첫 번째 항목만 기본 표시되며, 이후 항목은 디버그 순회에 사용할 수 있습니다.")]
    [SerializeField] private StoryFlagSO requiredProgressFlag;

    public ProgramReportData Report => report;
    public StoryFlagSO RequiredProgressFlag => requiredProgressFlag;

    public ProgramReportDatabaseEntry(
        ProgramReportData reportData,
        StoryFlagSO progressFlag = null)
    {
        report = reportData;
        requiredProgressFlag = progressFlag;
    }
}
