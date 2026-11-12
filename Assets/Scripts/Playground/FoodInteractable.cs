using UnityEngine;

public sealed class FoodInteractable : RoomInteractable
{
    [SerializeField] private FoodConsumptionController consumptionController;
    [SerializeField] private GameObject consumedTarget;
    [SerializeField] private string eatPrompt = "\uBA39\uAE30";
    [SerializeField] private string cooldownPrompt = "\uC544\uC9C1 \uBA39\uC744 \uC218 \uC5C6\uB2E4";

    public override string PromptText
    {
        get
        {
            ResolveReferences();
            return CanEatNow ? eatPrompt : cooldownPrompt;
        }
    }

    private bool CanEatNow
    {
        get
        {
            ResolveReferences();
            return consumptionController == null || consumptionController.CanEat;
        }
    }

    private void Awake()
    {
        ResolveReferences();
    }

    public override bool CanInteract(RoomInteractionController interactor)
    {
        ResolveReferences();
        return base.CanInteract(interactor) && CanEatNow;
    }

    public override void Interact(RoomInteractionController interactor)
    {
        ResolveReferences();

        if (consumptionController != null && !consumptionController.TryConsumeFood())
        {
            return;
        }

        GameObject target = consumedTarget != null ? consumedTarget : gameObject;
        target.SetActive(false);

        if (target != gameObject)
        {
            enabled = false;
        }
    }

    private void ResolveReferences()
    {
        if (consumptionController == null)
        {
            consumptionController = FindFirstObjectByType<FoodConsumptionController>();
        }
    }
}
