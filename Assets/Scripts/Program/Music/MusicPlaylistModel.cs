using System.Collections.Generic;

/// <summary>Ordered playlist state, kept independent from the UI.</summary>
public sealed class MusicPlaylistModel
{
    private readonly List<MusicTrackSO> tracks = new List<MusicTrackSO>();

    public IReadOnlyList<MusicTrackSO> Tracks => tracks;
    public int Count => tracks.Count;
    public int SelectedIndex { get; private set; } = -1;
    public int CurrentIndex { get; private set; } = -1;

    public MusicTrackSO SelectedTrack => IsValidIndex(SelectedIndex) ? tracks[SelectedIndex] : null;
    public MusicTrackSO CurrentTrack => IsValidIndex(CurrentIndex) ? tracks[CurrentIndex] : null;

    public int Add(MusicTrackSO track)
    {
        if (track == null)
            return -1;

        int existingIndex = IndexOf(track);
        if (existingIndex >= 0)
        {
            SelectedIndex = existingIndex;
            return existingIndex;
        }

        tracks.Add(track);
        SelectedIndex = tracks.Count - 1;
        return SelectedIndex;
    }

    public bool Select(int index)
    {
        if (!IsValidIndex(index))
            return false;

        SelectedIndex = index;
        return true;
    }

    public int GetPlayTargetIndex()
    {
        if (IsValidIndex(SelectedIndex))
            return SelectedIndex;
        if (IsValidIndex(CurrentIndex))
            return CurrentIndex;
        return tracks.Count > 0 ? 0 : -1;
    }

    public bool SetCurrent(int index)
    {
        if (!IsValidIndex(index))
            return false;

        CurrentIndex = index;
        return true;
    }

    public bool TryGetNext(out int index)
    {
        index = CurrentIndex + 1;
        return IsValidIndex(index);
    }

    public bool TryGetPrevious(out int index)
    {
        index = CurrentIndex - 1;
        return IsValidIndex(index);
    }

    public bool RemoveSelected(out bool removedCurrent, out int replacementIndex)
    {
        removedCurrent = false;
        replacementIndex = -1;

        if (!IsValidIndex(SelectedIndex))
            return false;

        int removedIndex = SelectedIndex;
        removedCurrent = removedIndex == CurrentIndex;
        tracks.RemoveAt(removedIndex);

        if (tracks.Count == 0)
        {
            SelectedIndex = -1;
            CurrentIndex = -1;
            return true;
        }

        SelectedIndex = System.Math.Min(removedIndex, tracks.Count - 1);

        if (removedCurrent)
        {
            CurrentIndex = SelectedIndex;
            replacementIndex = CurrentIndex;
        }
        else if (removedIndex < CurrentIndex)
        {
            CurrentIndex--;
        }

        return true;
    }

    public void Clear()
    {
        tracks.Clear();
        SelectedIndex = -1;
        CurrentIndex = -1;
    }

    public void RestoreIndices(int selectedIndex, int currentIndex)
    {
        SelectedIndex = IsValidIndex(selectedIndex) ? selectedIndex : -1;
        CurrentIndex = IsValidIndex(currentIndex) ? currentIndex : -1;
    }

    public int IndexOf(MusicTrackSO track)
    {
        if (track == null)
            return -1;

        for (int i = 0; i < tracks.Count; i++)
        {
            if (tracks[i] != null && tracks[i].HasSameIdentity(track))
                return i;
        }

        return -1;
    }

    private bool IsValidIndex(int index)
    {
        return index >= 0 && index < tracks.Count;
    }
}
