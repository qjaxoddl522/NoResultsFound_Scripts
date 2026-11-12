using UnityEngine;

/// <summary>
/// A scene-authored world-space objective marker. The visual is supplied by
/// the designer through a child Transform and SpriteRenderer; this component
/// only controls visibility, fading, pulsing, and camera-facing behaviour.
/// </summary>
[DisallowMultipleComponent]
public sealed class WorldObjectiveIndicator : MonoBehaviour
{
    [Header("Identity")]
    [SerializeField] private string indicatorId;

    [Header("Visual")]
    [SerializeField] private Transform visualRoot;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Camera targetCamera;
    [SerializeField] private bool faceCamera = true;
    [SerializeField] private bool useCameraUp = true;

    [Header("Interaction")]
    [Tooltip("Hide this indicator after its linked RoomInteractable accepts an interaction. Leave disabled for objectives that should only complete after a later story event.")]
    [SerializeField] private bool hideOnTargetInteraction;
    [Tooltip("Optional. If empty, this component looks for a RoomInteractable on the same GameObject and then its parents.")]
    [SerializeField] private RoomInteractable interactionTarget;

    [Header("Animation")]
    [SerializeField, Min(0f)] private float fadeDuration = 0.18f;
    [SerializeField, Min(0.01f)] private float pulseDuration = 1.1f;
    [SerializeField] private float minimumScale = 0.92f;
    [SerializeField] private float maximumScale = 1.08f;
    [SerializeField] private bool useUnscaledTime = true;

    private Vector3 baseLocalScale = Vector3.one;
    private Color baseColor = Color.white;
    private float visibility;
    private float targetVisibility;
    private bool initialized;
    private bool warnedMissingVisual;
    private Camera cachedCamera;
    private RoomInteractable subscribedInteractionTarget;

    public string IndicatorId => StoryEventBus.NormalizeKey(indicatorId);
    public bool IsVisible => targetVisibility > 0f || visibility > 0f;

    private void Awake()
    {
        Initialize();
        HideImmediate();
    }

    private void OnEnable()
    {
        BindTargetInteraction();
    }

    private void OnDisable()
    {
        UnbindTargetInteraction();
        HideImmediate();
    }

    private void OnValidate()
    {
        fadeDuration = Mathf.Max(0f, fadeDuration);
        pulseDuration = Mathf.Max(0.01f, pulseDuration);
        minimumScale = Mathf.Max(0f, minimumScale);
        maximumScale = Mathf.Max(minimumScale, maximumScale);

        if (Application.isPlaying)
            BindTargetInteraction();
    }

    private void Update()
    {
        if (!initialized)
            Initialize();

        if (visualRoot == null || spriteRenderer == null)
            return;

        if (!Mathf.Approximately(visibility, targetVisibility))
        {
            float deltaTime = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            float speed = fadeDuration <= 0f ? float.PositiveInfinity : 1f / fadeDuration;
            visibility = Mathf.MoveTowards(visibility, targetVisibility, speed * deltaTime);
            ApplyVisibility();
        }

        if (visibility <= 0f || !visualRoot.gameObject.activeSelf)
            return;

        float clock = useUnscaledTime ? Time.unscaledTime : Time.time;
        float wave = (Mathf.Sin(clock * Mathf.PI * 2f / pulseDuration) + 1f) * 0.5f;
        float scale = Mathf.Lerp(minimumScale, maximumScale, wave);
        visualRoot.localScale = Vector3.Scale(baseLocalScale, Vector3.one * scale);
    }

    private void LateUpdate()
    {
        if (!faceCamera || visibility <= 0f || visualRoot == null || !visualRoot.gameObject.activeInHierarchy)
            return;

        Camera camera = ResolveCamera();
        if (camera == null)
            return;

        Vector3 direction = camera.transform.position - visualRoot.position;
        if (direction.sqrMagnitude <= 0.0001f)
            return;

        Vector3 up = useCameraUp ? camera.transform.up : Vector3.up;
        visualRoot.rotation = Quaternion.LookRotation(direction, up);
    }

