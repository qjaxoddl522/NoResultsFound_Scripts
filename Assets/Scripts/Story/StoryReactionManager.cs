using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using StarterAssets;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class StoryReactionManager : MonoBehaviour
{
    private sealed class MatchedRule
    {
        public StoryTriggerBoardProfileSO Profile;
        public StoryTriggerBoardNode RuleNode;
        public int ProfileIndex;
        public int RuleIndex;
    }

    [SerializeField] private List<StoryTriggerBoardProfileSO> profiles = new List<StoryTriggerBoardProfileSO>();
    [SerializeField] private bool subscribeToGlobalEvents = true;
    [SerializeField] private bool logExecution;
    [SerializeField, Min(1)] private int maxLogEntries = 80;

    [Header("Ending Transition")]
    [SerializeField, Min(0f)] private float endingFadeOutDuration = 1f;
    [SerializeField] private Color endingFadeColor = Color.black;

    private StoryFlagStore flagStore;
    private StoryMonologuePresenter monologuePresenter;
    private PackageManager packageManager;
    private DeliveryController deliveryController;
    private VisitorController visitorController;
    private BoardPresentationController boardPresentationController;
    private RoomDayTimeController timeController;

    private readonly Dictionary<string, int> runCounts = new Dictionary<string, int>(StringComparer.Ordinal);
    private readonly Dictionary<string, float> lastRunTimes = new Dictionary<string, float>(StringComparer.Ordinal);
    private readonly HashSet<string> runningRuleKeys = new HashSet<string>(StringComparer.Ordinal);
    private readonly List<StoryReactionLogEntry> recentLogs = new List<StoryReactionLogEntry>();
    private readonly List<MatchedRule> matchedRules = new List<MatchedRule>();
    private bool endingSceneTransitionStarted;
    private CancellationTokenSource actionChainLifetime;

    public static StoryReactionManager Instance { get; private set; }
    public IReadOnlyList<StoryReactionLogEntry> RecentLogs => recentLogs;

    private void Awake()
    {
        if (Instance != null && Instance != this)
            Debug.LogWarning("Multiple StoryReactionManager instances exist. The latest instance will be used.", this);

        Instance = this;
        ResolveReferences();

        if (timeController != null)
            StoryEventBus.RegisterTimeContext(timeController);
    }

    private void OnEnable()
    {
        ResolveReferences();

        if (timeController != null)
            StoryEventBus.RegisterTimeContext(timeController);

        if (subscribeToGlobalEvents)
            StoryEventBus.Raised += HandleStoryEvent;
    }

    private void OnDisable()
    {
        if (subscribeToGlobalEvents)
            StoryEventBus.Raised -= HandleStoryEvent;

        if (timeController != null)
            StoryEventBus.UnregisterTimeContext(timeController);

        // 컴포넌트만 꺼질 때는 계속하고, 오브젝트 비활성화 때 체인을 중단한다.
        if (!gameObject.activeInHierarchy)
            CancelActionChains();
    }

    private void OnDestroy()
    {
        CancelActionChains();
        if (Instance == this)
            Instance = null;
    }

    public void HandleStoryEvent(StoryEvent storyEvent)
    {
        if (!gameObject.activeInHierarchy)
            return;

        ResolveReferences();
        CollectMatchedRules(storyEvent);

        for (int i = 0; i < matchedRules.Count; i++)
        {
            MatchedRule match = matchedRules[i];
            if (CanRun(match, storyEvent))
            {
                actionChainLifetime ??= CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
                ExecuteRuleAsync(match, storyEvent, actionChainLifetime).Forget();
            }
        }
    }

    private void CancelActionChains()
    {
        CancellationTokenSource previous = actionChainLifetime;
        actionChainLifetime = null;
        if (previous == null)
            return;

        previous.Cancel();
        previous.Dispose();
        runningRuleKeys.Clear();
    }

    public void ClearSessionState()
    {
        runCounts.Clear();
        lastRunTimes.Clear();
        runningRuleKeys.Clear();
        recentLogs.Clear();
    }

    public StoryReactionManagerSnapshot ExportSnapshot()
    {
        StoryReactionManagerSnapshot snapshot = new StoryReactionManagerSnapshot();

        foreach (KeyValuePair<string, int> pair in runCounts)
        {
            if (string.IsNullOrWhiteSpace(pair.Key))
                continue;

            snapshot.runCounts.Add(new StoryReactionRunCountSnapshot
            {
                key = pair.Key,
                count = pair.Value
            });
        }

        float now = Time.unscaledTime;
        foreach (KeyValuePair<string, float> pair in lastRunTimes)
        {
            if (string.IsNullOrWhiteSpace(pair.Key))
                continue;

            snapshot.cooldowns.Add(new StoryReactionCooldownSnapshot
            {
                key = pair.Key,
                elapsedSinceLastRun = Mathf.Max(0f, now - pair.Value)
            });
        }

        for (int i = 0; i < recentLogs.Count; i++)
        {
            StoryReactionLogEntry entry = recentLogs[i];
            snapshot.recentLogs.Add(new StoryReactionLogSnapshot
            {
                time = entry.Time,
                eventName = entry.EventName,
                subjectKey = entry.SubjectKey,
                graphName = entry.GraphName,
                ruleName = entry.RuleName,
                message = entry.Message
            });
        }

        return snapshot;
    }

    public void ImportSnapshot(StoryReactionManagerSnapshot snapshot)
    {
        ClearSessionState();

        if (snapshot == null)
            return;

        if (snapshot.runCounts != null)
        {
            for (int i = 0; i < snapshot.runCounts.Count; i++)
            {
                StoryReactionRunCountSnapshot countSnapshot = snapshot.runCounts[i];
                if (countSnapshot == null || string.IsNullOrWhiteSpace(countSnapshot.key))
                    continue;

                runCounts[countSnapshot.key] = Mathf.Max(0, countSnapshot.count);
            }
        }

        float now = Time.unscaledTime;
        if (snapshot.cooldowns != null)
        {
            for (int i = 0; i < snapshot.cooldowns.Count; i++)
            {
                StoryReactionCooldownSnapshot cooldownSnapshot = snapshot.cooldowns[i];
                if (cooldownSnapshot == null || string.IsNullOrWhiteSpace(cooldownSnapshot.key))
                    continue;

                float elapsed = Mathf.Max(0f, cooldownSnapshot.elapsedSinceLastRun);
                lastRunTimes[cooldownSnapshot.key] = now - elapsed;
            }
        }

        if (snapshot.recentLogs != null)
        {
            int maxEntries = Mathf.Max(1, maxLogEntries);
            for (int i = 0; i < snapshot.recentLogs.Count && recentLogs.Count < maxEntries; i++)
            {
                StoryReactionLogSnapshot logSnapshot = snapshot.recentLogs[i];
                if (logSnapshot == null)
                    continue;

                recentLogs.Add(new StoryReactionLogEntry(
                    logSnapshot.time,
                    logSnapshot.eventName,
                    logSnapshot.subjectKey,
                    logSnapshot.graphName,
                    logSnapshot.ruleName,
                    logSnapshot.message));
            }
        }
    }

    private void CollectMatchedRules(StoryEvent storyEvent)
    {
        matchedRules.Clear();

        for (int profileIndex = 0; profileIndex < profiles.Count; profileIndex++)
        {
            StoryTriggerBoardProfileSO profile = profiles[profileIndex];
            if (profile == null || !profile.HasBoardData)
                continue;

            CollectProfileMatchedRules(profile, profileIndex, storyEvent);
        }

        matchedRules.Sort(CompareMatchedRules);
    }

    private void CollectProfileMatchedRules(
        StoryTriggerBoardProfileSO profile,
        int profileIndex,
        StoryEvent storyEvent)
    {
        IReadOnlyList<StoryTriggerBoardNode> nodes = profile.Nodes;
        for (int nodeIndex = 0; nodeIndex < nodes.Count; nodeIndex++)
        {
            StoryTriggerBoardNode triggerNode = nodes[nodeIndex];
            if (triggerNode == null
                || triggerNode.Kind != StoryTriggerBoardNodeKind.Trigger
                || !triggerNode.MatchesEvent(storyEvent))
            {
                continue;
            }

            foreach (StoryTriggerBoardEdge edge in profile.GetOutgoingEdges(triggerNode.NodeId))
            {
                if (edge == null || edge.Kind != StoryTriggerBoardEdgeKind.TriggerToRule)
                    continue;

                StoryTriggerBoardNode ruleNode = profile.FindNode(edge.ToNodeId);
                if (ruleNode == null
                    || ruleNode.Kind != StoryTriggerBoardNodeKind.Rule
                    || !ruleNode.MatchesSubject(storyEvent)
                    || !AreProfileConditionsMet(profile, ruleNode, storyEvent))
                {
                    continue;
                }

                matchedRules.Add(new MatchedRule
                {
                    Profile = profile,
                    RuleNode = ruleNode,
                    ProfileIndex = profileIndex,
                    RuleIndex = nodeIndex
                });
            }
        }
    }

    private bool AreProfileConditionsMet(
        StoryTriggerBoardProfileSO profile,
        StoryTriggerBoardNode ruleNode,
        StoryEvent storyEvent)
    {
        foreach (StoryTriggerBoardEdge edge in profile.GetOutgoingEdges(ruleNode.NodeId))
        {
            if (edge == null || edge.Kind != StoryTriggerBoardEdgeKind.RuleToCondition)
                continue;

            StoryTriggerBoardNode conditionNode = profile.FindNode(edge.ToNodeId);
            if (conditionNode == null || conditionNode.Kind != StoryTriggerBoardNodeKind.Condition)
                continue;

            StoryCondition condition = conditionNode.Condition;
            if (condition != null && !condition.IsMet(storyEvent, flagStore))
                return false;
        }

        return true;
    }

    private static int CompareMatchedRules(MatchedRule left, MatchedRule right)
    {
        int priorityCompare = GetPriority(right).CompareTo(GetPriority(left));
        if (priorityCompare != 0)
            return priorityCompare;

        int profileCompare = left.ProfileIndex.CompareTo(right.ProfileIndex);
        return profileCompare != 0 ? profileCompare : left.RuleIndex.CompareTo(right.RuleIndex);
    }

    private bool CanRun(MatchedRule match, StoryEvent storyEvent)
    {
        string ruleKey = BuildRuleKey(match);
        if (runningRuleKeys.Contains(ruleKey))
        {
            AddLog(storyEvent, match, "Skipped: already running");
            return false;
        }

        string repeatKey = BuildRepeatKey(match, storyEvent);
        int runCount = runCounts.TryGetValue(repeatKey, out int existingCount) ? existingCount : 0;

        switch (GetRepeatPolicy(match))
        {
            case StoryReactionRepeatPolicy.Once:
                if (runCount > 0)
                    return Skip(storyEvent, match, "Skipped: once");
                break;

            case StoryReactionRepeatPolicy.OncePerDay:
                if (runCount > 0)
                    return Skip(storyEvent, match, "Skipped: once per day");
                break;

            case StoryReactionRepeatPolicy.MaxCount:
                if (runCount >= GetMaxCount(match))
                    return Skip(storyEvent, match, "Skipped: max count");
                break;

            case StoryReactionRepeatPolicy.Cooldown:
                if (lastRunTimes.TryGetValue(repeatKey, out float lastRunTime)
                    && Time.unscaledTime - lastRunTime < GetCooldownSeconds(match))
                {
                    return Skip(storyEvent, match, "Skipped: cooldown");
                }
                break;
        }

        return true;
    }

    private bool Skip(StoryEvent storyEvent, MatchedRule match, string message)
    {
        AddLog(storyEvent, match, message);
        return false;
    }

    private async UniTask ExecuteRuleAsync(
        MatchedRule match,
        StoryEvent storyEvent,
        CancellationTokenSource lifetime)
    {
        CancellationToken cancellationToken = lifetime.Token;
        cancellationToken.ThrowIfCancellationRequested();
        string ruleKey = BuildRuleKey(match);
        string repeatKey = BuildRepeatKey(match, storyEvent);

        runningRuleKeys.Add(ruleKey);
        runCounts[repeatKey] = runCounts.TryGetValue(repeatKey, out int count) ? count + 1 : 1;
        lastRunTimes[repeatKey] = Time.unscaledTime;
        AddLog(storyEvent, match, "Started");

        try
        {
            bool succeeded = await ExecuteProfileRuleAsync(match, storyEvent, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            AddLog(storyEvent, match, succeeded ? "Completed" : "Failed");
        }
        finally
        {
            // 재활성화 후 시작한 새 규칙의 잠금을 이전 작업이 해제하지 않도록 한다.
            if (ReferenceEquals(actionChainLifetime, lifetime))
                runningRuleKeys.Remove(ruleKey);
        }
    }

    private async UniTask<bool> ExecuteProfileRuleAsync(
        MatchedRule match,
        StoryEvent storyEvent,
        CancellationToken cancellationToken)
    {
        List<StoryTriggerBoardNode> firstActionNodes = GetFirstActionNodes(match.Profile, match.RuleNode);
        if (firstActionNodes.Count <= 0)
            return true;

        // 단일 체인은 합류용 배열과 작업을 생성하지 않는다.
        if (firstActionNodes.Count == 1)
            return await ExecuteProfileActionChainAsync(match.Profile, firstActionNodes[0], storyEvent, cancellationToken);

        var chains = new UniTask<bool>[firstActionNodes.Count];
        for (int i = 0; i < firstActionNodes.Count; i++)
        {
            chains[i] = ExecuteProfileActionChainAsync(
                match.Profile,
                firstActionNodes[i],
                storyEvent,
                cancellationToken);
        }

        bool[] results = await UniTask.WhenAll(chains);
        foreach (bool succeeded in results)
        {
            if (!succeeded)
                return false;
        }
        return true;
    }

    private async UniTask<bool> ExecuteProfileActionChainAsync(
        StoryTriggerBoardProfileSO profile,
        StoryTriggerBoardNode firstActionNode,
        StoryEvent storyEvent,
        CancellationToken cancellationToken)
    {
        StoryTriggerBoardNode current = firstActionNode;
        HashSet<string> visited = new HashSet<string>(StringComparer.Ordinal);

        try
        {
            while (current != null && visited.Add(current.NodeId))
            {
                cancellationToken.ThrowIfCancellationRequested();
                StoryAction action = current.Action;
                if (action != null)
                {
                    if (action.DelayBefore > 0f)
                        await UniTask.Delay(TimeSpan.FromSeconds(action.DelayBefore),
                            delayTiming: PlayerLoopTiming.LastUpdate, cancellationToken: cancellationToken);

                    await ExecuteActionAsync(action, storyEvent, cancellationToken);
                }

                current = GetNextActionNode(profile, current);
            }
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            // 오류를 기록하고 결과로 전달하여 다른 체인이 끝날 때까지 합류를 유지한다.
            Debug.LogException(exception, this);
            return false;
        }
    }

    private async UniTask ExecuteActionAsync(
        StoryAction action,
        StoryEvent storyEvent,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        switch (action.Kind)
        {
            case StoryActionKind.ShowMonologue:
                ResolveMonologuePresenter();
                if (monologuePresenter != null)
                    monologuePresenter.Show(action.MonologueText, action.MonologueVisibleSeconds);
                else
                    Debug.LogWarning("StoryReactionManager could not find a StoryMonologuePresenter.", this);
                break;

            case StoryActionKind.SpawnPackage:
                ResolvePackageManager();
                if (packageManager != null)
                    packageManager.Spawn(action.Package, action.SpawnPointId, this);
                else
                    Debug.LogWarning("StoryReactionManager could not find a PackageManager.", this);
                break;

            case StoryActionKind.SetFlag:
                ResolveFlagStore();
                if (flagStore != null)
                    flagStore.SetFlag(action.Flag, action.FlagValue);
                else
                    Debug.LogWarning("StoryReactionManager could not find a StoryFlagStore.", this);
                break;

            case StoryActionKind.RaiseStoryEvent:
                if (action.HasExplicitStoryEventId)
                    StoryEventBus.Raise(action.StoryEventId, action.SubjectKey, this);
                else if (action.StoryEvent != null)
                    StoryEventBus.Raise(action.StoryEvent, action.SubjectKey, this);
                break;

            case StoryActionKind.ShowAlert:
                ShowAlert(action);
                break;

            case StoryActionKind.Delay:
                if (action.DelaySeconds > 0f)
                    await UniTask.Delay(TimeSpan.FromSeconds(action.DelaySeconds),
                        delayTiming: PlayerLoopTiming.LastUpdate, cancellationToken: cancellationToken);
                break;

            case StoryActionKind.StartChatScenario:
                ChatScenarioStartBus.RequestStart(action.ChatScenario);
                break;

            case StoryActionKind.StartDelivery:
                StartDelivery(action);
                break;

            case StoryActionKind.StartVisitor:
                StartVisitor(action);
                break;

            case StoryActionKind.UnlockBoardReorganization:
                UnlockBoardReorganization();
                break;

            case StoryActionKind.TriggerEnding:
                switch (action.EndingSignalId)
                {
                    case StoryEndingActionIds.EndingTestScene:
                        if (Application.CanStreamedLevelBeLoaded(
                                StoryEndingActionIds.EndingTestSceneName))
                        {
                            // 엔딩 연출 본체는 기존 코루틴으로 두고 체인의 완료 대기에만 연결한다.
                            await TransitionToEndingScene(StoryEndingActionIds.EndingTestSceneName)
                                .ToUniTask(PlayerLoopTiming.LastUpdate, cancellationToken);
                        }
                        else
                        {
                            Debug.LogWarning(
                                $"StoryReactionManager could not load scene " +
                                $"'{StoryEndingActionIds.EndingTestSceneName}'.",
                                this);
                        }
                        break;

                    case StoryEndingActionIds.EndingChoiceScene:
                        if (Application.CanStreamedLevelBeLoaded(
                                StoryEndingActionIds.EndingChoiceSceneName))
                        {
                            await TransitionToEndingScene(StoryEndingActionIds.EndingChoiceSceneName)
                                .ToUniTask(PlayerLoopTiming.LastUpdate, cancellationToken);
                        }
                        else
                        {
                            Debug.LogWarning(
                                $"StoryReactionManager could not load scene " +
                                $"'{StoryEndingActionIds.EndingChoiceSceneName}'.",
                                this);
                        }
                        break;

                    case StoryEndingActionIds.DebugLog:
                        Debug.Log(
                            string.IsNullOrWhiteSpace(action.EndingLogMessage)
                                ? "[Story Ending Test] 로그 테스트 엔딩이 실행되었습니다."
                                : action.EndingLogMessage,
                            this);
                        break;

                    default:
                        Debug.LogWarning(
                            "StoryReactionManager cannot trigger an ending without an ending selection.",
                            this);
                        break;
                }
                break;
        }
    }

    private IEnumerator TransitionToEndingScene(string sceneName)
    {
        if (endingSceneTransitionStarted)
            yield break;

        endingSceneTransitionStarted = true;

        // FinalMotive already owns a fullscreen input shield and a live report
        // handoff. Move that report to the persistent canvas and load the choice
        // scene immediately; no black fade is used for this specific transition.
        if (EndingChoiceReportHandoff.HasPending)
        {
            BlockInputForEndingTransition();
            EndingChoiceReportHandoff.PromotePendingForSceneLoad();
            SceneManager.LoadScene(sceneName);
            yield break;
        }

        CanvasGroup fadeGroup = CreateEndingFadeOverlay();
        BlockInputForEndingTransition();

        float duration = Mathf.Max(0f, endingFadeOutDuration);
        if (duration <= 0f)
        {
            fadeGroup.alpha = 1f;
        }
        else
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                fadeGroup.alpha = Mathf.Clamp01(elapsed / duration);
                yield return null;
            }

            fadeGroup.alpha = 1f;
        }

        // The report is moved only after the transition is fully opaque, so the
        // temporary persistent canvas can never flash during the visible fade.
        EndingChoiceReportHandoff.PromotePendingForSceneLoad();
        SceneManager.LoadScene(sceneName);
    }

    private CanvasGroup CreateEndingFadeOverlay()
    {
        GameObject overlay = new GameObject(
            "EndingSceneFadeOverlay",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasGroup),
            typeof(GraphicRaycaster));

        Canvas canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = short.MaxValue;
        FixedAspectRatioRuntime.ConfigureOverlayCanvas(canvas);

        CanvasGroup group = overlay.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = true;
        group.blocksRaycasts = true;

        GameObject background = new GameObject(
            "Background",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        RectTransform backgroundRect = background.GetComponent<RectTransform>();
        backgroundRect.SetParent(overlay.transform, false);
        backgroundRect.anchorMin = Vector2.zero;
        backgroundRect.anchorMax = Vector2.one;
        backgroundRect.offsetMin = Vector2.zero;
        backgroundRect.offsetMax = Vector2.zero;

        Image image = background.GetComponent<Image>();
        image.color = endingFadeColor;
        image.raycastTarget = true;
        return group;
    }

    private static void BlockInputForEndingTransition()
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        InGamePauseMenuController[] pauseMenus = FindObjectsByType<InGamePauseMenuController>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        for (int i = 0; i < pauseMenus.Length; i++)
        {
            if (pauseMenus[i] != null)
                pauseMenus[i].enabled = false;
        }

        MonitorOSInteractionController[] monitorControllers =
            FindObjectsByType<MonitorOSInteractionController>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
        for (int i = 0; i < monitorControllers.Length; i++)
            monitorControllers[i]?.PushExternalInputBlock();

        RoomInteractionController[] roomControllers = FindObjectsByType<RoomInteractionController>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        for (int i = 0; i < roomControllers.Length; i++)
            roomControllers[i]?.SetSuspended(true);

        StarterAssetsInputs[] starterInputs = FindObjectsByType<StarterAssetsInputs>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        for (int i = 0; i < starterInputs.Length; i++)
        {
            StarterAssetsInputs input = starterInputs[i];
            if (input == null)
                continue;

            input.MoveInput(Vector2.zero);
            input.LookInput(Vector2.zero);
            input.JumpInput(false);
            input.SprintInput(false);
            input.CrouchInput(false);
            input.cursorInputForLook = false;
            input.cursorLocked = false;
            input.enabled = false;
        }

        FirstPersonController[] firstPersonControllers = FindObjectsByType<FirstPersonController>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        for (int i = 0; i < firstPersonControllers.Length; i++)
        {
            if (firstPersonControllers[i] != null)
                firstPersonControllers[i].enabled = false;
        }

        PlayerZoomController[] zoomControllers = FindObjectsByType<PlayerZoomController>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        for (int i = 0; i < zoomControllers.Length; i++)
        {
            if (zoomControllers[i] != null)
                zoomControllers[i].enabled = false;
        }
    }

    private static List<StoryTriggerBoardNode> GetFirstActionNodes(
        StoryTriggerBoardProfileSO profile,
        StoryTriggerBoardNode ruleNode)
    {
        List<StoryTriggerBoardNode> nodes = new List<StoryTriggerBoardNode>();
        HashSet<string> addedNodeIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (StoryTriggerBoardEdge edge in profile.GetOutgoingEdges(ruleNode.NodeId))
        {
            if (edge == null || edge.Kind != StoryTriggerBoardEdgeKind.RuleToAction)
                continue;

            StoryTriggerBoardNode node = profile.FindNode(edge.ToNodeId);
            if (node != null && node.Kind == StoryTriggerBoardNodeKind.Action)
            {
                if (addedNodeIds.Add(node.NodeId))
                    nodes.Add(node);
            }
        }

        return nodes;
    }

    private static StoryTriggerBoardNode GetNextActionNode(
        StoryTriggerBoardProfileSO profile,
        StoryTriggerBoardNode actionNode)
    {
        foreach (StoryTriggerBoardEdge edge in profile.GetOutgoingEdges(actionNode.NodeId))
        {
            if (edge == null || edge.Kind != StoryTriggerBoardEdgeKind.ActionToAction)
                continue;

            StoryTriggerBoardNode node = profile.FindNode(edge.ToNodeId);
            if (node != null && node.Kind == StoryTriggerBoardNodeKind.Action)
                return node;
        }

        return null;
    }

    private void ShowAlert(StoryAction action)
    {
        if (string.IsNullOrWhiteSpace(action.AlertText))
            return;

        if (AlertManager.Instance == null)
        {
            Debug.LogWarning("StoryReactionManager could not find an AlertManager.", this);
            return;
        }

        if (action.AlertVisibleSeconds > 0f)
            AlertManager.Instance.ShowAlert(action.AlertIcon, action.AlertText, action.AlertVisibleSeconds);
        else
            AlertManager.Instance.ShowAlert(action.AlertIcon, action.AlertText);
    }

    private void StartDelivery(StoryAction action)
    {
        ResolveDeliveryController();
        if (deliveryController == null)
        {
            Debug.LogWarning("StoryReactionManager could not find a DeliveryController.", this);
            return;
        }

        if (action.DeliveryItem != null)
        {
            deliveryController.TryStartDelivery(action.DeliveryItem);
            return;
        }

        deliveryController.TryStartDelivery();
    }

    private void StartVisitor(StoryAction action)
    {
        ResolveVisitorController();
        if (visitorController == null)
        {
            Debug.LogWarning("StoryReactionManager could not find a VisitorController.", this);
            return;
        }

        if (action.VisitorVisit != null)
        {
            visitorController.TryStartVisit(action.VisitorVisit);
            return;
        }

        visitorController.TryStartVisit(action.VisitorCodename, action.VisitorDialogueSequence);
    }

    private void UnlockBoardReorganization()
    {
        ResolveBoardPresentationController();
        if (boardPresentationController != null)
        {
            boardPresentationController.TryUnlockBoard();
            return;
        }

        if (EvidenceBoardRuntime.PresentationStage == EvidenceBoardPresentationStage.PersonalLocked)
            EvidenceBoardRuntime.SetPresentationStage(EvidenceBoardPresentationStage.PersonalReady);
    }

    private string BuildRuleKey(MatchedRule match)
    {
        string profileName = match.Profile != null ? match.Profile.name : "missing_profile";
        string nodeId = match.RuleNode != null ? match.RuleNode.NodeId : match.RuleIndex.ToString();
        return $"{profileName}:{nodeId}";
    }

    private string BuildRepeatKey(MatchedRule match, StoryEvent storyEvent)
    {
        string key = BuildRuleKey(match);
        if (GetRepeatPolicy(match) == StoryReactionRepeatPolicy.OncePerDay)
            return $"{storyEvent.RaisedAtDay}:{key}";

        return key;
    }

    private static int GetPriority(MatchedRule match)
    {
        return match.RuleNode != null ? match.RuleNode.Priority : 0;
    }

    private static StoryReactionRepeatPolicy GetRepeatPolicy(MatchedRule match)
    {
        return match.RuleNode != null ? match.RuleNode.RepeatPolicy : StoryReactionRepeatPolicy.Always;
    }

    private static int GetMaxCount(MatchedRule match)
    {
        return match.RuleNode != null ? match.RuleNode.MaxCount : 1;
    }

    private static float GetCooldownSeconds(MatchedRule match)
    {
        return match.RuleNode != null ? match.RuleNode.CooldownSeconds : 0f;
    }

    private static string GetRuleName(MatchedRule match)
    {
        return match.RuleNode != null ? match.RuleNode.DisplayName : "(Missing Rule)";
    }

    private static string GetGraphName(MatchedRule match)
    {
        return match.Profile != null ? match.Profile.name : "(Missing Profile)";
    }

    private void AddLog(StoryEvent storyEvent, MatchedRule match, string message)
    {
        StoryReactionLogEntry entry = new StoryReactionLogEntry(
            Time.unscaledTime,
            storyEvent.Event != null ? storyEvent.Event.DisplayName : storyEvent.EventId,
            storyEvent.SubjectKey,
            GetGraphName(match),
            GetRuleName(match),
            message);

        recentLogs.Insert(0, entry);
        while (recentLogs.Count > Mathf.Max(1, maxLogEntries))
            recentLogs.RemoveAt(recentLogs.Count - 1);

        if (logExecution)
            Debug.Log(entry.ToString(), this);
    }

    private void ResolveReferences()
    {
        ResolveFlagStore();
        ResolveMonologuePresenter();
        ResolvePackageManager();
        ResolveDeliveryController();
        ResolveVisitorController();
        ResolveBoardPresentationController();

        if (timeController == null)
            timeController = FindFirstObjectByType<RoomDayTimeController>(FindObjectsInactive.Include);
    }

    private void ResolveFlagStore()
    {
        if (flagStore != null)
            return;

        flagStore = StoryFlagStore.Instance != null
            ? StoryFlagStore.Instance
            : FindFirstObjectByType<StoryFlagStore>(FindObjectsInactive.Include);

        if (flagStore != null || !Application.isPlaying)
            return;

        flagStore = GetComponent<StoryFlagStore>();
        if (flagStore == null)
            flagStore = gameObject.AddComponent<StoryFlagStore>();
    }

    private void ResolveMonologuePresenter()
    {
        if (monologuePresenter == null)
            monologuePresenter = StoryMonologuePresenter.Instance != null
                ? StoryMonologuePresenter.Instance
                : FindFirstObjectByType<StoryMonologuePresenter>(FindObjectsInactive.Include);
    }

    private void ResolvePackageManager()
    {
        if (packageManager == null)
            packageManager = PackageManager.Instance != null
                ? PackageManager.Instance
                : FindFirstObjectByType<PackageManager>(FindObjectsInactive.Include);
    }

    private void ResolveDeliveryController()
    {
        if (deliveryController == null)
            deliveryController = FindFirstObjectByType<DeliveryController>(FindObjectsInactive.Include);
    }

    private void ResolveVisitorController()
    {
        if (visitorController == null)
            visitorController = FindFirstObjectByType<VisitorController>(FindObjectsInactive.Include);
    }

    private void ResolveBoardPresentationController()
    {
        if (boardPresentationController == null)
            boardPresentationController = FindFirstObjectByType<BoardPresentationController>(FindObjectsInactive.Include);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }
}

public readonly struct StoryReactionLogEntry
{
    public StoryReactionLogEntry(
        float time,
        string eventName,
        string subjectKey,
        string graphName,
        string ruleName,
        string message)
    {
        Time = time;
        EventName = eventName ?? string.Empty;
        SubjectKey = subjectKey ?? string.Empty;
        GraphName = graphName ?? string.Empty;
        RuleName = ruleName ?? string.Empty;
        Message = message ?? string.Empty;
    }

    public float Time { get; }
    public string EventName { get; }
    public string SubjectKey { get; }
    public string GraphName { get; }
    public string RuleName { get; }
    public string Message { get; }

    public override string ToString()
    {
        return $"[{Time:0.00}] {Message} | Event={EventName} Subject={SubjectKey} Rule={GraphName}/{RuleName}";
    }
}
