using UnityEngine;

[CreateAssetMenu(menuName = "OS/File System/Document File")]
public class OSDocumentFileSO : OSFileNodeSO
{
    [SerializeField] private GameObject documentPrefab;

    public override OSFileNodeKind Kind => OSFileNodeKind.Document;
    public GameObject DocumentPrefab => documentPrefab;
}
