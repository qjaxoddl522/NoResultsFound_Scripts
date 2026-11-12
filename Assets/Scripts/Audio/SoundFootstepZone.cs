using UnityEngine;

[DisallowMultipleComponent]
public sealed class SoundFootstepZone : MonoBehaviour
{
    [Header("Footstep Override")]
    [SerializeField] private string footstepLoopSfxId;
    [SerializeField] private string footstepOneShotSfxId;
    [SerializeField] private int priority;

    [Header("Player Detection")]
    [SerializeField] private string playerTag = "Player";

    [Header("Gizmo")]
    [SerializeField] private bool showGizmoAlways = true;
    [SerializeField] private Color gizmoColor = new Color(0.95f, 0.65f, 0.35f, 0.28f);

    public string FootstepLoopSfxId => footstepLoopSfxId;
    public string FootstepOneShotSfxId => footstepOneShotSfxId;
    public int Priority => priority;

    private Collider zoneCollider;

    private void OnEnable()
    {
        ResolveCollider();
        SoundEventRouter.RegisterFootstepZone(this);
    }

    private void OnDisable()
    {
        SoundEventRouter.ExitFootstepZone(this);
        SoundEventRouter.UnregisterFootstepZone(this);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (IsPlayer(other))
            SoundEventRouter.EnterFootstepZone(this);
    }

    private void OnTriggerStay(Collider other)
    {
        if (IsPlayer(other))
            SoundEventRouter.EnterFootstepZone(this);
    }

    private void OnTriggerExit(Collider other)
    {
        if (IsPlayer(other))
            SoundEventRouter.ExitFootstepZone(this);
    }

    public bool ContainsPlayer(CharacterController controller)
    {
        if (controller == null || !MatchesPlayerObject(controller.gameObject))
            return false;

        ResolveCollider();
        return zoneCollider != null && zoneCollider.bounds.Intersects(controller.bounds);
    }

    private bool IsPlayer(Collider other)
    {
        if (other == null)
            return false;

        if (!string.IsNullOrWhiteSpace(playerTag) && other.CompareTag(playerTag))
            return true;

        return other.GetComponentInParent<CharacterController>() != null;
    }

    private bool MatchesPlayerObject(GameObject playerObject)
    {
        if (playerObject == null)
            return false;

        return string.IsNullOrWhiteSpace(playerTag) || playerObject.CompareTag(playerTag);
    }

    private void ResolveCollider()
    {
        if (zoneCollider == null)
            zoneCollider = GetComponent<Collider>();
    }

    private void OnDrawGizmos()
    {
        if (!showGizmoAlways)
            return;

        DrawGizmo(new Color(gizmoColor.r, gizmoColor.g, gizmoColor.b, gizmoColor.a * 0.65f));
    }

    private void OnDrawGizmosSelected()
    {
        DrawGizmo(gizmoColor);
    }

    private void DrawGizmo(Color color)
    {
        ResolveCollider();
        if (zoneCollider == null)
            return;

        Gizmos.color = color;
        Gizmos.matrix = transform.localToWorldMatrix;

        if (zoneCollider is BoxCollider box)
        {
            Gizmos.DrawCube(box.center, box.size);
            Gizmos.color = new Color(color.r, color.g, color.b, Mathf.Min(1f, color.a * 2f));
            Gizmos.DrawWireCube(box.center, box.size);
        }
        else if (zoneCollider is SphereCollider sphere)
        {
            Gizmos.DrawSphere(sphere.center, sphere.radius);
            Gizmos.color = new Color(color.r, color.g, color.b, Mathf.Min(1f, color.a * 2f));
            Gizmos.DrawWireSphere(sphere.center, sphere.radius);
        }

        Gizmos.matrix = Matrix4x4.identity;
    }
}
