using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class ExperimentalRecordDetailSearchSource : MonoBehaviour
{
    [SerializeField] private TMP_Text[] excludedTexts = Array.Empty<TMP_Text>();
    [SerializeField] private bool excludeAutoBoundTexts = true;

    public TMP_Text[] ExcludedTexts => excludedTexts ?? Array.Empty<TMP_Text>();

    public string[] ReadSearchableTexts()
    {
        TMP_Text[] texts = GetComponentsInChildren<TMP_Text>(true);
        if (texts.Length <= 0)
            return Array.Empty<string>();

        HashSet<TMP_Text> excluded = BuildExcludedTextSet();
        List<string> result = new List<string>(texts.Length);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text text = texts[i];
            if (text != null
                && !excluded.Contains(text)
                && !IsAutoBoundText(text)
                && !string.IsNullOrWhiteSpace(text.text))
            {
                result.Add(text.text);
            }
        }

        return result.ToArray();
    }

    private HashSet<TMP_Text> BuildExcludedTextSet()
    {
        TMP_Text[] texts = ExcludedTexts;
        HashSet<TMP_Text> result = new HashSet<TMP_Text>();
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] != null)
                result.Add(texts[i]);
        }

        return result;
    }

    private bool IsAutoBoundText(TMP_Text text)
    {
        if (!excludeAutoBoundTexts || text == null)
            return false;

        switch (text.name)
        {
            case "TitleText":
            case "RecordIdText":
            case "SubjectNameText":
            case "SubjectText":
            case "AgeText":
            case "GenderText":
            case "SubjectMetadataText":
                return true;
            default:
                return false;
        }
    }
}
