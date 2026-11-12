using System;
using System.Collections.Generic;
using UnityEngine;

public static class UsbMountRuntime
{
    private const float MountRecognitionDelaySeconds = 0.8f;

    private static readonly HashSet<string> MountedMountIds = new HashSet<string>();
    private static readonly Dictionary<string, PendingMount> PendingMounts = new Dictionary<string, PendingMount>();
    private static readonly Dictionary<string, UsbMountDefinitionSO> RegisteredMounts =
        new Dictionary<string, UsbMountDefinitionSO>();
    private static UsbMountRuntimeRunner runner;

    public static event Action Changed;
    public static event Action<UsbMountDefinitionSO> Mounted;

    private sealed class PendingMount
    {
        public UsbMountDefinitionSO Mount;
        public float ReadyAt;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        MountedMountIds.Clear();
        PendingMounts.Clear();
        RegisteredMounts.Clear();
        runner = null;
        Changed = null;
        Mounted = null;
    }

    public static void RegisterDefinitions(IReadOnlyList<UsbMountDefinitionSO> mounts)
    {
        if (mounts == null)
            return;

        bool changed = false;
        for (int i = 0; i < mounts.Count; i++)
        {
            UsbMountDefinitionSO mount = mounts[i];
            if (mount == null)
                continue;

            string mountId = mount.MountId;
            if (string.IsNullOrEmpty(mountId))
                continue;

            if (!RegisteredMounts.TryGetValue(mountId, out UsbMountDefinitionSO existing) || existing != mount)
            {
                RegisteredMounts[mountId] = mount;
                changed = true;
            }
        }

        if (changed)
            Changed?.Invoke();
    }

    public static bool Mount(UsbMountDefinitionSO mount)
    {
        if (mount == null)
            return false;

        string mountId = mount.MountId;
        if (string.IsNullOrEmpty(mountId))
            return false;

        RegisteredMounts[mountId] = mount;

        if (MountedMountIds.Contains(mountId) || PendingMounts.ContainsKey(mountId))
            return true;

        PendingMounts[mountId] = new PendingMount
        {
            Mount = mount,
            ReadyAt = Time.unscaledTime + MountRecognitionDelaySeconds
        };
        EnsureRunner();
        return true;
    }

    public static bool IsMounted(UsbMountDefinitionSO mount)
    {
        if (mount == null)
            return false;

        string mountId = mount.MountId;
        return !string.IsNullOrEmpty(mountId) && MountedMountIds.Contains(mountId);
    }

    public static bool IsMountedOrPending(UsbMountDefinitionSO mount)
    {
        if (mount == null)
            return false;

        string mountId = mount.MountId;
        return !string.IsNullOrEmpty(mountId)
            && (MountedMountIds.Contains(mountId) || PendingMounts.ContainsKey(mountId));
    }

    internal static void UpdatePendingMounts()
    {
        if (PendingMounts.Count == 0)
            return;

        List<string> readyMountIds = null;
        foreach (KeyValuePair<string, PendingMount> pair in PendingMounts)
        {
            PendingMount pending = pair.Value;
            if (pending == null || Time.unscaledTime < pending.ReadyAt)
                continue;

            if (readyMountIds == null)
                readyMountIds = new List<string>();

            readyMountIds.Add(pair.Key);
        }

        if (readyMountIds == null)
            return;

        for (int i = 0; i < readyMountIds.Count; i++)
            CompletePendingMount(readyMountIds[i]);
    }

    private static void CompletePendingMount(string mountId)
    {
        if (string.IsNullOrEmpty(mountId) || !PendingMounts.TryGetValue(mountId, out PendingMount pending))
            return;

        PendingMounts.Remove(mountId);

        if (MountedMountIds.Contains(mountId))
            return;

        UsbMountDefinitionSO mount = pending != null ? pending.Mount : null;
        if (RegisteredMounts.TryGetValue(mountId, out UsbMountDefinitionSO registeredMount) && registeredMount != null)
            mount = registeredMount;

        if (mount == null)
            return;

        RegisteredMounts[mountId] = mount;
        MountedMountIds.Add(mountId);
        Changed?.Invoke();
        Mounted?.Invoke(mount);
    }

