using UnityEngine;

public static class SteamworksNetBootstrapper
{
#if !UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void EnsureSteamRuntime()
    {
        SteamRuntimeService runtime =
            Object.FindFirstObjectByType<SteamRuntimeService>(FindObjectsInactive.Include);
        GameObject runtimeObject;
        if (runtime == null)
        {
            runtimeObject = new GameObject("Steam Runtime");
            runtime = runtimeObject.AddComponent<SteamRuntimeService>();
            Object.DontDestroyOnLoad(runtimeObject);
        }
        else
        {
            runtimeObject = runtime.gameObject;
        }

        if (runtimeObject.GetComponent<SteamAchievementService>() == null)
            runtimeObject.AddComponent<SteamAchievementService>();
    }
#endif
}
