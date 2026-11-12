using System;
using UnityEngine;

public static class RansomwareRuntime
{
    public const string InfectedConditionKey = "ransomware.infected";
    public const string EndingSignalId = "ending_ransomware";

    private static bool isInfected;
    private static string infectionLink;
    private static OSProgramDefinition allowedProgramAfterInfection;

    public static bool IsInfected => isInfected;
    public static string InfectionLink => infectionLink;
    public static OSProgramDefinition AllowedProgramAfterInfection => allowedProgramAfterInfection;
    public static event Action<string> Infected;

    public static bool Infect(string sourceLink, OSProgramDefinition allowedProgram)
    {
        if (isInfected)
            return false;

        isInfected = true;
        infectionLink = sourceLink ?? string.Empty;
        allowedProgramAfterInfection = allowedProgram;
        Infected?.Invoke(infectionLink);
        return true;
    }

    public static void ResetForNewGame()
    {
        isInfected = false;
        infectionLink = string.Empty;
        allowedProgramAfterInfection = null;
    }

    public static bool IsConditionMet(string conditionKey)
    {
        return isInfected
            && string.Equals(
                Normalize(conditionKey),
                InfectedConditionKey,
                StringComparison.Ordinal);
    }

    public static bool CanOpenProgram(OSProgramDefinition programDefinition, UnityEngine.Object programKey, GameObject programPrefab)
    {
        if (!isInfected)
            return true;

        if (IsChatProgram(programDefinition, programKey, programPrefab))
            return true;

        OSProgramDefinition allowedProgram = allowedProgramAfterInfection;
        if (allowedProgram == null)
            return false;

        if (programDefinition == allowedProgram || programKey == allowedProgram)
            return true;

        if (programDefinition != null
            && string.Equals(programDefinition.SaveId, allowedProgram.SaveId, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return programPrefab != null && programPrefab == allowedProgram.ProgramPrefab;
    }

    private static bool IsChatProgram(OSProgramDefinition programDefinition, UnityEngine.Object programKey, GameObject programPrefab)
    {
        return ContainsChat(programDefinition != null ? programDefinition.SaveId : null)
            || ContainsChat(programDefinition != null ? programDefinition.name : null)
            || ContainsChat(programKey != null ? programKey.name : null)
            || ContainsChat(programPrefab != null ? programPrefab.name : null);
    }

    private static bool ContainsChat(string value)
    {
        return !string.IsNullOrWhiteSpace(value)
            && value.IndexOf("chat", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static string Normalize(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim().ToLowerInvariant();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        isInfected = false;
        infectionLink = string.Empty;
        allowedProgramAfterInfection = null;
        Infected = null;
    }
}
