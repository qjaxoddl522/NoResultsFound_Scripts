using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Serialization;

public enum DeliveryEventState
{
    Idle,
    WaitingForDoor,
    DoorOpened,
    BoxOpened,
    ItemTaken,
    Closing
}

public enum DeliveryFulfillmentMode
{
    OpenBoxPickupItem,
    CarryBoxToUnpackSurface
}

public sealed class DeliveryController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private DeliveryFrontDoorInteractable frontDoor;
    [SerializeField] private DeliveryBoxInteractable deliveryBox;
    [FormerlySerializedAs("pickupItem")]
    [SerializeField] private DeliveryPickupItemInteractable pickupPoint;
    [SerializeField] private DeliveryPackageCarryController packageCarryController;
    [SerializeField] private GameObject deliveryPersonRoot;

    [Header("Delivery Request")]
    [SerializeField] private DeliveryFulfillmentMode fulfillmentMode = DeliveryFulfillmentMode.OpenBoxPickupItem;
    [SerializeField] private DeliveryRequestDefinitionSO defaultRequest;
    [SerializeField] private DeliveryItemDefinitionSO defaultItem;
    [FormerlySerializedAs("keyboardTestRequests")]
    [SerializeField] private List<DeliveryRequestDefinitionSO> fallbackRequests = new List<DeliveryRequestDefinitionSO>();

    [Header("Delivery Movement")]
    [Tooltip("Root to move. If empty, Delivery Person Root will be moved.")]
    [SerializeField] private Transform deliveryMoveRoot;
    [Tooltip("The placed position is treated as the near/arrival position. The delivery starts from this local offset.")]
    [SerializeField] private Vector3 approachStartLocalOffset = new Vector3(0f, 0f, -1.2f);
    [Tooltip("After pickup, the delivery moves away to the placed position plus this local offset.")]
    [SerializeField] private Vector3 exitEndLocalOffset = new Vector3(0f, 0f, -1.2f);
    [FormerlySerializedAs("approachDelayAfterDoorOpened")]
    [SerializeField, Min(0f)] private float approachDelayAfterDoorOpeningStarted = 0f;
    [SerializeField, Min(0f)] private float approachDuration = 0.75f;
    [SerializeField, Min(0f)] private float exitDelayAfterItemTaken = 0f;
    [SerializeField, Min(0f)] private float exitDuration = 0.75f;

    [Header("Sound Events")]
    [SerializeField] private string knockSoundEventId = "delivery_knock";

    [Header("Timing")]
    [SerializeField, Min(0f)] private float closeDelayAfterItemTaken = 1f;

    [Header("Events")]
    [SerializeField] private UnityEvent deliveryStarted = new UnityEvent();
    [SerializeField] private UnityEvent doorOpened = new UnityEvent();
    [SerializeField] private UnityEvent boxOpened = new UnityEvent();
    [SerializeField] private UnityEvent itemTaken = new UnityEvent();
    [SerializeField] private UnityEvent deliveryCompleted = new UnityEvent();

    private Coroutine closeRoutine;
    private Coroutine movementRoutine;
    private Vector3 deliveryRootLocalPosition;
    private bool hasDeliveryRootLocalPosition;
    private DeliveryRequestDefinitionSO activeRequest;
    private DeliveryItemDefinitionSO activeItem;
    private bool completedEventRaised;

    public DeliveryEventState State { get; private set; } = DeliveryEventState.Idle;
    public bool IsWaitingForDoor => State == DeliveryEventState.WaitingForDoor;
    public bool IsDoorOpened => State == DeliveryEventState.DoorOpened;
    public bool IsBoxOpened => State == DeliveryEventState.BoxOpened;
    public DeliveryFulfillmentMode FulfillmentMode => fulfillmentMode;
    public bool IsCarryBoxMode => fulfillmentMode == DeliveryFulfillmentMode.CarryBoxToUnpackSurface;
    public DeliveryRequestDefinitionSO ActiveRequest => activeRequest;
    public DeliveryItemDefinitionSO ActiveItem => activeItem;

    public event Action Started;
    public event Action<DeliveryRequestDefinitionSO, DeliveryItemDefinitionSO> RequestStarted;
    public event Action DoorOpened;
    public event Action BoxOpened;
    public event Action<DeliveryItemDefinitionSO> ItemTaken;
    public event Action Completed;

    private void Awake()
    {
        ResolveReferences();
        ResetDeliveryObjects();
    }

    private void OnDisable()
    {
        StopCloseRoutine();
        StopMovementRoutine();
    }

    public bool TryStartDelivery()
    {
        return TryStartDelivery(ResolveDefaultRequest(), ResolveDefaultItem());
    }

    public bool TryStartDelivery(DeliveryRequestDefinitionSO request)
    {
        return TryStartDelivery(request, ResolveItem(request));
    }

    public bool TryStartDelivery(DeliveryItemDefinitionSO item)
    {
        return TryStartDelivery(null, item);
    }

    private bool TryStartDelivery(DeliveryRequestDefinitionSO request, DeliveryItemDefinitionSO item)
    {
        ResolveReferences();

        if (State != DeliveryEventState.Idle)
            return false;

        if (DeliveryInventoryRuntime.HasItem)
            return false;

        if (IsCarryBoxMode && packageCarryController != null && packageCarryController.IsCarrying)
            return false;

        item = ResolveItem(request, item);
        if (item == null)
            return false;

        StopCloseRoutine();
        StopMovementRoutine();
        CaptureDeliveryRootLocalPositionIfNeeded();
        activeRequest = request;
        activeItem = item;
        completedEventRaised = false;
        State = DeliveryEventState.WaitingForDoor;
        SetDeliveryRootLocalPosition(deliveryRootLocalPosition + approachStartLocalOffset);
        SetActive(deliveryPersonRoot, true);

        if (frontDoor != null)
            frontDoor.SetDeliveryAvailable(true);

        if (deliveryBox != null)
            deliveryBox.SetDeliveryActive(true);

        if (pickupPoint != null && fulfillmentMode == DeliveryFulfillmentMode.OpenBoxPickupItem)
        {
            pickupPoint.gameObject.SetActive(true);
            pickupPoint.SetRuntimeItem(activeItem);
            pickupPoint.SetPickupAvailable(false);
        }

        PlayKnockSound();
        deliveryStarted.Invoke();
        Started?.Invoke();
        RequestStarted?.Invoke(activeRequest, activeItem);
        return true;
    }

    public DeliveryCheckpointSnapshot ExportCheckpoint()
    {
        if (DeliveryInventoryRuntime.HasItem || State == DeliveryEventState.Idle)
            return new DeliveryCheckpointSnapshot();

        DeliveryRequestDefinitionSO request = activeRequest;
        DeliveryItemDefinitionSO item = activeItem;
        if (packageCarryController != null && packageCarryController.IsCarrying)
        {
            request = packageCarryController.CurrentRequest;
            item = packageCarryController.CurrentItem;
        }

        return CreateCheckpoint(request, item);
    }

    public bool RestoreAtDoorCheckpoint(DeliveryRequestDefinitionSO request, DeliveryItemDefinitionSO item)
    {
        ResolveReferences();
        item = ResolveItem(request, item);
        if (item == null || DeliveryInventoryRuntime.HasItem)
            return false;

        StopCloseRoutine();
        StopMovementRoutine();
        packageCarryController?.ClearCarry();
        ResetDeliveryObjects();
        CaptureDeliveryRootLocalPositionIfNeeded();
        activeRequest = request;
        activeItem = item;
        completedEventRaised = false;
        State = DeliveryEventState.WaitingForDoor;
        SetDeliveryRootLocalPosition(deliveryRootLocalPosition + approachStartLocalOffset);
        SetActive(deliveryPersonRoot, true);
        frontDoor?.SetDeliveryAvailable(true);
        deliveryBox?.SetDeliveryActive(true);

        if (pickupPoint != null && fulfillmentMode == DeliveryFulfillmentMode.OpenBoxPickupItem)
        {
            pickupPoint.gameObject.SetActive(true);
            pickupPoint.SetRuntimeItem(activeItem);
            pickupPoint.SetPickupAvailable(false);
        }

        return true;
    }

    private static DeliveryCheckpointSnapshot CreateCheckpoint(
        DeliveryRequestDefinitionSO request,
        DeliveryItemDefinitionSO item)
    {
        return new DeliveryCheckpointSnapshot
        {
            restartAtDoor = item != null,
            requestId = request != null ? request.RequestId : string.Empty,
            itemId = item != null ? item.SaveId : string.Empty
        };
    }

    public bool TryOpenDoor(DeliveryFrontDoorInteractable door)
    {
        if (State != DeliveryEventState.WaitingForDoor || door == null)
            return false;

        if (!door.OpenDoor())
            return false;

        if (frontDoor != null)
            frontDoor.SetDeliveryAvailable(false);

        StopMovementRoutine();
        movementRoutine = StartCoroutine(ApproachAfterDoorOpeningStartedRoutine());
        return true;
    }

    public void NotifyBoxOpened(DeliveryBoxInteractable box)
    {
        if (State != DeliveryEventState.DoorOpened)
            return;

        State = DeliveryEventState.BoxOpened;
        if (pickupPoint != null)
            pickupPoint.SetPickupAvailable(true);

        boxOpened.Invoke();
        BoxOpened?.Invoke();
    }

    public bool NotifyBoxCarried(DeliveryBoxInteractable box)
    {
        if (!CanCarryBox())
            return false;

        ResolveReferences();

        if (packageCarryController == null)
        {
            Debug.LogWarning($"{nameof(DeliveryController)} needs a {nameof(DeliveryPackageCarryController)} to carry delivery boxes.", this);
            return false;
        }

        if (!packageCarryController.TryBeginCarry(activeRequest, activeItem))
            return false;

        RaiseDeliveryCompletedOnce();
        StopMovementRoutine();
        StopCloseRoutine();
        closeRoutine = StartCoroutine(CloseAfterDelay());
        return true;
    }

    public void NotifyItemTaken(DeliveryPickupItemInteractable item)
    {
        NotifyItemTaken(item, item != null ? item.Item : null);
    }

    public void NotifyItemTaken(DeliveryPickupItemInteractable item, DeliveryItemDefinitionSO takenItem)
    {
        if (State != DeliveryEventState.BoxOpened)
            return;

        State = DeliveryEventState.ItemTaken;
        itemTaken.Invoke();
        ItemTaken?.Invoke(takenItem);
        StopMovementRoutine();
        closeRoutine = StartCoroutine(CloseAfterDelay());
    }

    public bool CanOpenBox()
    {
        return State == DeliveryEventState.DoorOpened
            && fulfillmentMode == DeliveryFulfillmentMode.OpenBoxPickupItem;
    }

    public bool CanCarryBox()
    {
        return State == DeliveryEventState.DoorOpened
            && fulfillmentMode == DeliveryFulfillmentMode.CarryBoxToUnpackSurface
            && (packageCarryController == null || !packageCarryController.IsCarrying);
    }

    public bool CanUseBox()
    {
        return fulfillmentMode == DeliveryFulfillmentMode.CarryBoxToUnpackSurface
            ? CanCarryBox()
            : CanOpenBox();
    }

    public bool CanPickupItem()
    {
        return State == DeliveryEventState.BoxOpened && !DeliveryInventoryRuntime.HasItem;
    }

    public bool CanPickupItem(DeliveryPickupItemInteractable pickup)
    {
        if (!CanPickupItem() || pickup == null)
            return false;

        return activeItem == null || pickup.Item == activeItem;
    }

    private IEnumerator CloseAfterDelay()
    {
        State = DeliveryEventState.Closing;

        if (exitDelayAfterItemTaken > 0f)
            yield return new WaitForSeconds(exitDelayAfterItemTaken);

        yield return MoveDeliveryRootRoutine(
            deliveryRootLocalPosition + exitEndLocalOffset,
            exitDuration,
            null);

        if (closeDelayAfterItemTaken > 0f)
            yield return new WaitForSeconds(closeDelayAfterItemTaken);

        if (frontDoor != null)
        {
            frontDoor.CloseDoor(CompleteDelivery);
        }
        else
        {
            CompleteDelivery();
        }

        closeRoutine = null;
    }

    private void CompleteDelivery()
    {
        if (State != DeliveryEventState.Closing)
            return;

        State = DeliveryEventState.Idle;
        ResetDeliveryObjects();
        RaiseDeliveryCompletedOnce();
        completedEventRaised = false;
    }

    private IEnumerator ApproachAfterDoorOpeningStartedRoutine()
    {
        if (approachDelayAfterDoorOpeningStarted > 0f)
            yield return new WaitForSeconds(approachDelayAfterDoorOpeningStarted);

        yield return MoveDeliveryRootRoutine(
            deliveryRootLocalPosition,
            approachDuration,
            () =>
            {
                State = DeliveryEventState.DoorOpened;
                doorOpened.Invoke();
                DoorOpened?.Invoke();
            });

        movementRoutine = null;
    }

    private void PlayKnockSound()
    {
        SoundEventRouter.Raise(knockSoundEventId, frontDoor != null ? frontDoor.transform : transform);
    }

    private void ResetDeliveryObjects()
    {
        StopCloseRoutine();
        StopMovementRoutine();
        CaptureDeliveryRootLocalPositionIfNeeded();
        SetDeliveryRootLocalPosition(deliveryRootLocalPosition);
        SetActive(deliveryPersonRoot, false);

        if (frontDoor != null)
            frontDoor.SetDeliveryAvailable(false);

        if (deliveryBox != null)
            deliveryBox.SetDeliveryActive(false);

        if (pickupPoint != null)
        {
            pickupPoint.SetPickupAvailable(false);
            pickupPoint.ClearRuntimeItem();
        }

        activeRequest = null;
        activeItem = null;
    }

    private void RaiseDeliveryCompletedOnce()
    {
        if (completedEventRaised)
            return;

        completedEventRaised = true;
        deliveryCompleted.Invoke();
        Completed?.Invoke();
    }

    private void StopCloseRoutine()
    {
        if (closeRoutine == null)
            return;

        StopCoroutine(closeRoutine);
        closeRoutine = null;
    }

    private void StopMovementRoutine()
    {
        if (movementRoutine == null)
            return;

        StopCoroutine(movementRoutine);
        movementRoutine = null;
    }

    private IEnumerator MoveDeliveryRootRoutine(Vector3 targetLocalPosition, float duration, System.Action completed)
    {
        Transform root = ResolveDeliveryMoveRoot();
        if (root == null)
        {
            completed?.Invoke();
            yield break;
        }

        Vector3 startLocalPosition = root.localPosition;

        if (duration <= 0f)
        {
            root.localPosition = targetLocalPosition;
            movementRoutine = null;
            completed?.Invoke();
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = Mathf.SmoothStep(0f, 1f, t);
            root.localPosition = Vector3.LerpUnclamped(startLocalPosition, targetLocalPosition, eased);
            yield return null;
        }

        root.localPosition = targetLocalPosition;
        movementRoutine = null;
        completed?.Invoke();
    }

    private void CaptureDeliveryRootLocalPositionIfNeeded()
    {
        if (hasDeliveryRootLocalPosition)
            return;

        Transform root = ResolveDeliveryMoveRoot();
        if (root == null)
            return;

        deliveryRootLocalPosition = root.localPosition;
        hasDeliveryRootLocalPosition = true;
    }

    private void SetDeliveryRootLocalPosition(Vector3 localPosition)
    {
        Transform root = ResolveDeliveryMoveRoot();
        if (root != null)
            root.localPosition = localPosition;
    }

    private Transform ResolveDeliveryMoveRoot()
    {
        if (deliveryMoveRoot != null)
            return deliveryMoveRoot;

        return deliveryPersonRoot != null ? deliveryPersonRoot.transform : null;
    }

    private void ResolveReferences()
    {
        if (frontDoor == null)
            frontDoor = FindFirstObjectByType<DeliveryFrontDoorInteractable>(FindObjectsInactive.Include);

        if (deliveryBox == null)
            deliveryBox = FindFirstObjectByType<DeliveryBoxInteractable>(FindObjectsInactive.Include);

        if (pickupPoint == null)
            pickupPoint = FindFirstObjectByType<DeliveryPickupItemInteractable>(FindObjectsInactive.Include);

        if (packageCarryController == null)
            packageCarryController = FindFirstObjectByType<DeliveryPackageCarryController>(FindObjectsInactive.Include);
    }

    private DeliveryRequestDefinitionSO ResolveDefaultRequest()
    {
        if (defaultRequest != null)
            return defaultRequest;

        if (fallbackRequests != null)
        {
            for (int i = 0; i < fallbackRequests.Count; i++)
            {
                if (fallbackRequests[i] != null)
                    return fallbackRequests[i];
            }
        }

        return null;
    }

    private DeliveryItemDefinitionSO ResolveDefaultItem()
    {
        if (defaultItem != null)
            return defaultItem;

        if (pickupPoint != null)
            return pickupPoint.Item;

        return null;
    }

    private DeliveryItemDefinitionSO ResolveItem(DeliveryRequestDefinitionSO request)
    {
        return ResolveItem(request, null);
    }

    private DeliveryItemDefinitionSO ResolveItem(DeliveryRequestDefinitionSO request, DeliveryItemDefinitionSO fallback)
    {
        if (request != null && request.Item != null)
            return request.Item;

        if (fallback != null)
            return fallback;

        return ResolveDefaultItem();
    }

    private static void SetActive(GameObject target, bool active)
    {
        if (target != null && target.activeSelf != active)
            target.SetActive(active);
    }
}
