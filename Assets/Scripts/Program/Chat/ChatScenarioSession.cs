using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class ChatScenarioSession : MonoBehaviour
{
    private static bool debugAutoAdvanceEnabled;

    [SerializeField] private ChatScenarioSO startingScenario;
    [SerializeField] private MonoBehaviour conditionProviderSource;
    [SerializeField] private bool startOnStart = true;
    [SerializeField] private bool advanceFirstBeatOnStart = true;
    [SerializeField] private bool echoPlayerChoice = true;
    [SerializeField] private bool advanceAfterChoiceResponse = true;

    [Header("Events")]
    [SerializeField] private ChatScenarioEvent scenarioStarted = new ChatScenarioEvent();
    [SerializeField] private ChatLineEvent lineReceived = new ChatLineEvent();
    [SerializeField] private ChatChoicesEvent choicesPresented = new ChatChoicesEvent();
    [SerializeField] private UnityEvent choicesCleared = new UnityEvent();
    [SerializeField] private ChatChoiceEvent choiceSelected = new ChatChoiceEvent();
    [SerializeField] private ChatScenarioEvent scenarioCompleted = new ChatScenarioEvent();

    private readonly List<ChatLineSnapshot> transcript = new List<ChatLineSnapshot>();
    private readonly List<ChatTranscriptEntry> transcriptEntries = new List<ChatTranscriptEntry>();
    private readonly List<ChatChoice> currentChoices = new List<ChatChoice>();
    private readonly List<string> selectedChoiceIds = new List<string>();
    private readonly HashSet<string> executedTodoActionKeys = new HashSet<string>();
    private readonly HashSet<string> debugAutoAdvancedChoiceNodeIds = new HashSet<string>();

    private IChatConditionProvider conditionProvider;
    private ChatScenarioSO currentScenario;
    private ChatBeat currentNode;
    private ChatEndNode lastEndNode;
    private ChatBranch currentBranch;
    private bool waitingForChoice;
    private bool isPlayingLines;
    private bool completed;
    private Coroutine lineSequence;
    private int revision;
    private ChatBranch pendingResponseBranch;
    private ChatChoice pendingResponseChoice;
    private bool pendingResponsePassed;
    private ChatLine activeContactTypingLine;
    private bool skipCurrentLineDelayRequested;
    private bool isWaitingForSkippableLineDelay;
    private bool waitingForNodeAction;
    private bool nodeActionResumeRequested;
    private ChatScenarioPlaybackState playbackState;
    private string playbackNodeId = string.Empty;
    private string playbackTargetNodeId = string.Empty;
    private float playbackRemainingSeconds;
    private string debugAutoAdvanceBlockedNodeId = string.Empty;
    private bool restoredFromSnapshot;

    public ChatScenarioSO CurrentScenario => currentScenario;
    public ChatScenarioSO StartingScenario => startingScenario;
    public int CurrentBeatIndex => currentScenario != null ? currentScenario.IndexOfNode(currentNode) : -1;
    public ChatBeat CurrentNode => currentNode;
    public ChatEndNode LastEndNode => lastEndNode;
    public ChatBranch CurrentBranch => currentBranch;
    public bool IsWaitingForChoice => waitingForChoice;
    public bool IsWaitingForPictureSubmission => waitingForChoice && currentBranch != null && currentBranch.IsPictureSubmission;
    public bool IsWaitingForOrgChartSubmission => waitingForChoice && currentBranch != null && currentBranch.IsOrgChartSubmission;
    public bool IsWaitingForTextAnswer => waitingForChoice && currentBranch != null && currentBranch.IsTextAnswer;
    public bool IsPlayingLines => isPlayingLines;
    public bool IsCompleted => completed;
    public bool IsContactTyping => activeContactTypingLine != null;
    public bool IsWaitingForNodeAction => waitingForNodeAction;
    public bool CanSkipCurrentLineDelay => currentScenario != null
        && isPlayingLines
        && isWaitingForSkippableLineDelay
        && !waitingForChoice
        && !completed;
    public int Revision => revision;
    public IReadOnlyList<ChatLineSnapshot> Transcript => transcript;
    public IReadOnlyList<ChatTranscriptEntry> TranscriptEntries => transcriptEntries;
    public IReadOnlyList<ChatChoice> CurrentChoices => currentChoices;
    public IReadOnlyList<string> SelectedChoiceIds => selectedChoiceIds;

    public event Action<ChatScenarioSO> ScenarioStarted;
    public event Action<ChatLine> LineReceived;
    public event Action<IReadOnlyList<Sprite>> PlayerPicturesSent;
    public event Action<ChatLine, float> ContactTypingStarted;
    public event Action<ChatLine> ContactTypingEnded;
    public event Action<IReadOnlyList<ChatChoice>> ChoicesPresented;
    public event Action ChoicesCleared;
    public event Action<ChatChoice> ChoiceSelected;
    public event Action<ChatChoice, bool> ChoiceResponseCompleted;
    public event Action<ChatBranch, bool> BranchResponseCompleted;
    public event Action<ChatEndNode> EndNodeReached;
    public event Action<string, ChatBeat> NodeActionTriggered;
    public event Action<ChatScenarioSO> ScenarioCompleted;

    public static bool DebugAutoAdvanceEnabled => debugAutoAdvanceEnabled;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDebugAutoAdvance()
    {
        debugAutoAdvanceEnabled = false;
    }

    public static bool ToggleDebugAutoAdvance()
    {
        debugAutoAdvanceEnabled = !debugAutoAdvanceEnabled;
        return debugAutoAdvanceEnabled;
    }

    public void ResumeAfterNodeAction()
    {
        if (!waitingForNodeAction)
            return;

        nodeActionResumeRequested = true;
        MarkChanged();
    }

    protected virtual void Awake()
    {
        CacheConditionProvider();
    }

    private void Update()
    {
        if (!debugAutoAdvanceEnabled
            || !waitingForChoice
            || isPlayingLines
            || currentScenario == null
            || currentBranch == null
            || !currentBranch.IsChoice)
        {
            return;
        }

        ChatChoice choice = ResolveDebugAutoAdvanceChoice();
        if (choice == null || !TryMarkDebugAutoAdvanceChoiceNode())
            return;

        Choose(choice, null, true);
    }

    protected virtual void Start()
    {
        if (!restoredFromSnapshot
            && currentScenario == null
            && startOnStart
            && startingScenario != null)
        {
            StartScenario(startingScenario);
        }
    }

    public void StartScenario(ChatScenarioSO scenario)
    {
        StartScenario(scenario, true);
    }

    public void StartScenario(ChatScenarioSO scenario, bool clearTranscript)
    {
        if (scenario == null)
        {
            Debug.LogError("Cannot start chat because the scenario is missing.", this);
            return;
        }

        currentScenario = scenario;
        currentNode = scenario.EntryNode;
        lastEndNode = null;
        waitingForChoice = false;
        currentBranch = null;
        isPlayingLines = false;
        completed = false;
        waitingForNodeAction = false;
        nodeActionResumeRequested = false;
        if (clearTranscript)
        {
            transcript.Clear();
            transcriptEntries.Clear();
        }
        currentChoices.Clear();
        selectedChoiceIds.Clear();
        ResetDebugAutoAdvanceTracking();
        ClearPendingChoiceResponse();
        StopLineSequence();
        ClearPlaybackState();
        MarkChanged();

        scenarioStarted.Invoke(currentScenario);
        ScenarioStarted?.Invoke(currentScenario);

        if (advanceFirstBeatOnStart)
            Advance();
    }

    public void ConfigureRuntimeFrom(ChatScenarioSession source)
    {
        startOnStart = false;
        startingScenario = null;

        if (source != null)
        {
            conditionProviderSource = source.conditionProviderSource;
            advanceFirstBeatOnStart = source.advanceFirstBeatOnStart;
            echoPlayerChoice = source.echoPlayerChoice;
            advanceAfterChoiceResponse = source.advanceAfterChoiceResponse;

            if (conditionProviderSource == null)
            {
                MonoBehaviour[] sourceBehaviours = source.GetComponents<MonoBehaviour>();

                for (int i = 0; i < sourceBehaviours.Length; i++)
                {
                    if (sourceBehaviours[i] is not IChatConditionProvider)
                        continue;

                    conditionProviderSource = sourceBehaviours[i];
                    break;
                }
            }
        }

        CacheConditionProvider();
    }

    public void SeedTranscript(
        ChatScenarioSO scenario,
        IReadOnlyList<ChatLineSnapshot> lines,
        bool clearTranscript,
        ChatBeat waitingNode = null)
    {
        if (scenario == null)
            return;

        StopLineSequence();
        currentScenario = scenario;
        currentNode = waitingNode != null && waitingNode.HasBranch ? waitingNode : null;
        lastEndNode = null;
        waitingForChoice = currentNode != null;
        currentBranch = currentNode != null ? currentNode.Branch : null;
        isPlayingLines = false;
        completed = currentNode == null;
        currentChoices.Clear();
        selectedChoiceIds.Clear();
        ResetDebugAutoAdvanceTracking();
        ClearPendingChoiceResponse();
        ClearPlaybackState();

        if (clearTranscript)
        {
            transcript.Clear();
            transcriptEntries.Clear();
        }

        if (lines != null)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i] == null)
                    continue;

                transcript.Add(lines[i]);
                transcriptEntries.Add(ChatTranscriptEntry.FromLine(lines[i]));
            }
        }

        if (currentBranch != null && currentBranch.IsChoice)
        {
            IReadOnlyList<ChatChoice> choices = currentBranch.Choices;
            for (int i = 0; i < choices.Count; i++)
                currentChoices.Add(choices[i]);
        }

        MarkChanged();
    }

    public ChatScenarioSessionSnapshot ExportSnapshot()
    {
        ChatScenarioSessionSnapshot snapshot = new ChatScenarioSessionSnapshot
        {
            scenarioId = ResolveScenarioSaveId(currentScenario),
            currentNodeId = currentNode != null ? currentNode.NodeId : string.Empty,
            lastEndNodeId = ResolveEndNodeId(lastEndNode),
            waitingForChoice = waitingForChoice,
            completed = completed,
            playbackState = playbackState,
            playbackNodeId = playbackNodeId ?? string.Empty,
            playbackTargetNodeId = playbackTargetNodeId ?? string.Empty,
            playbackRemainingSeconds = Mathf.Max(0f, playbackRemainingSeconds)
        };

        snapshot.selectedChoiceIds.AddRange(selectedChoiceIds);
        snapshot.executedTodoActionKeys.AddRange(executedTodoActionKeys);

        for (int i = 0; i < transcript.Count; i++)
        {
            ChatLineSnapshot line = transcript[i];
            if (line == null)
                continue;

            snapshot.transcript.Add(ExportLineSnapshot(line));
        }

        return snapshot;
    }

    public void ImportSnapshot(ChatScenarioSessionSnapshot snapshot)
    {
        restoredFromSnapshot = snapshot != null;
        StopLineSequence();
        ClearPlaybackState();
        transcript.Clear();
        transcriptEntries.Clear();
        currentChoices.Clear();
        selectedChoiceIds.Clear();
        executedTodoActionKeys.Clear();
        ResetDebugAutoAdvanceTracking();
        ClearPendingChoiceResponse();

        if (snapshot == null)
        {
            currentScenario = null;
            currentNode = null;
            lastEndNode = null;
            currentBranch = null;
            waitingForChoice = false;
            isPlayingLines = false;
            completed = false;
            MarkChanged();
            return;
        }

        currentScenario = FindScenarioBySaveId(snapshot.scenarioId);
        string restoredNodeId = !string.IsNullOrWhiteSpace(snapshot.playbackNodeId)
            ? snapshot.playbackNodeId
            : snapshot.currentNodeId;
        currentNode = currentScenario != null && !string.IsNullOrWhiteSpace(restoredNodeId)
            ? currentScenario.GetNode(restoredNodeId)
            : null;
        lastEndNode = currentScenario != null ? FindEndNode(snapshot.lastEndNodeId) : null;
        currentBranch = currentNode != null && currentNode.HasBranch ? currentNode.Branch : null;
        waitingForChoice = snapshot.waitingForChoice && currentBranch != null;
        isPlayingLines = false;
        completed = snapshot.completed;

        if (snapshot.selectedChoiceIds != null)
        {
            for (int i = 0; i < snapshot.selectedChoiceIds.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(snapshot.selectedChoiceIds[i]))
                    selectedChoiceIds.Add(snapshot.selectedChoiceIds[i]);
            }
        }

        if (snapshot.executedTodoActionKeys != null)
        {
            for (int i = 0; i < snapshot.executedTodoActionKeys.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(snapshot.executedTodoActionKeys[i]))
                    executedTodoActionKeys.Add(snapshot.executedTodoActionKeys[i]);
            }
        }

        if (snapshot.transcript != null)
        {
            for (int i = 0; i < snapshot.transcript.Count; i++)
            {
                ChatLineSnapshot line = ImportLineSnapshot(snapshot.transcript[i]);
                if (line == null)
                    continue;

                transcript.Add(line);
                transcriptEntries.Add(ChatTranscriptEntry.FromLine(line));
            }
        }

        bool shouldResume = false;
        if (snapshot.playbackState != ChatScenarioPlaybackState.None && currentNode != null)
        {
            playbackState = snapshot.playbackState;
            playbackNodeId = currentNode.NodeId;
            playbackTargetNodeId = snapshot.playbackTargetNodeId ?? string.Empty;
            playbackRemainingSeconds = Mathf.Max(0f, snapshot.playbackRemainingSeconds);
            waitingForChoice = false;
            currentBranch = null;
            isPlayingLines = true;
            completed = false;
            shouldResume = true;
        }
        else
        {
            ClearPlaybackState();
            shouldResume = PrepareRestoredProgress();
        }

        if (waitingForChoice && currentBranch != null && currentBranch.IsChoice)
        {
            IReadOnlyList<ChatChoice> choices = currentBranch.Choices;
            for (int i = 0; i < choices.Count; i++)
                currentChoices.Add(choices[i]);
        }

        MarkChanged();

        if (shouldResume)
            lineSequence = StartCoroutine(ResumeAfterRestore(snapshot.playbackState));
    }

    public void Advance()
    {
        if (currentScenario == null || waitingForChoice || isPlayingLines || completed)
            return;

        if (currentNode == null)
        {
            CompleteCurrentScenario();
            return;
        }

        lineSequence = StartCoroutine(PlayBeat(currentNode));
    }

    public void SkipCurrentLineDelay()
    {
        if (CanSkipCurrentLineDelay)
            skipCurrentLineDelayRequested = true;
    }

    public ChatChoice ResolveCurrentChoice()
    {
        if (!waitingForChoice || currentBranch == null || !currentBranch.IsChoice || currentChoices.Count <= 0)
            return null;

        EnsureConditionProvider();

        ChatChoice fallbackChoice = null;

        for (int i = 0; i < currentChoices.Count; i++)
        {
            ChatChoice choice = currentChoices[i];

            if (choice == null)
                continue;

            if (!choice.HasConditions)
            {
                if (fallbackChoice == null)
                    fallbackChoice = choice;

                continue;
            }

            if (choice.AreConditionsMet(conditionProvider))
                return choice;
        }

        return fallbackChoice;
    }

    private ChatChoice ResolveDebugAutoAdvanceChoice()
    {
        ChatChoice resolved = ResolveCurrentChoice();
        if (resolved != null)
            return resolved;

        for (int i = 0; i < currentChoices.Count; i++)
        {
            if (currentChoices[i] != null)
                return currentChoices[i];
        }

        return null;
    }

    private bool TryMarkDebugAutoAdvanceChoiceNode()
    {
        string scenarioId = currentScenario != null ? currentScenario.ScenarioId : string.Empty;
        string nodeId = currentNode != null ? currentNode.NodeId : string.Empty;
        string key = $"{scenarioId}:{nodeId}:{CurrentBeatIndex}";

        if (debugAutoAdvancedChoiceNodeIds.Add(key))
        {
            debugAutoAdvanceBlockedNodeId = string.Empty;
            return true;
        }

        if (!string.Equals(debugAutoAdvanceBlockedNodeId, key, StringComparison.Ordinal))
        {
            debugAutoAdvanceBlockedNodeId = key;
            Debug.LogWarning(
                $"[Chat] Debug auto advance stopped because choice node '{nodeId}' was reached repeatedly.",
                this);
        }

        return false;
    }

    private void ResetDebugAutoAdvanceTracking()
    {
        debugAutoAdvancedChoiceNodeIds.Clear();
        debugAutoAdvanceBlockedNodeId = string.Empty;
    }

    public bool HasBlockedChoiceFailureRoute()
    {
        return ResolveBlockedChoiceFailure() != null;
    }

    public bool ShouldDeferCurrentChoiceInput()
    {
        if (completed
            || !waitingForChoice
            || currentBranch == null
            || !currentBranch.IsChoice
            || currentChoices.Count <= 0
            || ResolveCurrentChoice() != null)
        {
            return false;
        }

        EnsureConditionProvider();
        bool foundUnavailableChoice = false;

        for (int i = 0; i < currentChoices.Count; i++)
        {
            ChatChoice choice = currentChoices[i];
            if (choice == null
                || !choice.HasConditions
                || choice.AreConditionsMet(conditionProvider))
            {
                continue;
            }

            foundUnavailableChoice = true;
            if (!choice.DeferInputUntilConditionsMet)
                return false;
        }

        return foundUnavailableChoice;
    }

    public bool TryRejectBlockedChoiceAttempt()
    {
        if (isPlayingLines || currentScenario == null)
            return false;

        ChatChoice blockedChoice = ResolveBlockedChoiceFailure();
        if (blockedChoice == null)
            return false;

        Choose(blockedChoice);
        return true;
    }

    private ChatChoice ResolveBlockedChoiceFailure()
    {
        if (!waitingForChoice || currentBranch == null || !currentBranch.IsChoice || currentChoices.Count <= 0)
            return null;

        EnsureConditionProvider();

        for (int i = 0; i < currentChoices.Count; i++)
        {
            ChatChoice choice = currentChoices[i];
            if (choice == null
                || !choice.HasConditions
                || string.IsNullOrWhiteSpace(choice.FailTargetNodeId))
            {
                continue;
            }

            if (!choice.AreConditionsMet(conditionProvider))
                return choice;
        }

        return null;
    }

    private ChatBeat ResolveNextNode(ChatBeat from, string explicitNodeId)
    {
        if (currentScenario == null)
            return null;

        if (!string.IsNullOrEmpty(explicitNodeId))
            return currentScenario.GetNode(explicitNodeId);

        return null;
    }

    public void Choose(int choiceIndex)
    {
        if (!waitingForChoice || isPlayingLines || currentScenario == null)
            return;

        if (choiceIndex < 0 || choiceIndex >= currentChoices.Count)
        {
            Debug.LogError($"Choice index {choiceIndex} is out of range.", this);
            return;
        }

        Choose(currentChoices[choiceIndex]);
    }

    public void Choose(string choiceId)
    {
        if (!waitingForChoice || isPlayingLines || currentScenario == null)
            return;

        for (int i = 0; i < currentChoices.Count; i++)
        {
            if (currentChoices[i].ChoiceId == choiceId)
            {
                Choose(currentChoices[i]);
                return;
            }
        }

        Debug.LogError($"Choice id '{choiceId}' was not found.", this);
    }

    public void SubmitPictureSelection(IReadOnlyList<Sprite> selectedPictures)
    {
        if (!waitingForChoice || isPlayingLines || currentScenario == null)
            return;

        if (currentBranch == null || !currentBranch.IsPictureSubmission)
        {
            Debug.LogError("No picture submission branch is currently waiting.", this);
            return;
        }

        SubmitPictureBranch(selectedPictures);
    }

    public bool HasOrgChartSubmissionChoice()
    {
        return IsWaitingForOrgChartSubmission && currentScenario != null;
    }

    public void SubmitOrgChartSubmission()
    {
        if (!waitingForChoice || isPlayingLines || currentScenario == null)
            return;

        if (currentBranch == null || !currentBranch.IsOrgChartSubmission)
        {
            Debug.LogError("No org chart submission branch is currently waiting.", this);
            return;
        }

        SubmitOrgChartBranch();
    }

    public bool SubmitTextAnswer(string submittedText)
    {
        if (!waitingForChoice || isPlayingLines || currentScenario == null)
            return false;

        if (currentBranch == null || !currentBranch.IsTextAnswer)
        {
            Debug.LogError("No text answer branch is currently waiting.", this);
            return false;
        }

        ChatBranch activeBranch = currentBranch;
        ChatTextAnswer textAnswer = activeBranch.TextAnswer;

        if (textAnswer == null || !textAnswer.IsSubmittedTextCorrect(submittedText, out _))
            return false;

        string targetNodeId = activeBranch.ResolveTextAnswerTargetNodeId();

        waitingForChoice = false;
        StopLineSequence();
        ClearCurrentChoices();
        ClearCurrentBranch();
        SetPendingBranchResponse(activeBranch, null, true);
        lineSequence = StartCoroutine(PlayBranchResponse(activeBranch, null, targetNodeId, submittedText));
        return true;
    }

    public ChatScenarioSO ResolveNextScenario()
    {
        return currentScenario != null ? currentScenario.ResolveNextScenario(conditionProvider) : null;
    }

    public bool TryStartNextScenario()
    {
        ChatScenarioSO nextScenario = ResolveNextScenario();

        if (nextScenario == null)
            return false;

        StartScenario(nextScenario, false);
        return true;
    }

    public void Choose(ChatChoice choice)
    {
        if (choice != null && !currentChoices.Contains(choice))
        {
            Debug.LogError("The scripted chat response is not part of the current branch.", this);
            return;
        }

        Choose(choice, null);
    }

    private void Choose(
        ChatChoice choice,
        IReadOnlyList<Sprite> selectedPictures,
        bool forcePassedRoute = false)
    {
        if (currentBranch == null || !currentBranch.IsChoice || choice == null)
            return;

        EnsureConditionProvider();

        bool passed = forcePassedRoute || choice.AreConditionsMet(conditionProvider);
        ChatBranch activeBranch = currentBranch;

        waitingForChoice = false;
        StopLineSequence();
        ClearCurrentChoices();
        ClearCurrentBranch();

        if (!passed)
        {
            if (!string.IsNullOrEmpty(choice.FailTargetNodeId))
            {
                SetPendingBranchResponse(activeBranch, choice, false);
                lineSequence = StartCoroutine(
                    PlayBranchResponse(
                        activeBranch,
                        choice,
                        choice.FailTargetNodeId,
                        echoPlayerResponse: false));
                return;
            }

            RepresentCurrentChoices();
            ChoiceResponseCompleted?.Invoke(choice, false);
            BranchResponseCompleted?.Invoke(activeBranch, false);
            return;
        }

        choiceSelected.Invoke(choice);
        ChoiceSelected?.Invoke(choice);
        selectedChoiceIds.Add(choice.ChoiceId);
        SetPendingBranchResponse(activeBranch, choice, true);
        lineSequence = StartCoroutine(PlayBranchResponse(activeBranch, choice, choice.TargetNodeId));
    }

    private void SubmitPictureBranch(IReadOnlyList<Sprite> selectedPictures)
    {
        ChatBranch activeBranch = currentBranch;
        bool passed = activeBranch != null && activeBranch.FindMatchingPictureRoute(selectedPictures) != null;
        string targetNodeId = activeBranch != null ? activeBranch.ResolvePictureTargetNodeId(selectedPictures) : string.Empty;

        waitingForChoice = false;
        StopLineSequence();
        ClearCurrentChoices();
        ClearCurrentBranch();
        EmitPlayerPictures(selectedPictures);
        SetPendingBranchResponse(activeBranch, null, passed);
        lineSequence = StartCoroutine(PlayBranchResponse(activeBranch, null, targetNodeId));
    }

    private void SubmitOrgChartBranch()
    {
        EnsureConditionProvider();

        ChatBranch activeBranch = currentBranch;
        bool passed = conditionProvider != null && conditionProvider.IsConditionMet(ChatChoice.OrgChartCorrectConditionKey);
        string targetNodeId = activeBranch != null ? activeBranch.ResolveOrgChartTargetNodeId(passed) : string.Empty;
        InvestigationEventBus.Raise("orgchart.submitted", this, passed ? "correct" : "incorrect");

        waitingForChoice = false;
        StopLineSequence();
        ClearCurrentChoices();
        ClearCurrentBranch();
        SetPendingBranchResponse(activeBranch, null, passed);
        lineSequence = StartCoroutine(PlayBranchResponse(activeBranch, null, targetNodeId));
    }

    private void CompleteCurrentScenario(ChatEndNode endNode = null)
    {
        StopLineSequence();
        ClearCurrentChoices();
        lastEndNode = endNode;
        completed = true;
        MarkChanged();
        scenarioCompleted.Invoke(currentScenario);
        ScenarioCompleted?.Invoke(currentScenario);
    }

    private IEnumerator PlayBeat(ChatBeat beat)
    {
        isPlayingLines = true;

        // 노드 하나 = 라인 하나. 분기가 없으면 지연시간에 따라 다음 노드를 자동 재생한다.
        ChatBeat node = beat;
        HashSet<ChatBeat> debugVisitedNodes = null;

        while (node != null)
        {
            if (debugAutoAdvanceEnabled)
            {
                debugVisitedNodes ??= new HashSet<ChatBeat>();
                if (!debugVisitedNodes.Add(node))
                {
                    currentNode = node;
                    isPlayingLines = false;
                    lineSequence = null;
                    ClearPlaybackState();
                    MarkChanged();
                    Debug.LogWarning(
                        $"[Chat] Debug auto advance stopped because node '{node.NodeId}' formed a cycle.",
                        this);
                    yield break;
                }
            }

            currentNode = node;
            skipCurrentLineDelayRequested = false;
            MarkChanged();

            if (node.IsEndNode)
            {
                ChatEndNode reachedEndNode = node.EndNode;
                MarkChanged();
                NotifyPendingChoiceResponseCompleted();

                if (reachedEndNode != null && reachedEndNode.ActionStartDelay > 0f)
                {
                    yield return WaitTracked(
                        ChatScenarioPlaybackState.EndActionDelay,
                        node,
                        reachedEndNode.ActionStartDelay,
                        false);
                }

                currentNode = null;
                isPlayingLines = false;
                lineSequence = null;
                ExecuteEndNode(reachedEndNode);
                CompleteCurrentScenario(reachedEndNode);
                yield break;
            }

            if (node.IsMonologueNode)
            {
                yield return PlayMonologue(node);
                node = ResolveNextNode(node, node.DefaultNextNodeId);
                continue;
            }

            yield return PlayLine(node.Line, node, false, true);
            yield return ExecuteTodoActionAfterLine(node);
            yield return ExecuteNodeActionAfterLine(node, false);
            

            if (node.HasBranch)
            {
                MarkChanged();

                if (node.Branch.Delay > 0f)
                {
                    yield return WaitTracked(
                        ChatScenarioPlaybackState.BranchDelay,
                        node,
                        node.Branch.Delay,
                        false);
                }

                waitingForChoice = true;
                SetCurrentBranch(node.Branch);
                SetCurrentChoices(node.Branch.IsChoice ? node.Branch.Choices : Array.Empty<ChatChoice>());
                NotifyPendingChoiceResponseCompleted();
                isPlayingLines = false;
                lineSequence = null;
                yield break;
            }

            node = ResolveNextNode(node, node.DefaultNextNodeId);
        }

        currentNode = null;
        isPlayingLines = false;
        lineSequence = null;
        MarkChanged();
        NotifyPendingChoiceResponseCompleted();
        CompleteCurrentScenario();
    }

    private void ExecuteEndNode(ChatEndNode endNode)
    {
        if (endNode == null)
            return;

        if (!string.IsNullOrWhiteSpace(endNode.ActionId))
            EndingSignalBus.Raise(endNode.ActionId);

        EndNodeReached?.Invoke(endNode);
    }

    private IEnumerator ExecuteTodoActionAfterLine(ChatBeat node)
    {
        TodoNodeAction action = node != null ? node.TodoAction : null;
        if (action == null || !action.HasAction)
            yield break;

        if (!ShouldExecuteTodoAction(node, action))
            yield break;

        float delay = action.DelayAfterLine;
        if (delay > 0f)
        {
            yield return WaitTracked(
                ChatScenarioPlaybackState.TodoActionDelay,
                node,
                delay,
                false);
        }

        action.Execute();
    }

    private IEnumerator ExecuteNodeActionAfterLine(ChatBeat node, bool skipDelay)
    {
        ChatNodeAction action = node != null ? node.NodeAction : null;
        if (action == null || !action.HasAction)
            yield break;

        if (!skipDelay && action.DelayAfterLine > 0f)
        {
            yield return WaitTracked(
                ChatScenarioPlaybackState.NodeActionDelay,
                node,
                action.DelayAfterLine,
                false);
        }

        if (action.PauseAfterAction)
        {
            waitingForNodeAction = true;
            nodeActionResumeRequested = false;
            SetPlaybackState(ChatScenarioPlaybackState.NodeActionDelay, node, 0f, string.Empty);
            MarkChanged();
        }

        NodeActionTriggered?.Invoke(action.ActionId, node);

        if (!action.PauseAfterAction)
            yield break;

        while (waitingForNodeAction && !nodeActionResumeRequested)
            yield return null;

        waitingForNodeAction = false;
        nodeActionResumeRequested = false;
        ClearPlaybackState();
        MarkChanged();
    }

    private bool ShouldExecuteTodoAction(ChatBeat node, TodoNodeAction action)
    {
        if (action == null || !action.HasAction)
            return false;

        switch (action.ExecutionPolicy)
        {
            case TodoActionExecutionPolicy.Always:
                return true;
            case TodoActionExecutionPolicy.OncePerTask:
                return action.HasPendingRuntimeChange();
            case TodoActionExecutionPolicy.OncePerNode:
            default:
                string key = BuildTodoActionExecutionKey(node);
                return string.IsNullOrWhiteSpace(key) || executedTodoActionKeys.Add(key);
        }
    }

    private string BuildTodoActionExecutionKey(ChatBeat node)
    {
        if (node == null)
            return string.Empty;

        string scenarioKey = currentScenario != null && !string.IsNullOrWhiteSpace(currentScenario.ScenarioId)
            ? currentScenario.ScenarioId
            : currentScenario != null ? currentScenario.GetInstanceID().ToString() : "no-scenario";
        string nodeKey = !string.IsNullOrWhiteSpace(node.NodeId)
            ? node.NodeId
            : CurrentBeatIndex.ToString();

        return scenarioKey + ":" + nodeKey;
    }

    private IEnumerator PlayBranchResponse(
        ChatBranch branch,
        ChatChoice choice,
        string targetNodeId,
        string playerEchoText = null,
        bool echoPlayerResponse = true)
    {
        isPlayingLines = true;
        SetPlaybackState(ChatScenarioPlaybackState.BranchResponse, currentNode, 0f, targetNodeId);

        if (echoPlayerChoice && echoPlayerResponse)
        {
            if (branch != null && branch.IsOrgChartSubmission)
            {
                yield return PlayLine(ChatLineSnapshot.OrgChartSubmission(), currentNode);
            }
            else if (branch != null && branch.IsTextAnswer && !string.IsNullOrWhiteSpace(playerEchoText))
            {
                yield return PlayLine(new ChatLineSnapshot(ChatSpeaker.Player, playerEchoText, 0f), currentNode);
            }
            else if (branch != null && branch.IsChoice && choice != null && !string.IsNullOrWhiteSpace(choice.Text))
            {
                yield return PlayLine(ChatLineSnapshot.FromChoice(choice, currentNode), currentNode);
            }
        }

        isPlayingLines = false;
        lineSequence = null;
        currentNode = ResolveNextNode(currentNode, targetNodeId);
        ClearPlaybackState();
        MarkChanged();

        if (currentNode == null)
        {
            NotifyPendingChoiceResponseCompleted();
            CompleteCurrentScenario();
            yield break;
        }

        if (advanceAfterChoiceResponse)
        {
            Advance();
        }
        else
        {
            NotifyPendingChoiceResponseCompleted();
        }
    }

    private void RepresentCurrentChoices()
    {
        if (currentNode == null || !currentNode.HasBranch || !currentNode.Branch.IsChoice)
            return;

        waitingForChoice = true;
        SetCurrentBranch(currentNode.Branch);
        SetCurrentChoices(currentNode.Branch.Choices);
    }

    private IEnumerator PlayLine(ChatLine line, ChatBeat ownerNode = null, bool skipDelay = false, bool allowSkipDelay = false)
    {
        if (line == null)
            yield break;

        bool showContactTyping = ShouldShowContactTyping(line, skipDelay);

        if (showContactTyping)
            BeginContactTyping(line, line.Delay);

        if (!skipDelay && line.Delay > 0f)
        {
            yield return WaitTracked(
                ChatScenarioPlaybackState.LineDelay,
                ownerNode,
                line.Delay,
                allowSkipDelay);
        }

        if (showContactTyping)
            EndContactTyping(line);

        EmitLine(line, ownerNode);
    }

    private static bool ShouldShowContactTyping(ChatLine line, bool skipDelay)
    {
        return line != null
            && !skipDelay
            && line.Delay > 0f
            && line.Speaker == ChatSpeaker.Contact
            && line.MessageKind != ChatMessageKind.Photo
            && (!string.IsNullOrWhiteSpace(line.Text) || line.HasAttachment);
    }

    private void BeginContactTyping(ChatLine line, float duration)
    {
        if (line == null)
            return;

        activeContactTypingLine = line;
        ContactTypingStarted?.Invoke(line, Mathf.Max(0f, duration));
    }

    private void EndContactTyping(ChatLine line = null)
    {
        ChatLine endedLine = activeContactTypingLine != null ? activeContactTypingLine : line;

        if (endedLine == null)
            return;

        activeContactTypingLine = null;
        ContactTypingEnded?.Invoke(endedLine);
    }

    private void EmitLine(ChatLine line, ChatBeat ownerNode = null)
    {
        if (!HasMessagePayload(line))
            return;

        ChatLineSnapshot snapshot = ChatLineSnapshot.From(line, ownerNode);
        transcript.Add(snapshot);
        transcriptEntries.Add(ChatTranscriptEntry.FromLine(snapshot));
        MarkChanged();

        lineReceived.Invoke(snapshot);
        LineReceived?.Invoke(snapshot);
    }

    private static bool HasMessagePayload(ChatLine line)
    {
        return line != null
            && (!string.IsNullOrWhiteSpace(line.Text)
                || line.HasAttachment
                || line.HasPictures
                || line.IsOrgChartSubmission);
    }

    private void EmitPlayerPictures(IReadOnlyList<Sprite> pictures)
    {
        var snapshot = new ChatPictureMessageSnapshot(ChatSpeaker.Player, pictures);
        transcriptEntries.Add(ChatTranscriptEntry.FromPictures(snapshot));
        MarkChanged();

        PlayerPicturesSent?.Invoke(snapshot.Pictures);
    }

    private void SetCurrentChoices(IReadOnlyList<ChatChoice> choices)
    {
        currentChoices.Clear();

        if (choices != null)
        {
            for (int i = 0; i < choices.Count; i++)
                currentChoices.Add(choices[i]);
        }

        MarkChanged();
        choicesPresented.Invoke(new ChatChoiceList(currentChoices));
        ChoicesPresented?.Invoke(currentChoices);
    }

    private void ClearCurrentChoices()
    {
        if (currentChoices.Count <= 0 && currentBranch == null)
            return;

        currentChoices.Clear();
        MarkChanged();
        choicesCleared.Invoke();
        ChoicesCleared?.Invoke();
    }

    private void SetCurrentBranch(ChatBranch branch)
    {
        currentBranch = branch;
        MarkChanged();
    }

    private void ClearCurrentBranch()
    {
        currentBranch = null;
        MarkChanged();
    }

    private void StopLineSequence()
    {
        waitingForNodeAction = false;
        nodeActionResumeRequested = false;

        if (lineSequence == null)
            return;

        StopCoroutine(lineSequence);
        lineSequence = null;
        isPlayingLines = false;
        isWaitingForSkippableLineDelay = false;
        skipCurrentLineDelayRequested = false;
        EndContactTyping();
        ClearPlaybackState();
        MarkChanged();
    }

    private IEnumerator WaitTracked(
        ChatScenarioPlaybackState state,
        ChatBeat node,
        float seconds,
        bool allowSkipDelay)
    {
        float remainingDelay = Mathf.Max(0f, seconds);
        SetPlaybackState(state, node, remainingDelay, string.Empty);
        isWaitingForSkippableLineDelay = allowSkipDelay;
        MarkChanged();

        while (remainingDelay > 0f
            && !debugAutoAdvanceEnabled
            && (!allowSkipDelay || !skipCurrentLineDelayRequested))
        {
            playbackRemainingSeconds = remainingDelay;
            remainingDelay -= Time.deltaTime;
            yield return null;
        }

        isWaitingForSkippableLineDelay = false;
        skipCurrentLineDelayRequested = false;
        ClearPlaybackState();
        MarkChanged();
    }

    private void SetPlaybackState(
        ChatScenarioPlaybackState state,
        ChatBeat node,
        float remainingSeconds,
        string targetNodeId)
    {
        playbackState = state;
        playbackNodeId = node != null ? node.NodeId : currentNode != null ? currentNode.NodeId : string.Empty;
        playbackTargetNodeId = targetNodeId ?? string.Empty;
        playbackRemainingSeconds = Mathf.Max(0f, remainingSeconds);
    }

    private void ClearPlaybackState()
    {
        playbackState = ChatScenarioPlaybackState.None;
        playbackNodeId = string.Empty;
        playbackTargetNodeId = string.Empty;
        playbackRemainingSeconds = 0f;
    }

    private void CacheConditionProvider()
    {
        conditionProvider = conditionProviderSource as IChatConditionProvider;

        if (conditionProvider == null)
            conditionProvider = GetComponent<IChatConditionProvider>();

        if (conditionProviderSource != null && conditionProvider == null)
            Debug.LogError($"{conditionProviderSource.name} must implement IChatConditionProvider.", conditionProviderSource);
    }

    private void EnsureConditionProvider()
    {
        if (conditionProvider != null)
            return;

        CacheConditionProvider();
    }

    private void MarkChanged()
    {
        revision++;
    }

    private void SetPendingBranchResponse(ChatBranch branch, ChatChoice choice, bool passed)
    {
        pendingResponseBranch = branch;
        pendingResponseChoice = choice;
        pendingResponsePassed = passed;
    }

    private void NotifyPendingChoiceResponseCompleted()
    {
        if (pendingResponseBranch == null && pendingResponseChoice == null)
            return;

        ChatBranch branch = pendingResponseBranch;
        ChatChoice choice = pendingResponseChoice;
        bool passed = pendingResponsePassed;
        pendingResponseBranch = null;
        pendingResponseChoice = null;
        pendingResponsePassed = false;
        if (choice != null)
            ChoiceResponseCompleted?.Invoke(choice, passed);

        if (branch != null)
            BranchResponseCompleted?.Invoke(branch, passed);
    }

    private void ClearPendingChoiceResponse()
    {
        pendingResponseBranch = null;
        pendingResponseChoice = null;
        pendingResponsePassed = false;
    }

    private bool PrepareRestoredProgress()
    {
        if (completed || currentNode == null)
            return false;

        if (currentNode.IsEndNode)
        {
            completed = true;
            currentNode = null;
            currentBranch = null;
            waitingForChoice = false;
            return false;
        }

        if (waitingForChoice)
            return false;

        if (IsCurrentNodeLineAlreadyInTranscript())
        {
            if (currentNode.HasBranch)
            {
                waitingForChoice = true;
                currentBranch = currentNode.Branch;
                return false;
            }

            currentNode = ResolveNextNode(currentNode, currentNode.DefaultNextNodeId);
            currentBranch = null;

            if (currentNode == null || currentNode.IsEndNode)
            {
                completed = true;
                currentNode = null;
                return false;
            }
        }

        return currentNode != null;
    }

    private IEnumerator ResumeAfterRestore(ChatScenarioPlaybackState restoredPlaybackState)
    {
        yield return null;

        ChatBeat restoredNode = currentNode;
        if (currentScenario == null || restoredNode == null || completed)
        {
            FinishRestoredPlayback();
            yield break;
        }

        switch (restoredPlaybackState)
        {
            case ChatScenarioPlaybackState.LineDelay:
                ChatLine restoredLine = restoredNode.Line;
                float restoredLineDelay = playbackRemainingSeconds;
                bool restoreContactTyping =
                    ShouldShowContactTyping(restoredLine, false);
                if (restoreContactTyping)
                    BeginContactTyping(restoredLine, restoredLineDelay);

                yield return WaitTracked(
                    ChatScenarioPlaybackState.LineDelay,
                    restoredNode,
                    restoredLineDelay,
                    true);

                if (restoreContactTyping)
                    EndContactTyping(restoredLine);

                EmitLine(restoredLine, restoredNode);
                yield return ContinueAfterRestoredLine(restoredNode, false, false);
                yield break;

            case ChatScenarioPlaybackState.TodoActionDelay:
                yield return WaitTracked(
                    ChatScenarioPlaybackState.TodoActionDelay,
                    restoredNode,
                    playbackRemainingSeconds,
                    false);
                ExecuteTodoActionDirect(restoredNode);
                yield return ContinueAfterRestoredLine(restoredNode, true, false);
                yield break;

            case ChatScenarioPlaybackState.NodeActionDelay:
                yield return ExecuteNodeActionAfterLine(restoredNode, true);
                yield return ContinueAfterRestoredLine(restoredNode, true, true);
                yield break;

            case ChatScenarioPlaybackState.BranchDelay:
                yield return WaitTracked(
                    ChatScenarioPlaybackState.BranchDelay,
                    restoredNode,
                    playbackRemainingSeconds,
                    false);
                PresentBranch(restoredNode);
                yield break;

            case ChatScenarioPlaybackState.EndActionDelay:
                yield return WaitTracked(
                    ChatScenarioPlaybackState.EndActionDelay,
                    restoredNode,
                    playbackRemainingSeconds,
                    false);
                currentNode = null;
                ExecuteEndNode(restoredNode.EndNode);
                CompleteCurrentScenario(restoredNode.EndNode);
                FinishRestoredPlayback();
                yield break;

            case ChatScenarioPlaybackState.BranchResponse:
                string targetNodeId = playbackTargetNodeId;
                currentNode = ResolveNextNode(restoredNode, targetNodeId);
                NotifyPendingChoiceResponseCompleted();
                FinishRestoredPlayback();
                Advance();
                yield break;

            default:
                FinishRestoredPlayback();
                Advance();
                yield break;
        }
    }

    private IEnumerator ContinueAfterRestoredLine(
        ChatBeat node,
        bool skipTodoAction,
        bool skipNodeAction)
    {
        if (node == null)
        {
            FinishRestoredPlayback();
            yield break;
        }

        if (!skipTodoAction && !node.IsMonologueNode)
            yield return ExecuteTodoActionAfterLine(node);

        if (!skipNodeAction && !node.IsMonologueNode)
            yield return ExecuteNodeActionAfterLine(node, false);

        if (node.HasBranch)
        {
            if (node.Branch.Delay > 0f)
            {
                yield return WaitTracked(
                    ChatScenarioPlaybackState.BranchDelay,
                    node,
                    node.Branch.Delay,
                    false);
            }

            PresentBranch(node);
            yield break;
        }

        currentNode = ResolveNextNode(node, node.DefaultNextNodeId);
        MarkChanged();
        FinishRestoredPlayback();
        Advance();
    }

    private void PresentBranch(ChatBeat node)
    {
        if (node == null || !node.HasBranch)
        {
            FinishRestoredPlayback();
            return;
        }

        waitingForChoice = true;
        SetCurrentBranch(node.Branch);
        SetCurrentChoices(node.Branch.IsChoice ? node.Branch.Choices : Array.Empty<ChatChoice>());
        NotifyPendingChoiceResponseCompleted();
        FinishRestoredPlayback();
    }

    private void ExecuteTodoActionDirect(ChatBeat node)
    {
        TodoNodeAction action = node != null ? node.TodoAction : null;
        if (action != null && action.HasAction)
            action.Execute();
    }

    private void FinishRestoredPlayback()
    {
        isPlayingLines = false;
        lineSequence = null;
        ClearPlaybackState();
        MarkChanged();
    }

    private bool IsCurrentNodeLineAlreadyInTranscript()
    {
        if (currentNode == null || currentNode.Line == null || transcript.Count <= 0)
            return false;

        ChatLineSnapshot latest = transcript[transcript.Count - 1];
        ChatLine line = currentNode.Line;
        return latest != null
            && latest.Speaker == line.Speaker
            && latest.MessageKind == line.MessageKind
            && IsSameAuthoredLine(latest, line, currentNode)
            && latest.AttachmentFileNode == line.AttachmentFileNode
            && latest.AttachmentProgram == line.AttachmentProgram
            && latest.PictureCount == line.PictureCount
            && latest.IsOrgChartSubmission == line.IsOrgChartSubmission;
    }

    private IEnumerator PlayMonologue(ChatBeat node)
    {
        if (node == null || node.Line == null)
            yield break;

        StoryMonologuePresenter presenter = StoryMonologuePresenter.Instance != null
            ? StoryMonologuePresenter.Instance
            : FindFirstObjectByType<StoryMonologuePresenter>(FindObjectsInactive.Include);

        if (presenter == null)
        {
            Debug.LogWarning("Chat monologue could not find a StoryMonologuePresenter.", this);
            yield break;
        }

        presenter.Show(node.Line.Text, node.MonologueVisibleSeconds);

        // A monologue is presented outside the chat window. Keep the current chat UI
        // untouched until that presentation has fully faded out, then continue to the
        // next chat node.
        while (presenter != null && presenter.IsDisplaying)
            yield return null;
    }

    private static bool IsSameAuthoredLine(ChatLineSnapshot snapshot, ChatLine line, ChatBeat ownerNode)
    {
        if (snapshot == null || line == null)
            return false;

        string ownerNodeId = ownerNode != null ? ownerNode.NodeId : string.Empty;
        if (!string.IsNullOrWhiteSpace(snapshot.SourceNodeId) && !string.IsNullOrWhiteSpace(ownerNodeId))
        {
            return string.Equals(snapshot.SourceNodeId, ownerNodeId, StringComparison.Ordinal);
        }

        if (!string.IsNullOrWhiteSpace(snapshot.LocalizationKey)
            && !string.IsNullOrWhiteSpace(line.LocalizationKey))
        {
            return string.Equals(snapshot.LocalizationKey, line.LocalizationKey, StringComparison.Ordinal);
        }

        return string.Equals(snapshot.SourceText, line.SourceText, StringComparison.Ordinal);
    }

    private static ChatLineSaveSnapshot ExportLineSnapshot(ChatLineSnapshot line)
    {
        return new ChatLineSaveSnapshot
        {
            speaker = line.Speaker,
            messageKind = line.MessageKind,
            sourceNodeId = line.SourceNodeId ?? string.Empty,
            text = line.SourceText ?? string.Empty,
            localizationKey = line.LocalizationKey ?? string.Empty,
            delay = line.Delay,
            attachmentProgramSaveId = line.AttachmentProgram != null ? line.AttachmentProgram.SaveId : string.Empty,
            isOrgChartSubmission = line.IsOrgChartSubmission
        };
    }

    private ChatLineSnapshot ImportLineSnapshot(ChatLineSaveSnapshot snapshot)
    {
        if (snapshot == null)
            return null;

        OSProgramDefinition attachmentProgram = !string.IsNullOrWhiteSpace(snapshot.attachmentProgramSaveId)
            ? OSProgramDefinition.FindBySaveId(snapshot.attachmentProgramSaveId)
            : null;
        OSFileNodeSO attachmentFileNode = ResolveSnapshotAttachmentFileNode(snapshot);
        IReadOnlyList<Sprite> pictures = ResolveSnapshotPictures(snapshot);

        return new ChatLineSnapshot(
            snapshot.speaker,
            snapshot.text,
            Mathf.Max(0f, snapshot.delay),
            attachmentFileNode,
            attachmentProgram,
            snapshot.isOrgChartSubmission,
            snapshot.messageKind,
            pictures,
            snapshot.sourceNodeId,
            snapshot.localizationKey);
    }

    private OSFileNodeSO ResolveSnapshotAttachmentFileNode(ChatLineSaveSnapshot snapshot)
    {
        if (snapshot == null
            || currentScenario == null
            || string.IsNullOrWhiteSpace(snapshot.sourceNodeId))
        {
            return null;
        }

        ChatBeat sourceNode = currentScenario.GetNode(snapshot.sourceNodeId);
        ChatLine sourceLine = sourceNode != null ? sourceNode.Line : null;
        return sourceLine != null ? sourceLine.AttachmentFileNode : null;
    }

    private IReadOnlyList<Sprite> ResolveSnapshotPictures(ChatLineSaveSnapshot snapshot)
    {
        if (snapshot == null
            || snapshot.messageKind != ChatMessageKind.Photo
            || currentScenario == null
            || string.IsNullOrWhiteSpace(snapshot.sourceNodeId))
        {
            return Array.Empty<Sprite>();
        }

        ChatBeat sourceNode = currentScenario.GetNode(snapshot.sourceNodeId);
        ChatLine sourceLine = sourceNode != null ? sourceNode.Line : null;
        return sourceLine != null ? sourceLine.Pictures : Array.Empty<Sprite>();
    }

    private static string ResolveScenarioSaveId(ChatScenarioSO scenario)
    {
        if (scenario == null)
            return string.Empty;

        return !string.IsNullOrWhiteSpace(scenario.ScenarioId) ? scenario.ScenarioId.Trim() : scenario.name;
    }

    private static ChatScenarioSO FindScenarioBySaveId(string scenarioId)
    {
        if (string.IsNullOrWhiteSpace(scenarioId))
            return null;

        string normalized = scenarioId.Trim().ToLowerInvariant();
        ChatScenarioSO[] scenarios = Resources.FindObjectsOfTypeAll<ChatScenarioSO>();
        for (int i = 0; i < scenarios.Length; i++)
        {
            ChatScenarioSO scenario = scenarios[i];
            if (scenario == null)
                continue;

            string saveId = ResolveScenarioSaveId(scenario);
            if (string.Equals(saveId.Trim().ToLowerInvariant(), normalized, StringComparison.Ordinal))
                return scenario;
        }

        return null;
    }

    private string ResolveEndNodeId(ChatEndNode target)
    {
        if (currentScenario == null || target == null)
            return string.Empty;

        IReadOnlyList<ChatBeat> beats = currentScenario.Beats;
        for (int i = 0; i < beats.Count; i++)
        {
            ChatBeat beat = beats[i];
            if (beat != null && beat.IsEndNode && beat.EndNode == target)
                return beat.NodeId;
        }

        return string.Empty;
    }

    private ChatEndNode FindEndNode(string nodeId)
    {
        ChatBeat node = currentScenario != null && !string.IsNullOrWhiteSpace(nodeId)
            ? currentScenario.GetNode(nodeId)
            : null;

        return node != null && node.IsEndNode ? node.EndNode : null;
    }
}

