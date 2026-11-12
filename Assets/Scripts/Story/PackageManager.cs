using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

[DisallowMultipleComponent]
public sealed class PackageManager : MonoBehaviour
{
    [SerializeField] private bool logSpawns = true;

    private readonly Dictionary<string, PackageSpawnPoint> spawnPointsById = new Dictionary<string, PackageSpawnPoint>(StringComparer.Ordinal);

    public static PackageManager Instance { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
            Debug.LogWarning("Multiple PackageManager instances exist. The latest instance will be used.", this);

        Instance = this;
        RebuildSpawnPointCache();
    }

    private void OnEnable()
    {
        RebuildSpawnPointCache();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public bool Spawn(PackageDefinitionSO package, string spawnPointId, Object source = null)
    {
        if (package == null)
        {
            Debug.LogWarning("Package spawn failed because the package definition is missing.", source != null ? source : this);
            return false;
        }

        if (package.PackagePrefab == null)
        {
            Debug.LogWarning($"Package '{package.DisplayName}' has no prefab.", package);
            return false;
        }

        PackageSpawnPoint spawnPoint = ResolveSpawnPoint(spawnPointId);
        if (spawnPoint == null)
        {
            Debug.LogWarning($"Package spawn point '{spawnPointId}' was not found.", source != null ? source : this);
            return false;
        }

        if (spawnPoint.IsOccupied)
        {
            Debug.LogWarning($"Package spawn point '{spawnPoint.SpawnPointId}' is already occupied.", spawnPoint);
            return false;
        }

        Transform parent = spawnPoint.ParentSpawnedPackage ? spawnPoint.transform : null;
        GameObject instance = Instantiate(package.PackagePrefab, spawnPoint.transform.position, spawnPoint.transform.rotation, parent);
        instance.name = package.DisplayName;

        PackageInteractable interactable = instance.GetComponent<PackageInteractable>();
        if (interactable == null)
            interactable = instance.AddComponent<PackageInteractable>();

        interactable.Configure(package, this, spawnPoint);
        spawnPoint.Occupy(interactable);

        if (logSpawns)
            Debug.Log($"Package '{package.DisplayName}' spawned at '{spawnPoint.SpawnPointId}'.", this);

        return true;
    }

    public void HandlePackageOpened(PackageInteractable package)
    {
        if (package == null)
            return;

        PackageSpawnPoint spawnPoint = package.SpawnPoint;
        if (spawnPoint != null)
            spawnPoint.Clear(package);

        Destroy(package.gameObject);
    }

    public void RegisterSpawnPoint(PackageSpawnPoint spawnPoint)
    {
        if (spawnPoint == null)
            return;

        string normalizedId = spawnPoint.NormalizedSpawnPointId;
        if (string.IsNullOrEmpty(normalizedId))
            return;

        if (spawnPointsById.TryGetValue(normalizedId, out PackageSpawnPoint existing) && existing != null && existing != spawnPoint)
            Debug.LogWarning($"Duplicate package spawn point id '{spawnPoint.SpawnPointId}'. The latest one will be used.", spawnPoint);

        spawnPointsById[normalizedId] = spawnPoint;
    }

    public void UnregisterSpawnPoint(PackageSpawnPoint spawnPoint)
    {
        if (spawnPoint == null)
            return;

        string normalizedId = spawnPoint.NormalizedSpawnPointId;
        if (spawnPointsById.TryGetValue(normalizedId, out PackageSpawnPoint existing) && existing == spawnPoint)
            spawnPointsById.Remove(normalizedId);
    }

    private PackageSpawnPoint ResolveSpawnPoint(string spawnPointId)
    {
        string normalizedId = StoryEventBus.NormalizeKey(spawnPointId);
        if (string.IsNullOrEmpty(normalizedId))
            return null;

        if (spawnPointsById.TryGetValue(normalizedId, out PackageSpawnPoint spawnPoint) && spawnPoint != null)
            return spawnPoint;

        RebuildSpawnPointCache();
        return spawnPointsById.TryGetValue(normalizedId, out spawnPoint) ? spawnPoint : null;
    }

    private void RebuildSpawnPointCache()
    {
        spawnPointsById.Clear();
        PackageSpawnPoint[] spawnPoints = FindObjectsByType<PackageSpawnPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < spawnPoints.Length; i++)
            RegisterSpawnPoint(spawnPoints[i]);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }
}
