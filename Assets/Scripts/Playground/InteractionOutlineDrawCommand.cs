using UnityEngine;

public readonly struct InteractionOutlineDrawCommand
{
    public InteractionOutlineDrawCommand(Mesh mesh, Matrix4x4 matrix, string sourceName)
    {
        Mesh = mesh;
        Matrix = matrix;
        SourceName = sourceName;
    }

    public Mesh Mesh { get; }
    public Matrix4x4 Matrix { get; }
    public string SourceName { get; }
    public bool IsValid => Mesh != null;
}