public class ChatLineSnapshot : ChatLine
{
    private readonly ChatSpeaker snapshotSpeaker;
    private readonly string snapshotSourceText;
    private readonly string snapshotLocalizationKey;
    private readonly float snapshotDelay;
    private readonly OSFileNodeSO snapshotAttachmentFileNode;
    private readonly OSProgramDefinition snapshotAttachmentProgram;
    private readonly bool snapshotIsOrgChartSubmission;
    private readonly ChatMessageKind snapshotMessageKind;
    private readonly List<Sprite> snapshotPictures = new List<Sprite>();
    private readonly string snapshotSourceNodeId;

    public ChatLineSnapshot(ChatSpeaker speaker, string text, float delay)
        : this(speaker, text, delay, null, null, false)
    {
    }

    public ChatLineSnapshot(
        ChatSpeaker speaker,
        string text,
        float delay,
        OSFileNodeSO attachmentFileNode,
        OSProgramDefinition attachmentProgram,
        bool isOrgChartSubmission = false,
        ChatMessageKind messageKind = ChatMessageKind.Text,
        IReadOnlyList<Sprite> pictures = null,
        string sourceNodeId = null,
        string localizationKey = null)
    {
        snapshotSpeaker = speaker;
        snapshotSourceText = text ?? string.Empty;
        snapshotLocalizationKey = localizationKey ?? string.Empty;
        snapshotDelay = delay;
        snapshotAttachmentFileNode = attachmentFileNode;
        snapshotAttachmentProgram = attachmentProgram;
        snapshotIsOrgChartSubmission = isOrgChartSubmission;
        snapshotMessageKind = messageKind;
        snapshotSourceNodeId = sourceNodeId ?? string.Empty;

        if (pictures != null)
        {
            for (int i = 0; i < pictures.Count; i++)
            {
                if (pictures[i] != null)
                    snapshotPictures.Add(pictures[i]);
            }
        }
    }

