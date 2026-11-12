using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class ChatConversationController : MonoBehaviour
{
    [SerializeField] private ChatScenarioSession singleConversationSession;
    [SerializeField] private ChatScenarioView chatView;
    [SerializeField] private GameObject chatIn;
    [SerializeField] private bool listenForScenarioStartRequests = true;

    [HideInInspector, SerializeField] private GameObject chatList;
    [HideInInspector, SerializeField] private Transform chatTargetGroup;
    [HideInInspector, SerializeField] private ChatTargetItem chatTargetItemPrefab;
    [HideInInspector, SerializeField] private Button backButton;
    [HideInInspector, SerializeField] private TMP_Text conversationTitleText;
    [HideInInspector, SerializeField] private string picturePreviewText = "[사진]";
    [HideInInspector, SerializeField] private string attachmentPreviewText = "[첨부파일]";
    [HideInInspector, SerializeField] private ChatProfileDatabaseSO profileDatabase;
    [HideInInspector, SerializeField] private List<ChatProfileSO> contactProfiles = new List<ChatProfileSO>();
    [HideInInspector, SerializeField] private List<ChatScenarioSO> initialScenarios = new List<ChatScenarioSO>();
    [HideInInspector, SerializeField] private List<ChatScenarioSO> autoStartScenarios = new List<ChatScenarioSO>();
    [HideInInspector, SerializeField] private Button addFriendButton;
    [HideInInspector, SerializeField] private ChatAddFriendPanelController addFriendPanel;

    private readonly Dictionary<ChatProfileSO, ConversationState> conversations =
        new Dictionary<ChatProfileSO, ConversationState>();

    private OSProgramWindow programWindow;
    private ConversationState selectedConversation;
    private long activityOrder;
    private bool wasProgramWindowOpen;
    private bool restoredWindowState;

    private bool useConversationList => false;
    public bool UseConversationList => false;
    internal bool IsProgramWindowOpenForSave =>
        programWindow != null && programWindow.IsOpen;

    private void Awake()
    {
        CacheReferences();
        wasProgramWindowOpen = programWindow != null && programWindow.IsOpen;

        if (!useConversationList)
        {
            RestoreSingleConversationSessionFromRuntime();
            ApplySingleConversationMode();
            return;
        }

        if (singleConversationSession != null)
            singleConversationSession.enabled = false;

        if (chatView != null)
        {
            chatView.SetConversationListMode(true);
            chatView.BindController(null, true);
            chatView.ManagedReadRequested += HandleManagedReadRequested;
        }

        EnsureConversationHeader();
        EnsureAddFriendPanel();
        SeedVisibleConversations();
        SeedStartingConversations();
        ShowConversationList();
    }

    private void Start()
    {
        if (!useConversationList)
            return;

        if (!restoredWindowState)
            StartScenarios(autoStartScenarios);
    }

    private void Update()
    {
        if (!useConversationList || programWindow == null)
            return;

        bool isOpen = programWindow.IsOpen;

        if (isOpen && !wasProgramWindowOpen)
        {
            if (restoredWindowState)
                restoredWindowState = false;
            else
                ShowConversationList();
        }

        wasProgramWindowOpen = isOpen;
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
        SubscribeScenarioStartRequests();

        if (useConversationList)
        {
            ShowConversationList();
            RefreshAllConversationPreviewsFromTranscript();
        }
        else
            ApplySingleConversationMode();
    }

    private void OnDisable()
    {
        StoreSingleConversationSessionInRuntime();
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        UnsubscribeScenarioStartRequests();
    }

    private void OnDestroy()
    {
        StoreSingleConversationSessionInRuntime();
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        UnsubscribeScenarioStartRequests();

        if (backButton != null)
            backButton.onClick.RemoveListener(ShowConversationList);

        if (addFriendButton != null)
            addFriendButton.onClick.RemoveListener(ShowAddFriendPanel);

        if (addFriendPanel != null)
            addFriendPanel.CloseRequested -= ShowConversationList;

        if (chatView != null)
            chatView.ManagedReadRequested -= HandleManagedReadRequested;
    }

    public void StartScenario(ChatScenarioSO scenario)
    {
        if (scenario == null)
        {
            Debug.LogError("Cannot start chat because the scenario is missing.", this);
            return;
        }

        if (!useConversationList)
        {
            if (singleConversationSession != null)
                StartSingleConversationScenario(scenario);
            return;
        }

        ChatProfileSO contact = scenario.Contact;

        if (contact == null)
        {
            Debug.LogWarning($"다중 상대 채팅에서는 ChatScenarioSO에 Contact가 필요합니다: {scenario.name}", scenario);
            return;
        }

        ChatRuntime.MarkConversationVisible(contact);
        ConversationState conversation = GetOrCreateConversation(contact);
        ChatRuntime.AddFriend(contact);

        if (conversation.TransitionScheduled
            || (conversation.Session.CurrentScenario != null && !conversation.Session.IsCompleted))
        {
            conversation.PendingScenarios.Enqueue(scenario);
            return;
        }

        StartConversationScenario(conversation, scenario);
    }

    public bool TryStartAndOpenScenario(
        ChatScenarioSO scenario,
        out ChatScenarioSession session)
    {
        session = null;

        if (scenario == null)
        {
            Debug.LogError("Cannot start and open chat because the scenario is missing.", this);
            return false;
        }

        if (!useConversationList)
        {
            if (singleConversationSession == null)
                return false;

            StartSingleConversationScenario(scenario);
            session = singleConversationSession;
            return true;
        }

        ChatProfileSO contact = scenario.Contact;
        if (contact == null)
        {
            Debug.LogWarning(
                $"다중 상대 채팅에서는 ChatScenarioSO에 Contact가 필요합니다: {scenario.name}",
                scenario);
            return false;
        }

        ChatRuntime.MarkConversationVisible(contact);
        ChatRuntime.AddFriend(contact);
        ConversationState conversation = GetOrCreateConversation(contact);

        if (conversation.TransitionScheduled
            || conversation.InputGateTransitionScheduled
            || (conversation.Session.CurrentScenario != null
                && !conversation.Session.IsCompleted))
        {
            Debug.LogWarning(
                $"Cannot start intro chat because another scenario is active for {contact.name}.",
                this);
            return false;
        }

        OpenConversation(contact);
        StartConversationScenario(conversation, scenario);
        OpenConversation(contact);
        wasProgramWindowOpen = programWindow != null && programWindow.IsOpen;
        session = conversation.Session;
        return session != null;
    }

    public bool TryOpenScenarioConversation(
        ChatScenarioSO scenario,
        out ChatScenarioSession session)
    {
        session = null;

        if (scenario == null)
        {
            Debug.LogError(
                "Cannot open a chat conversation because the scenario is missing.",
                this);
            return false;
        }

        if (!useConversationList)
        {
            session = singleConversationSession;
            return session != null;
        }

        ChatProfileSO contact = scenario.Contact;
        if (contact == null)
        {
            Debug.LogWarning(
                $"다중 상대 채팅에서는 ChatScenarioSO에 Contact가 필요합니다: {scenario.name}",
                scenario);
            return false;
        }

        ChatRuntime.MarkConversationVisible(contact);
        ChatRuntime.AddFriend(contact);
        ConversationState conversation = GetOrCreateConversation(contact);

        if (conversation.TransitionScheduled
            || conversation.InputGateTransitionScheduled
            || (conversation.Session.CurrentScenario != null
                && !conversation.Session.IsCompleted))
        {
            Debug.LogWarning(
                $"Cannot prepare intro chat because another scenario is active for {contact.name}.",
                this);
            return false;
        }

        OpenConversation(contact);
        wasProgramWindowOpen = programWindow != null && programWindow.IsOpen;
        session = conversation.Session;
        return session != null;
    }

    public void StartScenarioAtNextInput(ChatScenarioSO scenario)
    {
        if (scenario == null)
        {
            Debug.LogError("Cannot start chat because the scenario is missing.", this);
            return;
        }

        if (!useConversationList)
        {
            if (singleConversationSession == null)
                return;

            if (singleConversationSession.CurrentScenario != null
                && !singleConversationSession.IsCompleted
                && !IsSessionWaitingForPlayerInput(singleConversationSession))
            {
                StartCoroutine(StartSingleScenarioAtNextInput(scenario));
                return;
            }

            StartSingleConversationScenario(scenario);
            return;
        }

        ChatProfileSO contact = scenario.Contact;

        if (contact == null)
        {
            Debug.LogWarning($"다중 상대 채팅에서는 ChatScenarioSO에 Contact가 필요합니다: {scenario.name}", scenario);
            return;
        }

        ChatRuntime.MarkConversationVisible(contact);
        ConversationState conversation = GetOrCreateConversation(contact);
        ChatRuntime.AddFriend(contact);

        if (conversation.TransitionScheduled
            || conversation.InputGateTransitionScheduled
            || (conversation.Session.CurrentScenario != null
                && !conversation.Session.IsCompleted
                && !IsSessionWaitingForPlayerInput(conversation.Session)))
        {
            conversation.InputGateScenarios.Enqueue(scenario);
            TryScheduleInputGateScenario(conversation);
            return;
        }

        StartConversationScenario(conversation, scenario);
    }

    public bool StartScenarios(IEnumerable<ChatScenarioSO> scenarios)
    {
        if (scenarios == null)
            return false;

        bool startedAny = false;
        foreach (ChatScenarioSO scenario in scenarios)
        {
            if (scenario == null)
                continue;

            StartScenario(scenario);
            startedAny = true;
        }

        return startedAny;
    }

    public bool HasReachedOrPassedDebugCheckpoint(ChatScenarioSO scenario, string checkpointNodeId)
    {
        if (scenario == null
            || string.IsNullOrWhiteSpace(checkpointNodeId)
            || singleConversationSession == null
            || singleConversationSession.CurrentScenario == null)
        {
            return false;
        }

        ChatScenarioSession session = singleConversationSession;
        if (session.CurrentScenario != scenario)
            return session.TranscriptEntries.Count > 0;

        if (session.IsCompleted)
            return true;

        ChatBeat currentNode = session.CurrentNode;
        return currentNode != null
            && IsDebugNodeReachable(scenario, checkpointNodeId, currentNode.NodeId);
    }

    public bool TrySeedDebugCheckpoint(ChatScenarioSO scenario, string checkpointNodeId)
    {
        if (scenario == null
            || singleConversationSession == null
            || !TryBuildDebugCheckpointPath(
                scenario,
                checkpointNodeId,
                out List<ChatBeat> path,
                out ChatBeat checkpointNode))
        {
            return false;
        }

        List<ChatLineSnapshot> transcript = BuildDebugCheckpointTranscript(path);
        singleConversationSession.SeedTranscript(scenario, transcript, true, checkpointNode);
        ApplySingleConversationMode();
        return true;
    }

    public bool TrySeedCompletedDebugScenarios(IReadOnlyList<ChatScenarioSO> scenarios)
    {
        if (singleConversationSession == null || scenarios == null || scenarios.Count == 0)
            return false;

        var transcripts = new List<List<ChatLineSnapshot>>(scenarios.Count);
        for (int i = 0; i < scenarios.Count; i++)
        {
            ChatScenarioSO scenario = scenarios[i];
            if (scenario == null
                || !TryBuildCompletedDebugTranscript(scenario, out List<ChatLineSnapshot> transcript))
            {
                return false;
            }

            transcripts.Add(transcript);
        }

        restoredWindowState = true;
        for (int i = 0; i < scenarios.Count; i++)
        {
            ChatScenarioSO scenario = scenarios[i];
            List<ChatLineSnapshot> transcript = transcripts[i];
            singleConversationSession.SeedTranscript(
                scenario,
                transcript,
                i == 0,
                null);
        }

        ApplySingleConversationMode();
        return true;
    }

    public bool TryCaptureSingleConversationSession(
        out ChatScenarioSessionSnapshot snapshot)
    {
        CacheReferences();
        snapshot = !useConversationList && singleConversationSession != null
            ? singleConversationSession.ExportSnapshot()
            : null;
        return snapshot != null;
    }

    public void RestoreSingleConversationSession(
        ChatScenarioSessionSnapshot snapshot)
    {
        if (useConversationList || snapshot == null)
            return;

        CacheReferences();
        if (singleConversationSession == null)
            return;

        restoredWindowState = true;
        singleConversationSession.ImportSnapshot(snapshot);
        ApplySingleConversationMode();
    }

    private void RestoreSingleConversationSessionFromRuntime()
    {
        if (ChatRuntime.TryGetSingleConversationSession(
            out ChatScenarioSessionSnapshot snapshot))
        {
            RestoreSingleConversationSession(snapshot);
        }
    }

    private void StoreSingleConversationSessionInRuntime()
    {
        if (!useConversationList && singleConversationSession != null)
            ChatRuntime.StoreSingleConversationSession(singleConversationSession.ExportSnapshot());
    }

    public void OpenAddedFriendConversation(ChatProfileSO profile)
    {
        if (!useConversationList || profile == null)
            return;

        ChatRuntime.AddFriend(profile);
        ChatRuntime.MarkConversationVisible(profile);
        GetOrCreateConversation(profile);
        OpenConversation(profile);

        if (profileDatabase != null
            && profileDatabase.TryGetFriendAddScenarioRule(profile, out ChatFriendAddScenarioRule rule))
        {
            StartScenario(rule.Scenario);
        }
    }

    public void OpenConversation(ChatProfileSO contact)
    {
        if (!useConversationList || contact == null || !conversations.TryGetValue(contact, out ConversationState conversation))
            return;

        CloseAddFriendPanelForNavigation();
        selectedConversation = conversation;
        ChatRuntime.MarkConversationRead(contact);
        SyncConversationRuntimeState(conversation);

        if (chatList != null)
            chatList.SetActive(false);

        if (chatIn != null)
            chatIn.SetActive(true);

        if (conversationTitleText != null)
            conversationTitleText.text = contact.DisplayName;

        if (chatView != null)
            chatView.BindController(conversation.Session, true);

        RefreshAggregateUnread();
    }

    public void ShowConversationList()
    {
        if (!useConversationList)
            return;

        selectedConversation = null;

        if (chatView != null)
            chatView.BindController(null, true);

        if (chatIn != null)
            chatIn.SetActive(false);

        CloseAddFriendPanelForNavigation();

        if (chatList != null)
            chatList.SetActive(true);

        RefreshAggregateUnread();
    }

    public void ShowAddFriendPanel()
    {
        if (!useConversationList || addFriendPanel == null)
            return;

        selectedConversation = null;

        if (chatView != null)
            chatView.BindController(null, true);

        if (chatIn != null)
            chatIn.SetActive(false);

        if (chatList != null)
            chatList.SetActive(true);

        addFriendPanel.Configure(profileDatabase);
        addFriendPanel.Open();
        RefreshAggregateUnread();
    }

    private static bool TryBuildDebugCheckpointPath(
        ChatScenarioSO scenario,
        string checkpointNodeId,
        out List<ChatBeat> path,
        out ChatBeat checkpointNode)
    {
        path = new List<ChatBeat>();
        checkpointNode = scenario != null ? scenario.GetNode(checkpointNodeId) : null;
        ChatBeat entryNode = scenario != null ? scenario.EntryNode : null;

        if (entryNode == null || checkpointNode == null || !checkpointNode.HasBranch)
            return false;

        var queue = new Queue<ChatBeat>();
        var previous = new Dictionary<ChatBeat, ChatBeat>();
        queue.Enqueue(entryNode);
        previous[entryNode] = null;

        while (queue.Count > 0)
        {
            ChatBeat node = queue.Dequeue();
            if (node == checkpointNode)
                break;

            List<string> successorIds = GetDebugSuccessorNodeIds(node, false);
            for (int i = 0; i < successorIds.Count; i++)
            {
                ChatBeat successor = scenario.GetNode(successorIds[i]);
                if (successor == null || previous.ContainsKey(successor))
                    continue;

                previous[successor] = node;
                queue.Enqueue(successor);
            }
        }

        if (!previous.ContainsKey(checkpointNode))
            return false;

        for (ChatBeat node = checkpointNode; node != null; node = previous[node])
            path.Add(node);

        path.Reverse();
        return path.Count > 0;
    }

    private static List<ChatLineSnapshot> BuildDebugCheckpointTranscript(IReadOnlyList<ChatBeat> path)
    {
        var lines = new List<ChatLineSnapshot>();
        if (path == null)
            return lines;

        for (int i = 0; i < path.Count; i++)
        {
            ChatBeat node = path[i];
            if (node == null)
                continue;

            if (HasDebugMessagePayload(node.Line))
                lines.Add(ChatLineSnapshot.From(node.Line, node));

            if (i + 1 < path.Count)
                AddDebugBranchResponse(lines, node, path[i + 1]);
        }

        return lines;
    }

    private static bool TryBuildCompletedDebugTranscript(
        ChatScenarioSO scenario,
        out List<ChatLineSnapshot> lines)
    {
        lines = new List<ChatLineSnapshot>();
        if (scenario == null || scenario.EntryNode == null)
            return false;

        var visitedNodes = new HashSet<ChatBeat>();
        ChatBeat node = scenario.EntryNode;

        while (node != null && visitedNodes.Add(node))
        {
            if (node.IsEndNode)
                return true;

            if (HasDebugMessagePayload(node.Line))
                lines.Add(ChatLineSnapshot.From(node.Line, node));

            string nextNodeId;
            if (node.HasBranch)
            {
                if (!TryAddPrimaryDebugBranchResponse(lines, node, out nextNodeId))
                    return false;
            }
            else
            {
                nextNodeId = node.DefaultNextNodeId;
            }

            if (string.IsNullOrWhiteSpace(nextNodeId))
                return true;

            node = scenario.GetNode(nextNodeId);
        }

        return false;
    }

    private static bool TryAddPrimaryDebugBranchResponse(
        List<ChatLineSnapshot> lines,
        ChatBeat node,
        out string nextNodeId)
    {
        nextNodeId = string.Empty;
        if (lines == null || node == null || !node.HasBranch)
            return false;

        ChatBranch branch = node.Branch;
        if (branch.IsChoice)
        {
            IReadOnlyList<ChatChoice> choices = branch.Choices;
            for (int i = 0; i < choices.Count; i++)
            {
                ChatChoice choice = choices[i];
                if (choice == null)
                    continue;

                ChatLineSnapshot choiceLine = ChatLineSnapshot.FromChoice(choice, node);
                if (choiceLine != null)
                    lines.Add(choiceLine);
                nextNodeId = choice.TargetNodeId;
                return true;
            }

            return false;
        }

        if (branch.IsPictureSubmission)
        {
            IReadOnlyList<ChatPictureSubmissionRoute> routes = branch.PictureRoutes;
            for (int i = 0; i < routes.Count; i++)
            {
                ChatPictureSubmissionRoute route = routes[i];
                if (route == null)
                    continue;

                if (route.Picture != null)
                {
                    lines.Add(new ChatLineSnapshot(
                        ChatSpeaker.Player,
                        string.Empty,
                        0f,
                        null,
                        null,
                        false,
                        ChatMessageKind.Photo,
                        new[] { route.Picture }));
                }

                nextNodeId = route.TargetNodeId;
                return true;
            }

            return false;
        }

        if (branch.IsOrgChartSubmission)
        {
            lines.Add(ChatLineSnapshot.OrgChartSubmission());
            nextNodeId = branch.OrgChartCorrectTargetNodeId;
            return true;
        }

        if (branch.IsTextAnswer)
        {
            IReadOnlyList<ChatAcceptedAnswer> answers = branch.TextAnswer.AcceptedAnswers;
            if (answers.Count > 0 && answers[0] != null)
            {
                lines.Add(new ChatLineSnapshot(
                    ChatSpeaker.Player,
                    answers[0].Text + branch.TextAnswer.SuffixText,
                    0f));
            }

            nextNodeId = branch.TextAnswerTargetNodeId;
            return true;
        }

        return false;
    }

    private static void AddDebugBranchResponse(
        List<ChatLineSnapshot> lines,
        ChatBeat node,
        ChatBeat nextNode)
    {
        if (lines == null || node == null || nextNode == null || !node.HasBranch)
            return;

        ChatBranch branch = node.Branch;
        if (branch.IsChoice)
        {
            IReadOnlyList<ChatChoice> choices = branch.Choices;
            for (int i = 0; i < choices.Count; i++)
            {
                ChatChoice choice = choices[i];
                if (choice == null
                    || (choice.TargetNodeId != nextNode.NodeId
                        && choice.FailTargetNodeId != nextNode.NodeId))
                {
                    continue;
                }

                ChatLineSnapshot choiceLine = ChatLineSnapshot.FromChoice(choice, node);
                if (choiceLine != null)
                    lines.Add(choiceLine);
                return;
            }
        }
        else if (branch.IsPictureSubmission)
        {
            IReadOnlyList<ChatPictureSubmissionRoute> routes = branch.PictureRoutes;
            for (int i = 0; i < routes.Count; i++)
            {
                ChatPictureSubmissionRoute route = routes[i];
                if (route == null || route.TargetNodeId != nextNode.NodeId || route.Picture == null)
                    continue;

                lines.Add(new ChatLineSnapshot(
                    ChatSpeaker.Player,
                    string.Empty,
                    0f,
                    null,
                    null,
                    false,
                    ChatMessageKind.Photo,
                    new[] { route.Picture }));
                return;
            }
        }
        else if (branch.IsOrgChartSubmission
            && (branch.OrgChartCorrectTargetNodeId == nextNode.NodeId
                || branch.OrgChartIncorrectTargetNodeId == nextNode.NodeId))
        {
            lines.Add(ChatLineSnapshot.OrgChartSubmission());
        }
        else if (branch.IsTextAnswer && branch.TextAnswerTargetNodeId == nextNode.NodeId)
        {
            IReadOnlyList<ChatAcceptedAnswer> answers = branch.TextAnswer.AcceptedAnswers;
            if (answers.Count <= 0 || answers[0] == null)
                return;

            lines.Add(new ChatLineSnapshot(
                ChatSpeaker.Player,
                answers[0].Text + branch.TextAnswer.SuffixText,
                0f));
        }
    }

    private static bool HasDebugMessagePayload(ChatLine line)
    {
        return line != null
            && (!string.IsNullOrWhiteSpace(line.Text)
                || line.HasAttachment
                || line.HasPictures
                || line.IsOrgChartSubmission);
    }

    private static bool IsDebugNodeReachable(
        ChatScenarioSO scenario,
        string fromNodeId,
        string targetNodeId)
    {
        ChatBeat fromNode = scenario != null ? scenario.GetNode(fromNodeId) : null;
        if (fromNode == null || string.IsNullOrWhiteSpace(targetNodeId))
            return false;

        var queue = new Queue<ChatBeat>();
        var visited = new HashSet<ChatBeat>();
        queue.Enqueue(fromNode);
        visited.Add(fromNode);

        while (queue.Count > 0)
        {
            ChatBeat node = queue.Dequeue();
            if (node.NodeId == targetNodeId)
                return true;

            List<string> successorIds = GetDebugSuccessorNodeIds(node, true);
            for (int i = 0; i < successorIds.Count; i++)
            {
                ChatBeat successor = scenario.GetNode(successorIds[i]);
                if (successor != null && visited.Add(successor))
                    queue.Enqueue(successor);
            }
        }

        return false;
    }

    private static List<string> GetDebugSuccessorNodeIds(ChatBeat node, bool includeFailureRoutes)
    {
        var result = new List<string>();
        if (node == null || node.IsEndNode)
            return result;

        if (!node.HasBranch)
        {
            AddDebugSuccessor(result, node.DefaultNextNodeId);
            return result;
        }

        ChatBranch branch = node.Branch;
        if (branch.IsChoice)
        {
            IReadOnlyList<ChatChoice> choices = branch.Choices;
            for (int i = 0; i < choices.Count; i++)
                AddDebugSuccessor(result, choices[i] != null ? choices[i].TargetNodeId : null);
            if (includeFailureRoutes)
            {
                for (int i = 0; i < choices.Count; i++)
                    AddDebugSuccessor(result, choices[i] != null ? choices[i].FailTargetNodeId : null);
            }
        }
        else if (branch.IsPictureSubmission)
        {
            IReadOnlyList<ChatPictureSubmissionRoute> routes = branch.PictureRoutes;
            for (int i = 0; i < routes.Count; i++)
                AddDebugSuccessor(result, routes[i] != null ? routes[i].TargetNodeId : null);
            if (includeFailureRoutes)
                AddDebugSuccessor(result, branch.PictureOtherTargetNodeId);
        }
        else if (branch.IsOrgChartSubmission)
        {
            AddDebugSuccessor(result, branch.OrgChartCorrectTargetNodeId);
            if (includeFailureRoutes)
                AddDebugSuccessor(result, branch.OrgChartIncorrectTargetNodeId);
        }
        else if (branch.IsTextAnswer)
        {
            AddDebugSuccessor(result, branch.TextAnswerTargetNodeId);
        }

        return result;
    }

    private static void AddDebugSuccessor(List<string> result, string nodeId)
    {
        if (!string.IsNullOrWhiteSpace(nodeId) && !result.Contains(nodeId))
            result.Add(nodeId);
    }

    private void CloseAddFriendPanelForNavigation()
    {
        if (addFriendPanel == null || !addFriendPanel.gameObject.activeSelf)
            return;

        addFriendPanel.CloseWithoutNotify();
    }

    private ConversationState GetOrCreateConversation(ChatProfileSO contact)
    {
        RegisterContactProfile(contact);

        if (conversations.TryGetValue(contact, out ConversationState existing))
            return existing;

        GameObject sessionObject = new GameObject($"ChatSession_{contact.name}");
        sessionObject.transform.SetParent(transform, false);
        ChatScenarioController session = sessionObject.AddComponent<ChatScenarioController>();
        session.ConfigureRuntimeFrom(singleConversationSession);
        RegisterStoryChatSession(session);

        var conversation = new ConversationState(contact, session);
        conversations.Add(contact, conversation);

        session.LineReceived += line => HandleLineReceived(conversation, line);
        session.PlayerPicturesSent += pictures => HandlePicturesSent(conversation);
        session.ChoicesPresented += choices => HandleInputGateReached(conversation);
        session.ScenarioCompleted += scenario => HandleScenarioCompleted(conversation, scenario);

        if (chatTargetItemPrefab != null && chatTargetGroup != null)
        {
            ChatTargetItem item = Instantiate(chatTargetItemPrefab, chatTargetGroup);
            item.gameObject.SetActive(true);
            item.Configure(contact, string.Empty, () => OpenConversation(contact));
            conversation.Item = item;
        }

        SyncConversationRuntimeState(conversation);
        return conversation;
    }

    private void RegisterStoryChatSession(ChatScenarioSession session)
    {
        if (session == null)
            return;

        StoryChatBridge bridge = GetComponent<StoryChatBridge>();

        if (bridge == null)
            bridge = GetComponentInParent<StoryChatBridge>(true);

        if (bridge == null)
            bridge = GetComponentInChildren<StoryChatBridge>(true);

        if (bridge != null)
            bridge.RegisterSession(session);
    }

    private void SeedVisibleConversations()
    {
        SeedVisibleConversations(profileDatabase != null ? profileDatabase.Profiles : null);
        SeedVisibleConversations(contactProfiles);
    }

    private void SeedVisibleConversations(IReadOnlyList<ChatProfileSO> profiles)
    {
        if (profiles == null)
            return;

        for (int i = 0; i < profiles.Count; i++)
        {
            ChatProfileSO contact = profiles[i];
            if (contact != null && ChatRuntime.IsConversationVisible(contact))
                GetOrCreateConversation(contact);
        }
    }

    private void RegisterContactProfile(ChatProfileSO contact)
    {
        if (contact == null)
            return;

        if (contactProfiles == null)
            contactProfiles = new List<ChatProfileSO>();

        if (!contactProfiles.Contains(contact))
            contactProfiles.Add(contact);
    }

    private void SeedStartingConversations()
    {
        if (initialScenarios == null)
            return;

        HashSet<ChatProfileSO> clearedContacts = new HashSet<ChatProfileSO>();

        for (int i = 0; i < initialScenarios.Count; i++)
        {
            ChatScenarioSO scenario = initialScenarios[i];
            if (scenario == null)
                continue;

            if (scenario.Contact == null)
            {
                Debug.LogWarning($"채팅 리스트에 미리 표시할 시나리오에는 Contact가 필요합니다: {scenario.name}", scenario);
                continue;
            }

            ChatRuntime.MarkConversationVisible(scenario.Contact);
            ConversationState conversation = GetOrCreateConversation(scenario.Contact);
            List<ChatLineSnapshot> initialLines = BuildInitialTranscriptUntilBranch(scenario, out ChatBeat waitingNode);
            bool clearTranscript = clearedContacts.Add(scenario.Contact);
            conversation.Session.SeedTranscript(scenario, initialLines, clearTranscript, waitingNode);
            ApplySeededConversationPreview(conversation, initialLines);
        }
    }

    private List<ChatLineSnapshot> BuildInitialTranscriptUntilBranch(ChatScenarioSO scenario, out ChatBeat waitingNode)
    {
        waitingNode = null;
        List<ChatLineSnapshot> lines = new List<ChatLineSnapshot>();
        if (scenario == null)
            return lines;

        HashSet<string> visitedNodeIds = new HashSet<string>();
        ChatBeat node = scenario.EntryNode;

        while (node != null)
        {
            if (!string.IsNullOrEmpty(node.NodeId) && !visitedNodeIds.Add(node.NodeId))
                break;

            if (node.IsEndNode)
                break;

            if (node.Line != null)
                lines.Add(ChatLineSnapshot.From(node.Line, node));

            if (node.HasBranch)
            {
                waitingNode = node;
                break;
            }

            node = !string.IsNullOrEmpty(node.DefaultNextNodeId)
                ? scenario.GetNode(node.DefaultNextNodeId)
                : null;
        }

        return lines;
    }

    private void ApplySeededConversationPreview(ConversationState conversation, IReadOnlyList<ChatLineSnapshot> initialLines)
    {
        if (conversation == null || initialLines == null || initialLines.Count <= 0)
            return;

        ChatLineSnapshot latestLine = initialLines[initialLines.Count - 1];
        string preview = ResolveLinePreview(latestLine);
        conversation.LatestContent = preview;
        conversation.LastActivityOrder = ++activityOrder;
        ChatRuntime.SetLatestContent(conversation.Contact, preview);
        ChatRuntime.MarkConversationRead(conversation.Contact);
        SyncConversationRuntimeState(conversation);
    }

    private void SyncConversationRuntimeState(ConversationState conversation)
    {
        if (conversation == null)
            return;

        conversation.LatestContent = ChatRuntime.GetLatestContent(conversation.Contact);
        conversation.UnreadCount = ChatRuntime.GetUnreadCount(conversation.Contact);

        if (conversation.Item != null)
        {
            conversation.Item.SetLatestContent(conversation.LatestContent);
            conversation.Item.SetUnreadCount(conversation.UnreadCount);
        }
    }

    private void RefreshConversationPreviewFromTranscript(
        ConversationState conversation,
        bool forceRuntimeUpdate = false)
    {
        if (conversation == null || conversation.Session == null)
            return;

        IReadOnlyList<ChatTranscriptEntry> entries = conversation.Session.TranscriptEntries;
        if (entries == null || entries.Count <= 0)
            return;

        for (int i = entries.Count - 1; i >= 0; i--)
        {
            ChatTranscriptEntry entry = entries[i];
            string preview = string.Empty;

            if (entry == null)
                continue;

            if (entry.IsPictures)
                preview = picturePreviewText;
            else if (entry.Line != null)
                preview = ResolveLinePreview(entry.Line);

            if (string.IsNullOrWhiteSpace(preview))
                continue;

            conversation.LatestContent = preview;
            if (!forceRuntimeUpdate)
                conversation.LastActivityOrder = ++activityOrder;

            if (forceRuntimeUpdate
                || string.IsNullOrWhiteSpace(ChatRuntime.GetLatestContent(conversation.Contact)))
            {
                ChatRuntime.SetLatestContent(conversation.Contact, preview);
            }

            if (conversation.Item != null)
            {
                conversation.Item.SetLatestContent(preview);
                conversation.Item.SetUnreadCount(conversation.UnreadCount);
            }

            return;
        }
    }

    private void HandleSelectedLocaleChanged(Locale locale)
    {
        if (!isActiveAndEnabled || !useConversationList)
            return;

        foreach (ConversationState conversation in conversations.Values)
        {
            if (conversation.Item != null)
            {
                conversation.Item.SetName(conversation.Contact != null
                    ? conversation.Contact.DisplayName
                    : string.Empty);
            }
        }

        if (selectedConversation != null && conversationTitleText != null)
        {
            conversationTitleText.text = selectedConversation.Contact != null
                ? selectedConversation.Contact.DisplayName
                : string.Empty;
        }

        RefreshAllConversationPreviewsFromTranscript();
    }

    private void RefreshAllConversationPreviewsFromTranscript()
    {
        foreach (ConversationState conversation in conversations.Values)
            RefreshConversationPreviewFromTranscript(conversation, true);

        RefreshAggregateUnread();
    }

    private void StartConversationScenario(ConversationState conversation, ChatScenarioSO scenario)
    {
        if (conversation == null || scenario == null)
            return;

        bool clearTranscript = conversation.Session.TranscriptEntries.Count == 0;
        conversation.Session.StartScenario(scenario, clearTranscript);
    }

    private void StartSingleConversationScenario(ChatScenarioSO scenario)
    {
        if (singleConversationSession == null || scenario == null)
            return;

        bool clearTranscript = singleConversationSession.TranscriptEntries.Count == 0;
        singleConversationSession.StartScenario(scenario, clearTranscript);
    }

    private IEnumerator StartSingleScenarioAtNextInput(ChatScenarioSO scenario)
    {
        while (singleConversationSession != null
            && singleConversationSession.CurrentScenario != null
            && !singleConversationSession.IsCompleted
            && !IsSessionWaitingForPlayerInput(singleConversationSession))
        {
            yield return null;
        }

        StartSingleConversationScenario(scenario);
    }

    private void HandleInputGateReached(ConversationState conversation)
    {
        TryScheduleInputGateScenario(conversation);
    }

    private void TryScheduleInputGateScenario(ConversationState conversation)
    {
        if (conversation == null
            || conversation.InputGateTransitionScheduled
            || conversation.InputGateScenarios.Count <= 0
            || !IsSessionWaitingForPlayerInput(conversation.Session))
        {
            return;
        }

        conversation.InputGateTransitionScheduled = true;
        StartCoroutine(StartInputGateScenarioNextFrame(conversation));
    }

    private IEnumerator StartInputGateScenarioNextFrame(ConversationState conversation)
    {
        yield return null;

        if (conversation == null)
            yield break;

        conversation.InputGateTransitionScheduled = false;

        if (conversation.InputGateScenarios.Count <= 0
            || !IsSessionWaitingForPlayerInput(conversation.Session))
        {
            yield break;
        }

        StartConversationScenario(conversation, conversation.InputGateScenarios.Dequeue());
    }

    private static bool IsSessionWaitingForPlayerInput(ChatScenarioSession session)
    {
        return session != null
            && (session.IsWaitingForChoice
                || session.IsWaitingForTextAnswer
                || session.IsWaitingForOrgChartSubmission
                || session.IsWaitingForPictureSubmission);
    }

    private void HandleLineReceived(ConversationState conversation, ChatLine line)
    {
        if (conversation == null || line == null)
            return;

        string preview = ResolveLinePreview(line);
        UpdateConversationPreview(conversation, preview);

        if (line.Speaker == ChatSpeaker.Contact)
        {
            bool isOpenAtBottom = IsConversationOpenAtBottom(conversation);
            bool isBeingRead = IsConversationBeingRead(conversation);
            conversation.UnreadCount = ChatRuntime.MarkContactMessageReceived(
                conversation.Contact,
                preview,
                isOpenAtBottom);

            if (!isBeingRead)
                ShowChatSystemNotification(conversation, preview);
        }

        RefreshAggregateUnread();
    }

    private void HandlePicturesSent(ConversationState conversation)
    {
        UpdateConversationPreview(conversation, picturePreviewText);
        RefreshAggregateUnread();
    }

    private void HandleScenarioCompleted(ConversationState conversation, ChatScenarioSO completedScenario)
    {
        if (conversation == null || conversation.TransitionScheduled)
            return;

        conversation.TransitionScheduled = true;
        StartCoroutine(StartNextScenarioAfterCompletion(conversation, completedScenario));
    }

    private IEnumerator StartNextScenarioAfterCompletion(
        ConversationState conversation,
        ChatScenarioSO completedScenario)
    {
        yield return null;
        conversation.TransitionScheduled = false;

        if (conversation.InputGateScenarios.Count > 0)
        {
            StartConversationScenario(conversation, conversation.InputGateScenarios.Dequeue());
            yield break;
        }

        ChatScenarioSO nextScenario = conversation.Session.ResolveNextScenario();

        if (nextScenario != null)
        {
            if (nextScenario.Contact != conversation.Contact)
            {
                Debug.LogWarning(
                    $"다중 상대 채팅의 Next Scenario는 같은 Contact를 지정해야 합니다: {completedScenario?.name} -> {nextScenario.name}",
                    nextScenario);
            }
            else
            {
                StartConversationScenario(conversation, nextScenario);
                yield break;
            }
        }

        if (conversation.PendingScenarios.Count > 0)
            StartConversationScenario(conversation, conversation.PendingScenarios.Dequeue());
    }

    private void UpdateConversationPreview(ConversationState conversation, string preview)
    {
        conversation.LatestContent = preview ?? string.Empty;
        conversation.LastActivityOrder = ++activityOrder;
        ChatRuntime.SetLatestContent(conversation.Contact, conversation.LatestContent);

        if (conversation.Item != null)
        {
            conversation.Item.SetLatestContent(conversation.LatestContent);
            conversation.Item.SetUnreadCount(conversation.UnreadCount);
            conversation.Item.transform.SetAsFirstSibling();
        }
    }

    private bool IsConversationBeingRead(ConversationState conversation)
    {
        return IsConversationOpenAtBottom(conversation)
            && chatView != null
            && chatView.IsProgramFocused;
    }

    private bool IsConversationOpenAtBottom(ConversationState conversation)
    {
        return selectedConversation == conversation
            && chatIn != null
            && chatIn.activeSelf
            && chatView != null
            && chatView.IsScrolledToLatestMessages;
    }

    private void RefreshAggregateUnread()
    {
        if (chatView == null)
            return;

        if (selectedConversation != null)
        {
            chatView.SetManagedUnreadState(
                selectedConversation.HasUnread,
                selectedConversation.LatestContent);
            return;
        }

        bool hasUnread = false;
        string latestMessage = string.Empty;
        long latestOrder = long.MinValue;

        foreach (ConversationState conversation in conversations.Values)
        {
            if (!conversation.HasUnread)
                continue;

            hasUnread = true;

            if (conversation.LastActivityOrder > latestOrder)
            {
                latestOrder = conversation.LastActivityOrder;
                latestMessage = conversation.LatestContent;
            }
        }

        chatView.SetManagedUnreadState(hasUnread, latestMessage);
    }

    private void HandleManagedReadRequested()
    {
        if (selectedConversation == null)
            return;

        ChatRuntime.MarkConversationRead(selectedConversation.Contact);
        SyncConversationRuntimeState(selectedConversation);
        RefreshAggregateUnread();
    }

    private string ResolveLinePreview(ChatLine line)
    {
        if (line != null && line.MessageKind == ChatMessageKind.Photo)
            return picturePreviewText;

        if (!string.IsNullOrWhiteSpace(line.Text))
            return line.Text;

        if (!string.IsNullOrWhiteSpace(line.AttachmentDisplayLabel))
            return line.AttachmentDisplayLabel;

        return attachmentPreviewText;
    }

    private void SubscribeScenarioStartRequests()
    {
        if (!listenForScenarioStartRequests)
            return;

        ChatScenarioStartBus.ScenarioStartRequested -= HandleScenarioStartRequested;
        ChatScenarioStartBus.ScenarioStartRequested += HandleScenarioStartRequested;
        ChatScenarioStartBus.ScenarioInputGateStartRequested -= HandleScenarioInputGateStartRequested;
        ChatScenarioStartBus.ScenarioInputGateStartRequested += HandleScenarioInputGateStartRequested;
        ChatScenarioStartBus.ScenarioBatchStartRequested -= HandleScenarioBatchStartRequested;
        ChatScenarioStartBus.ScenarioBatchStartRequested += HandleScenarioBatchStartRequested;

        StartScenarios(ChatScenarioStartBus.ConsumePendingRequests());
        StartInputGateScenarios(ChatScenarioStartBus.ConsumePendingInputGateRequests());
    }

    private void UnsubscribeScenarioStartRequests()
    {
        ChatScenarioStartBus.ScenarioStartRequested -= HandleScenarioStartRequested;
        ChatScenarioStartBus.ScenarioInputGateStartRequested -= HandleScenarioInputGateStartRequested;
        ChatScenarioStartBus.ScenarioBatchStartRequested -= HandleScenarioBatchStartRequested;
    }

    private void HandleScenarioStartRequested(ChatScenarioSO scenario)
    {
        StartScenario(scenario);
    }

    private void HandleScenarioInputGateStartRequested(ChatScenarioSO scenario)
    {
        StartScenarioAtNextInput(scenario);
    }

    private void HandleScenarioBatchStartRequested(IReadOnlyList<ChatScenarioSO> scenarios)
    {
        StartScenarios(scenarios);
    }

    private bool StartInputGateScenarios(IEnumerable<ChatScenarioSO> scenarios)
    {
        if (scenarios == null)
            return false;

        bool startedAny = false;
        foreach (ChatScenarioSO scenario in scenarios)
        {
            if (scenario == null)
                continue;

            StartScenarioAtNextInput(scenario);
            startedAny = true;
        }

        return startedAny;
    }

    private void HandleChatRuntimeChanged(ChatRuntimeChange change)
    {
        if (change == null)
            return;

        if (change.ConversationListChanged)
            SeedVisibleConversations();

        foreach (ConversationState conversation in conversations.Values)
        {
            if (conversation == null)
                continue;

            string profileId = ChatRuntime.GetProfileKey(conversation.Contact);
            if (!string.IsNullOrEmpty(change.ProfileId)
                && !string.Equals(change.ProfileId, profileId, System.StringComparison.Ordinal))
                continue;

            SyncConversationRuntimeState(conversation);
        }

        RefreshAggregateUnread();
    }

    private void RaiseChatAlertSound()
    {
        SoundEventRouter.Raise(SoundEventIds.ChatMessageReceived);
    }

    private void ShowChatSystemNotification(ConversationState conversation, string preview)
    {
        RaiseChatAlertSound();

        AlertManager alertManager = AlertManager.Instance;
        if (alertManager == null)
        {
            Debug.LogWarning("Chat notification could not find an AlertManager.", this);
            return;
        }

        string contactName = conversation?.Contact != null
            ? conversation.Contact.DisplayName
            : string.Empty;
        string content = string.IsNullOrWhiteSpace(contactName)
            ? preview
            : $"{contactName.Trim()}: {preview}";
        OSProgramDefinition program = programWindow != null
            ? programWindow.ProgramDefinition
            : null;

        if (program != null)
            alertManager.ShowProgramAlert(program, program.Icon, content);
        else
            alertManager.ShowAlert((Sprite)null, content);
    }

    private void ApplySingleConversationMode()
    {
        if (chatView != null)
        {
            chatView.SetConversationListMode(false);
            chatView.BindController(singleConversationSession, true);
        }

        if (chatList != null)
            chatList.SetActive(false);

        if (chatIn != null)
            chatIn.SetActive(true);
    }

    private void CacheReferences()
    {
        if (singleConversationSession == null)
            singleConversationSession = GetComponent<ChatScenarioSession>();

        if (chatView == null)
            chatView = GetComponent<ChatScenarioView>();

        if (programWindow == null)
            programWindow = GetComponentInParent<OSProgramWindow>(true);

        if (chatList == null)
            chatList = FindChildByName(transform, "ChatList")?.gameObject;

        if (chatIn == null)
            chatIn = FindChildByName(transform, "ChatIn")?.gameObject;

        if (chatTargetGroup == null)
            chatTargetGroup = FindChildByName(transform, "ChatTargetGroup");

        if (backButton == null)
        {
            Transform backButtonTransform = FindChildByName(transform, "BackButton");
            backButton = backButtonTransform != null ? backButtonTransform.GetComponent<Button>() : null;
        }

        if (conversationTitleText == null)
        {
            Transform titleTransform = FindChildByName(transform, "ConversationTitle");
            conversationTitleText = titleTransform != null ? titleTransform.GetComponent<TMP_Text>() : null;
        }

        if (addFriendButton == null)
        {
            Transform addFriendButtonTransform = FindChildByName(transform, "AddFriendBtn");
            addFriendButton = addFriendButtonTransform != null ? addFriendButtonTransform.GetComponent<Button>() : null;
        }

        if (addFriendPanel == null)
        {
            Transform addFriendPanelTransform = FindChildByName(transform, "AddFriend");
            addFriendPanel = addFriendPanelTransform != null
                ? addFriendPanelTransform.GetComponent<ChatAddFriendPanelController>()
                : null;
        }
    }

    private ChatProfileSO ResolveProfileById(string profileId)
    {
        if (string.IsNullOrWhiteSpace(profileId))
            return null;

        string normalized = profileId.Trim().ToLowerInvariant();
        ChatProfileSO profile = ResolveProfileById(profileDatabase != null ? profileDatabase.Profiles : null, normalized);
        if (profile != null)
            return profile;

        profile = ResolveProfileById(contactProfiles, normalized);
        if (profile != null)
            return profile;

        ChatProfileSO[] profiles = Resources.FindObjectsOfTypeAll<ChatProfileSO>();
        for (int i = 0; i < profiles.Length; i++)
        {
            ChatProfileSO candidate = profiles[i];
            if (candidate != null
                && string.Equals(ChatRuntime.GetProfileKey(candidate), normalized, System.StringComparison.Ordinal))
            {
                return candidate;
            }
        }

        return null;
    }

    private static ChatProfileSO ResolveProfileById(IReadOnlyList<ChatProfileSO> profiles, string normalizedProfileId)
    {
        if (profiles == null || string.IsNullOrWhiteSpace(normalizedProfileId))
            return null;

        for (int i = 0; i < profiles.Count; i++)
        {
            ChatProfileSO profile = profiles[i];
            if (profile != null
                && string.Equals(ChatRuntime.GetProfileKey(profile), normalizedProfileId, System.StringComparison.Ordinal))
            {
                return profile;
            }
        }

        return null;
    }

    private void EnsureConversationHeader()
    {
        if (chatIn == null)
            return;

        if (backButton != null)
        {
            backButton.onClick.RemoveListener(ShowConversationList);
            backButton.onClick.AddListener(ShowConversationList);
        }

        if (conversationTitleText == null)
        {
            GameObject titleObject = new GameObject(
                "ConversationTitle",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
            titleObject.transform.SetParent(chatIn.transform, false);

            RectTransform rect = titleObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(28f, -16f);
            rect.sizeDelta = new Vector2(-160f, 56f);

            conversationTitleText = titleObject.GetComponent<TMP_Text>();
            conversationTitleText.fontSize = 24f;
            conversationTitleText.alignment = TextAlignmentOptions.MidlineLeft;
            conversationTitleText.raycastTarget = false;
        }
    }

    private void EnsureAddFriendPanel()
    {
        if (addFriendPanel != null)
        {
            addFriendPanel.Configure(profileDatabase);
            addFriendPanel.CloseRequested -= ShowConversationList;
            addFriendPanel.CloseRequested += ShowConversationList;
            addFriendPanel.gameObject.SetActive(false);
        }

        if (addFriendButton != null)
        {
            addFriendButton.onClick.RemoveListener(ShowAddFriendPanel);
            addFriendButton.onClick.AddListener(ShowAddFriendPanel);
        }
    }

    private static Transform FindChildByName(Transform root, string childName)
    {
        if (root == null)
            return null;

        if (root.name == childName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform result = FindChildByName(root.GetChild(i), childName);

            if (result != null)
                return result;
        }

        return null;
    }

    private sealed class ConversationState
    {
        public ConversationState(ChatProfileSO contact, ChatScenarioSession session)
        {
            Contact = contact;
            Session = session;
        }

        public ChatProfileSO Contact { get; }
        public ChatScenarioSession Session { get; }
        public Queue<ChatScenarioSO> PendingScenarios { get; } = new Queue<ChatScenarioSO>();
        public Queue<ChatScenarioSO> InputGateScenarios { get; } = new Queue<ChatScenarioSO>();
        public ChatTargetItem Item { get; set; }
        public string LatestContent { get; set; } = string.Empty;
        public int UnreadCount { get; set; }
        public bool HasUnread => UnreadCount > 0;
        public bool TransitionScheduled { get; set; }
        public bool InputGateTransitionScheduled { get; set; }
        public long LastActivityOrder { get; set; }
    }
}
