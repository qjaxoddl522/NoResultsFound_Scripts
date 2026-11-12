using UnityEngine;

public sealed class RoomInfoLabelStyleProvider : MonoBehaviour
{
    [SerializeField] private RoomInfoLabelStyleSO defaultStyle;

    private static RoomInfoLabelStyleProvider activeProvider;

    public static RoomInfoLabelStyleSO DefaultStyle
    {
        get
        {
            if (activeProvider == null)
                activeProvider = FindFirstObjectByType<RoomInfoLabelStyleProvider>();

            return activeProvider != null ? activeProvider.defaultStyle : null;
        }
    }

    private void OnEnable()
    {
        activeProvider = this;
    }

    private void OnDisable()
    {
        if (activeProvider == this)
            activeProvider = null;
    }
}
