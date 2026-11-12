using StarterAssets;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Serialization;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Canvas))]
public sealed class SettingsOverlayController : MonoBehaviour
{
    [SerializeField] private Canvas canvas;
    [SerializeField, FormerlySerializedAs("applyButton")] private Button closeButton;
    [SerializeField] private SettingsOverlayTransitionController transitionController;
    [SerializeField] private bool lockPlayerInputWhileOpen = true;

    private CanvasGroup overlayCanvasGroup;
    private bool isBound;
    private SettingsWindowController settingsWindow;
    private bool isOpen;
    private bool inputLockActive;
    private MonitorOSInteractionController[] lockedMonitorOSControllers;
    private RoomInteractionController[] lockedRoomInteractionControllers;
    private bool[] savedRoomInteractionSuspended;
    private StarterAssetsInputs[] lockedStarterInputs;
    private bool[] savedCursorInputForLook;
    private bool[] savedCursorLocked;
    private FirstPersonController[] lockedFirstPersonControllers;
    private bool[] savedFirstPersonControllerEnabled;
    private PlayerZoomController[] lockedZoomControllers;
    private bool[] savedZoomControllerEnabled;

    public bool IsOpen => isOpen;

    public static SettingsOverlayController Ensure(GameObject root)
    {
        if (root == null)
            return null;

        SettingsOverlayController controller = root.GetComponent<SettingsOverlayController>();
        if (controller == null)
            controller = root.AddComponent<SettingsOverlayController>();

        controller.ResolveReferences();
        controller.BindButtons();
        return controller;
    }

    private void Awake()
    {
        ResolveReferences();
        BindButtons();
    }

    private void OnEnable()
    {
        ResolveReferences();
        BindButtons();
    }

    private void OnDisable()
    {
        UnbindButtons();
        RestoreModalInputLock();
    }

    private void LateUpdate()
    {
        if (inputLockActive)
            ForceModalCursorVisible();
    }

    private void OnDestroy()
    {
        UnbindButtons();
        RestoreModalInputLock();
    }

    public void SetOpen(bool open)
    {
        SetOpen(open, false);
    }

    public void SetOpen(bool open, bool instant)
    {
        ResolveReferences();
        BindButtons();

        if (open)
        {
            isOpen = true;

            if (!gameObject.activeSelf)
                gameObject.SetActive(true);

            ResolveReferences();
            BindButtons();
            SetOverlayPresentationEnabled(true);
            settingsWindow?.BeginEditing();
            ApplyModalInputLock();

            if (transitionController != null)
            {
                if (instant)
                    transitionController.SetVisibleInstant(true);
                else
                    transitionController.PlayOpen();
            }

            return;
        }

        isOpen = false;
        ClearSelectionIfInside();

        if (transitionController == null)
        {
            FinishClose();
            return;
        }

        if (instant || !gameObject.activeInHierarchy)
        {
            transitionController.SetVisibleInstant(false);
            FinishClose();
            return;
        }

        transitionController.PlayClose(FinishClose);
    }

    public void Open()
    {
        SetOpen(true);
    }

    public void Close()
    {
        ResolveReferences();
        settingsWindow?.Close();
        SetOpen(false);
    }

    public void Toggle()
    {
        if (IsOpen)
            Close();
        else
            Open();
    }

    public void SetSortingOrder(int sortingOrder)
    {
        ResolveReferences();

        if (canvas == null)
            return;

        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = sortingOrder;
        FixedAspectRatioRuntime.ConfigureOverlayCanvas(canvas);
    }

    private void ResolveReferences()
    {
        if (canvas == null)
            canvas = GetComponent<Canvas>();

        if (overlayCanvasGroup == null)
            overlayCanvasGroup = GetComponent<CanvasGroup>();

        if (overlayCanvasGroup == null)
            overlayCanvasGroup = gameObject.AddComponent<CanvasGroup>();

        if (settingsWindow == null)
            settingsWindow = GetComponentInChildren<SettingsWindowController>(true);

        if (transitionController == null && settingsWindow != null)
            transitionController = settingsWindow.GetComponent<SettingsOverlayTransitionController>();

        if (transitionController == null && settingsWindow != null)
            transitionController = settingsWindow.gameObject.AddComponent<SettingsOverlayTransitionController>();

        closeButton = ResolveButton(closeButton, "CloseButton");
    }

