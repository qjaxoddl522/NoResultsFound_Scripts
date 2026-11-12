using UnityEngine;

[CreateAssetMenu(menuName = "OS/File System/Program File")]
public class OSProgramFileSO : OSFileNodeSO
{
    [SerializeField] private OSProgramDefinition program;

    public override OSFileNodeKind Kind => OSFileNodeKind.Program;
    public OSProgramDefinition Program => program;
}
