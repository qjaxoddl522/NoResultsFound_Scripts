#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class PlaygroundNoteSampleSetupUtility
{
    private const string MenuRoot = "Tools/Darkweb/Playground/Notes";
    private const string PrefabFolderPath = "Assets/Prefabs/Playground/Notes";
    private const string DataFolderPath = "Assets/Data/Playground/Notes";

    private const string OverlayPrefabPath = PrefabFolderPath + "/PlaygroundNoteReaderOverlay.prefab";
    private const string Page01PrefabPath = PrefabFolderPath + "/ExampleNotePage_01.prefab";
    private const string Page02PrefabPath = PrefabFolderPath + "/ExampleNotePage_02.prefab";
    private const string InteractablePrefabPath = PrefabFolderPath + "/ExampleNoteInteractable.prefab";
    private const string NoteDefinitionPath = DataFolderPath + "/ExamplePlaygroundNote.asset";

    private const string UiFontPath = "Assets/Fonts/NanumGothicCoding-Regular SDF.asset";
    private const string PaperFontPath = "Assets/Fonts/NanumMyeongjo SDF.asset";

    [MenuItem(MenuRoot + "/Create Or Update Editable Sample Setup")]
    public static void CreateOrUpdateEditableSampleSetup()
    {
        SampleAssets assets = CreateOrUpdateSampleAssets(true);
        Debug.Log(
            "Playground note sample setup created or updated.\n"
            + OverlayPrefabPath + "\n"
            + Page01PrefabPath + "\n"
            + Page02PrefabPath + "\n"
            + NoteDefinitionPath + "\n"
            + InteractablePrefabPath,
            assets.NoteDefinition);
    }

    [MenuItem(MenuRoot + "/Place Overlay In Active Scene")]
    public static void PlaceOverlayInActiveScene()
    {
        SampleAssets assets = CreateOrUpdateSampleAssets(false);
        PlaygroundNoteReaderOverlay existing = Object.FindFirstObjectByType<PlaygroundNoteReaderOverlay>(
            FindObjectsInactive.Include);

        if (existing != null)
        {
            Selection.activeGameObject = existing.gameObject;
            EditorGUIUtility.PingObject(existing);
            Debug.Log("A PlaygroundNoteReaderOverlay already exists in the active scene.", existing);
            return;
        }

        GameObject instance = PrefabUtility.InstantiatePrefab(assets.OverlayPrefab) as GameObject;
        if (instance == null)
        {
            Debug.LogError("Could not instantiate PlaygroundNoteReaderOverlay prefab.");
            return;
        }

        Undo.RegisterCreatedObjectUndo(instance, "Place Playground Note Reader Overlay");
        instance.name = "PlaygroundNoteReaderOverlay";
        instance.SetActive(false);

        if (instance.scene.IsValid())
            EditorSceneManager.MarkSceneDirty(instance.scene);

        Selection.activeGameObject = instance;
        EditorGUIUtility.PingObject(instance);
        Debug.Log("Placed PlaygroundNoteReaderOverlay in the active scene.", instance);
    }

    [MenuItem(MenuRoot + "/Add Example Note Interactable To Selected")]
    public static void AddExampleNoteInteractableToSelected()
    {
        SampleAssets assets = CreateOrUpdateSampleAssets(false);
        int changedCount = 0;

        foreach (GameObject target in Selection.gameObjects)
        {
            if (target == null)
                continue;

            if (EditorUtility.IsPersistent(target))
            {
                Debug.LogWarning("Select scene GameObjects to add the example note interactable.", target);
                continue;
            }

            Undo.RecordObject(target, "Configure Playground Note Interactable");
            target.layer = GetInteractableLayer();

            Collider collider = target.GetComponent<Collider>();
            if (collider == null)
                collider = Undo.AddComponent<BoxCollider>(target);

            PlaygroundNoteInteractable interactable = target.GetComponent<PlaygroundNoteInteractable>();
            if (interactable == null)
                interactable = Undo.AddComponent<PlaygroundNoteInteractable>(target);

            ConfigureInteractable(interactable, assets.NoteDefinition);
            EditorUtility.SetDirty(target);
            EditorUtility.SetDirty(interactable);
            PrefabUtility.RecordPrefabInstancePropertyModifications(target);
            PrefabUtility.RecordPrefabInstancePropertyModifications(interactable);

            if (target.scene.IsValid())
                EditorSceneManager.MarkSceneDirty(target.scene);

            changedCount++;
        }

        if (changedCount == 0)
        {
            EditorUtility.DisplayDialog(
                "Playground Notes",
                "Select at least one scene GameObject to configure as an example note interactable.",
                "OK");
            return;
        }

        Debug.Log($"Configured {changedCount} GameObject(s) as example note interactables.");
    }

    [MenuItem(MenuRoot + "/Add Example Note Interactable To Selected", true)]
    private static bool CanAddExampleNoteInteractableToSelected()
    {
        return Selection.gameObjects.Length > 0;
    }

    private static SampleAssets CreateOrUpdateSampleAssets(bool selectResult)
    {
        EnsureFolder(PrefabFolderPath);
        EnsureFolder(DataFolderPath);

        TMP_FontAsset uiFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(UiFontPath);
        TMP_FontAsset paperFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(PaperFontPath);
        if (paperFont == null)
            paperFont = uiFont;

        GameObject page01 = CreateOrUpdatePagePrefab(
            Page01PrefabPath,
            "ExampleNotePage_01",
            "Sample Note",
            "This is page 1. Replace this prefab with your own note layout, images, and TextMeshPro fields.",
            "Page prefab: ExampleNotePage_01",
            paperFont);

        GameObject page02 = CreateOrUpdatePagePrefab(
            Page02PrefabPath,
            "ExampleNotePage_02",
            "Second Page",
            "Each page is a separate prefab. Add more prefabs to the Note Definition page list to extend the note.",
            "Page prefab: ExampleNotePage_02",
            paperFont);

        PlaygroundNoteDefinitionSO noteDefinition = CreateOrLoadAsset<PlaygroundNoteDefinitionSO>(NoteDefinitionPath);
        ConfigureNoteDefinition(noteDefinition, page01, page02);

        GameObject overlayPrefab = CreateOrUpdateOverlayPrefab(uiFont);
        GameObject interactablePrefab = CreateOrUpdateInteractablePrefab(noteDefinition);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (selectResult)
        {
            Selection.activeObject = noteDefinition;
            EditorGUIUtility.PingObject(noteDefinition);
        }

        return new SampleAssets
        {
            OverlayPrefab = overlayPrefab,
            Page01Prefab = page01,
            Page02Prefab = page02,
            NoteDefinition = noteDefinition,
            InteractablePrefab = interactablePrefab
        };
    }

    private static GameObject CreateOrUpdateOverlayPrefab(TMP_FontAsset uiFont)
    {
        GameObject root = new GameObject(
            "PlaygroundNoteReaderOverlay",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster),
            typeof(CanvasGroup),
            typeof(PlaygroundNoteReaderOverlay));
        root.layer = LayerMask.NameToLayer("UI");

        RectTransform rootRect = root.transform as RectTransform;
        Stretch(rootRect);

        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 4000;

        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        CanvasGroup canvasGroup = root.GetComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        Button backdropButton = CreateButtonObject(
            "Backdrop",
            rootRect,
            string.Empty,
            new Color(0f, 0f, 0f, 0.72f),
            new Color(0f, 0f, 0f, 0.72f),
            uiFont);
        RectTransform backdropRect = backdropButton.transform as RectTransform;
        Stretch(backdropRect);
        backdropButton.transition = Selectable.Transition.None;

        RectTransform panelRect = CreateUIObject("Panel", rootRect);
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.anchoredPosition = Vector2.zero;
        panelRect.sizeDelta = new Vector2(920f, 680f);
        Image panelImage = panelRect.gameObject.AddComponent<Image>();
        panelImage.color = Color.clear;
        panelImage.raycastTarget = false;

        TMP_Text titleText = CreateText(
            "TitleText",
            panelRect,
            "Note",
            30f,
            TextAlignmentOptions.MidlineLeft,
            Color.white,
            uiFont);
        RectTransform titleRect = titleText.rectTransform;
        titleRect.anchorMin = new Vector2(0.5f, 0.5f);
        titleRect.anchorMax = new Vector2(0.5f, 0.5f);
        titleRect.pivot = new Vector2(0f, 0.5f);
        titleRect.anchoredPosition = new Vector2(-380f, 274f);
        titleRect.sizeDelta = new Vector2(702f, 46f);

        Button closeButton = CreateButtonObject(
            "CloseButton",
            panelRect,
            "X",
            new Color(0.16f, 0.16f, 0.16f, 1f),
            Color.white,
            uiFont);
        RectTransform closeRect = closeButton.transform as RectTransform;
        closeRect.anchorMin = new Vector2(0.5f, 0.5f);
        closeRect.anchorMax = new Vector2(0.5f, 0.5f);
        closeRect.pivot = new Vector2(0.5f, 0.5f);
        closeRect.anchoredPosition = new Vector2(359f, 274f);
        closeRect.sizeDelta = new Vector2(42f, 34f);

        RectTransform pageMountRoot = CreateUIObject("PageMountRoot", panelRect);
        pageMountRoot.anchorMin = new Vector2(0.5f, 0.5f);
        pageMountRoot.anchorMax = new Vector2(0.5f, 0.5f);
        pageMountRoot.pivot = new Vector2(0.5f, 0.5f);
        pageMountRoot.anchoredPosition = Vector2.zero;
        pageMountRoot.sizeDelta = new Vector2(760f, 500f);

        Button previousButton = CreateButtonObject(
            "PreviousButton",
            panelRect,
            "<",
            new Color(0.16f, 0.16f, 0.16f, 1f),
            Color.white,
            uiFont);
        RectTransform previousRect = previousButton.transform as RectTransform;
        previousRect.anchorMin = new Vector2(0.5f, 0.5f);
        previousRect.anchorMax = new Vector2(0.5f, 0.5f);
        previousRect.pivot = new Vector2(0.5f, 0.5f);
        previousRect.anchoredPosition = new Vector2(-118f, -278f);
        previousRect.sizeDelta = new Vector2(58f, 38f);

        Button nextButton = CreateButtonObject(
            "NextButton",
            panelRect,
            ">",
            new Color(0.16f, 0.16f, 0.16f, 1f),
            Color.white,
            uiFont);
        RectTransform nextRect = nextButton.transform as RectTransform;
        nextRect.anchorMin = new Vector2(0.5f, 0.5f);
        nextRect.anchorMax = new Vector2(0.5f, 0.5f);
        nextRect.pivot = new Vector2(0.5f, 0.5f);
        nextRect.anchoredPosition = new Vector2(118f, -278f);
        nextRect.sizeDelta = new Vector2(58f, 38f);

        TMP_Text pageText = CreateText(
            "PageText",
            panelRect,
            "1/2",
            18f,
            TextAlignmentOptions.Center,
            Color.white,
            uiFont);
        RectTransform pageTextRect = pageText.rectTransform;
        pageTextRect.anchorMin = new Vector2(0.5f, 0.5f);
        pageTextRect.anchorMax = new Vector2(0.5f, 0.5f);
        pageTextRect.pivot = new Vector2(0.5f, 0.5f);
        pageTextRect.anchoredPosition = new Vector2(0f, -278f);
        pageTextRect.sizeDelta = new Vector2(124f, 34f);

        PlaygroundNoteReaderOverlay overlay = root.GetComponent<PlaygroundNoteReaderOverlay>();
        SerializedObject serializedOverlay = new SerializedObject(overlay);
        SetObjectReference(serializedOverlay, "canvasGroup", canvasGroup);
        SetObjectReference(serializedOverlay, "pageMountRoot", pageMountRoot);
        SetObjectReference(serializedOverlay, "titleText", titleText);
        SetObjectReference(serializedOverlay, "pageText", pageText);
        SetObjectReference(serializedOverlay, "previousButton", previousButton);
        SetObjectReference(serializedOverlay, "nextButton", nextButton);
        SetObjectReference(serializedOverlay, "closeButton", closeButton);
        SetObjectReference(serializedOverlay, "backdropButton", backdropButton);
        SetBool(serializedOverlay, "buildFallbackUI", false);
        SetVector2(serializedOverlay, "referenceResolution", new Vector2(1920f, 1080f));
        SetVector2(serializedOverlay, "fallbackPanelSize", new Vector2(920f, 680f));
        SetBool(serializedOverlay, "sizePageMountRootToActivePage", true);
        SetVector2(serializedOverlay, "pageCenterOffset", Vector2.zero);
        serializedOverlay.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = SavePrefab(root, OverlayPrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject CreateOrUpdatePagePrefab(
        string path,
        string objectName,
        string title,
        string body,
        string footer,
        TMP_FontAsset font)
    {
        GameObject root = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        root.layer = LayerMask.NameToLayer("UI");

        RectTransform rootRect = root.transform as RectTransform;
        rootRect.sizeDelta = new Vector2(760f, 500f);

        Image background = root.GetComponent<Image>();
        background.color = new Color(0.98f, 0.96f, 0.9f, 1f);

        TMP_Text titleText = CreateText(
            "Title",
            rootRect,
            title,
            34f,
            TextAlignmentOptions.MidlineLeft,
            new Color(0.08f, 0.07f, 0.055f, 1f),
            font);
        RectTransform titleRect = titleText.rectTransform;
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.offsetMin = new Vector2(52f, -96f);
        titleRect.offsetMax = new Vector2(-52f, -42f);

        TMP_Text bodyText = CreateText(
            "Body",
            rootRect,
            body,
            23f,
            TextAlignmentOptions.TopLeft,
            new Color(0.1f, 0.09f, 0.075f, 1f),
            font);
        bodyText.textWrappingMode = TextWrappingModes.Normal;
        bodyText.lineSpacing = 12f;
        RectTransform bodyRect = bodyText.rectTransform;
        bodyRect.anchorMin = Vector2.zero;
        bodyRect.anchorMax = Vector2.one;
        bodyRect.offsetMin = new Vector2(58f, 88f);
        bodyRect.offsetMax = new Vector2(-58f, -126f);

        TMP_Text footerText = CreateText(
            "Footer",
            rootRect,
            footer,
            15f,
            TextAlignmentOptions.MidlineRight,
            new Color(0.33f, 0.29f, 0.22f, 1f),
            font);
        RectTransform footerRect = footerText.rectTransform;
        footerRect.anchorMin = new Vector2(0f, 0f);
        footerRect.anchorMax = new Vector2(1f, 0f);
        footerRect.pivot = new Vector2(0.5f, 0f);
        footerRect.offsetMin = new Vector2(52f, 38f);
        footerRect.offsetMax = new Vector2(-52f, 72f);

        GameObject prefab = SavePrefab(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject CreateOrUpdateInteractablePrefab(PlaygroundNoteDefinitionSO noteDefinition)
    {
        GameObject root = GameObject.CreatePrimitive(PrimitiveType.Cube);
        root.name = "ExampleNoteInteractable";
        root.layer = GetInteractableLayer();
        root.transform.localScale = new Vector3(0.58f, 0.035f, 0.4f);

        PlaygroundNoteInteractable interactable = root.AddComponent<PlaygroundNoteInteractable>();
        ConfigureInteractable(interactable, noteDefinition);

        GameObject prefab = SavePrefab(root, InteractablePrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static void ConfigureNoteDefinition(
        PlaygroundNoteDefinitionSO noteDefinition,
        GameObject page01,
        GameObject page02)
    {
        SerializedObject serializedDefinition = new SerializedObject(noteDefinition);
        SetString(serializedDefinition, "noteId", "example_playground_note");
        SetString(serializedDefinition, "displayName", "Example Note");
        SetString(serializedDefinition, "promptText", "Read Note");

        SerializedProperty pages = serializedDefinition.FindProperty("pagePrefabs");
        if (pages != null)
        {
            pages.arraySize = 2;
            pages.GetArrayElementAtIndex(0).objectReferenceValue = page01;
            pages.GetArrayElementAtIndex(1).objectReferenceValue = page02;
        }

        serializedDefinition.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(noteDefinition);
    }

    private static void ConfigureInteractable(
        PlaygroundNoteInteractable interactable,
        PlaygroundNoteDefinitionSO noteDefinition)
    {
        SerializedObject serializedInteractable = new SerializedObject(interactable);
        SetObjectReference(serializedInteractable, "noteDefinition", noteDefinition);
        SetObjectReference(serializedInteractable, "noteReaderOverlay", null);
        SetString(serializedInteractable, "promptOverride", string.Empty);
        SetString(serializedInteractable, "displayName", "Example Note");
        SetString(serializedInteractable, "promptText", "Read Note");
        SetBool(serializedInteractable, "isInteractable", true);
        serializedInteractable.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Button CreateButtonObject(
        string objectName,
        Transform parent,
        string label,
        Color backgroundColor,
        Color labelColor,
        TMP_FontAsset font)
    {
        RectTransform rect = CreateUIObject(objectName, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = backgroundColor;
        image.raycastTarget = true;

        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;

        if (!string.IsNullOrEmpty(label))
        {
            TMP_Text labelText = CreateText(
                "Label",
                rect,
                label,
                18f,
                TextAlignmentOptions.Center,
                labelColor,
                font);
            Stretch(labelText.rectTransform);
        }

        return button;
    }

    private static TMP_Text CreateText(
        string objectName,
        Transform parent,
        string textValue,
        float fontSize,
        TextAlignmentOptions alignment,
        Color color,
        TMP_FontAsset font)
    {
        RectTransform rect = CreateUIObject(objectName, parent);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.text = textValue;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = color;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        if (font != null)
            text.font = font;

        return text;
    }

    private static RectTransform CreateUIObject(string objectName, Transform parent)
    {
        GameObject item = new GameObject(objectName, typeof(RectTransform));
        item.layer = LayerMask.NameToLayer("UI");
        item.transform.SetParent(parent, false);
        return item.transform as RectTransform;
    }

    private static GameObject SavePrefab(GameObject root, string path)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
        if (!success || prefab == null)
            Debug.LogError($"Failed to save prefab at {path}.");

        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    private static T CreateOrLoadAsset<T>(string path) where T : ScriptableObject
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null)
            return asset;

        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    private static void EnsureFolder(string path)
    {
        string[] parts = path.Split('/');
        string current = parts[0];

        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);

            current = next;
        }
    }

    private static int GetInteractableLayer()
    {
        int layer = LayerMask.NameToLayer("Interactable");
        return layer >= 0 ? layer : 0;
    }

    private static void Stretch(RectTransform rect)
    {
        if (rect == null)
            return;

        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void SetObjectReference(SerializedObject serializedObject, string propertyName, Object value)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property != null)
            property.objectReferenceValue = value;
    }

    private static void SetString(SerializedObject serializedObject, string propertyName, string value)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property != null)
            property.stringValue = value;
    }

    private static void SetBool(SerializedObject serializedObject, string propertyName, bool value)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property != null)
            property.boolValue = value;
    }

    private static void SetVector2(SerializedObject serializedObject, string propertyName, Vector2 value)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property != null)
            property.vector2Value = value;
    }

    private static void SetFloat(SerializedObject serializedObject, string propertyName, float value)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property != null)
            property.floatValue = value;
    }

    private sealed class SampleAssets
    {
        public GameObject OverlayPrefab;
        public GameObject Page01Prefab;
        public GameObject Page02Prefab;
        public PlaygroundNoteDefinitionSO NoteDefinition;
        public GameObject InteractablePrefab;
    }
}
#endif