    private void BindButtons()
    {
        if (isBound)
            UnbindButtons();

        if (closeButton != null)
            closeButton.onClick.AddListener(Close);

        isBound = true;
    }

    private void UnbindButtons()
    {
        if (!isBound)
            return;

        if (closeButton != null)
            closeButton.onClick.RemoveListener(Close);

        isBound = false;
    }

    private void FinishClose()
    {
        if (isOpen)
            return;

        RestoreModalInputLock();
        SetOverlayPresentationEnabled(false);
    }

    private void ApplyModalInputLock()
    {
        if (!lockPlayerInputWhileOpen || inputLockActive)
            return;

        inputLockActive = true;
        OSCursorController.PushSystemCursorOverride();

        lockedMonitorOSControllers = FindObjectsByType<MonitorOSInteractionController>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        for (int i = 0; i < lockedMonitorOSControllers.Length; i++)
        {
            MonitorOSInteractionController controller = lockedMonitorOSControllers[i];
            if (controller == null)
                continue;

            controller.PushExternalInputBlock();
        }

        lockedRoomInteractionControllers = FindObjectsByType<RoomInteractionController>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        savedRoomInteractionSuspended = new bool[lockedRoomInteractionControllers.Length];
        for (int i = 0; i < lockedRoomInteractionControllers.Length; i++)
        {
            RoomInteractionController controller = lockedRoomInteractionControllers[i];
            if (controller == null)
                continue;

            savedRoomInteractionSuspended[i] = controller.IsSuspended;
            controller.SetSuspended(true);
        }

        lockedStarterInputs = FindObjectsByType<StarterAssetsInputs>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        savedCursorInputForLook = new bool[lockedStarterInputs.Length];
        savedCursorLocked = new bool[lockedStarterInputs.Length];
        for (int i = 0; i < lockedStarterInputs.Length; i++)
        {
            StarterAssetsInputs inputs = lockedStarterInputs[i];
            if (inputs == null)
                continue;

            savedCursorInputForLook[i] = inputs.cursorInputForLook;
            savedCursorLocked[i] = inputs.cursorLocked;
            inputs.MoveInput(Vector2.zero);
            inputs.LookInput(Vector2.zero);
            inputs.JumpInput(false);
            inputs.SprintInput(false);
            inputs.CrouchInput(false);
            inputs.cursorInputForLook = false;
            inputs.cursorLocked = false;
        }

        lockedFirstPersonControllers = FindObjectsByType<FirstPersonController>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        savedFirstPersonControllerEnabled = new bool[lockedFirstPersonControllers.Length];
        for (int i = 0; i < lockedFirstPersonControllers.Length; i++)
        {
            FirstPersonController controller = lockedFirstPersonControllers[i];
            if (controller == null)
                continue;

            savedFirstPersonControllerEnabled[i] = controller.enabled;
            controller.enabled = false;
        }

        lockedZoomControllers = FindObjectsByType<PlayerZoomController>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        savedZoomControllerEnabled = new bool[lockedZoomControllers.Length];
        for (int i = 0; i < lockedZoomControllers.Length; i++)
        {
            PlayerZoomController zoomController = lockedZoomControllers[i];
            if (zoomController == null)
                continue;

            savedZoomControllerEnabled[i] = zoomController.enabled;
            zoomController.enabled = false;
        }

        ForceModalCursorVisible();
    }

