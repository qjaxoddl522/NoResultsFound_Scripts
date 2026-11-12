#if UNITY_EDITOR
using System;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

[InitializeOnLoad]
public static class EndingEpilogueOutroSetupEditor
{
    private const string MainPrefabPath =
        "Assets/Prefabs/Ending/EndingEpilogueScreen.prefab";
    private const string EndCardPrefabPath =
        "Assets/Prefabs/Ending/EndingEpilogueEndCardScreen.prefab";
    private const string ThankYouPrefabPath =
        "Assets/Prefabs/Ending/EndingEpilogueThankYouScreen.prefab";
    private const string FinalImagesPrefabPath =
        "Assets/Prefabs/Ending/EndingEpilogueFinalImagesScreen.prefab";
    private const string RasterFontPath = "Assets/Fonts/Galmuri11 RASTER.asset";
    private const string SdfFontPath = "Assets/Fonts/Galmuri14 SDF.asset";

    static EndingEpilogueOutroSetupEditor()
    {
        EditorApplication.update += TryEnsureSetupAfterCompilation;
    }

    [MenuItem("Darkweb/Ending/Setup Epilogue Outro Screens")]
    public static void EnsureSetup()
    {
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SdfFontPath)
            ?? AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(RasterFontPath);
        if (font == null)
            throw new InvalidOperationException("No TMP font is available for epilogue outro screens.");

        GameObject endCardPrefab = LoadOrCreateTextScreen(
            EndCardPrefabPath,
            "EndCardScreen",
            font,
            72f,
            "The End",
            "The End");
        GameObject thankYouPrefab = LoadOrCreateTextScreen(
            ThankYouPrefabPath,
            "ThankYouScreen",
            font,
            42f,
            "플레이해주셔서 감사합니다.",
            "Thank you for playing.");
        GameObject finalImagesPrefab = LoadOrCreateFinalImagesScreen();

        GameObject mainRoot = PrefabUtility.LoadPrefabContents(MainPrefabPath);
        try
        {
            EndingEpilogueSceneController controller =
                mainRoot.GetComponent<EndingEpilogueSceneController>();
            Transform canvas = mainRoot.transform.Find("EpiloguePresentationCanvas");
            if (controller == null || canvas == null)
            {
                throw new InvalidOperationException(
                    "EndingEpilogueScreen prefab is missing its controller or presentation canvas.");
            }

            EndingEpilogueOutroScreen endCard = EnsureNestedScreen(
                canvas,
                "EndCardScreen",
                endCardPrefab);
            EndingEpilogueOutroScreen thankYou = EnsureNestedScreen(
                canvas,
                "ThankYouScreen",
                thankYouPrefab);
            EndingEpilogueOutroScreen finalImages = EnsureNestedScreen(
                canvas,
                "FinalImagesScreen",
                finalImagesPrefab);

            endCard.transform.SetAsLastSibling();
            thankYou.transform.SetAsLastSibling();
            finalImages.transform.SetAsLastSibling();
            HideNestedScreenInScene(endCard);
            HideNestedScreenInScene(thankYou);
            HideNestedScreenInScene(finalImages);

            SerializedObject serialized = new SerializedObject(controller);
            SetReference(serialized, "endCardScreen", endCard);
            SetReference(serialized, "thankYouScreen", thankYou);
            SetReference(serialized, "finalImageScreen", finalImages);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(mainRoot, MainPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(mainRoot);
        }

        AssetDatabase.SaveAssets();
        Debug.Log(
            "Ending epilogue outro screens are ready. Assign the two final sprites "
            + "in EndingEpilogueFinalImagesScreen.prefab.");
    }

