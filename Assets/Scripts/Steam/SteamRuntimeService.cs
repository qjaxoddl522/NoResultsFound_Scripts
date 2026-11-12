using System;
using UnityEngine;

#if STEAMWORKS_NET && (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || UNITY_EDITOR)
using Steamworks;
#endif

[DisallowMultipleComponent]
public sealed class SteamRuntimeService : MonoBehaviour
{
    public static SteamRuntimeService Instance { get; private set; }
    public static bool IsInitialized { get; private set; }
    public static bool AreUserStatsReady { get; private set; }

    public static event Action RuntimeReady;
    public static event Action<bool> UserStatsAvailabilityChanged;
    public static event Action<bool> UserStatsStored;
    public static event Action SynchronizationRequested;

#if STEAMWORKS_NET && (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || UNITY_EDITOR)
    private Callback<UserStatsReceived_t> userStatsReceivedCallback;
    private Callback<UserStatsStored_t> userStatsStoredCallback;
#endif
    private bool ownsSteamApi;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        IsInitialized = false;
        AreUserStatsReady = false;
        RuntimeReady = null;
        UserStatsAvailabilityChanged = null;
        UserStatsStored = null;
        SynchronizationRequested = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        InitializeSteam();
    }

    private void Update()
    {
#if STEAMWORKS_NET && (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || UNITY_EDITOR)
        if (!IsInitialized)
            return;

        try
        {
            SteamAPI.RunCallbacks();
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[Steam] Callback processing failed: {exception.Message}", this);
        }
#endif
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus)
            SynchronizationRequested?.Invoke();
    }

    private void OnApplicationPause(bool paused)
    {
        if (!paused)
            SynchronizationRequested?.Invoke();
    }

    private void OnDestroy()
    {
        if (Instance != this)
            return;

#if STEAMWORKS_NET && (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || UNITY_EDITOR)
        userStatsReceivedCallback?.Dispose();
        userStatsStoredCallback?.Dispose();
        ShutdownOwnedSteamApi();
#endif

        Instance = null;
        IsInitialized = false;
        SetStatsReady(false);
    }

    private void InitializeSteam()
    {
#if STEAMWORKS_NET && (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || UNITY_EDITOR)
        try
        {
            uint configuredAppId = SteamAppIdConfig.LoadConfiguredAppId();
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
            if (configuredAppId > 0 && configuredAppId != SteamAppIdConfig.DevelopmentAppId)
            {
                if (SteamAPI.RestartAppIfNecessary(new AppId_t(configuredAppId)))
                {
                    Debug.Log("[Steam] Restarting the game through the Steam client.", this);
                    Application.Quit();
                    return;
                }
            }
#endif

            if (!SteamAPI.Init())
            {
                Debug.LogWarning(
                    "[Steam] Steam API initialization failed. Achievements will remain queued locally.",
                    this);
                return;
            }

            ownsSteamApi = true;
            IsInitialized = true;
            userStatsReceivedCallback = Callback<UserStatsReceived_t>.Create(HandleUserStatsReceived);
            userStatsStoredCallback = Callback<UserStatsStored_t>.Create(HandleUserStatsStored);

            // This Steamworks.NET/Steamworks SDK version removed
            // RequestCurrentStats: the Steam client synchronizes current-user
            // stats before starting the game process.
            SetStatsReady(true);
            RuntimeReady?.Invoke();
            SynchronizationRequested?.Invoke();
            Debug.Log($"[Steam] Initialized for App ID {SteamUtils.GetAppID().m_AppId}.", this);
        }
        catch (Exception exception)
        {
            ShutdownOwnedSteamApi();
            IsInitialized = false;
            SetStatsReady(false);
            Debug.LogWarning(
                $"[Steam] Steam is unavailable ({exception.GetType().Name}: {exception.Message}). "
                + "Achievements will remain queued locally.",
                this);
        }
#else
        Debug.Log("[Steam] Steamworks.NET is unavailable for this build target. Achievements remain local.", this);
#endif
    }

#if STEAMWORKS_NET && (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || UNITY_EDITOR)
    private void HandleUserStatsReceived(UserStatsReceived_t callback)
    {
        bool success = callback.m_eResult == EResult.k_EResultOK;
        SetStatsReady(success);
        if (success)
            SynchronizationRequested?.Invoke();
        else
            Debug.LogWarning($"[Steam] User stats retrieval failed: {callback.m_eResult}", this);
    }

    private void HandleUserStatsStored(UserStatsStored_t callback)
    {
        bool success = callback.m_eResult == EResult.k_EResultOK;
        UserStatsStored?.Invoke(success);
        if (!success)
            Debug.LogWarning($"[Steam] User stats storage failed: {callback.m_eResult}", this);
    }
#endif

    private void ShutdownOwnedSteamApi()
    {
#if STEAMWORKS_NET && (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || UNITY_EDITOR)
        if (!ownsSteamApi)
            return;

        try
        {
            SteamAPI.Shutdown();
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[Steam] Shutdown failed: {exception.Message}", this);
        }
        finally
        {
            ownsSteamApi = false;
        }
#endif
    }

    private static void SetStatsReady(bool ready)
    {
        if (AreUserStatsReady == ready)
            return;

        AreUserStatsReady = ready;
        UserStatsAvailabilityChanged?.Invoke(ready);
    }
}

public static class SteamAppIdConfig
{
    public const uint DevelopmentAppId = 480;
    public const string ResourceName = "SteamAppId";

    public static uint LoadConfiguredAppId()
    {
        TextAsset asset = Resources.Load<TextAsset>(ResourceName);
        if (asset == null || !uint.TryParse(asset.text.Trim(), out uint appId))
            return 0;

        return appId;
    }
}
