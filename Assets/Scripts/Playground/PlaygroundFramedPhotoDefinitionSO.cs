using UnityEngine;

[CreateAssetMenu(menuName = "Playground/Framed Photo Definition")]
public sealed class PlaygroundFramedPhotoDefinitionSO : ScriptableObject
{
    [SerializeField] private string photoId = "playground_framed_photo";
    [SerializeField] private string displayName = "Framed Photo";
    [SerializeField] private string promptText = "View Photo";
    [SerializeField] private Sprite worldPhotoSprite;
    [SerializeField] private Sprite detailPhotoSprite;

    public string PhotoId => string.IsNullOrWhiteSpace(photoId) ? name : photoId.Trim();
    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? PhotoId : displayName.Trim();
    public string PromptText => string.IsNullOrWhiteSpace(promptText) ? "View Photo" : promptText.Trim();
    public Sprite WorldPhotoSprite => worldPhotoSprite;
    public Sprite DetailPhotoSprite => detailPhotoSprite != null ? detailPhotoSprite : worldPhotoSprite;
    public bool HasValidPhoto => DetailPhotoSprite != null;
}
