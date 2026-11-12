using UnityEngine;
using UnityEngine.Localization;

[CreateAssetMenu(menuName = "OS/File System/Program Memo File")]
public sealed class OSProgramMemoFileSO : OSProgramFileSO
{
    [SerializeField] private LocalizedString localizedContent = new LocalizedString();

    public LocalizedString LocalizedContent => localizedContent;
}
