using StarterAssets;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(10000)]
public sealed class PlayerZoomController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private FirstPersonController firstPersonController;
    [SerializeField] private StarterAssetsInputs starterInputs;
    [SerializeField] private CinemachineCamera playerFollowCamera;
    [SerializeField] private Camera fallbackCamera;
    [SerializeField] private CinemachineBrain cinemachineBrain;

    [Header("Zoom")]
    [SerializeField] private float zoomFieldOfView = 18f;
    [SerializeField] private float zoomInDuration = 0.12f;
    [SerializeField] private float zoomOutDuration = 0.16f;
    [SerializeField] private bool requireLockedCursor;

    private float defaultFieldOfView;
    private float fieldOfViewVelocity;
    private float currentFieldOfView;
    private bool hasDefaultFieldOfView;
    private bool hasCurrentFieldOfView;
    private bool shouldApplyFieldOfView;

    [Header("Debug")]
    [SerializeField] private bool isZooming;
    [SerializeField] private float appliedFieldOfView;
    [SerializeField] private string resolvedCameraName;

    private void Awake()
    {
        ResolveReferences();
        CaptureDefaultFieldOfView();
    }

    private void OnEnable()
    {
        Camera.onPreCull += HandleCameraPreCull;
    }

    private void Update()
    {
        ResolveReferences();

        if (!hasDefaultFieldOfView)
        {
            CaptureDefaultFieldOfView();
        }

        if (!hasDefaultFieldOfView)
        {
            shouldApplyFieldOfView = false;
            return;
        }

        if (!CanControlZoom())
        {
            isZooming = false;
            shouldApplyFieldOfView = false;
            hasCurrentFieldOfView = false;
            fieldOfViewVelocity = 0f;
            RestoreVirtualCameraDefaultFieldOfView();
            return;
        }

        if (!hasCurrentFieldOfView)
        {
            currentFieldOfView = GetCurrentFieldOfView();
            hasCurrentFieldOfView = true;
        }

        isZooming = Mouse.current != null && Mouse.current.rightButton.isPressed;
        float targetFieldOfView = isZooming ? zoomFieldOfView : defaultFieldOfView;
        float smoothTime = isZooming ? zoomInDuration : zoomOutDuration;
        currentFieldOfView = Mathf.SmoothDamp(
            currentFieldOfView,
            targetFieldOfView,
            ref fieldOfViewVelocity,
            Mathf.Max(0.001f, smoothTime),
            Mathf.Infinity,
            Time.unscaledDeltaTime);
        shouldApplyFieldOfView = true;
    }

    private void LateUpdate()
    {
        if (shouldApplyFieldOfView && hasCurrentFieldOfView)
        {
            SetFieldOfView(currentFieldOfView);
        }
    }

    private void OnDisable()
    {
        Camera.onPreCull -= HandleCameraPreCull;
        RestoreDefaultFieldOfView();
    }

    private void HandleCameraPreCull(Camera renderingCamera)
    {
        if (renderingCamera == null
            || fallbackCamera == null
            || renderingCamera != fallbackCamera
            || !shouldApplyFieldOfView
            || !hasCurrentFieldOfView)
        {
            return;
        }

        renderingCamera.fieldOfView = Mathf.Max(1f, currentFieldOfView);
    }

    private bool CanControlZoom()
    {
        if (Mouse.current == null)
        {
            return false;
        }

        if (firstPersonController != null && !firstPersonController.enabled)
        {
            return false;
        }

        if (starterInputs != null && (!starterInputs.cursorInputForLook || !starterInputs.cursorLocked))
        {
            return false;
        }

        return !requireLockedCursor || Cursor.lockState == CursorLockMode.Locked;
    }

    private void ResolveReferences()
    {
        if (firstPersonController == null)
        {
            firstPersonController = GetComponent<FirstPersonController>();
        }

        if (starterInputs == null)
        {
            starterInputs = GetComponent<StarterAssetsInputs>();
        }

        if (playerFollowCamera == null)
        {
            playerFollowCamera = FindPlayerFollowCameraByName();
        }

        if (fallbackCamera == null)
        {
            fallbackCamera = Camera.main;
        }

        if (fallbackCamera != null && cinemachineBrain == null)
        {
            cinemachineBrain = fallbackCamera.GetComponent<CinemachineBrain>();
        }

        if (playerFollowCamera == null && cinemachineBrain != null)
        {
            playerFollowCamera = cinemachineBrain.ActiveVirtualCamera as CinemachineCamera;
        }

        resolvedCameraName = playerFollowCamera != null
            ? playerFollowCamera.name
            : fallbackCamera != null
                ? fallbackCamera.name
                : string.Empty;
    }

    private CinemachineCamera FindPlayerFollowCameraByName()
    {
        GameObject playerFollowCameraObject = GameObject.Find("PlayerFollowCamera");
        if (playerFollowCameraObject != null
            && playerFollowCameraObject.TryGetComponent(out CinemachineCamera namedCamera))
        {
            return namedCamera;
        }

        CinemachineCamera[] cameras = FindObjectsByType<CinemachineCamera>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < cameras.Length; i++)
        {
            if (cameras[i] != null && cameras[i].name == "PlayerFollowCamera")
            {
                return cameras[i];
            }
        }

        for (int i = 0; i < cameras.Length; i++)
        {
            if (cameras[i] != null && cameras[i].name.Contains("PlayerFollow"))
            {
                return cameras[i];
            }
        }

        return cameras.Length > 0 ? cameras[0] : null;
    }

    private void CaptureDefaultFieldOfView()
    {
        if (playerFollowCamera != null)
        {
            defaultFieldOfView = playerFollowCamera.Lens.FieldOfView;
            hasDefaultFieldOfView = true;
            return;
        }

        if (fallbackCamera != null)
        {
            defaultFieldOfView = fallbackCamera.fieldOfView;
            hasDefaultFieldOfView = true;
        }
    }

    private float GetCurrentFieldOfView()
    {
        if (playerFollowCamera != null)
        {
            return playerFollowCamera.Lens.FieldOfView;
        }

        return fallbackCamera != null ? fallbackCamera.fieldOfView : defaultFieldOfView;
    }

    private void SetFieldOfView(float fieldOfView)
    {
        fieldOfView = Mathf.Max(1f, fieldOfView);

        if (playerFollowCamera != null)
        {
            LensSettings lens = playerFollowCamera.Lens;
            lens.FieldOfView = fieldOfView;
            playerFollowCamera.Lens = lens;
        }

        if (fallbackCamera != null)
        {
            fallbackCamera.fieldOfView = fieldOfView;
        }

        appliedFieldOfView = fieldOfView;
    }

    private void RestoreVirtualCameraDefaultFieldOfView()
    {
        if (!hasDefaultFieldOfView || playerFollowCamera == null)
        {
            return;
        }

        LensSettings lens = playerFollowCamera.Lens;
        lens.FieldOfView = defaultFieldOfView;
        playerFollowCamera.Lens = lens;
    }

    private void RestoreDefaultFieldOfView()
    {
        if (!hasDefaultFieldOfView)
        {
            return;
        }

        fieldOfViewVelocity = 0f;
        SetFieldOfView(defaultFieldOfView);
    }
}