    public void Show()
    {
        Initialize();
        if (!HasVisual())
            return;

        if (visualRoot != transform && !visualRoot.gameObject.activeSelf)
            visualRoot.gameObject.SetActive(true);

        targetVisibility = 1f;
        if (fadeDuration <= 0f)
        {
            visibility = 1f;
            ApplyVisibility();
        }
    }

    public void Hide()
    {
        Initialize();
        if (!HasVisual())
            return;

        targetVisibility = 0f;
        if (fadeDuration <= 0f)
        {
            visibility = 0f;
            ApplyVisibility();
        }
    }

    public void HideImmediate()
    {
        Initialize();
        if (!HasVisual())
            return;

        targetVisibility = 0f;
        visibility = 0f;
        ApplyVisibility();
    }

    private void Initialize()
    {
        if (initialized)
            return;

        initialized = true;

        if (visualRoot == null)
            visualRoot = FindChildTransform(transform, "ObjectiveIndicatorVisual");

        if (spriteRenderer == null && visualRoot != null)
            spriteRenderer = visualRoot.GetComponentInChildren<SpriteRenderer>(true);

        if (visualRoot != null)
        {
            baseLocalScale = visualRoot.localScale;
            SetIgnoreRaycastLayerRecursively(visualRoot);
        }

        if (spriteRenderer != null)
            baseColor = spriteRenderer.color;

        if (!HasVisual() && !warnedMissingVisual)
        {
            warnedMissingVisual = true;
            Debug.LogWarning(
                $"{nameof(WorldObjectiveIndicator)} on '{name}' needs an ObjectiveIndicatorVisual child and SpriteRenderer.",
                this);
        }
    }

    private bool HasVisual()
    {
        return visualRoot != null && spriteRenderer != null;
    }

    private void ApplyVisibility()
    {
        if (!HasVisual())
            return;

        Color color = baseColor;
        color.a = baseColor.a * visibility;
        spriteRenderer.color = color;

        if (visibility <= 0f)
        {
            visualRoot.localScale = baseLocalScale;
            if (visualRoot != transform && visualRoot.gameObject.activeSelf)
                visualRoot.gameObject.SetActive(false);
        }
    }

    private Camera ResolveCamera()
    {
        if (targetCamera != null)
            return targetCamera;

        if (cachedCamera == null)
            cachedCamera = Camera.main;

        return cachedCamera;
    }

    private void BindTargetInteraction()
    {
        UnbindTargetInteraction();

        if (!hideOnTargetInteraction)
            return;

        RoomInteractable target = ResolveInteractionTarget();
        if (target == null)
            return;

        subscribedInteractionTarget = target;
        subscribedInteractionTarget.InteractionExecuted += HandleTargetInteractionExecuted;
    }

    private void UnbindTargetInteraction()
    {
        if (subscribedInteractionTarget != null)
            subscribedInteractionTarget.InteractionExecuted -= HandleTargetInteractionExecuted;

        subscribedInteractionTarget = null;
    }

    private RoomInteractable ResolveInteractionTarget()
    {
        if (interactionTarget != null)
            return interactionTarget;

        RoomInteractable localTarget = GetComponent<RoomInteractable>();
        return localTarget != null ? localTarget : GetComponentInParent<RoomInteractable>();
    }

    private void HandleTargetInteractionExecuted(RoomInteractionController interactor)
    {
        if (hideOnTargetInteraction)
            Hide();
    }

    private static Transform FindChildTransform(Transform root, string childName)
    {
        if (root == null)
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == childName)
                return child;

            Transform nested = FindChildTransform(child, childName);
            if (nested != null)
                return nested;
        }

        return null;
    }

    private static void SetIgnoreRaycastLayerRecursively(Transform root)
    {
        int ignoreRaycastLayer = LayerMask.NameToLayer("Ignore Raycast");
        if (root == null || ignoreRaycastLayer < 0)
            return;

        root.gameObject.layer = ignoreRaycastLayer;
        for (int i = 0; i < root.childCount; i++)
            SetIgnoreRaycastLayerRecursively(root.GetChild(i));
    }
}
