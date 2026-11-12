using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

[DisallowMultipleComponent]
public sealed class RansomwareController : MonoBehaviour
{
    [Header("Trigger Sites")]
    [FormerlySerializedAs("infectedLinkMatches")]
    [SerializeField] private string[] infectedSiteMatches = Array.Empty<string>();

    [Header("Allowed After Infection")]
    [SerializeField] private OSProgramDefinition chatProgram;

    [Header("Visuals")]
    [SerializeField] private Sprite ransomwareWallpaper;
    [SerializeField] private OSWallpaperManager wallpaperManager;

    [Header("Timing")]
    [Min(0f)]
    [SerializeField] private float fakeWindowVisibleSeconds = 0.75f;

    [Header("Alerts")]
    [SerializeField] private string blockedProgramMessage = "이 프로그램은 사용할 수 없습니다.";
    [SerializeField] private string blockedFileMessage = "파일에 접근할 수 없습니다.";

    private static readonly List<RansomwareController> instances = new List<RansomwareController>();
    private Coroutine infectionRoutine;

    private void OnEnable()
    {
        if (!instances.Contains(this))
            instances.Add(this);

        RansomwareRuntime.Infected -= HandleInfected;
        RansomwareRuntime.Infected += HandleInfected;

        if (RansomwareRuntime.IsInfected)
            ApplyInfectionVisuals();
    }

    private void OnDisable()
    {
        instances.Remove(this);
        RansomwareRuntime.Infected -= HandleInfected;

        if (infectionRoutine != null)
        {
            StopCoroutine(infectionRoutine);
            infectionRoutine = null;
        }
    }

    public static bool TryHandleBrowserSiteVisited(string address)
    {
        RansomwareController controller = FindMatchingController(address);
        if (controller == null)
            return false;

        controller.StartInfectionFromSite(address);
        return true;
    }

    public static void ShowBlockedProgramAlert()
    {
        RansomwareController controller = FindAnyController();
        controller?.ShowAlert(controller.blockedProgramMessage, null);
    }

    public static void ShowBlockedFileAlert(Sprite icon)
    {
        RansomwareController controller = FindAnyController();
        controller?.ShowAlert(controller.blockedFileMessage, icon);
    }

    private static RansomwareController FindMatchingController(string address)
    {
        for (int i = 0; i < instances.Count; i++)
        {
            RansomwareController controller = instances[i];
            if (controller != null && controller.MatchesSite(address))
                return controller;
        }

        return null;
    }

    private static RansomwareController FindAnyController()
    {
        for (int i = 0; i < instances.Count; i++)
        {
            if (instances[i] != null)
                return instances[i];
        }

        return null;
    }

    private void StartInfectionFromSite(string address)
    {
        if (RansomwareRuntime.IsInfected)
            return;

        if (infectionRoutine != null)
            StopCoroutine(infectionRoutine);

        infectionRoutine = StartCoroutine(InfectAfterSiteVisible(address));
    }

    private IEnumerator InfectAfterSiteVisible(string address)
    {
        if (fakeWindowVisibleSeconds > 0f)
            yield return new WaitForSecondsRealtime(fakeWindowVisibleSeconds);

        RansomwareRuntime.Infect(address, chatProgram);
        CloseAllPrograms();
        infectionRoutine = null;
    }

    private bool MatchesSite(string address)
    {
        if (string.IsNullOrWhiteSpace(address) || infectedSiteMatches == null)
            return false;

        string normalizedAddress = address.Trim();
        for (int i = 0; i < infectedSiteMatches.Length; i++)
        {
            string match = infectedSiteMatches[i];
            if (!string.IsNullOrWhiteSpace(match)
                && normalizedAddress.IndexOf(match.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    private void HandleInfected(string link)
    {
        ApplyInfectionVisuals();
    }

    private void ApplyInfectionVisuals()
    {
        if (ransomwareWallpaper == null)
            return;

        if (wallpaperManager == null)
            wallpaperManager = FindFirstObjectByType<OSWallpaperManager>(FindObjectsInactive.Include);

        if (wallpaperManager != null)
            wallpaperManager.SetWallpaper(ransomwareWallpaper);
    }

    private void CloseAllPrograms()
    {
        OSProgramManager manager = FindFirstObjectByType<OSProgramManager>(FindObjectsInactive.Include);
        if (manager != null)
            manager.CloseAll();
    }

    private void ShowAlert(string message, Sprite icon)
    {
        if (string.IsNullOrWhiteSpace(message) || AlertManager.Instance == null)
            return;

        AlertManager.Instance.ShowAlert(icon, message);
    }
}
