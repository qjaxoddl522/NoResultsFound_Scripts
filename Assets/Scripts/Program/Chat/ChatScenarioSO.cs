using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(menuName = "Program/Chat Scenario")]
public class ChatScenarioSO : ScriptableObject
{
    [SerializeField] private string scenarioId;
    [SerializeField] private ChatProfileSO contact;
    [SerializeField] private string entryNodeId;
    [SerializeField] private List<ChatBeat> beats = new List<ChatBeat>();
    [SerializeField] private List<ChatNextScenarioRule> nextScenarioRules = new List<ChatNextScenarioRule>();
#if UNITY_EDITOR
    [NonSerialized] private bool editorLineMigrationQueued;
#endif

    public string ScenarioId => scenarioId;
    public string SaveId => string.IsNullOrWhiteSpace(scenarioId) ? name : scenarioId.Trim();
    public ChatProfileSO Contact => contact;
    public string EntryNodeId => entryNodeId;
    public IReadOnlyList<ChatBeat> Beats => beats;
    public IReadOnlyList<ChatNextScenarioRule> NextScenarioRules => nextScenarioRules;

    public static ChatScenarioSO FindBySaveId(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return null;

        string normalized = id.Trim();
        ChatScenarioSO[] scenarios = Resources.FindObjectsOfTypeAll<ChatScenarioSO>();
        for (int i = 0; i < scenarios.Length; i++)
        {
            ChatScenarioSO scenario = scenarios[i];
            if (scenario != null && string.Equals(scenario.SaveId, normalized, StringComparison.OrdinalIgnoreCase))
                return scenario;
        }

        return null;
    }

    public ChatBeat EntryNode
    {
        get
        {
            if (!string.IsNullOrEmpty(entryNodeId))
            {
                ChatBeat node = GetNode(entryNodeId);

                if (node != null)
                    return node;
            }

            return beats.Count > 0 ? beats[0] : null;
        }
    }

    public ChatBeat GetNode(string nodeId)
    {
        if (string.IsNullOrEmpty(nodeId))
            return null;

        for (int i = 0; i < beats.Count; i++)
        {
            if (beats[i] != null && beats[i].NodeId == nodeId)
                return beats[i];
        }

        return null;
    }

    public int IndexOfNode(ChatBeat node)
    {
        return node == null ? -1 : beats.IndexOf(node);
    }

    public ChatScenarioSO ResolveNextScenario(IChatConditionProvider conditionProvider)
    {
        for (int i = 0; i < nextScenarioRules.Count; i++)
        {
            if (nextScenarioRules[i].IsMet(conditionProvider))
                return nextScenarioRules[i].NextScenario;
        }

        return null;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(scenarioId))
            scenarioId = Guid.NewGuid().ToString("N");

        if (editorLineMigrationQueued)
            return;

        editorLineMigrationQueued = true;
        UnityEditor.EditorApplication.delayCall += Editor_MigrateLinesOnMainThread;
    }

    private void Editor_MigrateLinesOnMainThread()
    {
        editorLineMigrationQueued = false;

        if (beats == null)
            return;

        bool changed = false;
        for (int i = 0; i < beats.Count; i++)
        {
            if (beats[i] != null)
                changed |= beats[i].Editor_EnsureLocalizationData();
        }

        if (changed)
            UnityEditor.EditorUtility.SetDirty(this);
    }

    public List<ChatBeat> Editor_Beats => beats;

    public void Editor_ConfigureIdentity(string id, ChatProfileSO contactProfile = null)
    {
        scenarioId = id?.Trim() ?? string.Empty;
        contact = contactProfile;
    }

    public void Editor_SetEntryNodeId(string nodeId)
    {
        entryNodeId = nodeId;
    }

    public ChatBeat Editor_AddNode(Vector2 position, ChatNodeKind kind = ChatNodeKind.Dialogue)
    {
        ChatBeat node = new ChatBeat();
        node.Editor_SetNodeId(Guid.NewGuid().ToString("N"));
        node.Editor_SetEditorPosition(position);
        node.Editor_SetKind(kind);
        node.Editor_SetLineDelayMode(ChatLineDelayMode.Auto);
        beats.Add(node);
        return node;
    }

    public void Editor_AddNode(ChatBeat node)
    {
        if (node == null)
            return;

        if (string.IsNullOrWhiteSpace(node.NodeId) || GetNode(node.NodeId) != null)
            node.Editor_SetNodeId(Guid.NewGuid().ToString("N"));

        beats.Add(node);
    }

    public void Editor_RemoveNode(ChatBeat node)
    {
        if (node == null)
            return;

        if (entryNodeId == node.NodeId)
            entryNodeId = string.Empty;

        for (int i = 0; i < beats.Count; i++)
        {
            if (beats[i] == null)
                continue;

            ChatBeat other = beats[i];

            if (other.DefaultNextNodeId == node.NodeId)
                other.Editor_SetDefaultNextNodeId(string.Empty);

            ChatBranch branch = other.Editor_Branch;

            if (branch == null)
                continue;

            if (branch.Kind == ChatBranchKind.Choice)
            {
                List<ChatChoice> choices = branch.Editor_Choices;

                for (int c = 0; c < choices.Count; c++)
                {
                    if (choices[c] != null && choices[c].TargetNodeId == node.NodeId)
                        choices[c].Editor_SetTargetNodeId(string.Empty);

                    if (choices[c] != null && choices[c].FailTargetNodeId == node.NodeId)
                        choices[c].Editor_SetFailTargetNodeId(string.Empty);
                }
            }
            else if (branch.Kind == ChatBranchKind.PictureSubmission)
            {
                List<ChatPictureSubmissionRoute> pictureRoutes = branch.Editor_PictureRoutes;

                for (int p = 0; p < pictureRoutes.Count; p++)
                {
                    if (pictureRoutes[p] != null && pictureRoutes[p].TargetNodeId == node.NodeId)
                        pictureRoutes[p].Editor_SetTargetNodeId(string.Empty);
                }

                if (branch.PictureOtherTargetNodeId == node.NodeId)
                    branch.Editor_SetPictureOtherTargetNodeId(string.Empty);
            }
            else if (branch.Kind == ChatBranchKind.OrgChartSubmission)
            {
                if (branch.OrgChartCorrectTargetNodeId == node.NodeId)
                    branch.Editor_SetOrgChartCorrectTargetNodeId(string.Empty);

                if (branch.OrgChartIncorrectTargetNodeId == node.NodeId)
                    branch.Editor_SetOrgChartIncorrectTargetNodeId(string.Empty);
            }
            else if (branch.Kind == ChatBranchKind.TextAnswer)
            {
                if (branch.TextAnswerTargetNodeId == node.NodeId)
                    branch.Editor_SetTextAnswerTargetNodeId(string.Empty);
            }
        }

        beats.Remove(node);
    }
