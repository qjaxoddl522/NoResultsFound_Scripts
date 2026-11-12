using System.Collections.Generic;
using UnityEngine;

public sealed class TitleSaveSlotsView : MonoBehaviour
{
    [Header("Slots")]
    [SerializeField, Min(1)] private int slotCount = GameSaveService.MaxAutosaveCount;
    [SerializeField] private Transform contentRoot;

    [Header("Editable Prefabs")]
    [SerializeField] private SaveDataItem filledItemPrefab;
    [SerializeField] private SaveDataItem emptyItemPrefab;

    private readonly List<SaveDataItem> generatedItems = new List<SaveDataItem>();

    public IReadOnlyList<SaveDataItem> GeneratedItems => generatedItems;

    private void Awake()
    {
        ResolveContentRoot();
        HideAuthoredItems();
    }

    public IReadOnlyList<SaveDataItem> Rebuild(IReadOnlyList<GameSaveEntry> saves)
    {
        ResolveContentRoot();
        ClearGeneratedItems();
        HideAuthoredItems();

        int visibleSlotCount = Mathf.Max(1, slotCount);
        int saveCount = saves != null ? Mathf.Min(saves.Count, visibleSlotCount) : 0;

        for (int i = 0; i < visibleSlotCount; i++)
        {
            bool hasSave = i < saveCount;
            SaveDataItem prefab = hasSave ? filledItemPrefab : emptyItemPrefab;
            if (prefab == null)
            {
                Debug.LogWarning(
                    $"{nameof(TitleSaveSlotsView)} is missing its " +
                    $"{(hasSave ? "filled" : "empty")} item prefab.",
                    this);
                continue;
            }

            SaveDataItem item = Instantiate(prefab, contentRoot);
            item.name = hasSave
                ? $"SaveDataItem ({i + 1})"
                : $"EmptySaveDataItem ({i + 1})";

            if (hasSave)
            {
                GameSaveEntry entry = saves[i];
                item.Bind(entry.Path, entry.SaveData);
            }
            else
            {
                item.PrepareAsEmptyVisual();
            }

            generatedItems.Add(item);
        }

        return generatedItems;
    }

    private void ResolveContentRoot()
    {
        if (contentRoot == null)
            contentRoot = transform;
    }

    private void HideAuthoredItems()
    {
        if (contentRoot == null)
            return;

        SaveDataItem[] authoredItems =
            contentRoot.GetComponentsInChildren<SaveDataItem>(true);
        for (int i = 0; i < authoredItems.Length; i++)
        {
            SaveDataItem item = authoredItems[i];
            if (item != null && !generatedItems.Contains(item))
                item.gameObject.SetActive(false);
        }
    }

    private void ClearGeneratedItems()
    {
        for (int i = 0; i < generatedItems.Count; i++)
        {
            SaveDataItem item = generatedItems[i];
            if (item == null)
                continue;

            item.gameObject.SetActive(false);
            Destroy(item.gameObject);
        }

        generatedItems.Clear();
    }
}
