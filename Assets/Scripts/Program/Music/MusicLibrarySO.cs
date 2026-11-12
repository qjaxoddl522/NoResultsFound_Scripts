using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "MusicLibrary", menuName = "Darkweb/Music/Library")]
public sealed class MusicLibrarySO : ScriptableObject
{
    [SerializeField] private List<MusicTrackSO> tracks = new List<MusicTrackSO>();

    public IReadOnlyList<MusicTrackSO> Tracks => tracks;

    private void OnValidate()
    {
        tracks ??= new List<MusicTrackSO>();

        for (int i = tracks.Count - 1; i >= 0; i--)
        {
            if (tracks[i] == null)
                tracks.RemoveAt(i);
        }
    }
}
