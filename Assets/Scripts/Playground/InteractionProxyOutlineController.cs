using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-50)]
public sealed class InteractionProxyOutlineController : MonoBehaviour
{
    public enum OutlineDebugMode
    {
        Off,
        FeatureTint,
        MaskPreview,
        DirectProxy
    }

    private static readonly Color DefaultCanInteractColor = new Color(0.157f, 1f, 0.29f, 1f);
    private static readonly Color DefaultCannotInteractColor = new Color(1f, 0.188f, 0.188f, 1f);
    private static readonly InteractionOutlineDrawCommand[] EmptyCommands = Array.Empty<InteractionOutlineDrawCommand>();
    private static readonly List<InteractionOutlineDrawCommand> ScratchCommands = new List<InteractionOutlineDrawCommand>(64);

    private static InteractionProxyOutlineController instance;
    private static DrawState currentState;
    private static Color canInteractColor = DefaultCanInteractColor;
    private static Color cannotInteractColor = DefaultCannotInteractColor;
    private static int thicknessPixels = 3;
    private static OutlineDebugMode debugMode;

    [SerializeField] private Color interactableColor = DefaultCanInteractColor;
    [SerializeField] private Color blockedColor = DefaultCannotInteractColor;
    [SerializeField, Range(1, 12)] private int outlineThicknessPixels = 3;

    [Header("Automatic Proxy")]
    [SerializeField] private bool useAutomaticVisualMeshes = true;
    [SerializeField, Min(1)] private int maxAutomaticRenderers = 32;
    [SerializeField, Min(100)] private int maxAutomaticVertices = 30000;
    [SerializeField] private bool useRendererBoundsWhenTooHeavy = true;

    [Header("Collider Fallback")]
    [SerializeField, Min(0.01f)] private float fallbackColliderScaleMultiplier = 1.06f;
    [SerializeField] private Vector3 fallbackColliderPadding;

    [Header("Debug")]
    [SerializeField] private OutlineDebugMode outlineDebugMode;
    [SerializeField] private string debugTarget = "None";
    [SerializeField] private string debugCollider = "None";
    [SerializeField] private string debugColliderType = "None";
    [SerializeField] private string debugDrawState = "No target";

    private struct DrawState
    {
        public RoomInteractable Target;
        public Collider HitCollider;
        public InteractionOutlineDrawCommand[] Commands;
        public int CommandCount;
        public Color Color;
        public int ThicknessPixels;
        public string SourceDescription;
        public bool IsValid;
    }

    private void Awake()
    {
        instance = this;
        ApplySettings();
    }

    private void OnValidate()
    {
        outlineThicknessPixels = Mathf.Max(1, outlineThicknessPixels);
        maxAutomaticRenderers = Mathf.Max(1, maxAutomaticRenderers);
        maxAutomaticVertices = Mathf.Max(100, maxAutomaticVertices);

        if (instance == this)
        {
            ApplySettings();
        }
    }

    private void OnDisable()
    {
        if (instance == this)
        {
            ClearTarget();
        }
    }

    public static void SetTarget(RoomInteractable target, Collider hitCollider, bool canInteract)
    {
        if (target == null)
        {
            ClearTarget();
            return;
        }

        if (currentState.IsValid &&
            currentState.Target == target &&
            currentState.HitCollider == hitCollider &&
            currentState.CommandCount > 0)
        {
            currentState.Color = ResolveOutlineColor(target, canInteract);
            currentState.ThicknessPixels = Mathf.Max(1, thicknessPixels);
            UpdateDebug(target, hitCollider, $"Draw data cached: {currentState.CommandCount} mesh(es) via {currentState.SourceDescription}");
            return;
        }

        UpdateDebug(target, hitCollider, "Resolving proxy");
        ScratchCommands.Clear();

        InteractionOutlineProxy proxy = ResolveProxy(target, hitCollider);
        string sourceDescription = "None";

        if (proxy != null)
        {
            proxy.TryCollectDrawData(target, hitCollider, ScratchCommands, out sourceDescription);
        }

        if (ScratchCommands.Count == 0 && ShouldUseAutomaticVisualMeshes())
        {
            InteractionOutlineProxy.AutomaticProxySettings settings = new InteractionOutlineProxy.AutomaticProxySettings(
                GetMaxAutomaticRenderers(),
                GetMaxAutomaticVertices(),
                ShouldUseRendererBoundsWhenTooHeavy(),
                GetFallbackColliderScaleMultiplier());

            InteractionOutlineProxy.TryCollectAutomaticVisualDrawData(target, ScratchCommands, settings, out sourceDescription);
        }

        if (ScratchCommands.Count == 0)
        {
            if (!InteractionOutlineProxy.TryAddColliderDrawData(
                    hitCollider,
                    GetFallbackColliderScaleMultiplier(),
                    GetFallbackColliderPadding(),
                    ScratchCommands))
            {
                UpdateDebug(target, hitCollider, proxy != null
                    ? $"No drawable mesh from {proxy.name}; collider fallback unsupported"
                    : "No automatic visual mesh and hit collider type is unsupported");
                ClearTarget();
                return;
            }

            sourceDescription = ScratchCommands[ScratchCommands.Count - 1].SourceName;
        }

        currentState = new DrawState
        {
            Target = target,
            HitCollider = hitCollider,
            Commands = ScratchCommands.ToArray(),
            CommandCount = ScratchCommands.Count,
            Color = ResolveOutlineColor(target, canInteract),
            ThicknessPixels = Mathf.Max(1, thicknessPixels),
            SourceDescription = sourceDescription,
            IsValid = true
        };

        UpdateDebug(target, hitCollider, $"Draw data ready: {currentState.CommandCount} mesh(es) via {sourceDescription}");
    }