    public static bool TryMountForItem(
        DeliveryItemDefinitionSO item,
        IReadOnlyList<UsbMountDefinitionSO> preferredMounts = null)
    {
        if (!TryFindMountForItem(item, preferredMounts, out UsbMountDefinitionSO mount))
            return false;

        return Mount(mount);
    }

    public static bool IsMountedOrPendingForItem(DeliveryItemDefinitionSO item)
    {
        return TryFindMountForItem(item, null, out UsbMountDefinitionSO mount)
            && IsMountedOrPending(mount);
    }

    public static void GetVisibleNodes(OSFolderSO folder, List<OSFileNodeSO> results)
    {
        if (folder == null || results == null || MountedMountIds.Count == 0)
            return;

        foreach (UsbMountDefinitionSO mount in RegisteredMounts.Values)
        {
            if (mount == null || mount.ParentFolder != folder || !MountedMountIds.Contains(mount.MountId))
                continue;

            AddUnique(results, mount.RevealedNode);
        }
    }

    public static UsbMountRuntimeSnapshot ExportSnapshot()
    {
        var snapshot = new UsbMountRuntimeSnapshot();
        foreach (string mountId in MountedMountIds)
            snapshot.mountedMountIds.Add(mountId);

        return snapshot;
    }

    public static void ImportSnapshot(UsbMountRuntimeSnapshot snapshot)
    {
        MountedMountIds.Clear();
        PendingMounts.Clear();

        if (snapshot != null && snapshot.mountedMountIds != null)
        {
            for (int i = 0; i < snapshot.mountedMountIds.Count; i++)
            {
                string mountId = UsbMountDefinitionSO.NormalizeMountId(snapshot.mountedMountIds[i]);
                if (!string.IsNullOrEmpty(mountId))
                    MountedMountIds.Add(mountId);
            }
        }

        Changed?.Invoke();
    }

    private static bool TryFindMountForItem(
        DeliveryItemDefinitionSO item,
        IReadOnlyList<UsbMountDefinitionSO> preferredMounts,
        out UsbMountDefinitionSO mount)
    {
        mount = null;
        if (item == null)
            return false;

        if (TryFindMountForItemInList(item, preferredMounts, out mount))
            return true;

        return TryFindMountForItemInList(item, RegisteredMounts.Values, out mount);
    }

    private static bool TryFindMountForItemInList(
        DeliveryItemDefinitionSO item,
        IEnumerable<UsbMountDefinitionSO> definitions,
        out UsbMountDefinitionSO mount)
    {
        mount = null;
        if (item == null || definitions == null)
            return false;

        foreach (UsbMountDefinitionSO candidate in definitions)
        {
            if (candidate != null && candidate.MatchesItem(item))
            {
                mount = candidate;
                return true;
            }
        }

        return false;
    }

    private static void AddUnique(List<OSFileNodeSO> results, OSFileNodeSO node)
    {
        if (node != null && !results.Contains(node))
            results.Add(node);
    }

    private static void EnsureRunner()
    {
        if (runner != null)
            return;

        GameObject runnerObject = new GameObject("UsbMountRuntimeRunner");
        UnityEngine.Object.DontDestroyOnLoad(runnerObject);
        runnerObject.hideFlags = HideFlags.HideAndDontSave;
        runner = runnerObject.AddComponent<UsbMountRuntimeRunner>();
    }
}

internal sealed class UsbMountRuntimeRunner : MonoBehaviour
{
    private void Update()
    {
        UsbMountRuntime.UpdatePendingMounts();
    }
}

internal static class UsbMountNotificationBridge
{
    private const string MountedMessage = "USB 연결됨";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        UsbMountRuntime.Mounted -= HandleMounted;
        UsbMountRuntime.Mounted += HandleMounted;
    }

    private static void HandleMounted(UsbMountDefinitionSO mount)
    {
        if (AlertManager.Instance == null)
        {
            Debug.LogWarning("USB 연결 알림을 띄울 AlertManager가 없습니다.");
            return;
        }

        AlertManager.Instance.ShowAlert(GetIcon(mount), MountedMessage);
    }

    private static Sprite GetIcon(UsbMountDefinitionSO mount)
    {
        return mount != null && mount.UsbItem != null ? mount.UsbItem.Icon : null;
    }
}