    private void RestoreModalInputLock()
    {
        if (!inputLockActive)
            return;

        if (lockedMonitorOSControllers != null)
        {
            for (int i = 0; i < lockedMonitorOSControllers.Length; i++)
            {
                MonitorOSInteractionController controller = lockedMonitorOSControllers[i];
                if (controller == null)
                    continue;

                controller.PopExternalInputBlock();
            }
        }

        if (lockedStarterInputs != null)
        {
            for (int i = 0; i < lockedStarterInputs.Length; i++)
            {
                StarterAssetsInputs inputs = lockedStarterInputs[i];
                if (inputs == null)
                    continue;

                inputs.cursorInputForLook = savedCursorInputForLook != null && i < savedCursorInputForLook.Length
                    ? savedCursorInputForLook[i]
                    : inputs.cursorInputForLook;
                inputs.cursorLocked = savedCursorLocked != null && i < savedCursorLocked.Length
                    ? savedCursorLocked[i]
                    : inputs.cursorLocked;
                inputs.MoveInput(Vector2.zero);
                inputs.LookInput(Vector2.zero);
                inputs.JumpInput(false);
                inputs.SprintInput(false);
                inputs.CrouchInput(false);
            }
        }

        if (lockedFirstPersonControllers != null)
        {
            for (int i = 0; i < lockedFirstPersonControllers.Length; i++)
            {
                FirstPersonController controller = lockedFirstPersonControllers[i];
                if (controller == null)
                    continue;

                controller.enabled = savedFirstPersonControllerEnabled != null
                    && i < savedFirstPersonControllerEnabled.Length
                    && savedFirstPersonControllerEnabled[i];
            }
        }

        if (lockedZoomControllers != null)
        {
            for (int i = 0; i < lockedZoomControllers.Length; i++)
            {
                PlayerZoomController zoomController = lockedZoomControllers[i];
                if (zoomController == null)
                    continue;

                zoomController.enabled = savedZoomControllerEnabled != null
                    && i < savedZoomControllerEnabled.Length
                    && savedZoomControllerEnabled[i];
            }
        }

        if (lockedRoomInteractionControllers != null)
        {
            for (int i = 0; i < lockedRoomInteractionControllers.Length; i++)
            {
                RoomInteractionController controller = lockedRoomInteractionControllers[i];
                if (controller == null)
                    continue;

                bool wasSuspended = savedRoomInteractionSuspended != null
                    && i < savedRoomInteractionSuspended.Length
                    && savedRoomInteractionSuspended[i];
                controller.SetSuspended(wasSuspended);
            }
        }

        inputLockActive = false;
        OSCursorController.PopSystemCursorOverride();
        ModalCursorStateResolver.Apply();
        ModalCursorStateResolver.ScheduleRefresh();

        lockedMonitorOSControllers = null;
        lockedRoomInteractionControllers = null;
        savedRoomInteractionSuspended = null;
        lockedStarterInputs = null;
        savedCursorInputForLook = null;
        savedCursorLocked = null;
        lockedFirstPersonControllers = null;
        savedFirstPersonControllerEnabled = null;
        lockedZoomControllers = null;
        savedZoomControllerEnabled = null;
    }

    private static void ForceModalCursorVisible()
    {
        Cursor.lockState = OSCursorController.UnlockedCursorLockMode;
        Cursor.visible = true;
    }

    private Button ResolveButton(Button current, string objectName)
    {
        if (current != null)
            return current;

        Transform target = FindDeepChild(transform, objectName);
        if (target == null)
            return null;

        Button button = target.GetComponent<Button>();
        if (button == null)
            button = target.gameObject.AddComponent<Button>();

        if (button.targetGraphic == null)
            button.targetGraphic = target.GetComponent<Graphic>();

        return button;
    }

    private static Transform FindDeepChild(Transform root, string childName)
    {
        if (root == null || string.IsNullOrWhiteSpace(childName))
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == childName)
                return child;

            Transform found = FindDeepChild(child, childName);
            if (found != null)
                return found;
        }

        return null;
    }

    private void ClearSelectionIfInside()
    {
        if (EventSystem.current == null || EventSystem.current.currentSelectedGameObject == null)
            return;

        if (EventSystem.current.currentSelectedGameObject.transform.IsChildOf(transform))
            EventSystem.current.SetSelectedGameObject(null);
    }

    private void SetOverlayPresentationEnabled(bool enabled)
    {
        if (overlayCanvasGroup != null)
        {
            overlayCanvasGroup.alpha = enabled ? 1f : 0f;
            overlayCanvasGroup.interactable = enabled;
            overlayCanvasGroup.blocksRaycasts = enabled;
        }
    }
}