#endif
}

[Serializable]
public class ChatBeat
{
    [SerializeField] private string nodeId;
    [SerializeField] private Vector2 editorPosition;
    [SerializeField] private ChatNodeKind kind;
    [SerializeField] private ChatLine line = new ChatLine();
    [SerializeField] private ChatBranch branch = new ChatBranch();
    [SerializeField] private ChatEndNode endNode = new ChatEndNode();
    [SerializeField, Min(0f)] private float monologueVisibleSeconds = 3f;
    [Tooltip("이 대사 노드에 도달했을 때 즉시 실행할 할 일 추가/완료 액션입니다.")]
    [SerializeField] private TodoNodeAction todoAction = new TodoNodeAction();
    [Tooltip("Optional action raised after this dialogue line has been delivered.")]
    [SerializeField] private ChatNodeAction nodeAction = new ChatNodeAction();
    [Tooltip("분기가 없는 노드가 끝난 뒤 이동할 노드. 비우면 시나리오 종료")]
    [SerializeField] private string defaultNextNodeId;

    [FormerlySerializedAs("choicesDelay")]
    [SerializeField, HideInInspector] private float legacyChoicesDelay;
    [FormerlySerializedAs("choices")]
    [SerializeField, HideInInspector] private List<ChatChoice> legacyChoices = new List<ChatChoice>();

    public string NodeId => nodeId;
    public Vector2 EditorPosition => editorPosition;
    public ChatNodeKind Kind => kind;
    public bool IsEndNode => kind == ChatNodeKind.End;
    public bool IsMonologueNode => kind == ChatNodeKind.Monologue;
    public ChatLine Line => line;
    public float MonologueVisibleSeconds => Mathf.Max(0f, monologueVisibleSeconds);
    public ChatEndNode EndNode => GetOrInitializeEndNode();
    public TodoNodeAction TodoAction => GetOrInitializeTodoAction();
    public ChatNodeAction NodeAction => GetOrInitializeNodeAction();
    public ChatBranch Branch => GetOrInitializeBranch();
    public bool HasBranch => kind == ChatNodeKind.Dialogue && Branch != null && Branch.HasConfiguredData;
    public string DefaultNextNodeId => defaultNextNodeId;

    private ChatEndNode GetOrInitializeEndNode()
    {
        if (endNode == null)
            endNode = new ChatEndNode();

        return endNode;
    }

    private TodoNodeAction GetOrInitializeTodoAction()
    {
        if (todoAction == null)
            todoAction = new TodoNodeAction();

        return todoAction;
    }

    private ChatNodeAction GetOrInitializeNodeAction()
    {
        if (nodeAction == null)
            nodeAction = new ChatNodeAction();

        return nodeAction;
    }

    private ChatBranch GetOrInitializeBranch()
    {
        if (branch == null)
            branch = new ChatBranch();

        MigrateLegacyBranchIfNeeded();
        return branch;
    }

    private void MigrateLegacyBranchIfNeeded()
    {
        if (branch == null || !branch.IsEffectivelyDefault)
            return;

        bool hasLegacyDelay = legacyChoicesDelay > 0f;
        bool hasLegacyChoices = HasLegacyChoices();

        if (!hasLegacyDelay && !hasLegacyChoices)
            return;

        ChatChoice legacySpecialChoice = GetSingleLegacySpecialChoice();

        if (legacySpecialChoice != null && legacySpecialChoice.RequiresPictureSelection)
        {
            branch.InitializePictureSubmission(
                legacyChoicesDelay,
                FindFirstValidSprite(legacySpecialChoice.RequiredPictures),
                legacySpecialChoice.TargetNodeId,
                legacySpecialChoice.FailTargetNodeId);
            return;
        }

        if (legacySpecialChoice != null && legacySpecialChoice.RequiresOrgChartSubmission)
        {
            branch.InitializeOrgChartSubmission(
                legacyChoicesDelay,
                legacySpecialChoice.TargetNodeId,
                legacySpecialChoice.FailTargetNodeId);
            return;
        }

        branch.InitializeChoiceBranch(legacyChoicesDelay, legacyChoices);
    }

    private bool HasLegacyChoices()
    {
        if (legacyChoices == null)
            return false;

        for (int i = 0; i < legacyChoices.Count; i++)
        {
            if (legacyChoices[i] != null)
                return true;
        }

        return false;
    }

    private ChatChoice GetSingleLegacySpecialChoice()
    {
        if (legacyChoices == null || legacyChoices.Count != 1)
            return null;

        ChatChoice choice = legacyChoices[0];

        if (choice == null)
            return null;

        if (choice.RequiresPictureSelection || choice.RequiresOrgChartSubmission)
            return choice;

        return null;
    }

    private static Sprite FindFirstValidSprite(IReadOnlyList<Sprite> sprites)
    {
        if (sprites == null)
            return null;

        for (int i = 0; i < sprites.Count; i++)
        {
            if (sprites[i] != null)
                return sprites[i];
        }

        return null;
    }

#if UNITY_EDITOR
    public ChatBranch Editor_Branch => GetOrInitializeBranch();
    public void Editor_SetNodeId(string id) => nodeId = id;
    public void Editor_SetEditorPosition(Vector2 position) => editorPosition = position;
    public void Editor_SetKind(ChatNodeKind value)
    {
        kind = value;

        if (kind == ChatNodeKind.End)
            defaultNextNodeId = string.Empty;
    }
    public void Editor_SetDefaultNextNodeId(string id) => defaultNextNodeId = id;
    public void Editor_SetNodeAction(string actionId, float delayAfterLine, bool pauseAfterAction)
    {
        GetOrInitializeNodeAction().Editor_Configure(actionId, delayAfterLine, pauseAfterAction);
    }
    public void Editor_SetLineDelay(float value)
    {
        if (line == null)
            line = new ChatLine();

        line.Editor_SetDelay(value);
    }

