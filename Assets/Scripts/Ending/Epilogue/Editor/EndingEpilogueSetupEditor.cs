#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class EndingEpilogueSetupEditor
{
    private const string ScenePath = "Assets/Scenes/EndingEpilogueScene.unity";
    private const string EndingChoiceScenePath = "Assets/Scenes/EndingChoiceScene.unity";
    private const string PrefabFolder = "Assets/Prefabs/Ending";
    private const string PrefabPath = PrefabFolder + "/EndingEpilogueScreen.prefab";
    private const string DataFolder = "Assets/Data/Ending";
    private const string SealSequencePath = DataFolder + "/EndingSealEpilogue.asset";
    private const string DisclosureSequencePath = DataFolder + "/EndingDisclosureEpilogue.asset";
    private const string NewsProfilePath = "Assets/Data/Monitor/MonitorCRT_News.asset";
    private const string CrtMaterialPath = "Assets/Materials/IntroNewsCRTDisplay.mat";
    private const string StaticMaterialPath = "Assets/Materials/IntroNewsStatic.mat";
    private const string RasterFontPath = "Assets/Fonts/Galmuri11 RASTER.asset";
    private const string SdfFontPath = "Assets/Fonts/Galmuri11 SDF.asset";
    private const string SoundEssentialsPath = "Assets/Sounds/SoundEssentials.prefab";

    [MenuItem("Darkweb/Ending/Setup Ending Epilogue")]
    public static void SetupEndingEpilogue()
    {
        if (!Application.isBatchMode
            && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        EnsureFolder(PrefabFolder);
        EnsureFolder(DataFolder);

        EndingEpilogueSequenceSO sealSequence =
            CreateSequenceIfMissing(SealSequencePath, "EndingSealEpilogue", 8);
        EndingEpilogueSequenceSO disclosureSequence =
            CreateSequenceIfMissing(
                DisclosureSequencePath,
                "EndingDisclosureEpilogue",
                9);
        MonitorCRTProfileSO crtProfile =
            AssetDatabase.LoadAssetAtPath<MonitorCRTProfileSO>(NewsProfilePath);
        Material crtMaterial = AssetDatabase.LoadAssetAtPath<Material>(CrtMaterialPath);
        Material staticMaterial =
            AssetDatabase.LoadAssetAtPath<Material>(StaticMaterialPath);
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(RasterFontPath)
            ?? AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SdfFontPath);
        GameObject soundEssentials =
            AssetDatabase.LoadAssetAtPath<GameObject>(SoundEssentialsPath);

        if (crtProfile == null
            || crtMaterial == null
            || staticMaterial == null
            || soundEssentials == null)
        {
            throw new InvalidOperationException(
                "Ending epilogue CRT visual or audio dependencies are missing. "
                + "Run Darkweb/Intro/Setup News Intro first and verify SoundEssentials.");
        }

        GameObject prefab = CreateOrReplacePrefab(
            sealSequence,
            disclosureSequence,
            crtProfile,
            crtMaterial,
            staticMaterial,
            font,
            soundEssentials);
        CreateOrReplaceScene(prefab);
        EndingEpilogueOutroSetupEditor.EnsureSetup();
        UpdateEndingChoiceSceneReference();
        UpdateBuildSettings();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Debug.Log(
            "EndingEpilogueScene was created. Add photos and localized paragraphs "
            + "to EndingSealEpilogue and EndingDisclosureEpilogue.");
    }

    public static void SetupEndingEpilogueBatch()
    {
        SetupEndingEpilogue();
    }

    private static EndingEpilogueSequenceSO CreateSequenceIfMissing(
        string path,
        string assetName,
        int endingNumber)
    {
        EndingEpilogueSequenceSO existing =
            AssetDatabase.LoadAssetAtPath<EndingEpilogueSequenceSO>(path);
        if (existing != null)
            return existing;

        EndingEpilogueSequenceSO sequence =
            ScriptableObject.CreateInstance<EndingEpilogueSequenceSO>();
        sequence.name = assetName;
        sequence.Editor_Configure(endingNumber, Array.Empty<EndingEpilogueSlide>());
        AssetDatabase.CreateAsset(sequence, path);
        return sequence;
    }

    private static GameObject CreateOrReplacePrefab(
        EndingEpilogueSequenceSO sealSequence,
        EndingEpilogueSequenceSO disclosureSequence,
        MonitorCRTProfileSO crtProfile,
        Material crtMaterial,
        Material staticMaterial,
        TMP_FontAsset font,
        GameObject soundEssentials)
    {
        GameObject root = new GameObject("EndingEpilogueScreen");
        EndingEpilogueSceneController controller =
            root.AddComponent<EndingEpilogueSceneController>();

        Camera sourceCamera = CreateCamera("EpilogueSourceCamera", root.transform, false);
        Camera displayCamera = CreateCamera("EpilogueDisplayCamera", root.transform, true);

        Canvas sourceCanvas = CreateCanvas(
            "EpilogueSourceCanvas",
            root.transform,
            sourceCamera,
            new Vector2(1200f, 900f));
        RectTransform photoViewport = CreateRect(
            "PhotoViewport",
            sourceCanvas.transform);
        Stretch(photoViewport);
        photoViewport.gameObject.AddComponent<RectMask2D>();

        Image photo = CreateImage("Photo", photoViewport, Color.white);
        Stretch(photo.rectTransform);
        photo.preserveAspect = false;
        photo.raycastTarget = false;
        AspectRatioFitter photoFitter = photo.gameObject.AddComponent<AspectRatioFitter>();
        photoFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        photoFitter.aspectRatio = 4f / 3f;

        RawImage staticOverlay = CreateRawImage(
            "StaticOverlay",
            sourceCanvas.transform,
            new Color(1f, 1f, 1f, 0f));
        Stretch(staticOverlay.rectTransform);
        staticOverlay.texture = Texture2D.whiteTexture;
        staticOverlay.material = staticMaterial;
        staticOverlay.raycastTarget = false;

        Canvas presentationCanvas = CreateCanvas(
            "EpiloguePresentationCanvas",
            root.transform,
            displayCamera,
            new Vector2(1920f, 1080f));
        Image background = CreateImage(
            "BlackBackground",
            presentationCanvas.transform,
            Color.black);
        Stretch(background.rectTransform);
        background.raycastTarget = false;

        RectTransform contentRoot = CreateRect(
            "PresentationContent",
            presentationCanvas.transform);
        Stretch(contentRoot);
        CanvasGroup contentCanvasGroup =
            contentRoot.gameObject.AddComponent<CanvasGroup>();

        RectTransform crtRoot = CreateRect("CrtScreenRoot", contentRoot);
        SetAnchoredRect(
            crtRoot,
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, 175f),
            new Vector2(760f, 570f));
        CanvasGroup crtCanvasGroup = crtRoot.gameObject.AddComponent<CanvasGroup>();

        RawImage crtOutput = CreateRawImage("CrtOutput", crtRoot, Color.white);
        Stretch(crtOutput.rectTransform);
        crtOutput.material = crtMaterial;
        crtOutput.raycastTarget = false;
        IntroNewsCrtPresenter presenter =
            crtOutput.gameObject.AddComponent<IntroNewsCrtPresenter>();
        SerializedObject presenterSerialized = new SerializedObject(presenter);
        SetReference(presenterSerialized, "output", crtOutput);
        SetReference(presenterSerialized, "crtProfile", crtProfile);
        SetReference(presenterSerialized, "materialTemplate", crtMaterial);
        presenterSerialized.ApplyModifiedPropertiesWithoutUndo();

        TMP_Text narrative = CreateText(
            "NarrativeText",
            contentRoot,
            font,
            32f,
            TextAlignmentOptions.TopLeft);
        SetAnchoredRect(
            narrative.rectTransform,
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, -285f),
            new Vector2(1040f, 205f));
        narrative.color = Color.white;
        narrative.textWrappingMode = TextWrappingModes.NoWrap;
        narrative.overflowMode = TextOverflowModes.Overflow;
        narrative.raycastTarget = false;

        TMP_Text continueText = CreateText(
            "ContinueIndicator",
            contentRoot,
            font,
            26f,
            TextAlignmentOptions.Center);
        continueText.text = "▼";
        continueText.color = new Color(0.55f, 0.78f, 1f, 1f);
        SetAnchoredRect(
            continueText.rectTransform,
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, -415f),
            new Vector2(60f, 40f));
        continueText.gameObject.AddComponent<CanvasGroup>();

        Image blackout = CreateImage(
            "FullscreenBlackout",
            presentationCanvas.transform,
            Color.black);
        Stretch(blackout.rectTransform);
        blackout.raycastTarget = true;
        blackout.transform.SetAsLastSibling();

        SerializedObject controllerSerialized = new SerializedObject(controller);
        SetString(controllerSerialized, "titleSceneName", "TitleScene");
        SetReference(controllerSerialized, "sealSequence", sealSequence);
        SetReference(controllerSerialized, "disclosureSequence", disclosureSequence);
        SetReference(controllerSerialized, "sourceCamera", sourceCamera);
        SetReference(controllerSerialized, "photoImage", photo);
        SetReference(controllerSerialized, "staticOverlay", staticOverlay);
        SetReference(controllerSerialized, "staticMaterialTemplate", staticMaterial);
        SetReference(controllerSerialized, "soundEssentialsPrefab", soundEssentials);
        controllerSerialized.FindProperty(
            "epilogueBgmFadeInDuration").floatValue = 2f;
        controllerSerialized.FindProperty(
            "epilogueBgmFadeOutDuration").floatValue = 2f;
        SetReference(controllerSerialized, "crtPresenter", presenter);
        SetReference(controllerSerialized, "crtScreenCanvasGroup", crtCanvasGroup);
        SetReference(controllerSerialized, "narrativeText", narrative);
        SetReference(controllerSerialized, "continueIndicator", continueText.gameObject);
        SetReference(controllerSerialized, "presentationCanvasGroup", contentCanvasGroup);
        SetReference(controllerSerialized, "fullscreenBlackout", blackout);
        SetReference(controllerSerialized, "centeredNarrativeFont", font);
        controllerSerialized.FindProperty(
            "centeredNarrativeStartDelay").floatValue = 1f;
        controllerSerialized.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        if (prefab == null)
            throw new InvalidOperationException("Failed to create EndingEpilogueScreen prefab.");
        return prefab;
    }

    private static Camera CreateCamera(string name, Transform parent, bool mainCamera)
    {
        GameObject cameraObject = new GameObject(name);
        cameraObject.transform.SetParent(parent, false);
        if (mainCamera)
            cameraObject.tag = "MainCamera";
        Camera camera = cameraObject.AddComponent<Camera>();
        if (mainCamera)
            cameraObject.AddComponent<AudioListener>();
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

    private static Canvas CreateCanvas(
        string name,
        Transform parent,
        Camera camera,
        Vector2 referenceResolution)
    {
        GameObject canvasObject = new GameObject(name);
        canvasObject.transform.SetParent(parent, false);
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 1f;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = referenceResolution;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        return canvas;
    }

    private static TMP_Text CreateText(
        string name,
        Transform parent,
        TMP_FontAsset font,
        float fontSize,
        TextAlignmentOptions alignment)
    {
        RectTransform rect = CreateRect(name, parent);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = font;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.text = string.Empty;
        return text;
    }

    private static Image CreateImage(string name, Transform parent, Color color)
    {
        RectTransform rect = CreateRect(name, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    private static RawImage CreateRawImage(string name, Transform parent, Color color)
    {
        RectTransform rect = CreateRect(name, parent);
        RawImage image = rect.gameObject.AddComponent<RawImage>();
        image.color = color;
        return image;
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        GameObject gameObject = new GameObject(name, typeof(RectTransform));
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

    private static void SetAnchoredRect(
        RectTransform rect,
        Vector2 anchor,
        Vector2 position,
        Vector2 size)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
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
            throw new InvalidOperationException("Failed to instantiate EndingEpilogueScreen.");
        SceneManager.MoveGameObjectToScene(instance, scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
    }

    private static void UpdateEndingChoiceSceneReference()
    {
        Scene scene = EditorSceneManager.OpenScene(
            EndingChoiceScenePath,
            OpenSceneMode.Single);
        EndingChoiceSceneController controller =
            UnityEngine.Object.FindFirstObjectByType<EndingChoiceSceneController>(
                FindObjectsInactive.Include);
        if (controller == null)
            throw new InvalidOperationException("EndingChoiceSceneController is missing.");

        SerializedObject serialized = new SerializedObject(controller);
        SetString(serialized, "endingEpilogueSceneName", "EndingEpilogueScene");
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(controller);
        EditorSceneManager.SaveScene(scene);
    }

    private static void UpdateBuildSettings()
    {
        List<EditorBuildSettingsScene> scenes =
            new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        scenes.RemoveAll(scene => scene.path == ScenePath);

        int endingChoiceIndex = scenes.FindIndex(
            scene => scene.path == EndingChoiceScenePath);
        int insertIndex = endingChoiceIndex >= 0
            ? endingChoiceIndex + 1
            : scenes.Count;
        scenes.Insert(insertIndex, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
        string folder = System.IO.Path.GetFileName(path);
        if (string.IsNullOrWhiteSpace(parent) || string.IsNullOrWhiteSpace(folder))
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
}
#endif