    public override ChatMessageKind MessageKind => snapshotMessageKind;
    public override ChatSpeaker Speaker => snapshotSpeaker;
    public override string SourceText => snapshotSourceText;
    public override string LocalizationKey => snapshotLocalizationKey;
    public override string Text => string.IsNullOrWhiteSpace(SourceText)
        ? string.Empty
        : ChatTextResolver.Resolve(LocalizationKey, SourceText);
    public override float Delay => snapshotDelay;
    public override Sprite Picture => snapshotPictures.Count > 0 ? snapshotPictures[0] : null;
    public override IReadOnlyList<Sprite> Pictures => snapshotPictures;
    public override OSFileNodeSO AttachmentFileNode => snapshotAttachmentFileNode;
    public override OSProgramDefinition AttachmentProgram => snapshotAttachmentProgram;
    public override bool IsOrgChartSubmission => snapshotIsOrgChartSubmission;
    public string SourceNodeId => snapshotSourceNodeId;

    public static ChatLineSnapshot From(ChatLine line)
    {
        return From(line, null);
    }

    public static ChatLineSnapshot From(ChatLine line, ChatBeat ownerNode)
    {
        return new ChatLineSnapshot(
            line.Speaker,
            line.SourceText,
            line.Delay,
            line.AttachmentFileNode,
            line.AttachmentProgram,
            line.IsOrgChartSubmission,
            line.MessageKind,
            line.Pictures,
            ownerNode != null ? ownerNode.NodeId : string.Empty,
            line.LocalizationKey);
    }

