using UnityEngine;

public sealed class MonitorInteractable : RoomInteractable
{
    [SerializeField] private MonitorOSInteractionController monitor;

    private RoomInteractionController suspendedInteractor;

    public override string PromptText
    {
        get
        {
            ResolveReferences();

            return base.PromptText;
        }
    }

    private void Awake()
    {
        ResolveReferences();
        Subscribe();
    }

    private void OnEnable()
    {
        Subscribe();
    }

    private void OnDisable()
    {
        if (monitor != null)
        {
            monitor.OSExited -= HandleOSExited;
        }

        if (suspendedInteractor != null)
        {
            suspendedInteractor.SetSuspended(false);
            suspendedInteractor = null;
        }
    }

    public override bool CanInteract(RoomInteractionController interactor)
    {
        ResolveReferences();
        return base.CanInteract(interactor)
            && monitor != null
            && monitor.CanEnterOS;
    }

    public override void Interact(RoomInteractionController interactor)
    {
        ResolveReferences();

        if (monitor == null || !monitor.TryEnterOS())
        {
            return;
        }

        suspendedInteractor = interactor;
        suspendedInteractor.SetSuspended(true);
    }

    private void ResolveReferences()
    {
        if (monitor == null)
        {
            monitor = GetComponent<MonitorOSInteractionController>();
        }

    }

    private void Subscribe()
    {
        ResolveReferences();

        if (monitor == null)
        {
            return;
        }

        monitor.OSExited -= HandleOSExited;
        monitor.OSExited += HandleOSExited;
    }

    private void HandleOSExited()
    {
        if (suspendedInteractor == null)
        {
            return;
        }

        suspendedInteractor.SetSuspended(false);
        suspendedInteractor = null;
    }
}