    public void Editor_SetLineDelayMode(ChatLineDelayMode value)
    {
        if (line == null)
            line = new ChatLine();

        line.Editor_SetDelayMode(value);
    }

    public bool Editor_EnsureBranchMigrated()
    {
        bool shouldMigrate = branch == null || branch.IsEffectivelyDefault;
        bool hasLegacyData = legacyChoicesDelay > 0f || HasLegacyChoices();

        if (!shouldMigrate || !hasLegacyData)
            return false;

        GetOrInitializeBranch();
        return true;
    }

    public void Editor_EnsureLineMigrated()
    {
        if (line == null)
            line = new ChatLine();

        line.Editor_MigrateLegacyPicturesIfNeeded();
    }

    public bool Editor_EnsureLocalizationData()
    {
        if (line == null)
            line = new ChatLine();

        line.Editor_MigrateLegacyPicturesIfNeeded();
        bool changed = false;

        ChatBranch activeBranch = GetOrInitializeBranch();
        if (activeBranch != null)
        {
            if (activeBranch.Kind == ChatBranchKind.Choice)
            {
                List<ChatChoice> activeChoices = activeBranch.Editor_Choices;
                for (int i = 0; i < activeChoices.Count; i++)
                {
                    if (activeChoices[i] != null)
                        changed |= activeChoices[i].Editor_EnsureLocalizationId();
                }
            }
            else if (activeBranch.Kind == ChatBranchKind.TextAnswer)
            {
                changed |= activeBranch.TextAnswer.Editor_EnsureLocalizationData();
            }
        }

        return changed;
    }

    public void Editor_ClearLocalizationIdentities()
    {
        if (line != null)
            line.Editor_ClearLocalizationIdentity();

        ChatBranch activeBranch = GetOrInitializeBranch();
        if (activeBranch == null)
            return;

        List<ChatChoice> activeChoices = activeBranch.Editor_Choices;
        for (int i = 0; i < activeChoices.Count; i++)
        {
            if (activeChoices[i] != null)
                activeChoices[i].Editor_ClearLocalizationIdentity();
        }

        activeBranch.TextAnswer.Editor_ClearLocalizationIdentity();
    }

    public ChatBeat Editor_CloneForClipboard(Vector2 relativePosition)
    {
        ChatBeat clone = JsonUtility.FromJson<ChatBeat>(JsonUtility.ToJson(this));
        clone.Editor_SetEditorPosition(relativePosition);
        return clone;
    }

    public ChatBeat Editor_CloneWithNewId(Vector2 position)
    {
        ChatBeat clone = JsonUtility.FromJson<ChatBeat>(JsonUtility.ToJson(this));
        clone.Editor_SetNodeId(Guid.NewGuid().ToString("N"));
        clone.Editor_SetEditorPosition(position);
        clone.Editor_ClearLocalizationIdentities();
        return clone;
    }
#endif
}

[Serializable]
public sealed class ChatNodeAction
{
    [SerializeField] private string actionId;
    [SerializeField, Min(0f)] private float delayAfterLine;
    [SerializeField] private bool pauseAfterAction;

    public string ActionId => actionId == null ? string.Empty : actionId.Trim();
    public float DelayAfterLine => Mathf.Max(0f, delayAfterLine);
    public bool PauseAfterAction => pauseAfterAction;
    public bool HasAction => !string.IsNullOrWhiteSpace(actionId);

#if UNITY_EDITOR
    public void Editor_Configure(string id, float delay, bool pause)
    {
        actionId = id?.Trim() ?? string.Empty;
        delayAfterLine = Mathf.Max(0f, delay);
        pauseAfterAction = pause;
    }
#endif
}

public enum ChatNodeKind
{
    [InspectorName("대사")]
    Dialogue = 0,
    [InspectorName("종료")]
    End = 1,
    [InspectorName("혼잣말")]
    Monologue = 2
}

[Serializable]
public class ChatEndNode
{
    [Tooltip("이 종료 노드에서 실행할 동작 ID입니다. ChatEndActionRouter와 엔딩 시스템에 함께 전달됩니다.")]
    [SerializeField] private string actionId;
    [Tooltip("종료 노드에 도달한 뒤 액션을 실행하기까지 기다릴 시간(초)입니다.")]
    [Min(0f)]
    [InspectorName("액션 시작 시간 (초)")]
    [SerializeField] private float actionStartDelay;
    [Tooltip("이 종료 노드 도달 시 OSDesktop의 TempEnd를 활성화합니다.")]
    [SerializeField] private bool activateTempEnd;

    public string ActionId => actionId;
    public float ActionStartDelay => Mathf.Max(0f, actionStartDelay);
    public bool ActivateTempEnd => activateTempEnd;
}

public enum ChatBranchKind
{
    Choice = 0,
    PictureSubmission = 1,
    OrgChartSubmission = 2,
    TextAnswer = 3
}

[Serializable]
public class ChatBranch
{
    [SerializeField] private ChatBranchKind kind;
    [SerializeField] private float delay;
    [SerializeField] private List<ChatChoice> choices = new List<ChatChoice>();

    [Header("Picture Submission")]
    [SerializeField] private List<ChatPictureSubmissionRoute> pictureRoutes = new List<ChatPictureSubmissionRoute>();
    [FormerlySerializedAs("pictureMatchTargetNodeId")]
    [SerializeField, HideInInspector] private string legacyPictureMatchTargetNodeId;
    [FormerlySerializedAs("targetPicture")]
    [SerializeField, HideInInspector] private Sprite legacyTargetPicture;
    [SerializeField] private string pictureOtherTargetNodeId;

