using System;
using System.Collections.Generic;
using UnityEngine;

public static class DeliveryInventoryRuntime
{
    private static DeliveryItemDefinitionSO currentItem;
    private static readonly HashSet<string> pickedLooseItemIds =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public static event Action<DeliveryItemDefinitionSO> Changed;

    public static DeliveryItemDefinitionSO CurrentItem => currentItem;
    public static bool HasItem => currentItem != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        currentItem = null;
        Changed = null;
    }

    public static bool TrySetItem(DeliveryItemDefinitionSO item)
    {
        if (item == null || currentItem != null)
            return false;

        currentItem = item;
        Changed?.Invoke(currentItem);
        return true;
    }

    public static bool HasExactItem(DeliveryItemDefinitionSO item)
    {
        return item != null && currentItem == item;
    }

    public static bool TryConsume(DeliveryItemDefinitionSO item)
    {
        if (!HasExactItem(item))
            return false;

        currentItem = null;
        pickedLooseItemIds.Clear();
        Changed?.Invoke(currentItem);
        return true;
    }

    public static bool TryConsumeAny(IReadOnlyList<DeliveryItemDefinitionSO> items)
    {
        if (currentItem == null || items == null)
            return false;

        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] != null && currentItem == items[i])
            {
                currentItem = null;
                Changed?.Invoke(currentItem);
                return true;
            }
        }

        return false;
    }

    public static bool TryConsumeCurrent(out DeliveryItemDefinitionSO consumedItem)
    {
        consumedItem = currentItem;
        if (consumedItem == null)
            return false;

        currentItem = null;
        Changed?.Invoke(currentItem);
        return true;
    }

    public static void Clear()
    {
        bool changed = currentItem != null || pickedLooseItemIds.Count > 0;
        currentItem = null;
        pickedLooseItemIds.Clear();
        ApplyLooseItemVisibility();
        if (changed)
            Changed?.Invoke(currentItem);
    }

    public static void MarkLooseItemPicked(string itemId)
    {
        itemId = NormalizeId(itemId);
        if (!string.IsNullOrEmpty(itemId))
            pickedLooseItemIds.Add(itemId);
    }

    public static bool WasLooseItemPicked(string itemId)
    {
        itemId = NormalizeId(itemId);
        return !string.IsNullOrEmpty(itemId) && pickedLooseItemIds.Contains(itemId);
    }

    public static bool WasLooseItemPickedFor(DeliveryItemDefinitionSO item)
    {
        if (item == null)
            return false;

#if UNITY_2023_1_OR_NEWER
        DeliveryLooseItemInteractable[] looseItems = UnityEngine.Object.FindObjectsByType<DeliveryLooseItemInteractable>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
#else
        DeliveryLooseItemInteractable[] looseItems = UnityEngine.Object.FindObjectsOfType<DeliveryLooseItemInteractable>(true);
#endif
        for (int i = 0; i < looseItems.Length; i++)
        {
            DeliveryLooseItemInteractable looseItem = looseItems[i];
            if (looseItem != null && looseItem.Item == item && WasLooseItemPicked(looseItem.SaveId))
                return true;
        }

        return false;
    }

    public static DeliveryInventorySnapshot ExportSnapshot()
    {
        DeliveryInventorySnapshot snapshot = new DeliveryInventorySnapshot
        {
            currentItemId = currentItem != null ? currentItem.SaveId : string.Empty
        };
        snapshot.pickedLooseItemIds.AddRange(pickedLooseItemIds);
        return snapshot;
    }

    public static void ImportSnapshot(DeliveryInventorySnapshot snapshot)
    {
        currentItem = snapshot != null
            ? DeliveryItemDefinitionSO.FindBySaveId(snapshot.currentItemId)
            : null;
        pickedLooseItemIds.Clear();
        if (snapshot != null && snapshot.pickedLooseItemIds != null)
        {
            for (int i = 0; i < snapshot.pickedLooseItemIds.Count; i++)
            {
                string id = NormalizeId(snapshot.pickedLooseItemIds[i]);
                if (!string.IsNullOrEmpty(id))
                    pickedLooseItemIds.Add(id);
            }
        }

        ApplyLooseItemVisibility();
        Changed?.Invoke(currentItem);
    }

    private static void ApplyLooseItemVisibility()
    {
#if UNITY_2023_1_OR_NEWER
        DeliveryLooseItemInteractable[] items = UnityEngine.Object.FindObjectsByType<DeliveryLooseItemInteractable>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
#else
        DeliveryLooseItemInteractable[] items = UnityEngine.Object.FindObjectsOfType<DeliveryLooseItemInteractable>(true);
#endif
        for (int i = 0; i < items.Length; i++)
            items[i]?.ApplySavedPickupState();
    }

    private static string NormalizeId(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }

}
