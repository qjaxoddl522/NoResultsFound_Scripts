using System;
using UnityEngine;
using UnityEngine.Serialization;

public enum DodgePatternId
{
    AimedStream,
    Fan,
    Radial,
    Spiral,
    Rain,
    SideCross,
    GapWall,
    ChainBurst
}

[Serializable]
public sealed class DodgePatternSettings
{
    public DodgePatternId pattern;
    [Min(0)] public int unlockLevel;
    [Min(1)] public int weight = 1;
}

[CreateAssetMenu(menuName = "OS/Dodge Game Config", fileName = "DodgeGameConfig")]
public sealed class DodgeGameConfigSO : ScriptableObject
{
    public const float LogicalWidth = 512f;
    public const float LogicalHeight = 384f;

    [Header("Player")]
    [Min(1f)] public float playerSpeed = 190f;
    [Range(0.1f, 1f)] public float focusMoveSpeedMultiplier = 0.45f;
    [Min(1f)] public float playerRadius = 3.2f;
    [Min(1f)] public float playerVisualSize = 12f;

    [Header("Timing")]
    [Min(0f)] public float readyDuration = 1f;
    [Min(0f)] public float gameOverFreezeDuration = 0.5f;
    [Min(0f)] public float gameOverSoundDelay = 0.25f;
    [Min(1f)] public float renderFramesPerSecond = 30f;
    [Min(0.1f)] public float difficultyStepSeconds = 20f;
    [Min(0f)] public float resumeCountStepSeconds = 0.33f;

    [Header("Bullets")]
    [Min(1)] public int prewarmBulletCount = 256;
    [Min(1)] public int maximumBulletCount = 500;
    [Min(0.1f)] public float bulletRadius = 3f;
    [Min(1f)] public float despawnMargin = 40f;
    [Min(1f)] public float baseBulletSpeed = 80f;
    [Min(0f)] public float bulletSpeedPerLevel = 8f;
    [Min(1f)] public float maximumBulletSpeed = 176f;

    [Header("Pattern pacing")]
    [Min(0.05f)] public float basePatternInterval = 1.5f;
    [Min(0f)] public float patternIntervalReduction = 0.07f;
    [Min(0.05f)] public float minimumPatternInterval = 0.65f;
    [FormerlySerializedAs("radialSafeDistance")]
    [Min(1f)] public float centerSpawnSafeDistance = 140f;
    [Min(1f)] public float wallGapSize = 72f;

    [Header("Pattern selection")]
    public DodgePatternSettings[] patterns =
    {
        new DodgePatternSettings { pattern = DodgePatternId.AimedStream, unlockLevel = 0 },
        new DodgePatternSettings { pattern = DodgePatternId.Radial, unlockLevel = 0 },
        new DodgePatternSettings { pattern = DodgePatternId.Fan, unlockLevel = 1 },
        new DodgePatternSettings { pattern = DodgePatternId.Rain, unlockLevel = 1 },
        new DodgePatternSettings { pattern = DodgePatternId.SideCross, unlockLevel = 2 },
        new DodgePatternSettings { pattern = DodgePatternId.GapWall, unlockLevel = 2 },
        new DodgePatternSettings { pattern = DodgePatternId.Spiral, unlockLevel = 3 },
        new DodgePatternSettings { pattern = DodgePatternId.ChainBurst, unlockLevel = 3 }
    };

    public int GetDifficultyLevel(float elapsedSeconds)
    {
        return Mathf.Max(0, Mathf.FloorToInt(Mathf.Max(0f, elapsedSeconds) / Mathf.Max(0.1f, difficultyStepSeconds)));
    }

    public float GetBulletSpeed(int level)
    {
        return Mathf.Min(maximumBulletSpeed, baseBulletSpeed + Mathf.Max(0, level) * bulletSpeedPerLevel);
    }

    public float GetPatternInterval(int level)
    {
        return Mathf.Max(minimumPatternInterval, basePatternInterval - Mathf.Max(0, level) * patternIntervalReduction);
    }

    public int GetConcurrentPatternLimit(int level)
    {
        if (level >= 6)
            return 3;
        if (level >= 3)
            return 2;
        return 1;
    }

    public bool IsPatternUnlocked(DodgePatternId pattern, int level)
    {
        if (patterns == null)
            return pattern == DodgePatternId.AimedStream || pattern == DodgePatternId.Radial;

        for (int i = 0; i < patterns.Length; i++)
        {
            DodgePatternSettings item = patterns[i];
            if (item != null && item.pattern == pattern)
                return item.unlockLevel <= Mathf.Max(0, level);
        }

        return false;
    }
}
