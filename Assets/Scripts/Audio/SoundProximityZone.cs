using UnityEngine;

public sealed class SoundProximityZone : MonoBehaviour
{
    [Header("Loop")]
    [SerializeField] private string zoneId;
    [SerializeField, Min(0f)] private float radius = 3f;
    [SerializeField] private Transform soundOrigin;

    [Header("Optional State Condition")]
    [SerializeField] private MonoBehaviour stateProviderSource;
    [SerializeField] private string stateKey;
    [SerializeField] private string expectedState;

    [Header("Gizmo")]
    [SerializeField] private bool showGizmoAlways = true;
    [SerializeField] private Color gizmoColor = new Color(0.2f, 0.7f, 1f, 0.35f);

    public string ZoneId => zoneId;
    public float Radius => radius;
    public string LoopKey => $"proximity:{GetInstanceID()}";
    public Vector3 Position => soundOrigin != null ? soundOrigin.position : transform.position;
    public bool CanPlay => MatchesStateCondition();

    private void OnEnable()
    {
        SoundEventRouter.RegisterProximityZone(this);
    }

    private void OnDisable()
    {
        SoundEventRouter.UnregisterProximityZone(this);
    }

    private void OnDrawGizmosSelected()
    {
        DrawRangeGizmo(gizmoColor);
    }

    private void OnDrawGizmos()
    {
        if (!showGizmoAlways)
            return;

        DrawRangeGizmo(new Color(gizmoColor.r, gizmoColor.g, gizmoColor.b, gizmoColor.a * 0.65f));
    }

    private void DrawRangeGizmo(Color color)
    {
        Gizmos.color = color;
        Gizmos.DrawWireSphere(Position, radius);
    }

    private bool MatchesStateCondition()
    {
        if (string.IsNullOrWhiteSpace(stateKey))
            return true;

        ISoundInteractionStateProvider stateProvider = stateProviderSource as ISoundInteractionStateProvider;
        if (stateProvider == null)
            stateProvider = GetComponentInParent<ISoundInteractionStateProvider>();

        if (stateProvider == null)
            return false;

        if (!stateProvider.TryGetSoundState(stateKey.Trim(), out string stateValue))
            return false;

        if (string.IsNullOrWhiteSpace(expectedState))
            return true;

        return string.Equals(
            stateValue?.Trim(),
            expectedState.Trim(),
            System.StringComparison.OrdinalIgnoreCase);
    }
}
