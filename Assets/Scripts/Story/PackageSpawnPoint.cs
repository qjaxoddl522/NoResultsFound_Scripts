using UnityEngine;

[DisallowMultipleComponent]
public sealed class PackageSpawnPoint : MonoBehaviour
{
    [SerializeField] private string spawnPointId = "front_door";
    [SerializeField] private bool parentSpawnedPackage = true;

    private PackageInteractable occupant;

    public string SpawnPointId => spawnPointId;
    public string NormalizedSpawnPointId => StoryEventBus.NormalizeKey(spawnPointId);
    public bool ParentSpawnedPackage => parentSpawnedPackage;
    public bool IsOccupied => occupant != null;
    public PackageInteractable Occupant => occupant;

    private void OnEnable()
    {
        if (PackageManager.Instance != null)
            PackageManager.Instance.RegisterSpawnPoint(this);
    }

    private void OnDisable()
    {
        if (PackageManager.Instance != null)
            PackageManager.Instance.UnregisterSpawnPoint(this);
    }

    public void Occupy(PackageInteractable package)
    {
        occupant = package;
    }

    public void Clear(PackageInteractable package)
    {
        if (occupant == package)
            occupant = null;
    }
}
