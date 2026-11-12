using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Darkweb/Evidence Board/Relationship Options", fileName = "EvidenceBoardRelationshipOptions")]
public sealed class EvidenceBoardRelationshipOptionsSO : ScriptableObject
{
    [SerializeField] private string emptyOptionText = "\uC120\uD0DD \uC548\uD568";
    [SerializeField] private List<string> options = new List<string>
    {
        "\uAC00\uC871",
        "\uCE5C\uAD6C",
        "\uC5F0\uC778",
        "\uB3D9\uB8CC",
        "\uC6D0\uD55C \uAD00\uACC4",
        "\uAC70\uB798 \uAD00\uACC4"
    };

    public string EmptyOptionText => string.IsNullOrWhiteSpace(emptyOptionText)
        ? "\uC120\uD0DD \uC548\uD568"
        : emptyOptionText.Trim();

    public IReadOnlyList<string> Options => options;
}
