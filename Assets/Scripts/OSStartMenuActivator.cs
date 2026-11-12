using UnityEngine;

public class OSStartMenuActivator : MonoBehaviour
{
    [SerializeField] private GameObject menuPanel;

    private void Awake()
    {
        UISelectableRegistryGuard.RepairIfNeeded();

        if (menuPanel != null)
            menuPanel.SetActive(true);
    }
}
