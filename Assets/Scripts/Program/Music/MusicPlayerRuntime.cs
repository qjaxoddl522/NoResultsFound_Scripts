using System;
using System.Collections.Generic;
using UnityEngine;

public static class MusicPlayerRuntime
{
    public const string ProgramSaveId = "Music";

    private static ProgramMusicController activeController;
    private static MusicPlayerSnapshot cachedSnapshot = new MusicPlayerSnapshot();

    public static bool HasActiveController => activeController != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntime()
    {
        activeController = null;
        cachedSnapshot = new MusicPlayerSnapshot();
    }

    public static void Register(ProgramMusicController controller)
    {
        if (controller == null)
            return;

        activeController = controller;
        controller.RestoreSnapshot(Clone(cachedSnapshot));
    }

    public static bool Unregister(ProgramMusicController controller)
    {
        if (controller == null || activeController != controller)
            return false;

        cachedSnapshot = Clone(controller.CaptureSnapshot());
        activeController = null;
        return true;
    }

    public static MusicPlayerSnapshot ExportSnapshot()
    {
        if (activeController != null)
            cachedSnapshot = Clone(activeController.CaptureSnapshot());

        return Clone(cachedSnapshot);
    }

    public static void ImportSnapshot(MusicPlayerSnapshot snapshot)
    {
        cachedSnapshot = Clone(snapshot);
        if (activeController != null)
            activeController.RestoreSnapshot(Clone(cachedSnapshot));
    }

    public static void PrepareForComputerRestore()
    {
        activeController = null;
        cachedSnapshot = new MusicPlayerSnapshot();
        SoundManager.Instance?.StopMedia();
    }

    public static void ResetForNewGame()
    {
        cachedSnapshot = new MusicPlayerSnapshot();
        if (activeController != null)
            activeController.RestoreSnapshot(Clone(cachedSnapshot));
        else
            SoundManager.Instance?.StopMedia();
    }

    private static MusicPlayerSnapshot Clone(MusicPlayerSnapshot source)
    {
        var clone = new MusicPlayerSnapshot();
        if (source == null)
            return clone;

        clone.initialized = source.initialized;
        clone.windowOpen = source.windowOpen;
        clone.selectedPlaylistIndex = source.selectedPlaylistIndex;
        clone.currentIndex = source.currentIndex;
        clone.selectedLibraryIndex = source.selectedLibraryIndex;
        clone.selectedArea = source.selectedArea;
        clone.playbackTime = Mathf.Max(0f, source.playbackTime);
        clone.playbackState = Enum.IsDefined(typeof(MusicPlaybackSaveState), source.playbackState)
            ? source.playbackState
            : MusicPlaybackSaveState.Stopped;
        clone.volume = Mathf.Clamp01(source.volume);
        clone.achievementAttemptValid = source.achievementAttemptValid;
        clone.achievementFurthestPlaybackTime = Mathf.Max(0f, source.achievementFurthestPlaybackTime);
        clone.playlist = new List<MusicPlaylistTrackSnapshot>();
        if (source.playlist == null)
            return clone;

        for (int i = 0; i < source.playlist.Count; i++)
        {
            MusicPlaylistTrackSnapshot track = source.playlist[i];
            if (track == null)
                continue;

            clone.playlist.Add(new MusicPlaylistTrackSnapshot
            {
                trackId = track.trackId ?? string.Empty,
                libraryIndex = track.libraryIndex
            });
        }

        return clone;
    }
}
