using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class TitleEndingCollectionView : MonoBehaviour
{
    [SerializeField] private Transform displayRoot;
    [SerializeField] private bool refreshOnEnable = true;
    [SerializeField] private bool clearExistingDisplays = true;
    [SerializeField] private EndingCollectionDisplayEntry[] entries = Array.Empty<EndingCollectionDisplayEntry>();

    private readonly List<GameObject> spawnedDisplays = new List<GameObject>();

    private void OnEnable()
    {
        if (refreshOnEnable)
        {
            Refresh();
        }
    }

    public void Refresh()
    {
        if (clearExistingDisplays)
        {
            ClearSpawnedDisplays();
        }

        for (int i = 0; i < entries.Length; i++)
        {
            EndingCollectionDisplayEntry entry = entries[i];
            if (entry == null || entry.DisplayPrefab == null)
            {
                continue;
            }

            if (!EndingCollectionStore.IsCollected(entry.EndingNumber))
            {
                continue;
            }

            SpawnDisplay(entry);
        }
    }

    public void ClearSpawnedDisplays()
    {
        for (int i = spawnedDisplays.Count - 1; i >= 0; i--)
        {
            GameObject display = spawnedDisplays[i];
            if (display != null)
            {
                Destroy(display);
            }
        }

        spawnedDisplays.Clear();
    }

    private void SpawnDisplay(EndingCollectionDisplayEntry entry)
    {
        Transform parent = entry.SpawnPoint != null
            ? entry.SpawnPoint
            : displayRoot != null
                ? displayRoot
                : transform;

        GameObject instance = Instantiate(entry.DisplayPrefab, parent, false);
        instance.name = entry.DisplayPrefab.name;

        if (entry.SpawnPoint != null)
        {
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;
        }

        spawnedDisplays.Add(instance);
    }
}

[Serializable]
public sealed class EndingCollectionDisplayEntry
{
    [SerializeField] private int endingNumber;
    [SerializeField] private GameObject displayPrefab;
    [SerializeField] private Transform spawnPoint;

    public int EndingNumber => endingNumber;
    public GameObject DisplayPrefab => displayPrefab;
    public Transform SpawnPoint => spawnPoint;
}
