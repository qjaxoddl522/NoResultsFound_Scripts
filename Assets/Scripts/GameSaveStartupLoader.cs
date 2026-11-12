using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class GameSaveStartupLoader : MonoBehaviour
{
    private static GameSaveStartupLoader instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureInstance()
    {
        if (instance != null)
            return;

        GameObject runner = new GameObject(nameof(GameSaveStartupLoader));
        instance = runner.AddComponent<GameSaveStartupLoader>();
        DontDestroyOnLoad(runner);
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!PlaygroundStartupRequest.ConsumeLoadAutosaveRequest(out string savePath))
            return;

        StartCoroutine(LoadAutosaveAfterSceneReady(savePath));
    }

    private IEnumerator LoadAutosaveAfterSceneReady(string savePath)
    {
        yield return null;
        yield return null;

        bool loaded = GameSaveService.LoadSaveData(savePath);
        PlaygroundComputerIntroController introController =
            PlaygroundComputerIntroController.EnsureForCurrentScene();
        if (introController != null)
        {
            introController.BeginAfterSaveLoad(loaded);
        }
        else
        {
            Debug.LogWarning(
                $"{nameof(GameSaveStartupLoader)} could not create a {nameof(PlaygroundComputerIntroController)} after loading the game scene.");
        }

        Debug.Log(loaded
            ? $"Loaded save data from {(string.IsNullOrWhiteSpace(savePath) ? GameSaveService.AutosavePath : savePath)}"
            : $"Save data load failed: {savePath}");
    }
}
