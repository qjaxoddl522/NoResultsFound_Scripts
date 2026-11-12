using UnityEngine;
using UnityEngine.Serialization;

[DisallowMultipleComponent]
public class ChatOrgChartSubmissionCoordinator : MonoBehaviour
{
    private const string SubmittedConditionKey = "orgchart.submitted";
    private const string CorrectConditionKey = "orgchart.correct";
    private const string AllCorrectConditionKey = "orgchart.all_correct";
    private const string PartialCorrectConditionKey = "orgchart.partial_correct";
    private const string NoneCorrectConditionKey = "orgchart.none_correct";
    private const string AnyCorrectConditionKey = "orgchart.any_correct";

    [SerializeField] private ChatScenarioSession session;
    [SerializeField] private ChatConditionStore conditionStore;
    [SerializeField] private OSProgramManager programManager;
    [FormerlySerializedAs("documentProgram")]
    [SerializeField] private OSProgramDefinition diagramProgram;
    [FormerlySerializedAs("requireDocumentProgramMatch")]
    [SerializeField] private bool requireDiagramProgramMatch;

    private OrgChartBoard pendingResultBoard;

    private void Awake()
    {
        ResolveReferences();
    }

    private void OnEnable()
    {
        Subscribe();
    }

    private void OnDisable()
    {
        Unsubscribe();
        pendingResultBoard = null;
    }

    public void Configure(ChatScenarioSession nextSession, OSProgramManager nextProgramManager)
    {
        if (session != nextSession)
        {
            Unsubscribe();
            session = nextSession;
            Subscribe();
        }

        if (nextProgramManager != null)
            programManager = nextProgramManager;

        ResolveReferences();
    }

    public bool TrySubmitDroppedOrgChart(OSProgramDefinition submittedProgram)
    {
        ResolveReferences();

        if (session == null || !session.HasOrgChartSubmissionChoice())
            return false;

        OSProgramDefinition targetProgram = ResolveDiagramProgram(submittedProgram);
        if (targetProgram == null)
            return false;

        if (requireDiagramProgramMatch && diagramProgram != null && submittedProgram != diagramProgram)
            return false;

        OrgChartBoard board = FindExistingOrgChartBoard(targetProgram);
        if (board == null)
        {
            SubmitOrgChartWithoutEvaluation();
            return true;
        }

        if (!board.TryEvaluateCurrentSubmissionDetailed(out OrgChartSubmissionResult result))
            return false;

        SetCondition(SubmittedConditionKey, true);
        SetSubmissionResultConditions(result);
        board.CompleteTruthProgressForSubmissionResult(result);
        pendingResultBoard = result.HasAnyCorrect ? board : null;
        session.SubmitOrgChartSubmission();
        return true;
    }

    private void SubmitOrgChartWithoutEvaluation()
    {
        SetCondition(SubmittedConditionKey, true);
        SetSubmissionResultConditions(null);
        pendingResultBoard = null;

        if (session != null)
            session.SubmitOrgChartSubmission();
    }

    private void HandleBranchResponseCompleted(ChatBranch branch, bool passed)
    {
        if (branch == null || !branch.IsOrgChartSubmission)
            return;

        OrgChartBoard board = pendingResultBoard;
        pendingResultBoard = null;

        if (board != null)
            board.ApplyPendingAcceptedFields();
    }

    private OrgChartBoard FindExistingOrgChartBoard(OSProgramDefinition targetProgram)
    {
        if (programManager == null || targetProgram == null)
            return null;

        if (!programManager.TryGetProgramWindow(targetProgram, out OSProgramWindow window) || window == null)
            return null;

        return window.GetComponentInChildren<OrgChartBoard>(true);
    }

    private OSProgramDefinition ResolveDiagramProgram(OSProgramDefinition submittedProgram)
    {
        return diagramProgram != null ? diagramProgram : submittedProgram;
    }

    private void SetCondition(string key, bool value)
    {
        if (conditionStore == null)
            ResolveReferences();

        if (conditionStore != null)
            conditionStore.SetCondition(key, value);
    }

    private void SetSubmissionResultConditions(OrgChartSubmissionResult result)
    {
        bool allCorrect = result != null && result.IsAllCorrect;
        bool partialCorrect = result != null && result.IsPartialCorrect;
        bool noneCorrect = result == null || result.IsNoneCorrect;
        bool anyCorrect = result != null && result.HasAnyCorrect;

        SetCondition(CorrectConditionKey, allCorrect);
        SetCondition(AllCorrectConditionKey, allCorrect);
        SetCondition(PartialCorrectConditionKey, partialCorrect);
        SetCondition(NoneCorrectConditionKey, noneCorrect);
        SetCondition(AnyCorrectConditionKey, anyCorrect);
    }

    private void ResolveReferences()
    {
        if (session == null)
            session = GetComponent<ChatScenarioSession>();

        if (conditionStore == null)
            conditionStore = GetComponent<ChatConditionStore>();
        if (conditionStore == null)
            conditionStore = GetComponentInParent<ChatConditionStore>();
        if (conditionStore == null && session != null)
            conditionStore = session.GetComponent<ChatConditionStore>();
        if (conditionStore == null && session != null)
            conditionStore = session.gameObject.AddComponent<ChatConditionStore>();

        if (programManager == null)
            programManager = GetComponentInParent<OSProgramManager>();
        if (programManager == null)
            programManager = FindFirstObjectByType<OSProgramManager>();
    }

    private void Subscribe()
    {
        if (session == null)
            return;

        session.BranchResponseCompleted -= HandleBranchResponseCompleted;
        session.BranchResponseCompleted += HandleBranchResponseCompleted;
    }

    private void Unsubscribe()
    {
        if (session != null)
            session.BranchResponseCompleted -= HandleBranchResponseCompleted;
    }
}
