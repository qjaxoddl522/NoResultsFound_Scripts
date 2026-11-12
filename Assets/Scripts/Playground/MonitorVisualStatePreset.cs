using UnityEngine;

[CreateAssetMenu(menuName = "Monitor/Visual State Preset")]
public sealed class MonitorVisualStatePreset : ScriptableObject
{
    [SerializeField, Range(0f, 1f)] private float globalVolumeWeight = 1f;

    public float GlobalVolumeWeight => globalVolumeWeight;
}
