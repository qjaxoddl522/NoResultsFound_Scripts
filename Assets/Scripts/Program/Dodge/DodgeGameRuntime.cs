using System;
using UnityEngine;

[Serializable]
public sealed class DodgeGameSnapshot
{
    public int highScore;
}

public static class DodgeGameRuntime
{
    private static int highScore;

    public static int HighScore => Mathf.Max(0, highScore);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSubsystem()
    {
        highScore = 0;
    }

    public static void ResetForNewGame()
    {
        highScore = 0;
    }

    public static bool TrySetHighScore(int score)
    {
        score = Mathf.Max(0, score);
        if (score <= highScore)
            return false;

        highScore = score;
        return true;
    }

    public static DodgeGameSnapshot ExportSnapshot()
    {
        return new DodgeGameSnapshot { highScore = HighScore };
    }

    public static void ImportSnapshot(DodgeGameSnapshot snapshot)
    {
        highScore = Mathf.Max(0, snapshot != null ? snapshot.highScore : 0);
        AchievementProgressService.ReportDodgeScore(highScore);
    }
}
