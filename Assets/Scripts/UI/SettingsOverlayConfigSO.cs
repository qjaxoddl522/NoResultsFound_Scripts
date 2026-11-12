using UnityEngine;

[CreateAssetMenu(menuName = "Settings/Settings Overlay Config")]
public sealed class SettingsOverlayConfigSO : ScriptableObject
{
    [Header("Prefab")]
    [SerializeField] private GameObject settingCanvasPrefab;

    [Header("Input")]
    [SerializeField] private bool enableToggleKey = true;
    [SerializeField] private KeyCode toggleKey = KeyCode.Escape;

    [Header("Overlay")]
    [SerializeField] private bool openOnFirstLoad;
    [SerializeField] private int sortingOrder = 1000;

    public GameObject SettingCanvasPrefab => settingCanvasPrefab;
    public bool EnableToggleKey => enableToggleKey;
    public KeyCode ToggleKey => toggleKey;
    public bool OpenOnFirstLoad => openOnFirstLoad;
    public int SortingOrder => sortingOrder;
}