    private static void TryEnsureSetupAfterCompilation()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode
            || EditorApplication.isCompiling
            || EditorApplication.isUpdating)
            return;

        EditorApplication.update -= TryEnsureSetupAfterCompilation;

        if (IsSetupComplete())
            return;

        try
        {
            EnsureSetup();
        }
        catch (Exception exception)
        {
            Debug.LogError($"Could not set up ending epilogue outro screens: {exception}");
        }
    }

    private static bool IsSetupComplete()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(EndCardPrefabPath) == null
            || AssetDatabase.LoadAssetAtPath<GameObject>(ThankYouPrefabPath) == null
            || AssetDatabase.LoadAssetAtPath<GameObject>(FinalImagesPrefabPath) == null)
        {
            return false;
        }

        GameObject mainPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MainPrefabPath);
        if (mainPrefab == null)
            return true;

        EndingEpilogueSceneController controller =
            mainPrefab.GetComponent<EndingEpilogueSceneController>();
        if (controller == null)
            return false;

        SerializedObject serialized = new SerializedObject(controller);
        EndingEpilogueOutroScreen endCard = GetReference(
            serialized,
            "endCardScreen");
        EndingEpilogueOutroScreen thankYou = GetReference(
            serialized,
            "thankYouScreen");
        EndingEpilogueOutroScreen finalImages = GetReference(
            serialized,
            "finalImageScreen");
        return endCard != null
            && thankYou != null
            && finalImages != null
            && !endCard.gameObject.activeSelf
            && !thankYou.gameObject.activeSelf
            && !finalImages.gameObject.activeSelf;
    }

    private static EndingEpilogueOutroScreen GetReference(
        SerializedObject serialized,
        string name)
    {
        SerializedProperty property = serialized.FindProperty(name);
        return property?.objectReferenceValue as EndingEpilogueOutroScreen;
    }

    private static GameObject LoadOrCreateTextScreen(
        string path,
        string screenName,
        TMP_FontAsset font,
        float fontSize,
        string korean,
        string english)
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null)
            return existing;

        GameObject root = CreateScreenRoot(screenName, out CanvasGroup group);
        CreateBlackBackground(root.transform);
        TMP_Text text = CreateText(
            "MessageText",
            root.transform,
            font,
            fontSize,
            TextAlignmentOptions.Center);
        Stretch(text.rectTransform);
        text.margin = new Vector4(120f, 80f, 120f, 80f);
        text.color = Color.white;
        text.text = korean;
        text.raycastTarget = false;

        ConfigureScreen(root, group, text, korean, english, null, null);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        UnityEngine.Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject LoadOrCreateFinalImagesScreen()
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(
            FinalImagesPrefabPath);
        if (existing != null)
            return existing;

        GameObject root = CreateScreenRoot("FinalImagesScreen", out CanvasGroup group);
        CreateBlackBackground(root.transform);

        Image left = CreateImage("ImageLeft", root.transform, Color.white);
        SetAnchoredRect(
            left.rectTransform,
            new Vector2(0.5f, 0.5f),
            new Vector2(-430f, 0f),
            new Vector2(760f, 760f));
        left.preserveAspect = true;
        left.raycastTarget = false;

        Image right = CreateImage("ImageRight", root.transform, Color.white);
        SetAnchoredRect(
            right.rectTransform,
            new Vector2(0.5f, 0.5f),
            new Vector2(430f, 0f),
            new Vector2(760f, 760f));
        right.preserveAspect = true;
        right.raycastTarget = false;

        ConfigureScreen(root, group, null, string.Empty, string.Empty, left, right);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, FinalImagesPrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject CreateScreenRoot(
        string name,
        out CanvasGroup canvasGroup)
    {
        GameObject root = new GameObject(name, typeof(RectTransform));
        Stretch(root.GetComponent<RectTransform>());
        canvasGroup = root.AddComponent<CanvasGroup>();
        canvasGroup.alpha = 1f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
        root.AddComponent<EndingEpilogueOutroScreen>();
        return root;
    }

    private static void ConfigureScreen(
        GameObject root,
        CanvasGroup group,
        TMP_Text text,
        string korean,
        string english,
        Image left,
        Image right)
    {
        EndingEpilogueOutroScreen screen =
            root.GetComponent<EndingEpilogueOutroScreen>();
        SerializedObject serialized = new SerializedObject(screen);
        SetReference(serialized, "canvasGroup", group);
        SetReference(serialized, "localizedText", text);
        SetReference(serialized, "leftImage", left);
        SetReference(serialized, "rightImage", right);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        screen.Editor_ConfigureLegacyText(korean, english);
        EditorUtility.SetDirty(screen);
    }

    private static EndingEpilogueOutroScreen EnsureNestedScreen(
        Transform parent,
        string name,
        GameObject prefab)
    {
        Transform existing = parent.Find(name);
        if (existing != null)
        {
            EndingEpilogueOutroScreen existingScreen =
                existing.GetComponent<EndingEpilogueOutroScreen>();
            if (existingScreen != null)
                return existingScreen;
        }

        GameObject instance = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
        if (instance == null)
            throw new InvalidOperationException($"Could not instantiate outro prefab '{name}'.");
        instance.name = name;
        return instance.GetComponent<EndingEpilogueOutroScreen>();
    }

    private static void HideNestedScreenInScene(
        EndingEpilogueOutroScreen screen)
    {
        if (screen == null || screen.CanvasGroup == null)
            return;

        screen.CanvasGroup.alpha = 0f;
        screen.CanvasGroup.interactable = false;
        screen.CanvasGroup.blocksRaycasts = false;
        screen.gameObject.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(
            screen.CanvasGroup);
        PrefabUtility.RecordPrefabInstancePropertyModifications(
            screen.gameObject);
    }

    private static void CreateBlackBackground(Transform parent)
    {
        Image background = CreateImage("BlackBackground", parent, Color.black);
        Stretch(background.rectTransform);
        background.raycastTarget = false;
    }

    private static TMP_Text CreateText(
        string name,
        Transform parent,
        TMP_FontAsset font,
        float fontSize,
        TextAlignmentOptions alignment)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform));
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
        text.font = font;
        text.fontSize = fontSize;
        text.alignment = alignment;
        return text;
    }

    private static Image CreateImage(string name, Transform parent, Color color)
    {
        GameObject imageObject = new GameObject(name, typeof(RectTransform));
        RectTransform rect = imageObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Image image = imageObject.AddComponent<Image>();
        image.color = color;
        return image;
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

    private static void SetReference(
        SerializedObject serialized,
        string propertyName,
        UnityEngine.Object value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property == null)
        {
            throw new MissingFieldException(
                serialized.targetObject.GetType().Name,
                propertyName);
        }
        property.objectReferenceValue = value;
    }

    private static void SetString(
        SerializedObject serialized,
        string propertyName,
        string value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property == null)
        {
            throw new MissingFieldException(
                serialized.targetObject.GetType().Name,
                propertyName);
        }
        property.stringValue = value;
    }
}
#endif
