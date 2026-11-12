using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Serialization;

[CreateAssetMenu(
    fileName = "EndingChoiceReport",
    menuName = "Darkweb/Ending/Choice Report Data")]
public sealed class EndingChoiceReportDataSO : ScriptableObject
{
    [Serializable]
    public sealed class LocalizedDocument
    {
        [Header("EndingScene String Table")]
        [SerializeField] private LocalizedString localizedTitle = new LocalizedString();
        [SerializeField] private LocalizedString localizedBody = new LocalizedString();
        [SerializeField] private LocalizedString localizedTransmissionTitle = new LocalizedString();
        [SerializeField] private List<LocalizedString> localizedTransmissionStages = new List<LocalizedString>();
        [SerializeField] private LocalizedString localizedCompletionMessage = new LocalizedString();

        [FormerlySerializedAs("title"), SerializeField, HideInInspector]
        private string legacyTitle;
        [FormerlySerializedAs("body"), SerializeField, HideInInspector, TextArea(12, 40)]
        private string legacyBody;
        [FormerlySerializedAs("transmissionTitle"), SerializeField, HideInInspector]
        private string legacyTransmissionTitle;
        [FormerlySerializedAs("transmissionStages"), SerializeField, HideInInspector]
        private List<string> legacyTransmissionStages = new List<string>();
        [FormerlySerializedAs("completionMessage"), SerializeField, HideInInspector]
        private string legacyCompletionMessage;

        private readonly List<string> resolvedTransmissionStages = new List<string>();

        public string Title => EndingLocalizedStringUtility.Resolve(localizedTitle, legacyTitle);
        public string Body => EndingLocalizedStringUtility.Resolve(localizedBody, legacyBody);
        public string TransmissionTitle =>
            EndingLocalizedStringUtility.Resolve(
                localizedTransmissionTitle,
                legacyTransmissionTitle);
        public IReadOnlyList<string> TransmissionStages
        {
            get
            {
                resolvedTransmissionStages.Clear();
                int count = Mathf.Max(
                    localizedTransmissionStages != null
                        ? localizedTransmissionStages.Count
                        : 0,
                    legacyTransmissionStages != null ? legacyTransmissionStages.Count : 0);
                for (int i = 0; i < count; i++)
                {
                    LocalizedString localized = localizedTransmissionStages != null
                        && i < localizedTransmissionStages.Count
                            ? localizedTransmissionStages[i]
                            : null;
                    string fallback = legacyTransmissionStages != null
                        && i < legacyTransmissionStages.Count
                            ? legacyTransmissionStages[i]
                            : string.Empty;
                    resolvedTransmissionStages.Add(
                        EndingLocalizedStringUtility.Resolve(localized, fallback));
                }

                return resolvedTransmissionStages;
            }
        }
        public string CompletionMessage =>
            EndingLocalizedStringUtility.Resolve(
                localizedCompletionMessage,
                legacyCompletionMessage);

        public string LegacyTitle => legacyTitle ?? string.Empty;
        public string LegacyBody => legacyBody ?? string.Empty;
        public string LegacyTransmissionTitle => legacyTransmissionTitle ?? string.Empty;
        public IReadOnlyList<string> LegacyTransmissionStages => legacyTransmissionStages;
        public string LegacyCompletionMessage => legacyCompletionMessage ?? string.Empty;

#if UNITY_EDITOR
        public void Editor_Configure(
            string documentTitle,
            string documentBody,
            string modalTitle,
            IReadOnlyList<string> stageMessages,
            string completedMessage)
        {
            legacyTitle = documentTitle ?? string.Empty;
            legacyBody = documentBody ?? string.Empty;
            legacyTransmissionTitle = modalTitle ?? string.Empty;
            legacyTransmissionStages = stageMessages != null
                ? new List<string>(stageMessages)
                : new List<string>();
            legacyCompletionMessage = completedMessage ?? string.Empty;
        }

        public void Editor_ConfigureLocalization(Guid tableGuid, string prefix, int stageCount)
        {
            localizedTitle = EndingLocalizedStringUtility.CreateReference(
                tableGuid,
                prefix + ".title");
            localizedBody = EndingLocalizedStringUtility.CreateReference(
                tableGuid,
                prefix + ".body");
            localizedTransmissionTitle = EndingLocalizedStringUtility.CreateReference(
                tableGuid,
                prefix + ".transmission.title");
            localizedTransmissionStages = new List<LocalizedString>();
            for (int i = 0; i < stageCount; i++)
            {
                localizedTransmissionStages.Add(EndingLocalizedStringUtility.CreateReference(
                    tableGuid,
                    $"{prefix}.transmission.stage.{i + 1}"));
            }

            localizedCompletionMessage = EndingLocalizedStringUtility.CreateReference(
                tableGuid,
                prefix + ".transmission.complete");
        }
#endif
    }

    [SerializeField] private string reportId = "ending_choice_report";
    [FormerlySerializedAs("korean"), SerializeField]
    private LocalizedDocument document = new LocalizedDocument();
    [FormerlySerializedAs("english"), SerializeField, HideInInspector]
    private LocalizedDocument legacyEnglish = new LocalizedDocument();

    public string ReportId => reportId ?? string.Empty;
    public LocalizedDocument Korean => document;
    public LocalizedDocument English => legacyEnglish;

    public LocalizedDocument ResolveCurrentDocument()
    {
        return document;
    }

#if UNITY_EDITOR
    public void Editor_Configure(
        string id,
        LocalizedDocument koreanDocument,
        LocalizedDocument englishDocument)
    {
        reportId = id ?? string.Empty;
        document = koreanDocument ?? new LocalizedDocument();
        legacyEnglish = englishDocument ?? new LocalizedDocument();
    }

    public void Editor_ConfigureLocalization(Guid tableGuid, string prefix)
    {
        document ??= new LocalizedDocument();
        int stageCount = Mathf.Max(
            document.LegacyTransmissionStages?.Count ?? 0,
            legacyEnglish?.LegacyTransmissionStages?.Count ?? 0);
        document.Editor_ConfigureLocalization(tableGuid, prefix, stageCount);
    }
#endif
}
