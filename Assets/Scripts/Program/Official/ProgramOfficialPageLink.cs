using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class ProgramOfficialPageLink : MonoBehaviour
{
    [SerializeField] private string targetPageId = string.Empty;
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

        button.onClick.AddListener(OpenPage);
    }

    private void OnDisable()
    {
        if (button != null)
            button.onClick.RemoveListener(OpenPage);
    }

    private void OpenPage()
    {
        if (controller == null)
            controller = GetComponentInParent<ProgramOfficialController>(true);

        if (controller != null)
            controller.NavigateToPage(targetPageId);
    }
}
