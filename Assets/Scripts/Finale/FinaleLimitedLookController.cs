using UnityEngine;
using UnityEngine.InputSystem;

public sealed class FinaleLimitedLookController : MonoBehaviour
{
    [Header("Horizontal Limits")]
    [SerializeField] private float minimumYaw = -25f;
    [SerializeField] private float maximumYaw = 25f;

    [Header("Vertical Limits")]
    [SerializeField] private float minimumPitch = -18f;
    [SerializeField] private float maximumPitch = 12f;

    [Header("Feel")]
    [SerializeField, Min(0f)] private float sensitivity = 0.08f;
    [SerializeField, Min(0.001f)] private float smoothTime = 0.06f;

    private bool inputEnabled;
    private float targetYaw;
    private float targetPitch;
    private float currentYaw;
    private float currentPitch;
    private float yawVelocity;
    private float pitchVelocity;

    public bool InputEnabled => inputEnabled;

    private void Awake()
    {
        ResetLook();
    }

    private void Update()
    {
        if (!inputEnabled || Mouse.current == null)
            return;

        Vector2 delta = Mouse.current.delta.ReadValue();
        targetYaw = Mathf.Clamp(targetYaw + delta.x * sensitivity, minimumYaw, maximumYaw);
        targetPitch = Mathf.Clamp(targetPitch - delta.y * sensitivity, minimumPitch, maximumPitch);

        currentYaw = Mathf.SmoothDampAngle(
            currentYaw,
            targetYaw,
            ref yawVelocity,
            smoothTime,
            Mathf.Infinity,
            Time.unscaledDeltaTime);
        currentPitch = Mathf.SmoothDampAngle(
            currentPitch,
            targetPitch,
            ref pitchVelocity,
            smoothTime,
            Mathf.Infinity,
            Time.unscaledDeltaTime);

        transform.localRotation = Quaternion.Euler(currentPitch, currentYaw, 0f);
    }

    public void SetInputEnabled(bool enabled)
    {
        inputEnabled = enabled;
        if (!enabled)
        {
            yawVelocity = 0f;
            pitchVelocity = 0f;
        }
    }

    public void ResetLook()
    {
        targetYaw = 0f;
        targetPitch = 0f;
        currentYaw = 0f;
        currentPitch = 0f;
        yawVelocity = 0f;
        pitchVelocity = 0f;
        transform.localRotation = Quaternion.identity;
    }

    private void OnValidate()
    {
        if (minimumYaw > maximumYaw)
            minimumYaw = maximumYaw;
        if (minimumPitch > maximumPitch)
            minimumPitch = maximumPitch;
    }
}
