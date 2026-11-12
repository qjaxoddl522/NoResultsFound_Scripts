using System;
using System.Collections.Generic;
using UnityEngine;

public static class OSDownloadRuntime
{
    private static readonly List<OSFileNodeSO> downloadedNodes = new List<OSFileNodeSO>();
    private static readonly HashSet<string> downloadedNodeIds =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public static event Action Changed;
    public static IReadOnlyList<OSFileNodeSO> DownloadedNodes => downloadedNodes;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        downloadedNodes.Clear();
        downloadedNodeIds.Clear();
        Changed = null;
    }

    public static bool Add(OSFileNodeSO node)
    {
        if (node == null || string.IsNullOrEmpty(node.SaveId) || !downloadedNodeIds.Add(node.SaveId))
            return false;

        downloadedNodes.Add(node);
        Changed?.Invoke();
        return true;
    }

    public static bool IsDownloaded(OSFileNodeSO node)
    {
        return node != null && downloadedNodeIds.Contains(node.SaveId);
    }

    public static void Clear()
    {
        if (downloadedNodeIds.Count == 0)
            return;

        downloadedNodes.Clear();
        downloadedNodeIds.Clear();
        Changed?.Invoke();
    }

    public static OSDownloadRuntimeSnapshot ExportSnapshot()
    {
        OSDownloadRuntimeSnapshot snapshot = new OSDownloadRuntimeSnapshot();
        snapshot.downloadedNodeIds.AddRange(downloadedNodeIds);
        return snapshot;
    }

    public static void ImportSnapshot(OSDownloadRuntimeSnapshot snapshot)
    {
        downloadedNodes.Clear();
        downloadedNodeIds.Clear();

        if (snapshot != null && snapshot.downloadedNodeIds != null)
        {
            for (int i = 0; i < snapshot.downloadedNodeIds.Count; i++)
            {
                string id = NormalizeId(snapshot.downloadedNodeIds[i]);
                if (string.IsNullOrEmpty(id) || !downloadedNodeIds.Add(id))
                    continue;

                OSFileNodeSO node = OSFileNodeSO.FindBySaveId(id);
                if (node != null && !downloadedNodes.Contains(node))
                    downloadedNodes.Add(node);
            }
        }

        Changed?.Invoke();
    }

    public static void NotifyNodeRegistered(OSFileNodeSO node)
    {
        if (node == null || !downloadedNodeIds.Contains(node.SaveId) || downloadedNodes.Contains(node))
            return;

        downloadedNodes.Add(node);
        Changed?.Invoke();
    }

    private static string NormalizeId(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }
}
