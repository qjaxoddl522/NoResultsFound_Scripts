using UnityEngine;
using UnityEngine.UI;

public class OSFileNodeOpener : MonoBehaviour
{
    [SerializeField] private OSProgramManager programManager;
    [SerializeField] private OSProgramDefinition fileExplorerProgram;
    [SerializeField] private OSProgramDefinition documentViewerProgram;
    [SerializeField] private OSProgramDefinition photoFileViewerProgram;
    [SerializeField] private OSProgramDefinition imageViewerProgram;

    public static OSProgramWindow OpenImageViewer(
        Component context,
        Sprite sprite,
        Image sourceImage = null)
    {
        if (context == null || sprite == null)
            return null;

        OSFileNodeOpener opener = context.GetComponentInParent<OSFileNodeOpener>(true);
        if (opener == null)
            opener = FindFirstObjectByType<OSFileNodeOpener>(FindObjectsInactive.Include);

        if (opener == null)
        {
            Debug.LogWarning("독립 이미지 뷰어를 열 OSFileNodeOpener를 찾지 못했습니다.", context);
            return null;
        }

        return opener.OpenImageViewer(sprite, sourceImage);
    }

    public OSProgramWindow OpenImageViewer(Sprite sprite, Image sourceImage = null)
    {
        if (sprite == null)
            return null;

        OSProgramWindow window = OpenProgramDefinition(imageViewerProgram, true, "image viewer");
        if (window == null)
            return null;

        ImageViewerController viewer =
            window.GetComponentInChildren<ImageViewerController>(true);
        if (viewer == null)
        {
            Debug.LogWarning("Image viewer program is missing ImageViewerController.", window);
            return window;
        }

        viewer.Show(sprite, sourceImage);
        return window;
    }

    public OSProgramWindow OpenNode(OSFileNodeSO node)
    {
        if (node == null)
            return null;

        if (RansomwareRuntime.IsInfected && !CanOpenDuringRansomware(node))
        {
            RansomwareController.ShowBlockedFileAlert(node.Icon);
            return null;
        }

        switch (node.Kind)
        {
            case OSFileNodeKind.Folder:
                return OpenFolder(node as OSFolderSO);
            case OSFileNodeKind.Program:
                return OpenProgramFile(node as OSProgramFileSO);
            case OSFileNodeKind.Document:
                return OpenDocumentFile(node as OSDocumentFileSO);
            case OSFileNodeKind.Photo:
                return OpenPhotoFile(node as OSPhotoFileSO);
            default:
                Debug.LogWarning($"Unsupported file node kind: {node.Kind}", node);
                return null;
        }
    }

    public OSProgramWindow OpenFolder(OSFolderSO folder)
    {
        if (folder == null)
        {
            Debug.LogWarning("Could not open folder because the folder node is missing.", this);
            return null;
        }

        OSProgramWindow window = OpenProgramDefinition(fileExplorerProgram, true, "file explorer");
        if (window == null)
            return null;

        FileExplorerController explorer = window.GetComponentInChildren<FileExplorerController>(true);
        if (explorer == null)
        {
            Debug.LogWarning("File Explorer program is missing FileExplorerController.", window);
            return window;
        }

        explorer.OpenFolderAsRoot(folder);
        explorer.SetWindowTitleSource(folder);
        return window;
    }

    public OSProgramWindow OpenProgramFile(OSProgramFileSO file)
    {
        if (file == null || file.Program == null)
        {
            Debug.LogWarning("Could not open program file because its program is missing.", file);
            return null;
        }

        if (file is OSProgramMemoFileSO memoFile)
            return OpenProgramMemoFile(memoFile);

        OSProgramWindow window = OpenProgramDefinition(file.Program, file.Program.AllowMultipleInstances, "program file");
        if (window != null)
            window.SetStateTextOverride(file.DisplayName);

        FileExplorerController explorer = window != null ? window.GetComponentInChildren<FileExplorerController>(true) : null;
        if (explorer != null)
            explorer.SetWindowTitleSource(file);

        return window;
    }

