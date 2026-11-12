using UnityEngine;

[DisallowMultipleComponent]
public sealed class PackageInteractable : RoomInteractable
{
    [SerializeField] private PackageDefinitionSO package;
    [SerializeField] private StoryEventSO openedEventOverride;
    [SerializeField] private string openedEventIdOverride;
    [SerializeField] private string openedSubjectKey;
    [SerializeField] private bool destroyOnOpen = true;

    private PackageManager manager;
    private PackageSpawnPoint spawnPoint;

    public PackageDefinitionSO Package => package;
    public PackageSpawnPoint SpawnPoint => spawnPoint;

    public void Configure(PackageDefinitionSO packageDefinition, PackageManager owner, PackageSpawnPoint ownerSpawnPoint)
    {
        package = packageDefinition;
        manager = owner;
        spawnPoint = ownerSpawnPoint;
    }

    public override void Interact(RoomInteractionController interactor)
    {
        StoryEventSO openedEvent = openedEventOverride != null
            ? openedEventOverride
            : package != null ? package.OpenedEvent : null;
        bool hasExplicitOpenedEventId = !string.IsNullOrWhiteSpace(openedEventIdOverride)
            || (package != null && package.HasExplicitOpenedEventId);
        string openedEventId = !string.IsNullOrWhiteSpace(openedEventIdOverride)
            ? openedEventIdOverride
            : package != null ? package.OpenedEventId : string.Empty;

        string subject = !string.IsNullOrWhiteSpace(openedSubjectKey)
            ? openedSubjectKey
            : package != null ? package.Id : string.Empty;

        if (hasExplicitOpenedEventId && !string.IsNullOrWhiteSpace(openedEventId))
            StoryEventBus.Raise(openedEventId, subject, this);
        else if (openedEvent != null)
            StoryEventBus.Raise(openedEvent, subject, this);

        if (!destroyOnOpen)
            return;

        if (manager != null)
            manager.HandlePackageOpened(this);
        else
            Destroy(gameObject);
    }
}