    [Header("Org Chart Submission")]
    [SerializeField] private string orgChartCorrectTargetNodeId;
    [SerializeField] private string orgChartIncorrectTargetNodeId;

    [Header("Text Answer")]
    [SerializeField] private ChatTextAnswer textAnswer = new ChatTextAnswer();
    [SerializeField, HideInInspector] private string textAnswerTargetNodeId;

    public ChatBranchKind Kind => kind;
    public float Delay => delay;
    public IReadOnlyList<ChatChoice> Choices => choices;
    public IReadOnlyList<ChatPictureSubmissionRoute> PictureRoutes => GetPictureRoutes();
    public string PictureOtherTargetNodeId => pictureOtherTargetNodeId;
    public string OrgChartCorrectTargetNodeId => orgChartCorrectTargetNodeId;
    public string OrgChartIncorrectTargetNodeId => orgChartIncorrectTargetNodeId;
    public ChatTextAnswer TextAnswer => GetTextAnswer();
    public string TextAnswerTargetNodeId => textAnswerTargetNodeId;
    public bool IsChoice => kind == ChatBranchKind.Choice;
    public bool IsPictureSubmission => kind == ChatBranchKind.PictureSubmission;
    public bool IsOrgChartSubmission => kind == ChatBranchKind.OrgChartSubmission;
    public bool IsTextAnswer => kind == ChatBranchKind.TextAnswer;
    public bool HasConfiguredData
    {
        get
        {
            switch (kind)
            {
                case ChatBranchKind.PictureSubmission:
                    return true;

                case ChatBranchKind.OrgChartSubmission:
                    return true;

                case ChatBranchKind.TextAnswer:
                    return true;

                default:
                    return choices != null && choices.Count > 0;
            }
        }
    }

    public bool IsEffectivelyDefault
    {
        get
        {
            return kind == ChatBranchKind.Choice
                && Mathf.Approximately(delay, 0f)
                && (choices == null || choices.Count == 0)
                && (pictureRoutes == null || pictureRoutes.Count == 0)
                && string.IsNullOrWhiteSpace(legacyPictureMatchTargetNodeId)
                && legacyTargetPicture == null
                && string.IsNullOrWhiteSpace(pictureOtherTargetNodeId)
                && string.IsNullOrWhiteSpace(orgChartCorrectTargetNodeId)
                && string.IsNullOrWhiteSpace(orgChartIncorrectTargetNodeId)
                && (textAnswer == null || textAnswer.IsEffectivelyDefault)
                && string.IsNullOrWhiteSpace(textAnswerTargetNodeId);
        }
    }

    private ChatTextAnswer GetTextAnswer()
    {
        if (textAnswer == null)
            textAnswer = new ChatTextAnswer();

        return textAnswer;
    }

    private IReadOnlyList<ChatPictureSubmissionRoute> GetPictureRoutes()
    {
        if (pictureRoutes == null)
            pictureRoutes = new List<ChatPictureSubmissionRoute>();

        MigrateLegacyPictureSubmissionIfNeeded();
        return pictureRoutes;
    }

    private void MigrateLegacyPictureSubmissionIfNeeded()
    {
        if (pictureRoutes == null)
            pictureRoutes = new List<ChatPictureSubmissionRoute>();

        if (legacyTargetPicture != null || !string.IsNullOrWhiteSpace(legacyPictureMatchTargetNodeId))
        {
            pictureRoutes.Add(new ChatPictureSubmissionRoute(legacyTargetPicture, legacyPictureMatchTargetNodeId));
            legacyTargetPicture = null;
            legacyPictureMatchTargetNodeId = string.Empty;
        }
    }

    public ChatPictureSubmissionRoute FindMatchingPictureRoute(IReadOnlyList<Sprite> selectedPictures)
    {
        IReadOnlyList<ChatPictureSubmissionRoute> routes = GetPictureRoutes();

        if (selectedPictures == null || routes == null)
            return null;

        for (int r = 0; r < routes.Count; r++)
        {
            ChatPictureSubmissionRoute route = routes[r];

            if (route == null || route.Picture == null)
                continue;

            for (int i = 0; i < selectedPictures.Count; i++)
            {
                if (selectedPictures[i] == route.Picture)
                    return route;
            }
        }

        return null;
    }

    public string ResolvePictureTargetNodeId(IReadOnlyList<Sprite> selectedPictures)
    {
        ChatPictureSubmissionRoute route = FindMatchingPictureRoute(selectedPictures);
        return route != null ? route.TargetNodeId : pictureOtherTargetNodeId;
    }

    public string ResolveOrgChartTargetNodeId(bool correct)
    {
        return correct ? orgChartCorrectTargetNodeId : orgChartIncorrectTargetNodeId;
    }

    public string ResolveTextAnswerTargetNodeId()
    {
        return textAnswerTargetNodeId;
    }

    public void InitializeChoiceBranch(float branchDelay, IReadOnlyList<ChatChoice> branchChoices)
    {
        kind = ChatBranchKind.Choice;
        delay = branchDelay;
        pictureRoutes.Clear();
        legacyPictureMatchTargetNodeId = string.Empty;
        legacyTargetPicture = null;
        pictureOtherTargetNodeId = string.Empty;
        orgChartCorrectTargetNodeId = string.Empty;
        orgChartIncorrectTargetNodeId = string.Empty;
        textAnswerTargetNodeId = string.Empty;

        choices.Clear();

        if (branchChoices == null)
            return;

        for (int i = 0; i < branchChoices.Count; i++)
        {
            if (branchChoices[i] != null)
                choices.Add(branchChoices[i]);
        }
    }

    public void InitializePictureSubmission(float branchDelay, Sprite requiredPicture, string matchTargetNodeId, string otherTargetNodeId)
    {
        kind = ChatBranchKind.PictureSubmission;
        delay = branchDelay;
        pictureRoutes.Clear();
        pictureRoutes.Add(new ChatPictureSubmissionRoute(requiredPicture, matchTargetNodeId));
        legacyPictureMatchTargetNodeId = string.Empty;
        legacyTargetPicture = null;
        pictureOtherTargetNodeId = otherTargetNodeId;
        orgChartCorrectTargetNodeId = string.Empty;
        orgChartIncorrectTargetNodeId = string.Empty;
        textAnswerTargetNodeId = string.Empty;
        choices.Clear();
    }

