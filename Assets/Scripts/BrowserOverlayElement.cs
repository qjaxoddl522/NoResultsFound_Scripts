using UnityEngine;

[DisallowMultipleComponent]
public sealed class BrowserOverlayElement : MonoBehaviour
{
    [SerializeField] private bool preserveWorldPosition;
    [SerializeField] private bool setAsLastSibling = true;
    [SerializeField] private bool mountToViewport;

    public void Mount(RectTransform overlayRoot)
    {
        if (overlayRoot == null)
            return;

        Transform mountRoot = mountToViewport && overlayRoot.parent != null
            ? overlayRoot.parent
            : overlayRoot;

        transform.SetParent(mountRoot, preserveWorldPosition);

        if (setAsLastSibling)
            transform.SetAsLastSibling();
    }
}
