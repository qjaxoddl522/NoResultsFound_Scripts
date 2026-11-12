#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class PlaygroundFramedPhotoSampleSetupUtility
{
    private const string MenuRoot = "Tools/Darkweb/Playground/Framed Photos";
    private const string PrefabFolderPath = "Assets/Prefabs/Playground/FramedPhotos";
    private const string DataFolderPath = "Assets/Data/Playground/FramedPhotos";

    private const string OverlayPrefabPath = PrefabFolderPath + "/PlaygroundFramedPhotoOverlay.prefab";
    private const string FramePrefabPath = PrefabFolderPath + "/ExampleFramedPhoto.prefab";
    private const string DefinitionPath = DataFolderPath + "/ExampleFramedPhoto.asset";

    private const string UiFontPath = "Assets/Fonts/NanumGothicCoding-Regular SDF.asset";
    private const string SampleSpritePath = "Assets/Sprites/Characters/Character_Profile_Default.png";

    private static readonly Vector2 WorldPhotoMaxSize = new Vector2(0.62f, 0.42f);

    [MenuItem(MenuRoot + "/Create Or Update Editable Sample Setup")]
    public static void CreateOrUpdateEditableSampleSetup()
    {
        SampleAssets assets = CreateOrUpdateSampleAssets(true);
        Debug.Log(
            "Playground framed photo sample setup created or updated.\n"
            + OverlayPrefabPath + "\n"
            + FramePrefabPath + "\n"
            + DefinitionPath,
            assets.Definition);
    }

    [MenuItem(MenuRoot + "/Place Overlay In Active Scene")]
    public static void PlaceOverlayInActiveScene()
    {
        SampleAssets assets = CreateOrUpdateSampleAssets(false);
        PlaygroundFramedPhotoOverlay existing = Object.FindFirstObjectByType<PlaygroundFramedPhotoOverlay>(
            FindObjectsInactive.Include);

        if (existing != null)
        {
            Selection.activeGameObject = existing.gameObject;
            EditorGUIUtility.PingObject(existing);
            Debug.Log("A PlaygroundFramedPhotoOverlay already exists in the active scene.", existing);
            return;
        }

        GameObject instance = PrefabUtility.InstantiatePrefab(assets.OverlayPrefab) as GameObject;
        if (instance == null)
        {
            Debug.LogError("Could not instantiate PlaygroundFramedPhotoOverlay prefab.");
            return;
        }

        Undo.RegisterCreatedObjectUndo(instance, "Place Playground Framed Photo Overlay");
        instance.name = "PlaygroundFramedPhotoOverlay";
        instance.SetActive(false);

        if (instance.scene.IsValid())
            EditorSceneManager.MarkSceneDirty(instance.scene);

        Selection.activeGameObject = instance;
        EditorGUIUtility.PingObject(instance);
        Debug.Log("Placed PlaygroundFramedPhotoOverlay in the active scene.", instance);
    }

    [MenuItem(MenuRoot + "/Add Framed Photo Interactable To Selected")]
    public static void AddFramedPhotoInteractableToSelected()
    {
        SampleAssets assets = CreateOrUpdateSampleAssets(false);
        int changedCount = 0;

        foreach (GameObject target in Selection.gameObjects)
        {
            if (target == null)
                continue;

            if (EditorUtility.IsPersistent(target))
            {
                Debug.LogWarning("Select scene GameObjects to add the framed photo interactable.", target);
                continue;
            }

            Undo.RecordObject(target, "Configure Playground Framed Photo Interactable");
            target.layer = GetInteractableLayer();

            Collider collider = target.GetComponent<Collider>();
            if (collider == null)
                collider = Undo.AddComponent<BoxCollider>(target);

            EvidenceBoardPhotoSurface surface = target.GetComponentInChildren<EvidenceBoardPhotoSurface>(true);
            if (surface == null)
            {
                GameObject surfaceObject = new GameObject("PhotoSurface");
                Undo.RegisterCreatedObjectUndo(surfaceObject, "Create Framed Photo Surface");
                surfaceObject.layer = target.layer;
                surfaceObject.transform.SetParent(target.transform, false);
                surfaceObject.transform.localPosition = Vector3.zero;
                surfaceObject.transform.localRotation = Quaternion.identity;
                surfaceObject.transform.localScale = Vector3.one;
                surface = Undo.AddComponent<EvidenceBoardPhotoSurface>(surfaceObject);
            }

            PlaygroundFramedPhotoInteractable interactable =
                target.GetComponent<PlaygroundFramedPhotoInteractable>();
            if (interactable == null)
                interactable = Undo.AddComponent<PlaygroundFramedPhotoInteractable>(target);

            ConfigureInteractable(interactable, assets.Definition, surface);
            interactable.ApplyWorldPhoto();

            EditorUtility.SetDirty(target);
            EditorUtility.SetDirty(interactable);
            EditorUtility.SetDirty(surface);
            PrefabUtility.RecordPrefabInstancePropertyModifications(target);
            PrefabUtility.RecordPrefabInstancePropertyModifications(interactable);
            PrefabUtility.RecordPrefabInstancePropertyModifications(surface);

            if (target.scene.IsValid())
                EditorSceneManager.MarkSceneDirty(target.scene);

            changedCount++;
        }

        if (changedCount == 0)
        {
            EditorUtility.DisplayDialog(
                "Playground Framed Photos",
                "Select at least one scene GameObject to configure as a framed photo interactable.",
                "OK");
            return;
        }

        Debug.Log($"Configured {changedCount} GameObject(s) as framed photo interactables.");
    }

    [MenuItem(MenuRoot + "/Add Framed Photo Interactable To Selected", true)]
    private static bool CanAddFramedPhotoInteractableToSelected()
    {
        return Selection.gameObjects.Length > 0;
    }

    private static SampleAssets CreateOrUpdateSampleAssets(bool selectResult)
    {
        EnsureFolder(PrefabFolderPath);
        EnsureFolder(DataFolderPath);

        TMP_FontAsset uiFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(UiFontPath);
        Sprite sampleSprite = LoadSpriteAtPath(SampleSpritePath);

        PlaygroundFramedPhotoDefinitionSO definition =
            CreateOrLoadAsset<PlaygroundFramedPhotoDefinitionSO>(DefinitionPath);
        ConfigureDefinition(definition, sampleSprite);

        GameObject overlayPrefab = CreateOrUpdateOverlayPrefab(uiFont);
        GameObject framePrefab = CreateOrUpdateFramePrefab(definition);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (selectResult)
        {
            Selection.activeObject = definition;
            EditorGUIUtility.PingObject(definition);
        }

        return new SampleAssets
        {
            OverlayPrefab = overlayPrefab,
            FramePrefab = framePrefab,
            Definition = definition
        };
    }

    private static GameObject CreateOrUpdateOverlayPrefab(TMP_FontAsset uiFont)
    {
        GameObject root = new GameObject(
            "PlaygroundFramedPhotoOverlay",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster),
            typeof(CanvasGroup),
            typeof(PlaygroundFramedPhotoOverlay));
        root.layer = GetLayerOrDefault("UI");

        RectTransform rootRect = root.transform as RectTransform;
        Stretch(rootRect);

        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 4600;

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
            new Color(0f, 0f, 0f, 0.78f),
            Color.white,
            uiFont);
        RectTransform backdropRect = backdropButton.transform as RectTransform;
        Stretch(backdropRect);
        backdropButton.transition = Selectable.Transition.None;

        RectTransform photoFrameRect = CreateUIObject("PhotoFrame", rootRect);
        photoFrameRect.anchorMin = new Vector2(0.5f, 0.5f);
        photoFrameRect.anchorMax = new Vector2(0.5f, 0.5f);
        photoFrameRect.pivot = new Vector2(0.5f, 0.5f);
        photoFrameRect.anchoredPosition = Vector2.zero;
        photoFrameRect.sizeDelta = new Vector2(1180f, 820f);
        Image photoFrameImage = photoFrameRect.gameObject.AddComponent<Image>();
        photoFrameImage.color = new Color(0.04f, 0.04f, 0.04f, 0.92f);
        photoFrameImage.raycastTarget = false;

        Image photoImage = CreateImage("PhotoImage", photoFrameRect);
        RectTransform photoRect = photoImage.transform as RectTransform;
        Stretch(photoRect);
        photoRect.offsetMin = new Vector2(28f, 28f);
        photoRect.offsetMax = new Vector2(-28f, -28f);
        photoImage.color = Color.white;
        photoImage.preserveAspect = true;
        photoImage.raycastTarget = false;

        TMP_Text titleText = CreateText(
            "TitleText",
            rootRect,
            "Framed Photo",
            30f,
            TextAlignmentOptions.MidlineLeft,
            Color.white,
            uiFont);
        RectTransform titleRect = titleText.rectTransform;
        titleRect.anchorMin = new Vector2(0.5f, 1f);
        titleRect.anchorMax = new Vector2(0.5f, 1f);
        titleRect.pivot = new Vector2(0f, 1f);
        titleRect.anchoredPosition = new Vector2(-560f, -46f);
        titleRect.sizeDelta = new Vector2(1040f, 48f);

        Button closeButton = CreateButtonObject(
            "CloseButton",
            rootRect,
            "X",
            new Color(0.16f, 0.16f, 0.16f, 1f),
            Color.white,
            uiFont);
        RectTransform closeRect = closeButton.transform as RectTransform;
        closeRect.anchorMin = new Vector2(0.5f, 1f);
        closeRect.anchorMax = new Vector2(0.5f, 1f);
        closeRect.pivot = new Vector2(0.5f, 0.5f);
        closeRect.anchoredPosition = new Vector2(575f, -54f);
        closeRect.sizeDelta = new Vector2(44f, 36f);

        PlaygroundFramedPhotoOverlay overlay = root.GetComponent<PlaygroundFramedPhotoOverlay>();
        SerializedObject serializedOverlay = new SerializedObject(overlay);
        SetObjectReference(serializedOverlay, "canvasGroup", canvasGroup);
        SetObjectReference(serializedOverlay, "photoImage", photoImage);
        SetObjectReference(serializedOverlay, "titleText", titleText);
        SetObjectReference(serializedOverlay, "closeButton", closeButton);
        SetObjectReference(serializedOverlay, "backdropButton", backdropButton);
        SetBool(serializedOverlay, "buildFallbackUI", false);
        SetVector2(serializedOverlay, "referenceResolution", new Vector2(1920f, 1080f));
        SetVector2(serializedOverlay, "fallbackPhotoAreaSize", new Vector2(1180f, 820f));
        serializedOverlay.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = SavePrefab(root, OverlayPrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject CreateOrUpdateFramePrefab(PlaygroundFramedPhotoDefinitionSO definition)
    {
        GameObject root = new GameObject(
            "ExampleFramedPhoto",
            typeof(BoxCollider),
            typeof(PlaygroundFramedPhotoInteractable));
        root.layer = GetInteractableLayer();

        BoxCollider collider = root.GetComponent<BoxCollider>();
        collider.size = new Vector3(0.88f, 0.64f, 0.08f);

        CreateFrameStrip("FrameTop", root.transform, new Vector3(0f, 0.315f, 0f), new Vector3(0.88f, 0.05f, 0.045f));
        CreateFrameStrip("FrameBottom", root.transform, new Vector3(0f, -0.315f, 0f), new Vector3(0.88f, 0.05f, 0.045f));
        CreateFrameStrip("FrameLeft", root.transform, new Vector3(-0.415f, 0f, 0f), new Vector3(0.05f, 0.64f, 0.045f));
        CreateFrameStrip("FrameRight", root.transform, new Vector3(0.415f, 0f, 0f), new Vector3(0.05f, 0.64f, 0.045f));

        GameObject photoSurfaceObject = new GameObject("PhotoSurface", typeof(EvidenceBoardPhotoSurface));
        photoSurfaceObject.layer = root.layer;
        photoSurfaceObject.transform.SetParent(root.transform, false);
        photoSurfaceObject.transform.localPosition = new Vector3(0f, 0f, -0.026f);
        photoSurfaceObject.transform.localRotation = Quaternion.identity;
        photoSurfaceObject.transform.localScale = Vector3.one;

        EvidenceBoardPhotoSurface photoSurface = photoSurfaceObject.GetComponent<EvidenceBoardPhotoSurface>();
        PlaygroundFramedPhotoInteractable interactable = root.GetComponent<PlaygroundFramedPhotoInteractable>();
        ConfigureInteractable(interactable, definition, photoSurface);
        interactable.ApplyWorldPhoto();

        GameObject prefab = SavePrefab(root, FramePrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static void CreateFrameStrip(string objectName, Transform parent, Vector3 localPosition, Vector3 localScale)
    {
        GameObject strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
        strip.name = objectName;
        strip.layer = parent.gameObject.layer;
        strip.transform.SetParent(parent, false);
        strip.transform.localPosition = localPosition;
        strip.transform.localRotation = Quaternion.identity;
        strip.transform.localScale = localScale;

        Collider collider = strip.GetComponent<Collider>();
        if (collider != null)
            Object.DestroyImmediate(collider);
    }

    private static void ConfigureDefinition(PlaygroundFramedPhotoDefinitionSO definition, Sprite sampleSprite)
    {
        SerializedObject serializedDefinition = new SerializedObject(definition);
        SetString(serializedDefinition, "photoId", "example_framed_photo");
        SetString(serializedDefinition, "displayName", "Example Framed Photo");
        SetString(serializedDefinition, "promptText", "View Photo");
        SetObjectReference(serializedDefinition, "worldPhotoSprite", sampleSprite);
        SetObjectReference(serializedDefinition, "detailPhotoSprite", sampleSprite);
        serializedDefinition.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(definition);
    }

    private static void ConfigureInteractable(
        PlaygroundFramedPhotoInteractable interactable,
        PlaygroundFramedPhotoDefinitionSO definition,
        EvidenceBoardPhotoSurface surface)
    {
        SerializedObject serializedInteractable = new SerializedObject(interactable);
        SetObjectReference(serializedInteractable, "photoDefinition", definition);
        SetObjectReference(serializedInteractable, "framedPhotoOverlay", null);
        SetObjectReference(serializedInteractable, "photoSurface", surface);
        SetVector2(serializedInteractable, "worldPhotoMaxSize", WorldPhotoMaxSize);
        SetString(serializedInteractable, "promptOverride", string.Empty);
        SetBool(serializedInteractable, "applyWorldPhotoOnEnable", true);
        SetBool(serializedInteractable, "updateWorldPhotoInEditMode", true);
        SetString(serializedInteractable, "displayName", "Example Framed Photo");
        SetString(serializedInteractable, "promptText", "View Photo");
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

    private static Image CreateImage(string objectName, Transform parent)
    {
        RectTransform rect = CreateUIObject(objectName, parent);
        return rect.gameObject.AddComponent<Image>();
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
        item.layer = GetLayerOrDefault("UI");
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

    private static Sprite LoadSpriteAtPath(string path)
    {
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite != null)
            return sprite;

        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Sprite nestedSprite)
                return nestedSprite;
        }

        return null;
    }

    private static int GetInteractableLayer()
    {
        int layer = LayerMask.NameToLayer("Interactable");
        return layer >= 0 ? layer : 0;
    }

    private static int GetLayerOrDefault(string layerName)
    {
        int layer = LayerMask.NameToLayer(layerName);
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

    private sealed class SampleAssets
    {
        public GameObject OverlayPrefab;
        public GameObject FramePrefab;
        public PlaygroundFramedPhotoDefinitionSO Definition;
    }
}
#endif
