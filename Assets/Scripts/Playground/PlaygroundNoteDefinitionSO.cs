using UnityEngine;

[CreateAssetMenu(menuName = "Playground/Note Definition")]
public sealed class PlaygroundNoteDefinitionSO : ScriptableObject
{
    [SerializeField] private string noteId = "playground_note";
    [SerializeField] private string displayName = "Note";
    [SerializeField] private string promptText = "Read";
    [SerializeField] private GameObject[] pagePrefabs = new GameObject[0];

    public string NoteId => string.IsNullOrWhiteSpace(noteId) ? name : noteId.Trim();
    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? NoteId : displayName.Trim();
    public string PromptText => string.IsNullOrWhiteSpace(promptText) ? "Read" : promptText.Trim();
    public int PageCount => pagePrefabs != null ? pagePrefabs.Length : 0;

    public bool HasValidPages
    {
        get
        {
            if (pagePrefabs == null)
                return false;

            for (int i = 0; i < pagePrefabs.Length; i++)
            {
                if (pagePrefabs[i] != null)
                    return true;
            }

            return false;
        }
    }

    public GameObject GetPagePrefab(int index)
    {
        if (pagePrefabs == null || index < 0 || index >= pagePrefabs.Length)
            return null;

        return pagePrefabs[index];
    }
}
