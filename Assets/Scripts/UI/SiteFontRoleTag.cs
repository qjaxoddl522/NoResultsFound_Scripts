using UnityEngine;

[DisallowMultipleComponent]
public sealed class SiteFontRoleTag : MonoBehaviour
{
    [SerializeField, InspectorName("폰트 역할")]
    private SiteFontRole role = SiteFontRole.Regular;

    public SiteFontRole Role => role;

    public bool SetRole(SiteFontRole value)
    {
        if (role == value)
            return false;

        role = value;
        return true;
    }
}