    public static ChatLineSnapshot FromChoice(ChatChoice choice, ChatBeat ownerNode = null)
    {
        if (choice == null)
            return null;

        return new ChatLineSnapshot(
            ChatSpeaker.Player,
            choice.SourceText,
            0f,
            null,
            null,
            false,
            ChatMessageKind.Text,
            null,
            string.Empty,
            choice.LocalizationKey);
    }

    public static ChatLineSnapshot OrgChartSubmission()
    {
        return new ChatLineSnapshot(
            ChatSpeaker.Player,
            string.Empty,
            0f,
            null,
            null,
            true);
    }
}

public class ChatPictureMessageSnapshot
{
    private readonly List<Sprite> pictures = new List<Sprite>();

    public ChatSpeaker Speaker { get; }
    public IReadOnlyList<Sprite> Pictures => pictures;

    public ChatPictureMessageSnapshot(ChatSpeaker speaker, IReadOnlyList<Sprite> source)
    {
        Speaker = speaker;

        if (source == null)
            return;

        for (int i = 0; i < source.Count; i++)
        {
            if (source[i] != null)
                pictures.Add(source[i]);
        }
    }
}

public class ChatTranscriptEntry
{
    private ChatTranscriptEntry(ChatLineSnapshot line, ChatPictureMessageSnapshot pictures)
    {
        Line = line;
        Pictures = pictures;
    }

