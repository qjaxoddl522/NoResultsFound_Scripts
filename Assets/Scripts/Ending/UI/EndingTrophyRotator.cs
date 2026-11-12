using UnityEngine;

public sealed class EndingTrophyRotator : MonoBehaviour
{
    [SerializeField] private Vector3 localRotationAxis = Vector3.up;
    [SerializeField] private float degreesPerSecond = 45f;
    [SerializeField] private bool useUnscaledTime = true;

    private void Update()
    {
        Vector3 axis = localRotationAxis.sqrMagnitude > 0f ? localRotationAxis.normalized : Vector3.up;
        float deltaTime = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        transform.Rotate(axis, degreesPerSecond * deltaTime, Space.Self);
    }
}
