using UnityEngine;

[DisallowMultipleComponent]
public sealed class BoardPresentationController : RoomInteractable
{
    [Header("Board Content")]
    [SerializeField] private GameObject personalLifeRoot;
    [SerializeField] private GameObject caseBoardRoot;
    [SerializeField] private Collider boardInteractionCollider;

    [Header("Prompts")]
    [SerializeField] private string clearPersonalBoardPrompt = "보드 정리하기";
    [SerializeField] private string installCaseBoardPrompt = "조직도 붙이기";

    [Header("Sound")]
    [SerializeField] private string installCaseBoardSoundEventId = "board_case_chart_attach";

    public EvidenceBoardPresentationStage CurrentStage => EvidenceBoardRuntime.PresentationStage;

    public override string PromptText => CurrentStage == EvidenceBoardPresentationStage.Empty
        ? installCaseBoardPrompt
        : clearPersonalBoardPrompt;

    private void Awake()
    {
        ResolveReferences();
    }

    private void OnEnable()
    {
        EvidenceBoardRuntime.PresentationStageChanged -= HandlePresentationStageChanged;
        EvidenceBoardRuntime.PresentationStageChanged += HandlePresentationStageChanged;
        ApplyPresentationStage(CurrentStage);
    }

    private void OnDisable()
    {
        EvidenceBoardRuntime.PresentationStageChanged -= HandlePresentationStageChanged;
    }

    public void UnlockBoard()
    {
        TryUnlockBoard();
    }

    public bool TryUnlockBoard()
    {
        if (CurrentStage != EvidenceBoardPresentationStage.PersonalLocked)
            return false;

        return EvidenceBoardRuntime.SetPresentationStage(EvidenceBoardPresentationStage.PersonalReady);
    }

    public override bool CanInteract(RoomInteractionController interactor)
    {
        return IsBoardTransitionInteractable()
            && base.CanInteract(interactor);
    }

    public override bool ShouldShowHoverFeedback(RoomInteractionController interactor)
    {
        return CanInteract(interactor);
    }

    public override bool ShouldShowPrompt(RoomInteractionController interactor)
    {
        return CanInteract(interactor);
    }

    public override void Interact(RoomInteractionController interactor)
    {
        if (!CanInteract(interactor))
            return;

        switch (CurrentStage)
        {
            case EvidenceBoardPresentationStage.PersonalReady:
                EvidenceBoardRuntime.SetPresentationStage(EvidenceBoardPresentationStage.Empty);
                break;

            case EvidenceBoardPresentationStage.Empty:
                if (EvidenceBoardRuntime.SetPresentationStage(EvidenceBoardPresentationStage.CaseBoard))
                    SoundEventRouter.Raise(installCaseBoardSoundEventId, transform);
                break;
        }
    }

    private bool IsBoardTransitionInteractable()
    {
        return CurrentStage == EvidenceBoardPresentationStage.PersonalReady
            || CurrentStage == EvidenceBoardPresentationStage.Empty;
    }

    private void HandlePresentationStageChanged(EvidenceBoardPresentationStage stage)
    {
        ApplyPresentationStage(stage);
    }

    private void ApplyPresentationStage(EvidenceBoardPresentationStage stage)
    {
        bool showPersonalLife = stage == EvidenceBoardPresentationStage.PersonalLocked
            || stage == EvidenceBoardPresentationStage.PersonalReady;
        bool showCaseBoard = stage == EvidenceBoardPresentationStage.CaseBoard;
        bool enableTransitionCollider = stage == EvidenceBoardPresentationStage.PersonalReady
            || stage == EvidenceBoardPresentationStage.Empty;

        if (personalLifeRoot != null && personalLifeRoot.activeSelf != showPersonalLife)
            personalLifeRoot.SetActive(showPersonalLife);

        if (caseBoardRoot != null && caseBoardRoot.activeSelf != showCaseBoard)
            caseBoardRoot.SetActive(showCaseBoard);

        if (boardInteractionCollider != null)
            boardInteractionCollider.enabled = enableTransitionCollider;
    }

    private void ResolveReferences()
    {
        Transform boardRoot = transform.parent;
        if (boardRoot != null)
        {
            if (personalLifeRoot == null)
            {
                Transform personalRoot = boardRoot.Find("PersonalLifeRoot");
                if (personalRoot != null)
                    personalLifeRoot = personalRoot.gameObject;
            }

            if (caseBoardRoot == null)
            {
                Transform caseRoot = boardRoot.Find("CaseBoardRoot");
                if (caseRoot != null)
                    caseBoardRoot = caseRoot.gameObject;
            }
        }

        if (boardInteractionCollider == null)
            boardInteractionCollider = GetComponent<Collider>();
    }
}
