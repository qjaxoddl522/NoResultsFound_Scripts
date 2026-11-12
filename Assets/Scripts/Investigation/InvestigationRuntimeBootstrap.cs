using UnityEngine;
using UnityEngine.SceneManagement;

public static class InvestigationRuntimeBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        EnsureRuntimeControllers();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureRuntimeControllers();
    }

    private static void EnsureRuntimeControllers()
    {
        RoomDayTimeController[] timeControllers =
            Object.FindObjectsByType<RoomDayTimeController>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        for (int i = 0; i < timeControllers.Length; i++)
        {
            RoomDayTimeController timeController = timeControllers[i];
            if (timeController != null && timeController.GetComponent<InvestigationClockController>() == null)
                timeController.gameObject.AddComponent<InvestigationClockController>();
        }

        OSProgramManager[] programManagers =
            Object.FindObjectsByType<OSProgramManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        for (int i = 0; i < programManagers.Length; i++)
        {
            OSProgramManager programManager = programManagers[i];
            if (programManager != null && programManager.GetComponent<InvestigationProgramEventEmitter>() == null)
                programManager.gameObject.AddComponent<InvestigationProgramEventEmitter>();
        }
    }
}