    public static void ClearTarget()
    {
        currentState = default;
        if (instance != null)
        {
            instance.debugTarget = "None";
            instance.debugCollider = "None";
            instance.debugColliderType = "None";
            instance.debugDrawState = "No target";
        }
    }

    public static bool TryGetDrawData(
        out InteractionOutlineDrawCommand[] commands,
        out int commandCount,
        out Color color,
        out int thickness)
    {
        if (!currentState.IsValid ||
            currentState.Target == null ||
            currentState.Commands == null ||
            currentState.CommandCount <= 0)
        {
            commands = EmptyCommands;
            commandCount = 0;
            color = Color.clear;
            thickness = 0;
            return false;
        }

        commands = currentState.Commands;
        commandCount = currentState.CommandCount;
        color = currentState.Color;
        thickness = currentState.ThicknessPixels;
        return true;
    }

    public static OutlineDebugMode DebugMode => debugMode;

    private static InteractionOutlineProxy ResolveProxy(RoomInteractable target, Collider hitCollider)
    {
        if (hitCollider != null)
        {
            InteractionOutlineProxy hitProxy = hitCollider.GetComponentInParent<InteractionOutlineProxy>();
            if (hitProxy != null && hitProxy.transform.IsChildOf(target.transform))
            {
                return hitProxy;
            }
        }

        return target.GetComponentInChildren<InteractionOutlineProxy>();
    }

    private static Color ResolveOutlineColor(RoomInteractable target, bool canInteract)
    {
        if (target != null && target.TryGetHoverOutlineColor(canInteract, out Color customColor))
            return customColor;

        return canInteract ? canInteractColor : cannotInteractColor;
    }

    private void ApplySettings()
    {
        canInteractColor = interactableColor;
        cannotInteractColor = blockedColor;
        thicknessPixels = Mathf.Max(1, outlineThicknessPixels);
        debugMode = outlineDebugMode;
    }

    private static bool ShouldUseAutomaticVisualMeshes()
    {
        return instance == null || instance.useAutomaticVisualMeshes;
    }

    private static int GetMaxAutomaticRenderers()
    {
        return instance != null ? Mathf.Max(1, instance.maxAutomaticRenderers) : 32;
    }

    private static int GetMaxAutomaticVertices()
    {
        return instance != null ? Mathf.Max(100, instance.maxAutomaticVertices) : 30000;
    }

    private static bool ShouldUseRendererBoundsWhenTooHeavy()
    {
        return instance == null || instance.useRendererBoundsWhenTooHeavy;
    }

    private static float GetFallbackColliderScaleMultiplier()
    {
        return instance != null ? Mathf.Max(0.01f, instance.fallbackColliderScaleMultiplier) : 1.06f;
    }

    private static Vector3 GetFallbackColliderPadding()
    {
        return instance != null ? instance.fallbackColliderPadding : Vector3.zero;
    }

    private static void UpdateDebug(RoomInteractable target, Collider hitCollider, string state)
    {
        if (instance == null)
        {
            return;
        }

        instance.debugTarget = target != null ? target.name : "None";
        instance.debugCollider = hitCollider != null ? hitCollider.name : "None";
        instance.debugColliderType = hitCollider != null ? hitCollider.GetType().Name : "None";
        instance.debugDrawState = state;
    }
}
