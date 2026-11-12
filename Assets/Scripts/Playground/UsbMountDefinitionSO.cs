using UnityEngine;

[CreateAssetMenu(menuName = "Delivery/USB Mount Definition")]
public sealed class UsbMountDefinitionSO : ScriptableObject
{
    [SerializeField] private string mountId = "usb.default";
    [SerializeField] private DeliveryItemDefinitionSO usbItem;
    [SerializeField] private OSFolderSO parentFolder;
    [SerializeField] private OSFileNodeSO revealedNode;

    public string MountId => NormalizeMountId(string.IsNullOrWhiteSpace(mountId) ? name : mountId);
    public DeliveryItemDefinitionSO UsbItem => usbItem;
    public OSFolderSO ParentFolder => parentFolder;
    public OSFileNodeSO RevealedNode => revealedNode;

    public bool MatchesItem(DeliveryItemDefinitionSO item)
    {
        if (item == null || usbItem == null)
            return false;

        return usbItem == item;
    }

    public static string NormalizeMountId(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim().ToLowerInvariant();
    }
}
