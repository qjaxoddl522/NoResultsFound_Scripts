using System;
using System.Collections;
using UnityEngine;

public sealed class DeliveryFrontDoorInteractable : RoomInteractable
{
    [Header("Delivery")]
    [SerializeField] private DeliveryController deliveryController;
    [SerializeField] private VisitorController visitorController;
    [SerializeField] private Transform doorPivot;
    [SerializeField] private Vector3 openLocalEuler = new Vector3(0f, 25f, 0f);
    [SerializeField, Min(0f)] private float transitionDuration = 0.35f;

    [Header("Prompt")]
    [SerializeField] private string openPrompt = "\uBB38 \uC5F4\uAE30";

    [Header("Sound Events")]
    [SerializeField] private string openSoundEventId = "front_door_open";
    [SerializeField] private string closeSoundEventId = "front_door_close";

    private Quaternion closedRotation;
    private Quaternion openRotation;
    private Coroutine transitionRoutine;
    private bool deliveryAvailable;
    private bool visitorAvailable;
    private bool isOpen;
    private bool initialized;

    public override string PromptText => openPrompt;
    public bool IsOpen => isOpen;
    public bool IsTransitioning => transitionRoutine != null;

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

    public void SetDeliveryAvailable(bool value)
    {
        deliveryAvailable = value;
    }

    public void SetVisitorAvailable(bool value)
    {
        visitorAvailable = value;
    }

    public override bool CanInteract(RoomInteractionController interactor)
    {
        ResolveControllers();
        bool canOpenForDelivery = deliveryAvailable
            && deliveryController != null
            && deliveryController.IsWaitingForDoor;
        bool canOpenForVisitor = visitorAvailable
            && visitorController != null
            && visitorController.IsWaitingForDoor;

        return base.CanInteract(interactor)
            && !isOpen
            && !IsTransitioning
            && (canOpenForDelivery || canOpenForVisitor);
    }

    public override bool ShouldShowPrompt(RoomInteractionController interactor)
    {
        return CanInteract(interactor);
    }

    public override bool ShouldShowHoverFeedback(RoomInteractionController interactor)
    {
        return CanInteract(interactor);
    }

    public override void Interact(RoomInteractionController interactor)
    {
        ResolveControllers();

        if (deliveryAvailable && deliveryController != null && deliveryController.IsWaitingForDoor)
        {
            deliveryController.TryOpenDoor(this);
            return;
        }

        if (visitorAvailable && visitorController != null && visitorController.IsWaitingForDoor)
            visitorController.TryOpenDoor(this);
    }

    public bool OpenDoor(Action completed = null)
    {
        Initialize();

        if (transitionRoutine != null || isOpen)
            return false;

        RaiseDoorSoundEvent(openSoundEventId);
        transitionRoutine = StartCoroutine(AnimateDoor(true, completed));
        return true;
    }

    public bool CloseDoor(Action completed = null)
    {
        Initialize();

        if (transitionRoutine != null)
        {
            StopCoroutine(transitionRoutine);
            transitionRoutine = null;
        }

        if (!isOpen)
        {
            completed?.Invoke();
            return false;
        }

        RaiseDoorSoundEvent(closeSoundEventId);
        transitionRoutine = StartCoroutine(AnimateDoor(false, completed));
        return true;
    }

    private void Initialize()
    {
        if (initialized)
            return;

        if (doorPivot == null)
            doorPivot = transform;

        closedRotation = doorPivot.localRotation;
        openRotation = closedRotation * Quaternion.Euler(openLocalEuler);
        doorPivot.localRotation = closedRotation;
        isOpen = false;
        initialized = true;
        ResolveControllers();
    }

    private IEnumerator AnimateDoor(bool targetOpen, Action completed)
    {
        Quaternion startRotation = doorPivot.localRotation;
        Quaternion targetRotation = targetOpen ? openRotation : closedRotation;

        if (transitionDuration <= 0f)
        {
            doorPivot.localRotation = targetRotation;
            isOpen = targetOpen;
            transitionRoutine = null;
            completed?.Invoke();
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
        completed?.Invoke();
    }

    private void ResolveControllers()
    {
        if (deliveryController == null)
            deliveryController = FindFirstObjectByType<DeliveryController>(FindObjectsInactive.Include);

        if (visitorController == null)
            visitorController = FindFirstObjectByType<VisitorController>(FindObjectsInactive.Include);
    }

    private void RaiseDoorSoundEvent(string eventId)
    {
        if (string.IsNullOrWhiteSpace(eventId))
            return;

        SoundEventRouter.Raise(eventId, doorPivot != null ? doorPivot : transform);
    }
}
