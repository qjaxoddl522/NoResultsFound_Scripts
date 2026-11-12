using UnityEngine;

public sealed class BedSleepInteractable : RoomInteractable, ISoundInteractionStateProvider
{
    private const string CanSleepStateKey = "can_sleep";
    private const string IsBusyStateKey = "is_busy";

    [SerializeField] private RoomSleepController sleepController;
    [SerializeField] private string sleepPrompt = "\uCDE8\uCE68";

    public override string PromptText
    {
        get
        {
            ResolveReferences();

            return sleepPrompt;
        }
    }

    private void Awake()
    {
        ResolveReferences();
    }

    public override bool CanInteract(RoomInteractionController interactor)
    {
        ResolveReferences();
        return base.CanInteract(interactor)
            && sleepController != null
            && !sleepController.IsBusy;
    }

    public override void Interact(RoomInteractionController interactor)
    {
        ResolveReferences();

        if (sleepController == null)
            return;

        sleepController.TrySleep();
    }

    public bool TryGetSoundState(string stateKey, out string stateValue)
    {
        ResolveReferences();

        if (string.Equals(stateKey, CanSleepStateKey, System.StringComparison.OrdinalIgnoreCase))
        {
            stateValue = sleepController != null && !sleepController.IsBusy ? "true" : "false";
            return true;
        }

        if (string.Equals(stateKey, IsBusyStateKey, System.StringComparison.OrdinalIgnoreCase))
        {
            stateValue = sleepController != null && sleepController.IsBusy ? "true" : "false";
            return true;
        }

        stateValue = string.Empty;
        return false;
    }

    private void ResolveReferences()
    {
        if (sleepController == null)
            sleepController = FindFirstObjectByType<RoomSleepController>();
    }
}
