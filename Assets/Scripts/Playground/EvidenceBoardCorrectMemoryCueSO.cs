using System;
using UnityEngine;
using UnityEngine.Localization;

[CreateAssetMenu(
    menuName = "Darkweb/Evidence Board/Correct Memory Cue",
    fileName = "EvidenceBoardCorrectMemoryCue")]
public sealed class EvidenceBoardCorrectMemoryCueSO : ScriptableObject
{
    [SerializeField] private Sprite image;
    [SerializeField] private LocalizedString monologueText = new LocalizedString();
    [SerializeField, TextArea(2, 8)] private string fallbackMonologueText = string.Empty;

    public Sprite Image => image;
    public LocalizedString MonologueText => monologueText;
    public string FallbackMonologueText => fallbackMonologueText ?? string.Empty;

    public string ResolveMonologueText()
    {
        string localized = ResolveLocalizedMonologueText();
        if (!string.IsNullOrWhiteSpace(localized))
            return localized.Trim();

        return string.IsNullOrWhiteSpace(fallbackMonologueText)
            ? string.Empty
            : fallbackMonologueText.Trim();
    }

    private string ResolveLocalizedMonologueText()
    {
        if (monologueText == null || monologueText.IsEmpty)
            return string.Empty;

        try
        {
            return monologueText.GetLocalizedString();
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Failed to resolve evidence board memory monologue: {exception.Message}", this);
            return string.Empty;
        }
    }
}
