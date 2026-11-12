using UnityEngine;

public sealed class DeliveryBoxInteractable : RoomInteractable
{
    [Header("Delivery")]
    [SerializeField] private DeliveryController deliveryController;
    [SerializeField] private GameObject closedBoxRoot;
    [SerializeField] private GameObject openBoxRoot;
    [SerializeField] private GameObject itemRoot;

    [Header("Prompt")]
    [SerializeField] private string openPrompt = "\uD0DD\uBC30 \uC5F4\uAE30";
    [SerializeField] private string carryPrompt = "\uD0DD\uBC30 \uB4E4\uAE30";

    private bool deliveryActive;
    private bool isOpened;

    public override string PromptText
    {
        get
        {
            ResolveController();
            return deliveryController != null && deliveryController.IsCarryBoxMode
                ? carryPrompt
                : openPrompt;
        }
    }

    private void Awake()
    {
        ResolveController();
        SetDeliveryActive(false);
    }

    public void SetDeliveryActive(bool active)
    {
        deliveryActive = active;
        isOpened = false;
        SetClosedBoxVisible(active);
        SetActive(openBoxRoot, false);
        SetActive(itemRoot, false);
    }

    public override bool CanInteract(RoomInteractionController interactor)
    {
        ResolveController();
        return base.CanInteract(interactor)
            && deliveryActive
            && !isOpened
            && deliveryController != null
            && deliveryController.CanUseBox();
    }

    public override bool ShouldShowPrompt(RoomInteractionController interactor)
    {
        return CanInteract(interactor);
    }

    public override bool ShouldShowHoverFeedback(RoomInteractionController interactor)
    {
        return CanInteract(interactor);
    }

    public override void Interact(RoomInteractionController interactor)
    {
        if (!CanInteract(interactor))
            return;

        if (deliveryController != null && deliveryController.IsCarryBoxMode)
        {
            if (!deliveryController.NotifyBoxCarried(this))
                return;

            isOpened = true;
            SetClosedBoxVisible(false);
            SetActive(openBoxRoot, false);
            SetActive(itemRoot, false);
            return;
        }

        isOpened = true;
        SetClosedBoxVisible(false);
        SetActive(openBoxRoot, true);
        SetActive(itemRoot, true);
        deliveryController?.NotifyBoxOpened(this);
    }

    private void ResolveController()
    {
        if (deliveryController == null)
            deliveryController = FindFirstObjectByType<DeliveryController>(FindObjectsInactive.Include);
    }

    private void SetClosedBoxVisible(bool visible)
    {
        if (closedBoxRoot == null)
            return;

        if (closedBoxRoot == gameObject)
        {
            SetRenderersEnabled(closedBoxRoot, visible);
            SetCollidersEnabled(closedBoxRoot, visible);
            return;
        }

        SetActive(closedBoxRoot, visible);
    }

    private static void SetRenderersEnabled(GameObject root, bool enabled)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
            renderers[i].enabled = enabled;
    }

    private static void SetCollidersEnabled(GameObject root, bool enabled)
    {
        Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
            colliders[i].enabled = enabled;
    }

    private static void SetActive(GameObject target, bool active)
    {
        if (target != null && target.activeSelf != active)
            target.SetActive(active);
    }
}