    private OSProgramWindow OpenProgramMemoFile(OSProgramMemoFileSO file)
    {
        ResolveProgramManager();

        if (programManager == null)
        {
            Debug.LogWarning("Could not find OSProgramManager.", this);
            return null;
        }

        OSProgramDefinition program = file.Program;
        OSProgramWindow window = programManager.OpenProgramWithDefinition(
            program.ProgramPrefab,
            file,
            false,
            program,
            openedWindow =>
            {
                if (openedWindow == null)
                    return;

                openedWindow.SetStateTextOverride(file.DisplayName);

                ProgramMemoFileContentController memoController =
                    openedWindow.GetComponentInChildren<ProgramMemoFileContentController>(true);
                if (memoController == null)
                {
                    Debug.LogWarning("Program memo file is missing ProgramMemoFileContentController.", openedWindow);
                    return;
                }

                memoController.Show(file);
            });

        if (window != null)
            window.SetStateTextOverride(file.DisplayName);

        return window;
    }

    public OSProgramWindow OpenDocumentFile(OSDocumentFileSO file)
    {
        if (file == null || file.DocumentPrefab == null)
        {
            Debug.LogWarning("Could not open document file because its document prefab is missing.", file);
            return null;
        }

        OSProgramWindow window = OpenProgramDefinition(
            documentViewerProgram,
            true,
            "document viewer",
            candidateWindow =>
            {
                DocumentFileViewerController candidateViewer =
                    candidateWindow != null ? candidateWindow.GetComponentInChildren<DocumentFileViewerController>(true) : null;
                candidateViewer?.FitWindowToFile(file);
            });
        if (window == null)
            return null;

        window.SetStateTextOverride(file.DisplayName);

        DocumentFileViewerController viewer = window.GetComponentInChildren<DocumentFileViewerController>(true);
        if (viewer == null)
        {
            Debug.LogWarning("Document viewer program is missing DocumentFileViewerController.", window);
            return window;
        }

        viewer.Show(file);
        return window;
    }

    public OSProgramWindow OpenPhotoFile(OSPhotoFileSO file)
    {
        if (file == null || file.Photo == null)
        {
            Debug.LogWarning("Could not open photo file because its sprite is missing.", file);
            return null;
        }

        OSProgramWindow window = OpenProgramDefinition(
            photoFileViewerProgram,
            true,
            "photo file viewer",
            candidateWindow =>
            {
                PhotoFileViewerController candidateViewer =
                    candidateWindow != null ? candidateWindow.GetComponentInChildren<PhotoFileViewerController>(true) : null;
                candidateViewer?.FitWindowToFile(file);
            });
        if (window == null)
            return null;

        window.SetStateTextOverride(file.DisplayName);

        PhotoFileViewerController viewer = window.GetComponentInChildren<PhotoFileViewerController>(true);
        if (viewer == null)
        {
            Debug.LogWarning("Photo file viewer program is missing PhotoFileViewerController.", window);
            return window;
        }

        viewer.Show(file);
        return window;
    }

    private OSProgramWindow OpenProgramDefinition(
        OSProgramDefinition program,
        bool allowMultipleInstances,
        string label,
        System.Action<OSProgramWindow> configureBeforeOpen = null)
    {
        if (program == null)
        {
            Debug.LogWarning($"Could not open {label} because its program definition is missing.", this);
            return null;
        }

        ResolveProgramManager();

        if (programManager == null)
        {
            Debug.LogWarning("Could not find OSProgramManager.", this);
            return null;
        }

        if (configureBeforeOpen != null)
            return programManager.OpenProgram(program, allowMultipleInstances, configureBeforeOpen);

        return programManager.OpenProgram(program, allowMultipleInstances);
    }

    private static bool CanOpenDuringRansomware(OSFileNodeSO node)
    {
        if (node is not OSProgramFileSO programFile || programFile.Program == null)
            return false;

        OSProgramDefinition program = programFile.Program;
        return RansomwareRuntime.CanOpenProgram(program, program, program.ProgramPrefab);
    }

    private void ResolveProgramManager()
    {
        if (programManager == null)
            programManager = GetComponentInParent<OSProgramManager>();

        if (programManager == null)
            programManager = FindFirstObjectByType<OSProgramManager>();
    }
}
