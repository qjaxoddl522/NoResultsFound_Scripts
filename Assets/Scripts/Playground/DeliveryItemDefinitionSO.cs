using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Delivery/Item Definition")]
public sealed class DeliveryItemDefinitionSO : ScriptableObject
{
    private static readonly Dictionary<string, DeliveryItemDefinitionSO> Registry =
        new Dictionary<string, DeliveryItemDefinitionSO>(StringComparer.OrdinalIgnoreCase);

    [SerializeField] private string saveId = string.Empty;
    [SerializeField] private string displayName = "\uD050\uBE0C";
    [SerializeField] private Sprite icon;
    [SerializeField] private GameObject pickupVisualPrefab;

    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName.Trim();
    public string SaveId => NormalizeId(string.IsNullOrWhiteSpace(saveId) ? name : saveId);
    public Sprite Icon => icon;
    public GameObject PickupVisualPrefab => pickupVisualPrefab;

    private void OnEnable()
    {
        Register(this);
    }

    public static DeliveryItemDefinitionSO FindBySaveId(string id)
    {
        id = NormalizeId(id);
        if (string.IsNullOrEmpty(id))
            return null;

        if (Registry.TryGetValue(id, out DeliveryItemDefinitionSO item) && item != null)
            return item;

        DeliveryItemDefinitionSO[] loaded = Resources.FindObjectsOfTypeAll<DeliveryItemDefinitionSO>();
        for (int i = 0; i < loaded.Length; i++)
            Register(loaded[i]);

        Registry.TryGetValue(id, out item);
        return item;
    }

    private static void Register(DeliveryItemDefinitionSO item)
    {
        if (item == null || string.IsNullOrEmpty(item.SaveId))
            return;

        if (Registry.TryGetValue(item.SaveId, out DeliveryItemDefinitionSO existing) &&
            existing != null && existing != item)
        {
            Debug.LogWarning($"Duplicate delivery item save ID '{item.SaveId}' on '{item.name}' and '{existing.name}'.", item);
            return;
        }

        Registry[item.SaveId] = item;
    }

    private static string NormalizeId(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }
}

[CreateAssetMenu(menuName = "Delivery/Request Definition")]
public sealed class DeliveryRequestDefinitionSO : ScriptableObject
{
    private static readonly Dictionary<string, DeliveryRequestDefinitionSO> Registry =
        new Dictionary<string, DeliveryRequestDefinitionSO>(StringComparer.OrdinalIgnoreCase);

    [SerializeField] private string requestId = "usb_delivery";
    [SerializeField] private string displayName = "USB Delivery";
    [SerializeField] private DeliveryItemDefinitionSO item;

    public string RequestId => string.IsNullOrWhiteSpace(requestId) ? name : requestId.Trim();
    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? RequestId : displayName.Trim();
    public DeliveryItemDefinitionSO Item => item;

    private void OnEnable()
    {
        Register(this);
    }

    public static DeliveryRequestDefinitionSO FindBySaveId(string id)
    {
        id = NormalizeId(id);
        if (string.IsNullOrEmpty(id))
            return null;

        if (Registry.TryGetValue(id, out DeliveryRequestDefinitionSO request) && request != null)
            return request;

        DeliveryRequestDefinitionSO[] loaded = Resources.FindObjectsOfTypeAll<DeliveryRequestDefinitionSO>();
        for (int i = 0; i < loaded.Length; i++)
            Register(loaded[i]);

        Registry.TryGetValue(id, out request);
        return request;
    }

    private static void Register(DeliveryRequestDefinitionSO request)
    {
        if (request == null || string.IsNullOrEmpty(request.RequestId))
            return;

        if (Registry.TryGetValue(request.RequestId, out DeliveryRequestDefinitionSO existing) &&
            existing != null && existing != request)
        {
            Debug.LogWarning($"Duplicate delivery request save ID '{request.RequestId}' on '{request.name}' and '{existing.name}'.", request);
            return;
        }

        Registry[request.RequestId] = request;
    }

    private static string NormalizeId(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }
}
