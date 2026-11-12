using System.Collections;
using StarterAssets;
using UnityEngine;

public static class ModalCursorStateResolver
{
    private static Runner runner;
    private static Coroutine refreshSequence;

    public static void Apply()
    {
        if (OSCursorController.IsSystemCursorOverrideActive || OSCursorController.HasActiveVirtualCursor)
            return;

        bool shouldLockCursor = false;
        StarterAssetsInputs[] starterInputs =
            Object.FindObjectsByType<StarterAssetsInputs>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        for (int i = 0; i < starterInputs.Length; i++)
        {
            StarterAssetsInputs input = starterInputs[i];
            if (input == null || !input.enabled || !input.gameObject.activeInHierarchy)
                continue;

            if (!input.cursorLocked)
                continue;

            shouldLockCursor = true;
            break;
        }

        Cursor.lockState = shouldLockCursor
            ? CursorLockMode.Locked
            : OSCursorController.UnlockedCursorLockMode;
        Cursor.visible = !shouldLockCursor;
    }

    public static void ScheduleRefresh(int frameCount = 2)
    {
        Runner activeRunner = EnsureRunner();
        if (activeRunner == null)
            return;

        if (refreshSequence != null)
            activeRunner.StopCoroutine(refreshSequence);

        refreshSequence = activeRunner.StartCoroutine(RefreshRoutine(Mathf.Max(0, frameCount)));
    }

    private static IEnumerator RefreshRoutine(int frameCount)
    {
        for (int i = 0; i < frameCount; i++)
        {
            yield return null;
            Apply();
        }

        refreshSequence = null;
    }

    private static Runner EnsureRunner()
    {
        if (runner != null)
            return runner;

        GameObject runnerObject = new GameObject(nameof(ModalCursorStateResolver));
        runnerObject.hideFlags = HideFlags.HideAndDontSave;
        Object.DontDestroyOnLoad(runnerObject);
        runner = runnerObject.AddComponent<Runner>();
        return runner;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        runner = null;
        refreshSequence = null;
    }

    private sealed class Runner : MonoBehaviour
    {
    }
}
