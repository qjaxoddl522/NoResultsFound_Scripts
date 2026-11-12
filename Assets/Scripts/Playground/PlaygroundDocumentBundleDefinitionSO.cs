using UnityEngine;

[CreateAssetMenu(menuName = "Playground/Document Bundle Definition")]
public sealed class PlaygroundDocumentBundleDefinitionSO : ScriptableObject
{
    [SerializeField] private string bundleId = "playground_document_bundle";
    [SerializeField] private string displayName = "Documents";
    [SerializeField] private string promptText = "Read Documents";
    [SerializeField] private GameObject[] documentPrefabs = new GameObject[0];

    public string BundleId => string.IsNullOrWhiteSpace(bundleId) ? name : bundleId.Trim();
    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? BundleId : displayName.Trim();
    public string PromptText => string.IsNullOrWhiteSpace(promptText) ? "Read Documents" : promptText.Trim();
    public int DocumentCount => documentPrefabs != null ? documentPrefabs.Length : 0;

    public bool HasValidDocuments
    {
        get
        {
            if (documentPrefabs == null)
                return false;

            for (int i = 0; i < documentPrefabs.Length; i++)
            {
                if (documentPrefabs[i] != null)
                    return true;
            }

            return false;
        }
    }

    public GameObject GetDocumentPrefab(int index)
    {
        if (documentPrefabs == null || index < 0 || index >= documentPrefabs.Length)
            return null;

        return documentPrefabs[index];
    }
}
