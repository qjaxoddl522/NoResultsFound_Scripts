using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "OS/File System/Folder")]
public class OSFolderSO : OSFileNodeSO
{
    [SerializeField] private OSFolderLockSO lockDefinition;
    [SerializeField] private OSFolderIconKind iconKind;
    [SerializeField] private bool useSavedPhotoRuntimeChildren;
    [SerializeField] private bool useDownloadedRuntimeChildren;
    [SerializeField] private List<OSFileNodeSO> children = new List<OSFileNodeSO>();
    [SerializeField, HideInInspector] private List<OSFolderGraphNodePosition> graphNodePositions = new List<OSFolderGraphNodePosition>();

    public override OSFileNodeKind Kind => OSFileNodeKind.Folder;
    public override Sprite Icon => OSFileIconCatalog.ResolveFolderIcon(iconKind);
    public OSFolderIconKind IconKind => iconKind;
    public bool HasLock => lockDefinition != null;
    public OSFolderLockSO LockDefinition => lockDefinition;
    public bool UseSavedPhotoRuntimeChildren => useSavedPhotoRuntimeChildren;
    public bool UseDownloadedRuntimeChildren => useDownloadedRuntimeChildren;
    public IReadOnlyList<OSFileNodeSO> Children => children;

#if UNITY_EDITOR
    public bool Editor_TryGetGraphNodePosition(string key, out Rect position)
    {
        position = default;

        if (string.IsNullOrEmpty(key) || graphNodePositions == null)
            return false;

        for (int i = 0; i < graphNodePositions.Count; i++)
        {
            OSFolderGraphNodePosition entry = graphNodePositions[i];
            if (entry != null && string.Equals(entry.Key, key, StringComparison.Ordinal))
            {
                position = entry.Position;
                return true;
            }
        }

        return false;
    }

    public void Editor_SetGraphNodePosition(string key, Rect position)
    {
        if (string.IsNullOrEmpty(key))
            return;

        if (graphNodePositions == null)
            graphNodePositions = new List<OSFolderGraphNodePosition>();

        for (int i = 0; i < graphNodePositions.Count; i++)
        {
            OSFolderGraphNodePosition entry = graphNodePositions[i];
            if (entry != null && string.Equals(entry.Key, key, StringComparison.Ordinal))
            {
                entry.Editor_SetPosition(position);
                return;
            }
        }

        graphNodePositions.Add(new OSFolderGraphNodePosition(key, position));
    }
#endif
}

public enum OSFolderIconKind
{
    Folder,
    UsbDrive
}

[Serializable]
public sealed class OSFolderGraphNodePosition
{
    [SerializeField] private string key;
    [SerializeField] private Rect position;

    public OSFolderGraphNodePosition(string key, Rect position)
    {
        this.key = key;
        this.position = position;
    }

    public string Key => key;
    public Rect Position => position;

#if UNITY_EDITOR
    public void Editor_SetPosition(Rect position)
    {
        this.position = position;
    }
#endif
}
