using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class GameObjectToggleButton : MonoBehaviour
{
    [SerializeField] private GameObject target;
    [SerializeField] private bool setInitialActiveState;
    [SerializeField] private bool initialActiveState = true;

    private Button button;

    private void Awake()
    {
        CacheComponents();

        if (setInitialActiveState && target != null)
            target.SetActive(initialActiveState);
    }

    private void OnEnable()
    {
        CacheComponents();
        BindButton();
    }

    private void OnDisable()
    {
        if (button != null)
            button.onClick.RemoveListener(ToggleTarget);
    }

    public void ToggleTarget()
    {
        if (target == null)
            FindTargetByName();

        if (target == null)
        {
            Debug.LogWarning("토글할 GameObject가 연결되어 있지 않음", this);
            return;
        }

        target.SetActive(!target.activeSelf);
    }

    private void CacheComponents()
    {
        if (button == null)
            button = GetComponent<Button>();

        if (target == null)
            FindTargetByName();
    }

    private void BindButton()
    {
        if (button == null)
            return;

        button.onClick.RemoveListener(ToggleTarget);
        button.onClick.AddListener(ToggleTarget);
    }

    private void FindTargetByName()
    {
        if (transform.parent == null)
            return;

        Transform found = transform.parent.Find("Note");
        target = found != null ? found.gameObject : null;
    }
}
