using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class IntroSceneController : MonoBehaviour
{
    [SerializeField] private string bootingSceneName = "IntroBootingScene";

    private static bool hasPendingNewGame;
    private static float pendingComputerIntroBlackHoldDuration;
    private bool isLoadingBootingScene;

    public static void PrepareForNewGame(float computerIntroBlackHoldDuration)
    {
        PlayerIdentityRuntime.ResetForNewGame();
        hasPendingNewGame = true;
        pendingComputerIntroBlackHoldDuration =
            Mathf.Max(0f, computerIntroBlackHoldDuration);
    }

    public void CompleteIntro()
    {
        if (!Application.isPlaying || isLoadingBootingScene)
            return;

        if (string.IsNullOrWhiteSpace(bootingSceneName))
        {
            Debug.LogWarning(
                $"{nameof(IntroSceneController)} has no booting scene name.",
                this);
            return;
        }

        isLoadingBootingScene = true;
        OSCursorController.HideActive();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = false;
        SceneManager.LoadScene(bootingSceneName);
    }

    public static bool TrySkipAllIntroToPlayground(
        string playgroundSceneName,
        float fallbackBlackHoldDuration,
        OSProgramDefinition introChatProgram,
        ChatScenarioSO introChatScenario,
        Color introBackgroundColor,
        float introAppearDelay,
        Object logContext)
    {
        if (string.IsNullOrWhiteSpace(playgroundSceneName)
            || !Application.CanStreamedLevelBeLoaded(playgroundSceneName))
        {
            Debug.LogWarning(
                $"Cannot skip intro because scene '{playgroundSceneName}' is unavailable.",
                logContext);
            return false;
        }

        if (!GameSaveService.SaveAutosave())
        {
            Debug.LogWarning(
                "Continuing after the intro skip without an initial autosave.",
                logContext);
        }

        float blackHoldDuration = ConsumeComputerIntroBlackHoldDuration(
            fallbackBlackHoldDuration);
        PlaygroundStartupRequest.RequestComputerIntro(
            blackHoldDuration,
            introChatProgram,
            introChatScenario,
            introBackgroundColor,
            introAppearDelay);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        SceneManager.LoadScene(playgroundSceneName);
        return true;
    }

    public static float ConsumeComputerIntroBlackHoldDuration(
        float fallbackDuration)
    {
        float duration = hasPendingNewGame
            ? pendingComputerIntroBlackHoldDuration
            : Mathf.Max(0f, fallbackDuration);
        hasPendingNewGame = false;
        pendingComputerIntroBlackHoldDuration = 0f;
        return duration;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        hasPendingNewGame = false;
        pendingComputerIntroBlackHoldDuration = 0f;
    }
}
