using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;

public enum OSFileNodeKind
{
    Folder,
    Program,
    Document,
    Photo
}

public abstract class OSFileNodeSO : ScriptableObject
{
    private static readonly Dictionary<string, OSFileNodeSO> Registry =
        new Dictionary<string, OSFileNodeSO>(StringComparer.OrdinalIgnoreCase);

    [SerializeField, Tooltip("Stable save ID. Existing assets fall back to the asset name when empty.")]
    private string saveId;
    [SerializeField] private LocalizedString localizedDisplayName;
    [SerializeField] private Sprite icon;

    [NonSerialized] private bool hasRuntimeDisplayName;
    [NonSerialized] private string runtimeDisplayName;
    [NonSerialized] private bool hasRuntimeIcon;
    [NonSerialized] private Sprite runtimeIcon;
    [NonSerialized] private string runtimeSaveId;

    public LocalizedString LocalizedDisplayName => localizedDisplayName;
    public string DisplayNameFallback => name;
    public string SaveId => NormalizeId(!string.IsNullOrWhiteSpace(runtimeSaveId)
        ? runtimeSaveId
        : (string.IsNullOrWhiteSpace(saveId) ? name : saveId));
    public string DisplayName => GetDisplayName();
    public virtual Sprite Icon => hasRuntimeIcon ? runtimeIcon : icon;
    public abstract OSFileNodeKind Kind { get; }

    protected virtual void OnEnable()
    {
        Register(this);
    }

    public static OSFileNodeSO FindBySaveId(string id)
    {
        id = NormalizeId(id);
        if (string.IsNullOrEmpty(id))
            return null;

        if (Registry.TryGetValue(id, out OSFileNodeSO node) && node != null)
            return node;

        OSFileNodeSO[] loaded = Resources.FindObjectsOfTypeAll<OSFileNodeSO>();
        for (int i = 0; i < loaded.Length; i++)
            Register(loaded[i]);

        if (!Registry.ContainsKey(id) && id.StartsWith("saved-photo:", StringComparison.OrdinalIgnoreCase))
        {
            List<OSFileNodeSO> runtimePhotos = SavedPhotoRuntime.CreateSavedPhotoNodes();
            for (int i = 0; i < runtimePhotos.Count; i++)
                Register(runtimePhotos[i]);
        }

        Registry.TryGetValue(id, out node);
        return node;
    }

    public string GetDisplayName()
    {
        if (hasRuntimeDisplayName)
            return runtimeDisplayName ?? string.Empty;

        if (HasLocalizedDisplayName)
        {
            string localizedName = localizedDisplayName.GetLocalizedString();
            if (!string.IsNullOrWhiteSpace(localizedName))
                return localizedName;
        }

        return DisplayNameFallback;
    }

    public void RegisterDisplayNameChanged(LocalizedString.ChangeHandler handler)
    {
        if (handler == null)
            return;

        if (hasRuntimeDisplayName)
        {
            handler(runtimeDisplayName ?? string.Empty);
            return;
        }

        if (!HasLocalizedDisplayName)
        {
            handler(DisplayNameFallback);
            return;
        }

        localizedDisplayName.StringChanged += handler;
        localizedDisplayName.RefreshString();
    }

    public void UnregisterDisplayNameChanged(LocalizedString.ChangeHandler handler)
    {
        if (handler == null || !HasLocalizedDisplayName)
            return;

        localizedDisplayName.StringChanged -= handler;
    }

    public void ConfigureRuntimeDisplayName(string displayName)
    {
        hasRuntimeDisplayName = true;
        runtimeDisplayName = displayName ?? string.Empty;
    }

    public void ConfigureRuntimeIcon(Sprite sprite)
    {
        hasRuntimeIcon = true;
        runtimeIcon = sprite;
    }

    public void ConfigureRuntimeSaveId(string id)
    {
        runtimeSaveId = NormalizeId(id);
        Register(this);
    }

    public void ClearRuntimeOverrides()
    {
        hasRuntimeDisplayName = false;
        runtimeDisplayName = null;
        hasRuntimeIcon = false;
        runtimeIcon = null;
        runtimeSaveId = null;
        Register(this);
    }

    private bool HasLocalizedDisplayName => localizedDisplayName != null && !localizedDisplayName.IsEmpty;

    private static void Register(OSFileNodeSO node)
    {
        if (node == null || string.IsNullOrEmpty(node.SaveId))
            return;

        if (Registry.TryGetValue(node.SaveId, out OSFileNodeSO existing) &&
            existing != null && existing != node)
        {
            Debug.LogWarning($"Duplicate file node save ID '{node.SaveId}' on '{node.name}' and '{existing.name}'.", node);
            return;
        }

        Registry[node.SaveId] = node;
        OSDownloadRuntime.NotifyNodeRegistered(node);
    }

    private static string NormalizeId(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }
}
