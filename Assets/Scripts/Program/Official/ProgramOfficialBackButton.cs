using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class ProgramOfficialBackButton : MonoBehaviour
{
    [SerializeField] private ProgramOfficialController controller = null;

    private Button button;

    private void Awake()
    {
        button = GetComponent<Button>();

        if (controller == null)
            controller = GetComponentInParent<ProgramOfficialController>(true);
    }

    private void OnEnable()
    {
        if (button == null)
            button = GetComponent<Button>();

        button.onClick.AddListener(GoBack);
    }

    private void OnDisable()
    {
        if (button != null)
            button.onClick.RemoveListener(GoBack);
    }

    private void GoBack()
    {
        if (controller == null)
            controller = GetComponentInParent<ProgramOfficialController>(true);

        if (controller != null)
            controller.GoBack();
    }
}
