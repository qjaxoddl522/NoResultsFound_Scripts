using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class OSProgramLaunchButton : MonoBehaviour
{
    [SerializeField] private OSProgramManager programManager;
    [SerializeField] private OSProgramDefinition program;
    [SerializeField] private OSFileNodeSO fileNode;
    [SerializeField] private OSFileNodeOpener fileNodeOpener;

    private Button button;

    public OSProgramDefinition Program => ResolveProgram();
    public OSFileNodeSO FileNode => fileNode;

    private void Awake()
    {
        CacheReferences();
        BindButton();
    }

    private void OnEnable()
    {
        CacheReferences();
        BindButton();
    }

    private void OnDisable()
    {
        if (button != null)
            button.onClick.RemoveListener(OpenProgram);
    }

    public void OpenProgram()
    {
        CacheReferences();

        if (fileNode != null)
        {
            if (fileNodeOpener == null)
            {
                Debug.LogWarning("파일 노드를 열 OSFileNodeOpener를 찾지 못함", this);
                return;
            }

            fileNodeOpener.OpenNode(fileNode);
            return;
        }

        if (programManager == null)
        {
            Debug.LogWarning("Program Manager를 찾지 못해 프로그램을 열 수 없음", this);
            return;
        }

        OSProgramDefinition resolvedProgram = ResolveProgram();
        if (resolvedProgram == null)
        {
            Debug.LogWarning("열 프로그램 정의가 연결되어 있지 않음", this);
            return;
        }

        programManager.OpenProgram(resolvedProgram);
    }

    private void CacheReferences()
    {
        if (button == null)
            button = GetComponent<Button>();

        if (programManager == null)
            programManager = FindFirstObjectByType<OSProgramManager>();

        ResolveFileNodeOpener();
    }

    private OSProgramDefinition ResolveProgram()
    {
        if (fileNode is OSProgramFileSO programFile && programFile.Program != null)
            return programFile.Program;

        return program;
    }

    private void ResolveFileNodeOpener()
    {
        if (fileNodeOpener == null)
            fileNodeOpener = GetComponentInParent<OSFileNodeOpener>();

        if (fileNodeOpener == null)
            fileNodeOpener = FindFirstObjectByType<OSFileNodeOpener>();
    }

    private void BindButton()
    {
        if (button == null)
            return;

        button.onClick.RemoveListener(OpenProgram);
        button.onClick.AddListener(OpenProgram);
    }
}
