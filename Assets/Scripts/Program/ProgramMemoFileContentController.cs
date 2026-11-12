using TMPro;
using UnityEngine;
using UnityEngine.Localization;

[DisallowMultipleComponent]
[RequireComponent(typeof(TMP_InputField))]
public sealed class ProgramMemoFileContentController : MonoBehaviour, IOSProgramWindowSaveState
{
    [SerializeField] private TMP_InputField inputField;

    private OSProgramMemoFileSO currentFile;
    private LocalizedString subscribedContent;
    private bool configuredFromFile;

    public bool IsConfiguredFromFile => configuredFromFile;
    public string SaveStateKey => "program.memo-file";

    private void Awake()
    {
        CacheReferences();
    }

    private void OnEnable()
    {
        CacheReferences();

        if (configuredFromFile && currentFile != null)
            Show(currentFile);
    }

    private void OnDisable()
    {
        UnsubscribeContent();
    }

    private void OnDestroy()
    {
        UnsubscribeContent();
    }

    public void Show(OSProgramMemoFileSO file)
    {
        CacheReferences();
        UnsubscribeContent();

        currentFile = file;
        configuredFromFile = currentFile != null;

        if (inputField == null)
            return;

        if (!configuredFromFile)
        {
            inputField.readOnly = false;
            return;
        }

        inputField.interactable = true;
        inputField.readOnly = true;
        ApplyContent(ResolveContent(currentFile.LocalizedContent));
        SubscribeContent(currentFile.LocalizedContent);
    }

    public string CaptureWindowStateJson()
    {
        return JsonUtility.ToJson(new OSFileViewerWindowSnapshot
        {
            fileId = currentFile != null ? currentFile.SaveId : string.Empty
        });
    }

    public void RestoreWindowStateJson(string json)
    {
        OSFileViewerWindowSnapshot snapshot = JsonUtility.FromJson<OSFileViewerWindowSnapshot>(json);
        OSProgramMemoFileSO file = snapshot != null
            ? OSFileNodeSO.FindBySaveId(snapshot.fileId) as OSProgramMemoFileSO
            : null;
        if (file != null)
            Show(file);
    }

    private void CacheReferences()
    {
        if (inputField == null)
            inputField = GetComponent<TMP_InputField>();
    }

    private void SubscribeContent(LocalizedString content)
    {
        if (content == null || content.IsEmpty)
            return;

        subscribedContent = content;
        subscribedContent.StringChanged += HandleContentChanged;
        subscribedContent.RefreshString();
    }

    private void UnsubscribeContent()
    {
        if (subscribedContent != null)
            subscribedContent.StringChanged -= HandleContentChanged;

        subscribedContent = null;
    }

    private void HandleContentChanged(string content)
    {
        if (!configuredFromFile)
            return;

        ApplyContent(content);
    }

    private void ApplyContent(string content)
    {
        if (inputField == null)
            return;

        inputField.SetTextWithoutNotify(content ?? string.Empty);
        inputField.ForceLabelUpdate();
    }

    private static string ResolveContent(LocalizedString content)
    {
        if (content == null || content.IsEmpty)
            return string.Empty;

        string localized = content.GetLocalizedString();
        return localized ?? string.Empty;
    }
}