    public ChatLineSnapshot Line { get; }
    public ChatPictureMessageSnapshot Pictures { get; }
    public bool IsPictures => Pictures != null;

    public static ChatTranscriptEntry FromLine(ChatLineSnapshot line)
    {
        return new ChatTranscriptEntry(line, null);
    }

    public static ChatTranscriptEntry FromPictures(ChatPictureMessageSnapshot pictures)
    {
        return new ChatTranscriptEntry(null, pictures);
    }
}

[Serializable]
public class ChatScenarioEvent : UnityEvent<ChatScenarioSO>
{
}

[Serializable]
public class ChatLineEvent : UnityEvent<ChatLine>
{
}

[Serializable]
public class ChatChoiceEvent : UnityEvent<ChatChoice>
{
}

[Serializable]
public class ChatChoicesEvent : UnityEvent<ChatChoiceList>
{
}

[Serializable]
public class ChatChoiceList
{
    [SerializeField] private List<ChatChoice> choices = new List<ChatChoice>();

    public IReadOnlyList<ChatChoice> Choices => choices;

    public ChatChoiceList()
    {
    }

    public ChatChoiceList(IReadOnlyList<ChatChoice> choices)
    {
        this.choices.Clear();

        for (int i = 0; i < choices.Count; i++)
            this.choices.Add(choices[i]);
    }
}
