#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class IntroNewsSetupEditor
{
    private const string ScenePath = "Assets/Scenes/IntroNewsScene.unity";
    private const string TitleScenePath = "Assets/Scenes/TitleScene.unity";
    private const string SignatureScenePath = "Assets/Scenes/IntroSignatureScene.unity";
    private const string PrefabFolder = "Assets/Prefabs/Intro";
    private const string PrefabPath = PrefabFolder + "/IntroNewsScreen.prefab";
    private const string DataFolder = "Assets/Data/Intro";
    private const string SequencePath = DataFolder + "/IntroNewsSequence.asset";
    private const string MonitorFolder = "Assets/Data/Monitor";
    private const string SourceProfilePath = MonitorFolder + "/MonitorCRT_Playground.asset";
    private const string NewsProfilePath = MonitorFolder + "/MonitorCRT_News.asset";
    private const string MaterialFolder = "Assets/Materials";
    private const string CrtMaterialPath = MaterialFolder + "/IntroNewsCRTDisplay.mat";
    private const string StaticMaterialPath = MaterialFolder + "/IntroNewsStatic.mat";
    private const string SoundEssentialsPath = "Assets/Sounds/SoundEssentials.prefab";

    [MenuItem("Darkweb/Intro/Setup News Intro")]
    public static void SetupNewsIntro()
    {
        if (!Application.isBatchMode
            && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        EnsureFolder(PrefabFolder);
        EnsureFolder(DataFolder);
        EnsureFolder(MonitorFolder);
        EnsureFolder(MaterialFolder);

        IntroNewsSequenceSO sequence = CreateSequenceIfMissing();
        MonitorCRTProfileSO profile = CreateNewsProfileIfMissing();
        Material crtMaterial = CreateMaterialIfMissing(
            CrtMaterialPath,
            "Darkweb/Intro/NewsCRTDisplay");
        Material staticMaterial = CreateMaterialIfMissing(
            StaticMaterialPath,
            "Darkweb/Intro/NewsStatic");
        GameObject soundEssentials =
            AssetDatabase.LoadAssetAtPath<GameObject>(SoundEssentialsPath);

        if (soundEssentials == null)
        {
            throw new InvalidOperationException(
                "SoundEssentials is missing.");
        }

        GameObject prefab = CreateOrReplacePrefab(
            sequence,
            profile,
            crtMaterial,
            staticMaterial,
            soundEssentials);
        CreateOrReplaceScene(prefab);
        UpdateTitleScene();
        UpdateBuildSettings();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Debug.Log("IntroNewsScene and its news presentation assets were created.");
    }

    public static void SetupNewsIntroBatch()
    {
        SetupNewsIntro();
    }

    private static IntroNewsSequenceSO CreateSequenceIfMissing()
    {
        IntroNewsSequenceSO existing =
            AssetDatabase.LoadAssetAtPath<IntroNewsSequenceSO>(SequencePath);
        if (existing != null)
            return existing;

        IntroNewsSequenceSO sequence =
            ScriptableObject.CreateInstance<IntroNewsSequenceSO>();
        sequence.name = "IntroNewsSequence";
        AssetDatabase.CreateAsset(sequence, SequencePath);
        return sequence;
    }

    private static MonitorCRTProfileSO CreateNewsProfileIfMissing()
    {
        MonitorCRTProfileSO existing =
            AssetDatabase.LoadAssetAtPath<MonitorCRTProfileSO>(NewsProfilePath);
        if (existing != null)
            return existing;

        MonitorCRTProfileSO source =
            AssetDatabase.LoadAssetAtPath<MonitorCRTProfileSO>(SourceProfilePath);
        MonitorCRTProfileSO profile = source != null
            ? UnityEngine.Object.Instantiate(source)
            : ScriptableObject.CreateInstance<MonitorCRTProfileSO>();
        profile.name = "MonitorCRT_News";
        AssetDatabase.CreateAsset(profile, NewsProfilePath);

        SerializedObject serialized = new SerializedObject(profile);
        SetBool(serialized, "curvatureEnabled", true);
        SetFloat(serialized, "curvature", 0.018f);
        SetFloat(serialized, "waveIntervalMin", 0.6f);
        SetFloat(serialized, "waveIntervalMax", 1.5f);
        SetFloat(serialized, "waveDurationMin", 0.18f);
        SetFloat(serialized, "waveDurationMax", 0.35f);
        SetFloat(serialized, "glitchCheckIntervalMin", 0.6f);
        SetFloat(serialized, "glitchCheckIntervalMax", 1.5f);
        SetFloat(serialized, "glitchTriggerChance", 1f);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        profile.ClampValues();
        EditorUtility.SetDirty(profile);
        return profile;
    }

    private static Material CreateMaterialIfMissing(
        string path,
        string shaderName)
    {
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
            return existing;

        Shader shader = Shader.Find(shaderName);
        if (shader == null)
        {
            throw new InvalidOperationException(
                $"Required shader '{shaderName}' was not found.");
        }

        Material material = new Material(shader)
        {
            name = System.IO.Path.GetFileNameWithoutExtension(path)
        };
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static GameObject CreateOrReplacePrefab(
        IntroNewsSequenceSO sequence,
        MonitorCRTProfileSO profile,
        Material crtMaterial,
        Material staticMaterial,
        GameObject soundEssentials)
    {
        GameObject root = new GameObject("IntroNewsScreen");
        IntroNewsSceneController controller =
            root.AddComponent<IntroNewsSceneController>();

        Camera sourceCamera = CreateSourceCamera(root.transform);
        Camera displayCamera = CreateDisplayCamera(root.transform);
        Canvas sourceCanvas = CreateCanvas(
            "NewsSourceCanvas",
            root.transform,
            RenderMode.ScreenSpaceCamera,
            new Vector2(1200f, 900f));
        sourceCanvas.worldCamera = sourceCamera;
        sourceCanvas.planeDistance = 1f;

        RectTransform photoViewport = CreateRect(
            "PhotoViewport",
            sourceCanvas.transform);
        Stretch(photoViewport);
        photoViewport.gameObject.AddComponent<RectMask2D>();

        Image photoImage = CreateImage(
            "Photo",
            photoViewport,
            Color.white);
        Stretch(photoImage.rectTransform);
        photoImage.preserveAspect = false;
        photoImage.raycastTarget = false;
        AspectRatioFitter photoAspectFitter =
            photoImage.gameObject.AddComponent<AspectRatioFitter>();
        photoAspectFitter.aspectMode =
            AspectRatioFitter.AspectMode.EnvelopeParent;
        photoAspectFitter.aspectRatio = 4f / 3f;

        RawImage staticOverlay = CreateRawImage(
            "StaticOverlay",
            sourceCanvas.transform,
            new Color(1f, 1f, 1f, 0f));
        Stretch(staticOverlay.rectTransform);
        staticOverlay.texture = Texture2D.whiteTexture;
        staticOverlay.material = staticMaterial;
        staticOverlay.raycastTarget = false;

        Canvas presentationCanvas = CreateCanvas(
            "PresentationCanvas",
            root.transform,
            RenderMode.ScreenSpaceCamera,
            new Vector2(1920f, 1080f));
        presentationCanvas.worldCamera = displayCamera;
        presentationCanvas.planeDistance = 1f;
        presentationCanvas.sortingOrder = 0;

        Image background = CreateImage(
            "BlackBackground",
            presentationCanvas.transform,
            Color.black);
        Stretch(background.rectTransform);
        background.raycastTarget = false;

        RectTransform screenRoot = CreateRect(
            "CrtScreenRoot",
            presentationCanvas.transform);
        SetCenteredSize(screenRoot, new Vector2(1200f, 900f));
        CanvasGroup screenCanvasGroup = screenRoot.gameObject.AddComponent<CanvasGroup>();

        RawImage output = CreateRawImage(
            "CrtOutput",
            screenRoot,
            Color.white);
        Stretch(output.rectTransform);
        output.material = crtMaterial;
        output.raycastTarget = false;

        IntroNewsCrtPresenter presenter =
            output.gameObject.AddComponent<IntroNewsCrtPresenter>();
        SerializedObject presenterSerialized = new SerializedObject(presenter);
        SetReference(presenterSerialized, "output", output);
        SetReference(presenterSerialized, "crtProfile", profile);
        SetReference(presenterSerialized, "materialTemplate", crtMaterial);
        presenterSerialized.ApplyModifiedPropertiesWithoutUndo();

        Image lineImage = CreateImage(
            "PowerLine",
            presentationCanvas.transform,
            new Color(0.88f, 0.95f, 0.92f, 1f));
        RectTransform powerLine = lineImage.rectTransform;
        SetCenteredSize(powerLine, new Vector2(1200f, 4f));
        lineImage.raycastTarget = false;
        CanvasGroup lineCanvasGroup =
            lineImage.gameObject.AddComponent<CanvasGroup>();
        lineImage.gameObject.SetActive(false);

        SerializedObject controllerSerialized = new SerializedObject(controller);
        SetString(controllerSerialized, "nextSceneName", "IntroSignatureScene");
        SetReference(controllerSerialized, "sequence", sequence);
        SetReference(controllerSerialized, "sourceCamera", sourceCamera);
        SetReference(controllerSerialized, "photoImage", photoImage);
        SetReference(controllerSerialized, "photoTransform", photoImage.rectTransform);
        SetReference(controllerSerialized, "staticOverlay", staticOverlay);
        SetReference(controllerSerialized, "staticMaterialTemplate", staticMaterial);
        SetReference(controllerSerialized, "soundEssentialsPrefab", soundEssentials);
        SetReference(controllerSerialized, "crtPresenter", presenter);
        SetReference(controllerSerialized, "crtScreenRoot", screenRoot);
        SetReference(controllerSerialized, "crtScreenCanvasGroup", screenCanvasGroup);
        SetReference(controllerSerialized, "powerLine", powerLine);
        SetReference(controllerSerialized, "powerLineCanvasGroup", lineCanvasGroup);
        controllerSerialized.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        if (prefab == null)
            throw new InvalidOperationException("Failed to create IntroNewsScreen prefab.");
        return prefab;
    }

    private static Camera CreateSourceCamera(Transform parent)
    {
        GameObject cameraObject = new GameObject("NewsSourceCamera");
        cameraObject.transform.SetParent(parent, false);
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.orthographic = true;
        camera.orthographicSize = 5f;
        camera.nearClipPlane = 0.01f;
        camera.farClipPlane = 100f;
        camera.allowHDR = false;
        camera.allowMSAA = false;
        return camera;
    }

    private static Camera CreateDisplayCamera(Transform parent)
    {
        GameObject cameraObject = new GameObject("DisplayCamera");
        cameraObject.transform.SetParent(parent, false);
        cameraObject.tag = "MainCamera";
        Camera camera = cameraObject.AddComponent<Camera>();
        cameraObject.AddComponent<AudioListener>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.orthographic = true;
        camera.orthographicSize = 5f;
        camera.nearClipPlane = 0.01f;
        camera.farClipPlane = 100f;
        camera.allowHDR = false;
        camera.allowMSAA = false;
        camera.targetDisplay = 0;
        return camera;
    }

    private static Canvas CreateCanvas(
        string name,
        Transform parent,
        RenderMode renderMode,
        Vector2 referenceResolution)
    {
        GameObject canvasObject = new GameObject(name);
        canvasObject.transform.SetParent(parent, false);
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = renderMode;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = referenceResolution;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        return canvas;
    }

    private static Image CreateImage(
        string name,
        Transform parent,
        Color color)
    {
        RectTransform rect = CreateRect(name, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    private static RawImage CreateRawImage(
        string name,
        Transform parent,
        Color color)
    {
        RectTransform rect = CreateRect(name, parent);
        RawImage image = rect.gameObject.AddComponent<RawImage>();
        image.color = color;
        return image;
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        GameObject gameObject = new GameObject(
            name,
            typeof(RectTransform));
        RectTransform rect = gameObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
    }

    private static void SetCenteredSize(RectTransform rect, Vector2 size)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;
        rect.localScale = Vector3.one;
    }

    private static void CreateOrReplaceScene(GameObject prefab)
    {
        Scene scene = EditorSceneManager.NewScene(
            NewSceneSetup.EmptyScene,
            NewSceneMode.Single);
        GameObject instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
        if (instance == null)
            throw new InvalidOperationException("Failed to instantiate IntroNewsScreen.");
        SceneManager.MoveGameObjectToScene(instance, scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
    }

    private static void UpdateTitleScene()
    {
        Scene scene = EditorSceneManager.OpenScene(
            TitleScenePath,
            OpenSceneMode.Single);
        TitleMenuController controller =
            UnityEngine.Object.FindFirstObjectByType<TitleMenuController>(
                FindObjectsInactive.Include);
        if (controller == null)
            throw new InvalidOperationException("TitleMenuController is missing.");

        SerializedObject serialized = new SerializedObject(controller);
        SetString(serialized, "introSceneName", "IntroNewsScene");
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(controller);
        EditorSceneManager.SaveScene(scene);
    }

    private static void UpdateBuildSettings()
    {
        List<EditorBuildSettingsScene> scenes =
            new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        scenes.RemoveAll(scene => scene.path == ScenePath);

        int titleIndex = scenes.FindIndex(scene => scene.path == TitleScenePath);
        int insertIndex = titleIndex >= 0 ? titleIndex + 1 : 0;
        scenes.Insert(insertIndex, new EditorBuildSettingsScene(ScenePath, true));

        int newsIndex = scenes.FindIndex(scene => scene.path == ScenePath);
        int signatureIndex = scenes.FindIndex(scene => scene.path == SignatureScenePath);
        if (signatureIndex >= 0 && signatureIndex != newsIndex + 1)
        {
            EditorBuildSettingsScene signature = scenes[signatureIndex];
            scenes.RemoveAt(signatureIndex);
            newsIndex = scenes.FindIndex(scene => scene.path == ScenePath);
            scenes.Insert(newsIndex + 1, signature);
        }

        EditorBuildSettings.scenes = scenes.ToArray();
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        string parent = System.IO.Path.GetDirectoryName(path)
            ?.Replace('\\', '/');
        string folder = System.IO.Path.GetFileName(path);
        if (string.IsNullOrEmpty(parent) || string.IsNullOrEmpty(folder))
            throw new InvalidOperationException($"Invalid asset folder '{path}'.");
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, folder);
    }

    private static void SetReference(
        SerializedObject serialized,
        string propertyName,
        UnityEngine.Object value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property == null)
            throw new MissingFieldException(serialized.targetObject.GetType().Name, propertyName);
        property.objectReferenceValue = value;
    }

    private static void SetString(
        SerializedObject serialized,
        string propertyName,
        string value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property == null)
            throw new MissingFieldException(serialized.targetObject.GetType().Name, propertyName);
        property.stringValue = value;
    }

    private static void SetFloat(
        SerializedObject serialized,
        string propertyName,
        float value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property == null)
            throw new MissingFieldException(serialized.targetObject.GetType().Name, propertyName);
        property.floatValue = value;
    }

    private static void SetBool(
        SerializedObject serialized,
        string propertyName,
        bool value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property == null)
            throw new MissingFieldException(serialized.targetObject.GetType().Name, propertyName);
        property.boolValue = value;
    }
}
#endif