    public void InitializeOrgChartSubmission(float branchDelay, string correctTargetNodeId, string incorrectTargetNodeId)
    {
        kind = ChatBranchKind.OrgChartSubmission;
        delay = branchDelay;
        pictureRoutes.Clear();
        legacyPictureMatchTargetNodeId = string.Empty;
        legacyTargetPicture = null;
        pictureOtherTargetNodeId = string.Empty;
        orgChartCorrectTargetNodeId = correctTargetNodeId;
        orgChartIncorrectTargetNodeId = incorrectTargetNodeId;
        textAnswerTargetNodeId = string.Empty;
        choices.Clear();
    }

#if UNITY_EDITOR
    public List<ChatChoice> Editor_Choices => choices;
    public List<ChatPictureSubmissionRoute> Editor_PictureRoutes
    {
        get
        {
            GetPictureRoutes();
            return pictureRoutes;
        }
    }

    public void Editor_SetKind(ChatBranchKind value) => kind = value;
    public void Editor_SetDelay(float value) => delay = value;
    public void Editor_SetPictureOtherTargetNodeId(string value) => pictureOtherTargetNodeId = value;
    public void Editor_SetOrgChartCorrectTargetNodeId(string value) => orgChartCorrectTargetNodeId = value;
    public void Editor_SetOrgChartIncorrectTargetNodeId(string value) => orgChartIncorrectTargetNodeId = value;
    public void Editor_SetTextAnswerTargetNodeId(string value) => textAnswerTargetNodeId = value;
#endif
}

[Serializable]
public class ChatPictureSubmissionRoute
{
    [SerializeField] private Sprite picture;
    [SerializeField] private string targetNodeId;

    public ChatPictureSubmissionRoute(Sprite picture, string targetNodeId)
    {
        this.picture = picture;
        this.targetNodeId = targetNodeId;
    }

    public Sprite Picture => picture;
    public string TargetNodeId => targetNodeId;

#if UNITY_EDITOR
    public void Editor_SetTargetNodeId(string value) => targetNodeId = value;
#endif
}

[Serializable]
public class ChatTextAnswer
{
    [Tooltip("플레이어가 입력해야 하는 정답입니다. 정답을 입력한 뒤 Enter 또는 전송 버튼을 누르면 Suffix Text가 자동으로 붙어 전송됩니다.")]
    [SerializeField, HideInInspector] private List<string> acceptedAnswers = new List<string>();
    [SerializeField] private List<ChatAcceptedAnswer> localizedAcceptedAnswers = new List<ChatAcceptedAnswer>();
    [TextArea(1, 3)]
    [Tooltip("정답을 전송할 때 자동으로 붙일 문장입니다. 예: \" 입니다.\"")]
    [SerializeField] private string suffixText;
    [SerializeField, HideInInspector] private string suffixLocalizationKey;
    [Tooltip("영문 대소문자를 구분하지 않고 정답을 판정합니다.")]
    [SerializeField] private bool ignoreCase = true;

    public IReadOnlyList<ChatAcceptedAnswer> AcceptedAnswers => GetAcceptedAnswers();
    public string SourceSuffixText => suffixText ?? string.Empty;
    public string SuffixLocalizationKey => suffixLocalizationKey ?? string.Empty;
    public string SuffixText => string.IsNullOrWhiteSpace(SourceSuffixText)
        ? string.Empty
        : ChatTextResolver.Resolve(SuffixLocalizationKey, SourceSuffixText);
    public bool IgnoreCase => ignoreCase;
    public bool HasAcceptedAnswer => FindFirstAcceptedAnswer() != null;
    public bool IsEffectivelyDefault => !HasAcceptedAnswer
        && string.IsNullOrEmpty(SourceSuffixText)
        && ignoreCase;

    public bool TryMatchAnswerPrefix(string input, out string acceptedAnswer)
    {
        acceptedAnswer = null;
        string normalizedInput = NormalizeAnswer(input);
        IReadOnlyList<ChatAcceptedAnswer> answers = GetAcceptedAnswers();

        for (int i = 0; i < answers.Count; i++)
        {
            ChatAcceptedAnswer answer = answers[i];

            if (answer == null)
                continue;

            string localizedAnswer = answer.Text;
            string sourceAnswer = answer.SourceText;
            if (TryMatchCandidate(normalizedInput, localizedAnswer, out acceptedAnswer)
                || (!string.Equals(localizedAnswer, sourceAnswer, StringComparison.Ordinal)
                    && TryMatchCandidate(normalizedInput, sourceAnswer, out acceptedAnswer)))
                return true;
        }

        return false;
    }

    public bool IsSubmittedTextCorrect(string submittedText, out string acceptedAnswer)
    {
        acceptedAnswer = null;
        string normalizedSubmitted = NormalizeAnswer(submittedText);
        IReadOnlyList<ChatAcceptedAnswer> answers = GetAcceptedAnswers();
        var checkedCandidates = new HashSet<string>(StringComparer.Ordinal);

        for (int i = 0; i < answers.Count; i++)
        {
            ChatAcceptedAnswer answer = answers[i];

            if (answer == null)
                continue;

            string localizedAnswer = answer.Text;
            string sourceAnswer = answer.SourceText;
            string localizedSuffix = SuffixText;
            string sourceSuffix = SourceSuffixText;

            if (TryMatchSubmittedCandidate(normalizedSubmitted, localizedAnswer, localizedSuffix, checkedCandidates, out acceptedAnswer)
                || TryMatchSubmittedCandidate(normalizedSubmitted, sourceAnswer, localizedSuffix, checkedCandidates, out acceptedAnswer)
                || TryMatchSubmittedCandidate(normalizedSubmitted, localizedAnswer, sourceSuffix, checkedCandidates, out acceptedAnswer)
                || TryMatchSubmittedCandidate(normalizedSubmitted, sourceAnswer, sourceSuffix, checkedCandidates, out acceptedAnswer))
                return true;
        }

        return false;
    }

