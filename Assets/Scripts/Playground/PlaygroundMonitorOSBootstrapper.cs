using UnityEngine;
using UnityEngine.SceneManagement;

public static class PlaygroundMonitorOSBootstrapper
{
    private const string PlaygroundScenePath = "Assets/Scenes/Playground.unity";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        ValidateMonitorStation(SceneManager.GetActiveScene());
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ValidateMonitorStation(scene);
    }

    private static void ValidateMonitorStation(Scene scene)
    {
        if (!scene.isLoaded || scene.path != PlaygroundScenePath)
        {
            return;
        }

        MonitorOSInteractionController[] controllers =
            Object.FindObjectsByType<MonitorOSInteractionController>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        if (controllers.Length == 0)
        {
            Debug.LogWarning("[MonitorOS] Playground has no placed MonitorStation prefab instance.");
        }
    }
}
