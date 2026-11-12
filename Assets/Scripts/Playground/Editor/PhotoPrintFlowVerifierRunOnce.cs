using System;
using System.IO;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class PhotoPrintFlowVerifierRunOnce
{
    private const string RequestFileName = "PhotoPrintVerifier.request";
    private const double CheckIntervalSeconds = 1.0;

    private static bool isRunning;
    private static double nextCheckTime;

    static PhotoPrintFlowVerifierRunOnce()
    {
        EditorApplication.delayCall -= TryRunRequestedVerification;
        EditorApplication.delayCall += TryRunRequestedVerification;
        EditorApplication.update -= TryRunRequestedVerification;
        EditorApplication.update += TryRunRequestedVerification;
    }

    private static void TryRunRequestedVerification()
    {
        if (isRunning)
            return;

        double now = EditorApplication.timeSinceStartup;
        if (now < nextCheckTime)
            return;

        nextCheckTime = now + CheckIntervalSeconds;

        string logsDirectory = GetLogsDirectory();
        string requestPath = Path.Combine(logsDirectory, RequestFileName);
        if (!File.Exists(requestPath))
            return;

        Directory.CreateDirectory(logsDirectory);
        isRunning = true;

        try
        {
            PhotoPrintFlowVerifier.RunPhotoPrintFlowCheckAndWriteResult();
            Debug.Log("Photo print flow run-once verification passed.");
        }
        catch (Exception ex)
        {
            Debug.LogError($"Photo print flow run-once verification failed.\n{ex}");
        }
        finally
        {
            isRunning = false;
            try
            {
                File.Delete(requestPath);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"Could not delete photo print verifier request file: {ex.Message}");
            }
        }
    }

    private static string GetLogsDirectory()
    {
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        return Path.Combine(projectRoot, "Logs");
    }
}