    private ChatAcceptedAnswer FindFirstAcceptedAnswer()
    {
        IReadOnlyList<ChatAcceptedAnswer> answers = GetAcceptedAnswers();

        for (int i = 0; i < answers.Count; i++)
        {
            if (answers[i] != null && !string.IsNullOrWhiteSpace(answers[i].SourceText))
                return answers[i];
        }

        return null;
    }

    private List<ChatAcceptedAnswer> GetAcceptedAnswers()
    {
        localizedAcceptedAnswers ??= new List<ChatAcceptedAnswer>();

        if (localizedAcceptedAnswers.Count == 0 && acceptedAnswers != null)
        {
            for (int i = 0; i < acceptedAnswers.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(acceptedAnswers[i]))
                    localizedAcceptedAnswers.Add(new ChatAcceptedAnswer(acceptedAnswers[i]));
            }
        }

        return localizedAcceptedAnswers;
    }

    private bool TryMatchCandidate(string normalizedInput, string candidate, out string matched)
    {
        matched = null;

        if (string.IsNullOrWhiteSpace(candidate)
            || !string.Equals(normalizedInput, NormalizeAnswer(candidate), StringComparison.Ordinal))
        {
            return false;
        }

        matched = candidate;
        return true;
    }

    private bool TryMatchSubmittedCandidate(
        string normalizedInput,
        string answer,
        string suffix,
        HashSet<string> checkedCandidates,
        out string matchedAnswer)
    {
        matchedAnswer = null;

        if (string.IsNullOrWhiteSpace(answer))
            return false;

        string normalizedCandidate = NormalizeAnswer(answer + (suffix ?? string.Empty));
        if (!checkedCandidates.Add(normalizedCandidate)
            || !string.Equals(normalizedInput, normalizedCandidate, StringComparison.Ordinal))
        {
            return false;
        }

        matchedAnswer = answer;
        return true;
    }

    private string NormalizeAnswer(string value)
    {
        string normalized = (value ?? string.Empty).Trim().Normalize(NormalizationForm.FormKC);
        return ignoreCase ? normalized.ToLowerInvariant() : normalized;
    }

#if UNITY_EDITOR
    public List<ChatAcceptedAnswer> Editor_AcceptedAnswers => GetAcceptedAnswers();

    public bool Editor_MigrateLegacyAcceptedAnswers()
    {
        localizedAcceptedAnswers ??= new List<ChatAcceptedAnswer>();
        bool changed = false;

        if (acceptedAnswers != null)
        {
            for (int i = 0; i < acceptedAnswers.Count; i++)
            {
                string legacyAnswer = acceptedAnswers[i];
                if (string.IsNullOrWhiteSpace(legacyAnswer) || ContainsSourceAnswer(legacyAnswer))
                    continue;

                localizedAcceptedAnswers.Add(new ChatAcceptedAnswer(legacyAnswer));
                changed = true;
            }

            if (acceptedAnswers.Count > 0)
            {
                acceptedAnswers.Clear();
                changed = true;
            }
        }

        return changed;
    }

    public bool Editor_EnsureLocalizationData()
    {
        bool changed = Editor_MigrateLegacyAcceptedAnswers();
        List<ChatAcceptedAnswer> answers = GetAcceptedAnswers();

        for (int i = 0; i < answers.Count; i++)
        {
            if (answers[i] != null)
                changed |= answers[i].Editor_EnsureAnswerId();
        }

        return changed;
    }

    public void Editor_SetSuffixLocalizationKey(string key) => suffixLocalizationKey = key ?? string.Empty;

    public void Editor_ClearLocalizationIdentity()
    {
        suffixLocalizationKey = string.Empty;
        List<ChatAcceptedAnswer> answers = GetAcceptedAnswers();

        for (int i = 0; i < answers.Count; i++)
        {
            if (answers[i] != null)
                answers[i].Editor_ClearLocalizationIdentity();
        }
    }

    private bool ContainsSourceAnswer(string source)
    {
        for (int i = 0; i < localizedAcceptedAnswers.Count; i++)
        {
            ChatAcceptedAnswer answer = localizedAcceptedAnswers[i];
            if (answer != null && string.Equals(answer.SourceText, source, StringComparison.Ordinal))
                return true;
        }

        return false;
    }
#endif
}

[Serializable]
public class ChatAcceptedAnswer
{
    [SerializeField, HideInInspector] private string answerId;
    [TextArea(1, 3)]
    [SerializeField] private string sourceText;
    [SerializeField, HideInInspector] private string localizationKey;

    public ChatAcceptedAnswer()
    {
    }

    public ChatAcceptedAnswer(string sourceText)
    {
        this.sourceText = sourceText ?? string.Empty;
    }

    public string AnswerId => answerId ?? string.Empty;
    public string SourceText => sourceText ?? string.Empty;
    public string LocalizationKey => localizationKey ?? string.Empty;
    public string Text => string.IsNullOrWhiteSpace(SourceText)
        ? string.Empty
        : ChatTextResolver.Resolve(LocalizationKey, SourceText);

#if UNITY_EDITOR
    public bool Editor_EnsureAnswerId()
    {
        if (!string.IsNullOrWhiteSpace(answerId))
            return false;

        answerId = Guid.NewGuid().ToString("N");
        return true;
    }

    public void Editor_SetLocalizationKey(string key) => localizationKey = key ?? string.Empty;

    public void Editor_ClearLocalizationIdentity()
    {
        answerId = string.Empty;
        localizationKey = string.Empty;
    }
#endif
}

[Serializable]
public class ChatLine : ISerializationCallbackReceiver
{
    private const float LegacyDefaultDelay = 1.5f;
    private const float AutoDelayBaseSeconds = 0.6f;
    private const float AutoDelayPerCharacterSeconds = 0.075f;
    private const float AutoDelayMinimumSeconds = 0.5f;
    private const float AutoDelayMaximumSeconds = 1.5f;
    private const float AutoPhotoDelaySeconds = 1.2f;

