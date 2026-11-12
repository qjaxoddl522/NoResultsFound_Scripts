using UnityEngine;

[CreateAssetMenu(menuName = "OS/File System/Icon Catalog")]
public sealed class OSFileIconCatalog : ScriptableObject
{
    private const string ResourcePath = "OSFileIconCatalog";

    [SerializeField] private Sprite defaultFolderIcon;
    [SerializeField] private Sprite lockedFolderIcon;
    [SerializeField] private Sprite usbDriveIcon;
    [SerializeField] private Sprite defaultFileIcon;
    [SerializeField] private Sprite defaultPhotoIcon;

    private static OSFileIconCatalog cachedCatalog;

    public Sprite DefaultFolderIcon => defaultFolderIcon;
    public Sprite LockedFolderIcon => lockedFolderIcon;
    public Sprite UsbDriveIcon => usbDriveIcon;
    public Sprite DefaultFileIcon => defaultFileIcon;
    public Sprite DefaultPhotoIcon => defaultPhotoIcon;

    public static Sprite ResolveFolderIcon(OSFolderIconKind iconKind, Sprite fallback = null)
    {
        switch (iconKind)
        {
            case OSFolderIconKind.UsbDrive:
                return ResolveUsbDriveIcon(ResolveDefaultFolderIcon(fallback));
            default:
                return ResolveDefaultFolderIcon(fallback);
        }
    }

    public static Sprite ResolveDefaultFolderIcon(Sprite fallback = null)
    {
        OSFileIconCatalog catalog = LoadDefault();
        return catalog != null && catalog.defaultFolderIcon != null
            ? catalog.defaultFolderIcon
            : fallback;
    }

    public static Sprite ResolveLockedFolderIcon(Sprite fallback = null)
    {
        OSFileIconCatalog catalog = LoadDefault();
        return catalog != null && catalog.lockedFolderIcon != null
            ? catalog.lockedFolderIcon
            : fallback;
    }

    public static Sprite ResolveUsbDriveIcon(Sprite fallback = null)
    {
        OSFileIconCatalog catalog = LoadDefault();
        return catalog != null && catalog.usbDriveIcon != null
            ? catalog.usbDriveIcon
            : fallback;
    }

    public static Sprite ResolveDefaultFileIcon(Sprite fallback = null)
    {
        OSFileIconCatalog catalog = LoadDefault();
        return catalog != null && catalog.defaultFileIcon != null
            ? catalog.defaultFileIcon
            : fallback;
    }

    public static Sprite ResolveDefaultPhotoIcon(Sprite fallback = null)
    {
        OSFileIconCatalog catalog = LoadDefault();
        return catalog != null && catalog.defaultPhotoIcon != null
            ? catalog.defaultPhotoIcon
            : fallback;
    }

    private static OSFileIconCatalog LoadDefault()
    {
        if (cachedCatalog == null)
            cachedCatalog = Resources.Load<OSFileIconCatalog>(ResourcePath);

        return cachedCatalog;
    }
}
