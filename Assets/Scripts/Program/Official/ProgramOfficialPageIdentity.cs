using UnityEngine;

[DisallowMultipleComponent]
public class ProgramOfficialPageIdentity : MonoBehaviour
{
    [SerializeField] private string pageId = string.Empty;

    public string PageId => pageId;
}
