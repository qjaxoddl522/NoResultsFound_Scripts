using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class FileExplorerRootSectionsView : MonoBehaviour
{
    [Header("Layout")]
    [SerializeField] private GameObject layoutRoot;
    [SerializeField] private GameObject internalSectionRoot;
    [SerializeField] private Transform internalFilesRoot;
    [SerializeField] private GameObject usbDriveSectionRoot;
    [SerializeField] private Transform usbDriveFilesRoot;

    public void SetLayoutActive(bool active)
    {
        GameObject target = layoutRoot != null ? layoutRoot : gameObject;
        if (target.activeSelf != active)
            target.SetActive(active);
    }

    public void Render(
        IReadOnlyList<OSFileNodeSO> internalNodes,
        IReadOnlyList<OSFileNodeSO> usbDriveNodes,
        FileExplorerItemView itemPrefab,
        Action<FileExplorerItemView, OSFileNodeSO> onSelected,
        Action<OSFileNodeSO> onOpened,
        Func<OSFileNodeSO, Sprite> resolveIconOverride,
        List<FileExplorerItemView> spawnedItems)
    {
        SetSectionActive(internalSectionRoot, internalNodes);
        SetSectionActive(usbDriveSectionRoot, usbDriveNodes);

        if (itemPrefab == null)
            return;

        RenderNodes(internalFilesRoot, internalNodes, itemPrefab, onSelected, onOpened, resolveIconOverride, spawnedItems);
        RenderNodes(usbDriveFilesRoot, usbDriveNodes, itemPrefab, onSelected, onOpened, resolveIconOverride, spawnedItems);
    }

    public void Clear()
    {
        SetSectionActive(internalSectionRoot, null);
        SetSectionActive(usbDriveSectionRoot, null);
    }

    private static void SetSectionActive(GameObject sectionRoot, IReadOnlyList<OSFileNodeSO> nodes)
    {
        if (sectionRoot == null)
            return;

        bool active = HasNodes(nodes);
        if (sectionRoot.activeSelf != active)
            sectionRoot.SetActive(active);
    }

    private static void RenderNodes(
        Transform parent,
        IReadOnlyList<OSFileNodeSO> nodes,
        FileExplorerItemView itemPrefab,
        Action<FileExplorerItemView, OSFileNodeSO> onSelected,
        Action<OSFileNodeSO> onOpened,
        Func<OSFileNodeSO, Sprite> resolveIconOverride,
        List<FileExplorerItemView> spawnedItems)
    {
        if (parent == null || nodes == null)
            return;

        for (int i = 0; i < nodes.Count; i++)
        {
            OSFileNodeSO node = nodes[i];
            if (node == null)
                continue;

            FileExplorerItemView item = Instantiate(itemPrefab, parent, false);
            item.Configure(node, onSelected, onOpened, resolveIconOverride);
            spawnedItems?.Add(item);
        }
    }

    private static bool HasNodes(IReadOnlyList<OSFileNodeSO> nodes)
    {
        if (nodes == null)
            return false;

        for (int i = 0; i < nodes.Count; i++)
        {
            if (nodes[i] != null)
                return true;
        }

        return false;
    }
}
