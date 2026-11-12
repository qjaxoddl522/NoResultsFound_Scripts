using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class EndingController : MonoBehaviour
{
    private const string PandoraEndingSignalId = "ending_pandora";
    private const string NineOctoBanEndingSignalId = "ending_nineocto_ban";

    [Header("Prefab Endings")]
    [SerializeField] private EndingDefinitionSO[] endings = Array.Empty<EndingDefinitionSO>();
    [SerializeField] private Transform endingRoot;
    [SerializeField] private EndingRootRegistry rootRegistry;
    [SerializeField] private bool replaceActiveEnding = true;

    [Header("Scene Endings")]
    [SerializeField] private SceneEndingRegistration[] sceneEndings = Array.Empty<SceneEndingRegistration>();

    [Header("Common Ending Flow")]
    [SerializeField] private string titleSceneName = "TitleScene";
    [SerializeField, Min(0f)] private float defaultDelayBeforeEndingPanel = 0.35f;
    [SerializeField, Min(0f)] private float endingPanelFadeInDuration = 1f;
    [SerializeField, Min(0f)] private float endingPanelFadeOutDuration = 0.75f;
    [SerializeField, Min(0f)] private float delayAfterEndingPanel = 0.75f;
    [SerializeField, Min(0f)] private float signalOnlyTitleFadeOutDuration = 1f;
    [SerializeField, Min(0f)] private float signalOnlyTitleFadeInDuration = 1f;
    [SerializeField] private Color signalOnlyTitleFadeColor = Color.black;
    [SerializeField] private int ransomwareEndingNumber = 4;
    [SerializeField] private int communityAccountLockedEndingNumber = CommunityAccountLockRuntime.EndingNumber;
    [SerializeField] private int nineOctoBanEndingNumber = 3;
    [SerializeField] private int pandoraEndingNumber = 6;
    [SerializeField, Min(0f)] private float pandoraEndingDelaySeconds = 2f;

    private readonly HashSet<int> playedEndingNumbers = new HashSet<int>();
    private GameObject activeEndingInstance;
    private EndingSequenceBehaviour activeEndingSequence;
    private Coroutine endingFlowRoutine;

    public GameObject ActiveEndingInstance => activeEndingInstance;
    public EndingSequenceBehaviour ActiveEndingSequence => activeEndingSequence;
    public static event Action<int> AnyEndingStarted;
    public event Action<EndingDefinitionSO> EndingStarted;

    public string GetPlayedEndingsJson()
    {
        List<int> endingNumbers = new List<int>(playedEndingNumbers);
        endingNumbers.Sort();

        EndingSaveJson saveJson = new EndingSaveJson
        {
            endingNumbers = endingNumbers
        };

        return JsonUtility.ToJson(saveJson);
    }

    private void OnEnable()
    {
        EndingSignalBus.SignalRaised += HandleEndingSignal;
    }

    private void OnDisable()
    {
        EndingSignalBus.SignalRaised -= HandleEndingSignal;
    }

    public bool TryShowEndingByNumber(int endingNumber)
    {
        if (TryShowSceneEndingByNumber(endingNumber))
        {
            return true;
        }

        EndingDefinitionSO ending = FindEndingByNumber(endingNumber);
        return TryShowEnding(ending);
    }

    public bool TryShowEndingForSignal(string signalId)
    {
        if (TryShowSceneEndingBySignal(signalId))
        {
            return true;
        }

        EndingDefinitionSO ending = FindEndingBySignal(signalId);
        if (TryShowEnding(ending))
        {
            return true;
        }

        if (string.Equals(signalId?.Trim(), RansomwareRuntime.EndingSignalId, StringComparison.Ordinal))
        {
            return TryShowSignalOnlyEndingWithPanel(ransomwareEndingNumber, defaultDelayBeforeEndingPanel);
        }

        if (string.Equals(signalId?.Trim(), CommunityAccountLockRuntime.EndingSignalId, StringComparison.Ordinal))
        {
            return TryShowSignalOnlyEndingWithPanel(communityAccountLockedEndingNumber, defaultDelayBeforeEndingPanel);
        }

        if (string.Equals(signalId?.Trim(), NineOctoBanEndingSignalId, StringComparison.Ordinal))
        {
            return TryShowSignalOnlyEndingWithPanel(nineOctoBanEndingNumber, defaultDelayBeforeEndingPanel);
        }

        if (string.Equals(signalId?.Trim(), PandoraEndingSignalId, StringComparison.Ordinal))
        {
            return TryShowSignalOnlyEndingWithPanel(pandoraEndingNumber, pandoraEndingDelaySeconds);
        }

        return false;
    }

    public void CloseActiveEnding()
    {
        if (activeEndingSequence != null)
        {
            activeEndingSequence.Stop();
            activeEndingSequence = null;
        }

        if (activeEndingInstance == null)
        {
            return;
        }

        Destroy(activeEndingInstance);
        activeEndingInstance = null;
    }

    public void PlayEndingPanelThenLoadTitle(
        string targetTitleSceneName = null,
        float fadeOutDuration = -1f,
        float fadeInDuration = -1f,
        Color? fadeColor = null)
    {
        string resolvedTitleSceneName = string.IsNullOrWhiteSpace(targetTitleSceneName)
            ? titleSceneName
            : targetTitleSceneName;
        float resolvedFadeOutDuration = fadeOutDuration >= 0f
            ? fadeOutDuration
            : signalOnlyTitleFadeOutDuration;
        float resolvedFadeInDuration = fadeInDuration >= 0f
            ? fadeInDuration
            : signalOnlyTitleFadeInDuration;
        Color resolvedFadeColor = fadeColor ?? signalOnlyTitleFadeColor;

        StartEndingFlow(
            0f,
            resolvedTitleSceneName,
            resolvedFadeOutDuration,
            resolvedFadeInDuration,
            resolvedFadeColor);
    }

    private void HandleEndingSignal(string signalId)
    {
        TryShowEndingForSignal(signalId);
    }

    private bool TryShowEnding(EndingDefinitionSO ending)
    {
        if (ending == null)
        {
            return false;
        }

        if (!ending.AllowRepeat && playedEndingNumbers.Contains(ending.EndingNumber))
        {
            return false;
        }

        if (ending.EndingPrefab == null)
        {
            Debug.LogWarning($"Ending {ending.EndingNumber} has no ending prefab.", ending);
            return false;
        }

        if (replaceActiveEnding)
        {
            CloseActiveEnding();
        }

        GameSaveService.SaveBeforeEnding(ending.EndingNumber);

        Transform root = ResolveSpawnRoot(ending);
        activeEndingInstance = Instantiate(ending.EndingPrefab, root, false);
        activeEndingInstance.SetActive(true);
        activeEndingSequence = activeEndingInstance.GetComponentInChildren<EndingSequenceBehaviour>(true);

        if (activeEndingSequence != null)
        {
            activeEndingSequence.Play(ending, this);
        }

        RecordEndingStarted(ending.EndingNumber);
        EndingStarted?.Invoke(ending);
        AnyEndingStarted?.Invoke(ending.EndingNumber);
        return true;
    }

    private Transform ResolveSpawnRoot(EndingDefinitionSO ending)
    {
        if (ending != null
            && rootRegistry != null
            && rootRegistry.TryGetRoot(ending.SpawnRootId, out Transform registeredRoot))
        {
            return registeredRoot;
        }

        if (ending != null && !string.IsNullOrWhiteSpace(ending.SpawnRootId))
        {
            Debug.LogWarning(
                $"Ending {ending.EndingNumber} requested spawn root '{ending.SpawnRootId}', but it was not registered. Using default ending root.",
                ending);
        }

        return endingRoot != null ? endingRoot : transform;
    }

    private bool TryShowSceneEndingBySignal(string signalId)
    {
        SceneEndingRegistration ending = FindSceneEndingBySignal(signalId);
        return TryShowSceneEnding(ending);
    }

    private bool TryShowSceneEndingByNumber(int endingNumber)
    {
        SceneEndingRegistration ending = FindSceneEndingByNumber(endingNumber);
        return TryShowSceneEnding(ending);
    }

    private bool TryShowSceneEnding(SceneEndingRegistration ending)
    {
        if (ending == null)
        {
            return false;
        }

        if (!ending.AllowRepeat && playedEndingNumbers.Contains(ending.EndingNumber))
        {
            return false;
        }

        if (ending.Sequence == null)
        {
            Debug.LogWarning(
                $"Scene ending {ending.EndingNumber} matched signal '{ending.TriggerSignalId}', but has no sequence. Falling back to other ending handlers.",
                this);
            return false;
        }

        if (ending.Sequence != null && replaceActiveEnding)
        {
            CloseActiveEnding();
        }

        GameSaveService.SaveBeforeEnding(ending.EndingNumber);

        activeEndingInstance = null;
        activeEndingSequence = ending.Sequence;
        activeEndingSequence.Play(null, this);

        RecordEndingStarted(ending.EndingNumber);
        AnyEndingStarted?.Invoke(ending.EndingNumber);
        return true;
    }

    private bool TryRecordSignalOnlyEnding(int endingNumber)
    {
        if (playedEndingNumbers.Contains(endingNumber))
        {
            return false;
        }

        GameSaveService.SaveBeforeEnding(endingNumber);
        RecordEndingStarted(endingNumber);
        AnyEndingStarted?.Invoke(endingNumber);
        return true;
    }

    private void RecordEndingStarted(int endingNumber)
    {
        playedEndingNumbers.Add(endingNumber);
        EndingCollectionStore.MarkCollected(endingNumber);
    }

    private bool TryShowSignalOnlyEndingWithPanel(int endingNumber, float delaySeconds)
    {
        if (!TryRecordSignalOnlyEnding(endingNumber))
        {
            return false;
        }

        StartEndingFlow(delaySeconds, titleSceneName, signalOnlyTitleFadeOutDuration, signalOnlyTitleFadeInDuration, signalOnlyTitleFadeColor);
        return true;
    }

    private void StartEndingFlow(
        float delayBeforePanel,
        string targetTitleSceneName,
        float titleFadeOutDuration,
        float titleFadeInDuration,
        Color fadeColor)
    {
        if (endingFlowRoutine != null)
        {
            StopCoroutine(endingFlowRoutine);
            endingFlowRoutine = null;
        }

        endingFlowRoutine = StartCoroutine(PlayEndingFlow(
            delayBeforePanel,
            targetTitleSceneName,
            titleFadeOutDuration,
            titleFadeInDuration,
            fadeColor));
    }

    private IEnumerator PlayEndingFlow(
        float delayBeforePanel,
        string targetTitleSceneName,
        float titleFadeOutDuration,
        float titleFadeInDuration,
        Color fadeColor)
    {
        if (delayBeforePanel > 0f)
            yield return new WaitForSeconds(delayBeforePanel);

        bool panelCompleted = false;
        bool panelStarted = EndingPanelController.TryPlayProgressPanel(
            endingPanelFadeInDuration,
            endingPanelFadeOutDuration,
            fadeColor,
            () => panelCompleted = true);

        if (panelStarted)
        {
            while (!panelCompleted)
                yield return null;
        }

        if (delayAfterEndingPanel > 0f)
            yield return new WaitForSeconds(delayAfterEndingPanel);

        bool titleTransitionCompleted = false;
        bool titleTransitionStarted = EndingPanelController.TryFadeLoadTitle(
            targetTitleSceneName,
            titleFadeOutDuration,
            titleFadeInDuration,
            fadeColor,
            () => titleTransitionCompleted = true);

        if (titleTransitionStarted)
        {
            while (!titleTransitionCompleted)
                yield return null;
        }
        else if (!string.IsNullOrWhiteSpace(targetTitleSceneName))
        {
            SceneManager.LoadScene(targetTitleSceneName);
        }

        endingFlowRoutine = null;
    }

    private EndingDefinitionSO FindEndingBySignal(string signalId)
    {
        if (string.IsNullOrWhiteSpace(signalId))
        {
            return null;
        }

        for (int i = 0; i < endings.Length; i++)
        {
            EndingDefinitionSO ending = endings[i];
            if (ending != null && ending.MatchesSignal(signalId))
            {
                return ending;
            }
        }

        return null;
    }

    private EndingDefinitionSO FindEndingByNumber(int endingNumber)
    {
        for (int i = 0; i < endings.Length; i++)
        {
            EndingDefinitionSO ending = endings[i];
            if (ending != null && ending.EndingNumber == endingNumber)
            {
                return ending;
            }
        }

        return null;
    }

    private SceneEndingRegistration FindSceneEndingBySignal(string signalId)
    {
        if (string.IsNullOrWhiteSpace(signalId))
        {
            return null;
        }

        for (int i = 0; i < sceneEndings.Length; i++)
        {
            SceneEndingRegistration ending = sceneEndings[i];
            if (ending != null && ending.MatchesSignal(signalId))
            {
                return ending;
            }
        }

        return null;
    }

    private SceneEndingRegistration FindSceneEndingByNumber(int endingNumber)
    {
        for (int i = 0; i < sceneEndings.Length; i++)
        {
            SceneEndingRegistration ending = sceneEndings[i];
            if (ending != null && ending.EndingNumber == endingNumber)
            {
                return ending;
            }
        }

        return null;
    }

    [Serializable]
    private sealed class EndingSaveJson
    {
        public List<int> endingNumbers = new List<int>();
    }
}
