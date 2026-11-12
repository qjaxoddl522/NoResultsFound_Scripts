using UnityEngine;
using UnityEngine.Localization;

[CreateAssetMenu(fileName = "MusicTrack", menuName = "Darkweb/Music/Track")]
public sealed class MusicTrackSO : ScriptableObject
{
    [SerializeField] private string trackId;
    [SerializeField] private LocalizedString localizedTitle = new LocalizedString();
    [SerializeField] private AudioClip audioClip;
    [SerializeField, Range(0f, 1f)] private float volume = 1f;

    public string TrackId => trackId;
    public LocalizedString LocalizedTitle => localizedTitle;
    public AudioClip AudioClip => audioClip;
    public float Volume => volume;
    public float Duration => audioClip != null ? audioClip.length : 0f;

    public string GetDisplayTitle()
    {
        if (localizedTitle != null && !localizedTitle.IsEmpty)
        {
            string value = localizedTitle.GetLocalizedString();
            if (!string.IsNullOrWhiteSpace(value))
                return value;
        }

        return string.IsNullOrWhiteSpace(name) ? "Untitled" : name;
    }

    public bool HasSameIdentity(MusicTrackSO other)
    {
        if (other == null)
            return false;

        if (!string.IsNullOrWhiteSpace(trackId) && !string.IsNullOrWhiteSpace(other.trackId))
            return string.Equals(trackId, other.trackId, System.StringComparison.Ordinal);

        return ReferenceEquals(this, other);
    }

    private void OnValidate()
    {
        volume = Mathf.Clamp01(volume);
        trackId = trackId != null ? trackId.Trim() : string.Empty;
    }
}
