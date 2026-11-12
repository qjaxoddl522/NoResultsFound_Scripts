using System;
using System.Globalization;
using UnityEngine;

[Serializable]
public sealed class PlayerIdentitySnapshot
{
    public string playerName = string.Empty;
    public string signaturePngBase64 = string.Empty;
}

public static class PlayerIdentityRuntime
{
    public const int MaxNameLength = 16;

    private static string playerName = string.Empty;
    private static string signaturePngBase64 = string.Empty;

    public static string PlayerName => playerName;
    public static string SignaturePngBase64 => signaturePngBase64;
    public static bool HasSignature => !string.IsNullOrEmpty(signaturePngBase64);

    public static bool TrySetName(string value)
    {
        if (!TryNormalizeName(value, out string normalized))
            return false;

        playerName = normalized;
        return true;
    }

    public static bool TryNormalizeName(string value, out string normalized)
    {
        normalized = (value ?? string.Empty).Trim();

        if (normalized.Length == 0 ||
            normalized.IndexOfAny(new[] { '\r', '\n', '<', '>' }) >= 0)
        {
            normalized = string.Empty;
            return false;
        }

        if (new StringInfo(normalized).LengthInTextElements > MaxNameLength)
        {
            normalized = string.Empty;
            return false;
        }

        return true;
    }

    public static void ResetForNewGame()
    {
        playerName = string.Empty;
        signaturePngBase64 = string.Empty;
    }

    public static bool TrySetSignaturePngBase64(string value)
    {
        if (!TryDecodePng(value, out _))
            return false;

        signaturePngBase64 = value;
        return true;
    }

    public static void ClearSignature()
    {
        signaturePngBase64 = string.Empty;
    }

    public static PlayerIdentitySnapshot ExportSnapshot()
    {
        return new PlayerIdentitySnapshot
        {
            playerName = playerName,
            signaturePngBase64 = signaturePngBase64
        };
    }

    public static void ImportSnapshot(PlayerIdentitySnapshot snapshot)
    {
        playerName = snapshot != null
            && TryNormalizeName(snapshot.playerName, out string normalized)
                ? normalized
                : string.Empty;
        signaturePngBase64 = snapshot != null
            && TryDecodePng(snapshot.signaturePngBase64, out _)
                ? snapshot.signaturePngBase64
                : string.Empty;
    }

    private static bool TryDecodePng(string value, out byte[] bytes)
    {
        bytes = null;
        if (string.IsNullOrWhiteSpace(value))
            return false;

        try
        {
            bytes = Convert.FromBase64String(value);
        }
        catch (FormatException)
        {
            return false;
        }

        return bytes.Length >= 8
            && bytes[0] == 0x89
            && bytes[1] == 0x50
            && bytes[2] == 0x4E
            && bytes[3] == 0x47
            && bytes[4] == 0x0D
            && bytes[5] == 0x0A
            && bytes[6] == 0x1A
            && bytes[7] == 0x0A;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        ResetForNewGame();
    }
}