    [SerializeField] private ChatMessageKind messageKind;
    [SerializeField] private ChatSpeaker speaker;
    [TextArea(2, 5)]
    [SerializeField] private string text;
    [SerializeField, HideInInspector] private string localizationKey;
    [SerializeField] private Sprite picture;
    [FormerlySerializedAs("pictures")]
    [SerializeField, HideInInspector] private List<Sprite> legacyPictures = new List<Sprite>();
    [FormerlySerializedAs("delay")]
    [SerializeField] private float manualDelay = LegacyDefaultDelay;
    [SerializeField] private ChatLineDelayMode delayMode = ChatLineDelayMode.Auto;
    [SerializeField, HideInInspector] private bool delayModeInitialized;

    [Header("File Message")]
    [Tooltip("Message Kind가 File일 때 설치/다운로드할 OS 파일 노드. 프로그램 파일은 바탕화면 아이콘을 활성화하고, 일반 파일은 Downloads에 추가합니다.")]
    [SerializeField] private OSFileNodeSO attachmentFileNode;
    [Tooltip("Legacy: File 타입에서 클릭 시 설치할 프로그램")]
    [SerializeField] private OSProgramDefinition attachmentProgram;

    public virtual ChatMessageKind MessageKind => messageKind;
    public virtual ChatSpeaker Speaker => speaker;
    public virtual string SourceText => text ?? string.Empty;
    public virtual string LocalizationKey => localizationKey ?? string.Empty;
    public virtual string Text => string.IsNullOrWhiteSpace(SourceText)
        ? string.Empty
        : ChatTextResolver.Resolve(LocalizationKey, SourceText);
    public virtual float Delay => UsesManualDelayOnly || delayMode == ChatLineDelayMode.Manual
        ? Mathf.Max(0f, manualDelay)
        : CalculateAutoDelay(Text, AttachmentDisplayLabel, MessageKind, PictureCount);
    public virtual Sprite Picture => picture != null ? picture : FindFirstValidSprite(legacyPictures);
    public virtual IReadOnlyList<Sprite> Pictures => Picture != null ? new[] { Picture } : Array.Empty<Sprite>();
    public ChatLineDelayMode DelayMode => delayMode;
    public float ManualDelay => Mathf.Max(0f, manualDelay);
    public float AutoDelay => CalculateAutoDelay(Text, AttachmentDisplayLabel, MessageKind, PictureCount);
    public bool UsesManualDelayOnly => MessageKind == ChatMessageKind.Photo || MessageKind == ChatMessageKind.File;
    public virtual OSFileNodeSO AttachmentFileNode => attachmentFileNode;
    public virtual OSProgramDefinition AttachmentProgram => attachmentProgram;
    public string AttachmentDisplayLabel
    {
        get
        {
            if (HasFileAttachment && AttachmentFileNode != null)
                return AttachmentFileNode.DisplayName;

            if (HasFileAttachment && AttachmentProgram != null)
                return AttachmentProgram.name;

            return string.Empty;
        }
    }
    public bool HasPictures => MessageKind == ChatMessageKind.Photo && PictureCount > 0;
    public bool HasFileAttachment => MessageKind == ChatMessageKind.File
        && (AttachmentFileNode != null || AttachmentProgram != null);
    public int PictureCount => CountValidPictures(Pictures);
    public bool HasAttachment => HasFileAttachment;
    public virtual bool IsOrgChartSubmission => false;

#if UNITY_EDITOR
    public void Editor_SetSpeaker(ChatSpeaker value)
    {
        speaker = value;
    }

    public void Editor_SetSourceText(string value)
    {
        text = value ?? string.Empty;
    }
#endif

    public static float CalculateAutoDelay(string text, string attachmentLabel = null)
    {
        return CalculateAutoDelay(text, attachmentLabel, ChatMessageKind.Text, 0);
    }

    public static float CalculateAutoDelay(
        string text,
        string attachmentLabel,
        ChatMessageKind messageKind,
        int pictureCount)
    {
        string source = !string.IsNullOrWhiteSpace(text) ? text : attachmentLabel;
        int visibleCharacterCount = CountVisibleCharacters(source);

        if (messageKind == ChatMessageKind.Photo && pictureCount > 0)
            return AutoPhotoDelaySeconds;

        if (visibleCharacterCount <= 0)
            return 0f;

        float delay = AutoDelayBaseSeconds + visibleCharacterCount * AutoDelayPerCharacterSeconds;
        return Mathf.Clamp(delay, AutoDelayMinimumSeconds, AutoDelayMaximumSeconds);
    }

    public void OnBeforeSerialize()
    {
    }

    public void OnAfterDeserialize()
    {
        MigrateDelayModeIfNeeded();
    }

    private void MigrateLegacyPicturesIfNeeded()
    {
        if (picture != null)
            return;

        picture = FindFirstValidSprite(legacyPictures);
    }

    private void MigrateDelayModeIfNeeded()
    {
        if (delayModeInitialized)
            return;

        delayMode = Mathf.Approximately(manualDelay, LegacyDefaultDelay)
            ? ChatLineDelayMode.Auto
            : ChatLineDelayMode.Manual;
        delayModeInitialized = true;
    }

    private static int CountVisibleCharacters(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return 0;

        int count = 0;

        for (int i = 0; i < value.Length; i++)
        {
            if (!char.IsWhiteSpace(value[i]))
                count++;
        }

        return count;
    }

    private static int CountValidPictures(IReadOnlyList<Sprite> source)
    {
        if (source == null)
            return 0;

        int count = 0;
        for (int i = 0; i < source.Count; i++)
        {
            if (source[i] != null)
                count++;
        }

        return count;
    }

    private static Sprite FindFirstValidSprite(IReadOnlyList<Sprite> source)
    {
        if (source == null)
            return null;

        for (int i = 0; i < source.Count; i++)
        {
            if (source[i] != null)
                return source[i];
        }

        return null;
    }

#if UNITY_EDITOR
    public void Editor_MigrateLegacyPicturesIfNeeded()
    {
        MigrateLegacyPicturesIfNeeded();
    }

