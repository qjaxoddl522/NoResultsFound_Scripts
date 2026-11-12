using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public abstract class RoomInteractable : MonoBehaviour
{
    [SerializeField] private string displayName = "Interactable";
    [SerializeField] private string promptText = "Interact";
    [SerializeField] private bool isInteractable = true;

    public string DisplayName => displayName;
    public virtual string PromptText => promptText;

    /// <summary>
    /// Raised after this interactable has accepted an interaction call from
    /// <see cref="RoomInteractionController"/>. Consumers can use it for
    /// presentation-only reactions without each interactable needing to know
    /// about those systems.
    /// </summary>
    public event Action<RoomInteractionController> InteractionExecuted;

    public virtual bool CanInteract(RoomInteractionController interactor)
    {
        return isInteractable && enabled && gameObject.activeInHierarchy;
    }

    public virtual bool ShouldShowHoverFeedback(RoomInteractionController interactor)
    {
        return enabled && gameObject.activeInHierarchy;
    }

    public virtual bool ShouldShowPrompt(RoomInteractionController interactor)
    {
        return enabled && gameObject.activeInHierarchy;
    }

    public virtual bool TryGetHoverOutlineColor(bool canInteract, out Color color)
    {
        color = default;
        return false;
    }

    public virtual void OnHoverEntered(RoomInteractionController interactor)
    {
    }

    public virtual void OnHoverExited(RoomInteractionController interactor)
    {
    }

    public abstract void Interact(RoomInteractionController interactor);

    internal void NotifyInteractionExecuted(RoomInteractionController interactor)
    {
        InteractionExecuted?.Invoke(interactor);
    }
}

public sealed class RoomInteractionController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera mainCamera;
    [SerializeField] private CanvasGroup promptCanvasGroup;
    [SerializeField] private TextMeshProUGUI promptLabel;
    [SerializeField] private RectTransform reticle;

    [Header("Interaction")]
    [SerializeField] private float interactDistance = 2.5f;
    [SerializeField] private LayerMask interactableLayers = 1 << 6;

    [Header("Reticle")]
    [SerializeField] private float reticleIdleSize = 6f;
    [SerializeField] private float reticleInteractSize = 18f;
    [SerializeField] private float reticleLerpSpeed = 14f;

    private RoomInteractable currentInteractable;
    private bool suspended;
    private float reticleTargetSize;

    public bool IsSuspended => suspended;
    public RoomInteractable CurrentInteractable => currentInteractable;

    private void Awake()
    {
        ResolveReferences();
        reticleTargetSize = reticleIdleSize;
        ApplyReticleSize(reticleIdleSize);
        SetReticleVisible(true);
        SetPromptVisible(false);
    }

    private void Update()
    {
        if (suspended)
        {
            ClearCurrentInteractable();
            return;
        }

        RoomInteractable interactable = FindLookTarget(out RaycastHit hit);
        if (interactable == null)
        {
            ClearCurrentInteractable();
            return;
        }

        bool canInteract = interactable.CanInteract(this);
        bool showPrompt = interactable.ShouldShowPrompt(this);
        bool showHoverFeedback = interactable.ShouldShowHoverFeedback(this);

        if (!canInteract && !showPrompt && !showHoverFeedback)
        {
            ClearCurrentInteractable();
            return;
        }

        if (currentInteractable != interactable)
        {
            if (currentInteractable != null)
                currentInteractable.OnHoverExited(this);

            currentInteractable = interactable;
            currentInteractable.OnHoverEntered(this);
        }

        if (showPrompt)
            ShowPrompt(interactable.PromptText, canInteract);
        else
            SetPromptVisible(false);

        if (showHoverFeedback)
        {
            InteractionProxyOutlineController.SetTarget(interactable, hit.collider, canInteract);
        }
        else
        {
            InteractionProxyOutlineController.ClearTarget();
        }

        if (canInteract && WasInteractPressed())
        {
            PlayInteractionSound(interactable);
            interactable.Interact(this);
            interactable.NotifyInteractionExecuted(this);
        }
    }

    private void LateUpdate()
    {
        UpdateReticleSize();
    }

    public void SetSuspended(bool value)
    {
        suspended = value;
        SetReticleVisible(!suspended);

        if (suspended)
        {
            ClearCurrentInteractable();
            ApplyReticleSize(reticleIdleSize);
        }
    }

    private void ResolveReferences()
    {
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }
    }

    private RoomInteractable FindLookTarget(out RaycastHit hit)
    {
        hit = default;

        if (mainCamera == null)
        {
            ResolveReferences();
        }

        if (mainCamera == null)
        {
            return null;
        }

        Ray ray = new Ray(mainCamera.transform.position, mainCamera.transform.forward);
        if (!Physics.Raycast(ray, out hit, interactDistance, interactableLayers, QueryTriggerInteraction.Collide))
        {
            return null;
        }

        return hit.collider.GetComponentInParent<RoomInteractable>();
    }

    private void PlayInteractionSound(RoomInteractable interactable)
    {
        SoundEventRouter.RaiseRoomInteraction(interactable);
    }

    private void ClearCurrentInteractable()
    {
        if (currentInteractable != null)
            currentInteractable.OnHoverExited(this);

        currentInteractable = null;
        InteractionProxyOutlineController.ClearTarget();
        SetReticleInteractive(false);
        SetPromptVisible(false);
    }

    private void ShowPrompt(string prompt, bool canInteract)
    {
        if (string.IsNullOrWhiteSpace(prompt))
        {
            SetPromptVisible(false);
            SetReticleInteractive(canInteract);
            return;
        }

        if (promptLabel != null)
        {
            promptLabel.text = prompt;
            promptLabel.enabled = true;
        }

        SetPromptVisible(true);
        SetReticleInteractive(canInteract);
    }

    private void SetPromptVisible(bool visible)
    {
        if (promptCanvasGroup != null)
        {
            promptCanvasGroup.alpha = PromptGroupContainsReticle() ? 1f : visible ? 1f : 0f;
            promptCanvasGroup.interactable = false;
            promptCanvasGroup.blocksRaycasts = false;
        }

        if (promptLabel != null)
        {
            promptLabel.enabled = visible;
        }
    }

    private void SetReticleInteractive(bool value)
    {
        reticleTargetSize = value ? reticleInteractSize : reticleIdleSize;
    }

    private void UpdateReticleSize()
    {
        if (reticle == null)
        {
            return;
        }

        float currentSize = reticle.sizeDelta.x;
        float nextSize = Mathf.Lerp(currentSize, reticleTargetSize, Time.deltaTime * reticleLerpSpeed);
        ApplyReticleSize(nextSize);
    }

    private void ApplyReticleSize(float size)
    {
        if (reticle == null)
        {
            return;
        }

        reticle.sizeDelta = new Vector2(size, size);
    }

    private void SetReticleVisible(bool visible)
    {
        if (reticle == null)
        {
            return;
        }

        reticle.gameObject.SetActive(visible);
    }

    private bool PromptGroupContainsReticle()
    {
        return reticle != null
            && promptCanvasGroup != null
            && reticle.IsChildOf(promptCanvasGroup.transform);
    }

    private static bool WasInteractPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            return true;

        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            return true;
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.E))
            return true;
#endif

        return false;
    }
}
