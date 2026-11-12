using System.Collections;
using UnityEngine;

public sealed class HingedDoorInteractable : RoomInteractable, ISoundInteractionStateProvider
{
    private const string IsOpenSoundStateKey = "is_open";

    [Header("Door")]
    [SerializeField] private Transform doorPivot;
    [SerializeField] private Vector3 openLocalEuler = new Vector3(0f, -100f, 0f);
    [SerializeField] private float transitionDuration = 0.35f;
    [SerializeField] private bool startsOpen;

    [Header("Prompt")]
    [SerializeField] private string openPrompt = "문 열기";
    [SerializeField] private string closePrompt = "문 닫기";

    private Quaternion closedRotation;
    private Quaternion openRotation;
    private Coroutine transitionRoutine;
    private bool isOpen;
    private bool initialized;

    public override string PromptText
    {
        get
        {
            return isOpen ? closePrompt : openPrompt;
        }
    }

    private void Awake()
    {
        Initialize();
    }

    private void OnDisable()
    {
        if (transitionRoutine != null)
        {
            StopCoroutine(transitionRoutine);
            transitionRoutine = null;
        }
    }

    public override bool CanInteract(RoomInteractionController interactor)
    {
        return base.CanInteract(interactor)
            && transitionRoutine == null;
    }

    public override bool ShouldShowHoverFeedback(RoomInteractionController interactor)
    {
        return base.ShouldShowHoverFeedback(interactor) && transitionRoutine == null;
    }

    public override void Interact(RoomInteractionController interactor)
    {
        Initialize();

        if (transitionRoutine != null)
        {
            return;
        }

        transitionRoutine = StartCoroutine(AnimateDoor(!isOpen));
    }

    public bool TryGetSoundState(string stateKey, out string stateValue)
    {
        if (string.Equals(stateKey, IsOpenSoundStateKey, System.StringComparison.OrdinalIgnoreCase))
        {
            stateValue = isOpen ? "true" : "false";
            return true;
        }

        stateValue = string.Empty;
        return false;
    }

    private void Initialize()
    {
        if (initialized)
        {
            return;
        }

        if (doorPivot == null)
        {
            doorPivot = transform;
        }

        closedRotation = doorPivot.localRotation;
        openRotation = closedRotation * Quaternion.Euler(openLocalEuler);
        isOpen = startsOpen;
        doorPivot.localRotation = isOpen ? openRotation : closedRotation;
        initialized = true;
    }

    private IEnumerator AnimateDoor(bool targetOpen)
    {
        Quaternion startRotation = doorPivot.localRotation;
        Quaternion targetRotation = targetOpen ? openRotation : closedRotation;

        if (transitionDuration <= 0f)
        {
            doorPivot.localRotation = targetRotation;
            isOpen = targetOpen;
            transitionRoutine = null;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < transitionDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / transitionDuration);
            float eased = Mathf.SmoothStep(0f, 1f, t);
            doorPivot.localRotation = Quaternion.Slerp(startRotation, targetRotation, eased);
            yield return null;
        }

        doorPivot.localRotation = targetRotation;
        isOpen = targetOpen;
        transitionRoutine = null;
    }
}
