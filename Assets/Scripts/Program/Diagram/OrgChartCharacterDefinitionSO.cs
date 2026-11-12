using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;

[Serializable]
public sealed class OrgChartLocaleAnswerSet
{
    [SerializeField] private Locale locale;
    [SerializeField] private List<string> nicknameAnswers = new List<string>();
    [SerializeField] private List<string> roleAnswers = new List<string>();

    public Locale Locale => locale;

    public IReadOnlyList<string> GetAnswers(OrgChartFieldId fieldId)
    {
        return fieldId == OrgChartFieldId.Nickname
            ? nicknameAnswers
            : roleAnswers;
    }
}

[CreateAssetMenu(fileName = "OrgChartCharacterDefinition", menuName = "Darkweb/Diagram/Character Definition")]
public sealed class OrgChartCharacterDefinitionSO : ScriptableObject
{
    [SerializeField] private string definitionId = string.Empty;
    [SerializeField] private List<OrgChartLocaleAnswerSet> localeAnswers = new List<OrgChartLocaleAnswerSet>();

    public string DefinitionId => definitionId;

    public IReadOnlyList<string> GetAnswers(Locale locale, OrgChartFieldId fieldId)
    {
        if (locale == null)
            return Array.Empty<string>();

        string localeCode = locale.Identifier.Code;
        for (int i = 0; i < localeAnswers.Count; i++)
        {
            OrgChartLocaleAnswerSet answerSet = localeAnswers[i];
            Locale answerLocale = answerSet != null ? answerSet.Locale : null;
            if (answerLocale != null &&
                string.Equals(
                    answerLocale.Identifier.Code,
                    localeCode,
                    StringComparison.OrdinalIgnoreCase))
            {
                return answerSet.GetAnswers(fieldId);
            }
        }

        return Array.Empty<string>();
    }
}