    public void Editor_SetDelay(float value)
    {
        manualDelay = value;
        delayMode = ChatLineDelayMode.Manual;
        delayModeInitialized = true;
    }

    public void Editor_SetDelayMode(ChatLineDelayMode value)
    {
        delayMode = value;
        delayModeInitialized = true;
    }

    public void Editor_SetLocalizationKey(string key) => localizationKey = key ?? string.Empty;

    public void Editor_ClearLocalizationIdentity()
    {
        localizationKey = string.Empty;
    }
#endif
}

public enum ChatMessageKind
{
    Text = 0,
    Photo = 1,
    File = 2
}

public enum ChatLineDelayMode
{
    Auto = 0,
    Manual = 1
}

[Serializable]
public class ChatChoice
{
    public const string OrgChartCorrectConditionKey = "orgchart.correct";

    [SerializeField] private string choiceId;
    [TextArea(1, 3)]
    [SerializeField] private string text;
    [SerializeField, HideInInspector] private string localizationId;
    [SerializeField, HideInInspector] private string localizationKey;
    [Tooltip("이 입력 텍스트가 사용된 뒤 이동할 노드. 비우면 시나리오 종료")]
    [SerializeField] private string targetNodeId;
    [Tooltip("이 입력 텍스트를 사용하기 위해 모두 충족해야 하는 조건")]
    [SerializeField] private List<ChatCondition> conditions = new List<ChatCondition>();
    [Tooltip("조건이 충족되지 않은 상태에서 입력을 시도했을 때 이동할 노드")]
    [SerializeField] private string failTargetNodeId;
    [Tooltip("모든 조건이 충족될 때까지 이 답장의 입력 UI를 숨깁니다.")]
    [SerializeField] private bool deferInputUntilConditionsMet;

    [Header("Legacy")]
    [SerializeField, HideInInspector] private bool requiresPictureSelection;
    [SerializeField, HideInInspector] private List<Sprite> requiredPictures = new List<Sprite>();
    [SerializeField, HideInInspector] private bool requiresOrgChartSubmission;

    public string ChoiceId => choiceId;
    public string LocalizationId => localizationId ?? string.Empty;
    public string SourceText => text ?? string.Empty;
    public string LocalizationKey => localizationKey ?? string.Empty;
    public string Text => string.IsNullOrWhiteSpace(SourceText)
        ? string.Empty
        : ChatTextResolver.Resolve(LocalizationKey, SourceText);
    public string TargetNodeId => targetNodeId;
    public string FailTargetNodeId => failTargetNodeId;
    public bool DeferInputUntilConditionsMet => deferInputUntilConditionsMet;
    public IReadOnlyList<ChatCondition> Conditions => conditions;
    public bool HasConditions => conditions.Count > 0;
    public bool HasFailureBranch => HasConditions || !string.IsNullOrWhiteSpace(failTargetNodeId);
    public bool RequiresPictureSelection => requiresPictureSelection;
    public IReadOnlyList<Sprite> RequiredPictures => requiredPictures;
    public bool RequiresOrgChartSubmission => requiresOrgChartSubmission;

    public bool AreConditionsMet(IChatConditionProvider conditionProvider)
    {
        for (int i = 0; i < conditions.Count; i++)
        {
            if (!conditions[i].IsMet())
                return false;
        }

        return true;
    }

#if UNITY_EDITOR
    public void Editor_SetTargetNodeId(string id) => targetNodeId = id;
    public void Editor_SetFailTargetNodeId(string id) => failTargetNodeId = id;

    public bool Editor_EnsureLocalizationId()
    {
        if (!string.IsNullOrWhiteSpace(localizationId))
            return false;

        localizationId = Guid.NewGuid().ToString("N");
        return true;
    }

    public void Editor_SetLocalizationKey(string key) => localizationKey = key ?? string.Empty;

    public void Editor_ClearLocalizationIdentity()
    {
        localizationId = string.Empty;
        localizationKey = string.Empty;
    }
#endif
}

[Serializable]
public class ChatNextScenarioRule
{
    [SerializeField] private ChatScenarioSO nextScenario;
    [SerializeField] private List<ChatCondition> conditions = new List<ChatCondition>();

    public ChatScenarioSO NextScenario => nextScenario;
    public IReadOnlyList<ChatCondition> Conditions => conditions;

    public bool IsMet(IChatConditionProvider conditionProvider)
    {
        if (nextScenario == null)
            return false;

        for (int i = 0; i < conditions.Count; i++)
        {
            if (!conditions[i].IsMet())
                return false;
        }

        return true;
    }
}

[Serializable]
public class ChatCondition
{
    [Tooltip("사이트가 지정되지 않은 경우 이 프로그램의 설치(아이콘 활성) 여부로 판정")]
    [SerializeField] private OSProgramDefinition requiredProgram;
    [Tooltip("지정하면 Browser에서 이 사이트에 한 번이라도 정상 접속했는지 판정. 프로그램 조건보다 우선")]
    [SerializeField] private ProgramBrowserSiteData requiredSite;
    [Tooltip("사이트 또는 프로그램 판정 결과가 이 값과 같아야 조건 충족")]
    [SerializeField] private bool expectedValue = true;

    public OSProgramDefinition RequiredProgram => requiredProgram;
    public ProgramBrowserSiteData RequiredSite => requiredSite;
    public bool ExpectedValue => expectedValue;

    public bool IsMet()
    {
        if (requiredSite != null)
            return WebsiteSessionState.HasVisited(requiredSite.Address) == expectedValue;

        if (requiredProgram != null)
            return IsProgramInstalled(requiredProgram) == expectedValue;

        return true;
    }

    private static bool IsProgramInstalled(OSProgramDefinition program)
    {
        OSProgramIcon icon = OSProgramAttachmentAction.FindProgramIcon(program);
        return icon != null && icon.gameObject.activeSelf;
    }
}

public enum ChatSpeaker
{
    Contact,
    Player,
    System
}
