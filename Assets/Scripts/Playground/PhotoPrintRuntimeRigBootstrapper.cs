using UnityEngine;
using UnityEngine.SceneManagement;

public static class PhotoPrintRuntimeRigBootstrapper
{
    private const string TargetSceneName = "Playground";
    private const string RigName = "PhotoPrintRuntimeRig";
    private const int InteractableLayer = 6;
    private static bool warnedIncompleteManualRig;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneLoaded()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureInitialSceneRig()
    {
        EnsureRigForScene(SceneManager.GetActiveScene());
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureRigForScene(scene);
    }

    private static void EnsureRigForScene(Scene scene)
    {
        if (!scene.IsValid() || scene.name != TargetSceneName)
            return;

        if (GameObject.Find(RigName) != null)
            return;

        bool hasPrinter = Object.FindFirstObjectByType<PrinterController>(FindObjectsInactive.Exclude) != null;
        bool hasStack = Object.FindFirstObjectByType<PrintedPhotoStackInteractable>(FindObjectsInactive.Exclude) != null;
        bool hasBoardSlot = Object.FindFirstObjectByType<EvidenceBoardPhotoSlot>(FindObjectsInactive.Exclude) != null;
        if (hasPrinter || hasStack || hasBoardSlot)
        {
            WarnIfManualRigIsIncomplete(hasPrinter, hasStack, hasBoardSlot);
            return;
        }

        CreateRuntimeRig();
    }

    private static void WarnIfManualRigIsIncomplete(bool hasPrinter, bool hasStack, bool hasBoardSlot)
    {
        if (warnedIncompleteManualRig || (hasPrinter && hasStack && hasBoardSlot))
            return;

        warnedIncompleteManualRig = true;
        string missing = string.Empty;
        AppendMissing(ref missing, hasPrinter, "PrinterController");
        AppendMissing(ref missing, hasStack, "PrintedPhotoStackInteractable");
        AppendMissing(ref missing, hasBoardSlot, "EvidenceBoardPhotoSlot");
        Debug.LogWarning(
            $"Manual photo print rig detected, so the runtime fallback rig will not spawn. Missing: {missing}.");
    }

    private static void AppendMissing(ref string missing, bool exists, string label)
    {
        if (exists)
            return;

        if (!string.IsNullOrEmpty(missing))
            missing += ", ";

        missing += label;
    }

    private static void CreateRuntimeRig()
    {
        Camera camera = Camera.main;
        Vector3 forward = camera != null ? Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized : Vector3.forward;
        if (forward.sqrMagnitude <= 0.001f)
            forward = Vector3.forward;

        Vector3 origin = camera != null
            ? camera.transform.position + forward * 1.8f - Vector3.up * 0.35f
            : new Vector3(0f, 1.1f, 1.8f);

        GameObject root = new GameObject(RigName);
        root.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(-forward, Vector3.up));

        GameObject printer = CreatePrimitiveChild(
            "RuntimePrinter",
            root.transform,
            new Vector3(-0.75f, -0.2f, 0f),
            new Vector3(0.58f, 0.28f, 0.42f),
            new Color(0.18f, 0.18f, 0.2f, 1f),
            0);
        Object.Destroy(printer.GetComponent<Collider>());

        Transform paperStart = CreateAnchor("PaperStart", printer.transform, new Vector3(0f, 0.24f, -0.25f));
        Transform paperEnd = CreateAnchor("PaperEnd", printer.transform, new Vector3(0f, 0.24f, 0.4f));
        Transform stackTarget = CreateAnchor("PhotoStackTarget", root.transform, new Vector3(0.05f, -0.1f, 0f));

        PrinterController printerController = printer.AddComponent<PrinterController>();
        printerController.ConfigureRuntimePaperPath(paperStart, paperEnd, stackTarget);

        GameObject stack = CreatePrimitiveChild(
            "RuntimePrintedPhotoStack",
            root.transform,
            new Vector3(0.05f, -0.2f, 0f),
            new Vector3(0.5f, 0.1f, 0.35f),
            new Color(0.92f, 0.92f, 0.84f, 1f),
            InteractableLayer);
        stack.AddComponent<PrintedPhotoStackInteractable>();

        for (int i = 0; i < 3; i++)
        {
            GameObject slot = CreatePrimitiveChild(
                $"RuntimeEvidenceBoardSlot_{i + 1:00}",
                root.transform,
                new Vector3(0.75f, 0.35f + i * 0.62f, 0f),
                new Vector3(0.46f, 0.58f, 0.04f),
                new Color(0.22f, 0.2f, 0.16f, 1f),
                InteractableLayer);
            EvidenceBoardPhotoSlot boardSlot = slot.AddComponent<EvidenceBoardPhotoSlot>();
            boardSlot.ConfigureRuntimeSlot($"runtime-board-slot-{i + 1:00}");
        }
    }

    private static GameObject CreatePrimitiveChild(
        string objectName,
        Transform parent,
        Vector3 localPosition,
        Vector3 localScale,
        Color color,
        int layer)
    {
        GameObject item = GameObject.CreatePrimitive(PrimitiveType.Cube);
        item.name = objectName;
        item.layer = layer;
        item.transform.SetParent(parent, false);
        item.transform.localPosition = localPosition;
        item.transform.localRotation = Quaternion.identity;
        item.transform.localScale = localScale;

        Renderer renderer = item.GetComponent<Renderer>();
        if (renderer != null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");

            if (shader != null)
            {
                renderer.material = new Material(shader);
                renderer.material.color = color;
            }
        }

        return item;
    }

    private static Transform CreateAnchor(string objectName, Transform parent, Vector3 localPosition)
    {
        GameObject anchor = new GameObject(objectName);
        anchor.transform.SetParent(parent, false);
        anchor.transform.localPosition = localPosition;
        anchor.transform.localRotation = Quaternion.identity;
        anchor.transform.localScale = Vector3.one;
        return anchor.transform;
    }
}
