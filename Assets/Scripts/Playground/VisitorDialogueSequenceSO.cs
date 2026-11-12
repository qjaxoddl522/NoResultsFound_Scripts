using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;

[CreateAssetMenu(menuName = "Story/Visitor Dialogue Sequence", fileName = "VisitorDialogueSequence")]
public sealed class VisitorDialogueSequenceSO : ScriptableObject
{
    [SerializeField] private List<VisitorDialogueLine> lines = new List<VisitorDialogueLine>();

    public IReadOnlyList<VisitorDialogueLine> Lines => lines;

    public bool HasPlayableLine
    {
        get
        {
            if (lines == null)
                return false;

            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i] != null && lines[i].HasText)
                    return true;
            }

            return false;
        }
    }
}

[Serializable]
public sealed class VisitorDialogueLine
{
    [SerializeField] private LocalizedString text;
    [TextArea(2, 4)]
    [SerializeField] private string fallbackText;
    [SerializeField, Min(0f)] private float visibleSeconds = 3f;

    public float VisibleSeconds => visibleSeconds > 0f ? visibleSeconds : 3f;

    public bool HasText => !string.IsNullOrWhiteSpace(ResolveText());

    public string ResolveText()
    {
        string localizedText = ResolveLocalizedText();
        if (!string.IsNullOrWhiteSpace(localizedText))
            return localizedText.Trim();

        return string.IsNullOrWhiteSpace(fallbackText) ? string.Empty : fallbackText.Trim();
    }

    private string ResolveLocalizedText()
    {
        if (text == null || text.IsEmpty)
            return string.Empty;

        try
        {
            return text.GetLocalizedString();
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Failed to resolve visitor dialogue localized text: {exception.Message}");
            return string.Empty;
        }
    }
}
