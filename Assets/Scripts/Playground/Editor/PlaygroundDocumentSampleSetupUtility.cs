#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class PlaygroundDocumentSampleSetupUtility
{
    private const string MenuRoot = "Tools/Darkweb/Playground/Documents";
    private const string PrefabFolderPath = "Assets/Prefabs/Playground/Documents";
    private const string DataFolderPath = "Assets/Data/Playground/Documents";

    private const string OverlayPrefabPath = PrefabFolderPath + "/PlaygroundDocumentBundleOverlay.prefab";
    private const string CardPrefabPath = PrefabFolderPath + "/PlaygroundDocumentCard.prefab";
    private const string NdaPrefabPath = PrefabFolderPath + "/Document_NDA.prefab";
    private const string EmploymentPrefabPath = PrefabFolderPath + "/Document_EmploymentContract.prefab";
    private const string CodeTablePrefabPath = PrefabFolderPath + "/Document_CodeTable.prefab";
    private const string InteractablePrefabPath = PrefabFolderPath + "/ExampleDocumentEnvelopeInteractable.prefab";
    private const string DefinitionPath = DataFolderPath + "/SungHyunEnvelopeDocuments.asset";

    private const string UiFontPath = "Assets/Fonts/NanumGothicCoding-Regular SDF.asset";
    private const string PaperFontPath = "Assets/Fonts/NanumMyeongjo SDF.asset";

    private static readonly Vector2 DocumentSize = new Vector2(620f, 880f);

    [MenuItem(MenuRoot + "/Create Or Update Editable Sample Setup")]
    public static void CreateOrUpdateEditableSampleSetup()
    {
        SampleAssets assets = CreateOrUpdateSampleAssets(true);
        Debug.Log(
            "Playground document sample setup created or updated.\n"
            + OverlayPrefabPath + "\n"
            + CardPrefabPath + "\n"
            + NdaPrefabPath + "\n"
            + EmploymentPrefabPath + "\n"
            + CodeTablePrefabPath + "\n"
            + DefinitionPath + "\n"
            + InteractablePrefabPath,
            assets.Definition);
    }

    [MenuItem(MenuRoot + "/Place Overlay In Active Scene")]
    public static void PlaceOverlayInActiveScene()
    {
        SampleAssets assets = CreateOrUpdateSampleAssets(false);
        PlaygroundDocumentBundleOverlay existing = Object.FindFirstObjectByType<PlaygroundDocumentBundleOverlay>(
            FindObjectsInactive.Include);

        if (existing != null)
        {
            Selection.activeGameObject = existing.gameObject;
            EditorGUIUtility.PingObject(existing);
            Debug.Log("A PlaygroundDocumentBundleOverlay already exists in the active scene.", existing);
            return;
        }

        GameObject instance = PrefabUtility.InstantiatePrefab(assets.OverlayPrefab) as GameObject;
        if (instance == null)
        {
            Debug.LogError("Could not instantiate PlaygroundDocumentBundleOverlay prefab.");
            return;
        }

        Undo.RegisterCreatedObjectUndo(instance, "Place Playground Document Bundle Overlay");
        instance.name = "PlaygroundDocumentBundleOverlay";
        instance.SetActive(false);

        if (instance.scene.IsValid())
            EditorSceneManager.MarkSceneDirty(instance.scene);

        Selection.activeGameObject = instance;
        EditorGUIUtility.PingObject(instance);
        Debug.Log("Placed PlaygroundDocumentBundleOverlay in the active scene.", instance);
    }

    [MenuItem(MenuRoot + "/Add Document Bundle Interactable To Selected")]
    public static void AddDocumentBundleInteractableToSelected()
    {
        SampleAssets assets = CreateOrUpdateSampleAssets(false);
        int changedCount = 0;

        foreach (GameObject target in Selection.gameObjects)
        {
            if (target == null)
                continue;

            if (EditorUtility.IsPersistent(target))
            {
                Debug.LogWarning("Select scene GameObjects to add the document bundle interactable.", target);
                continue;
            }

            Undo.RecordObject(target, "Configure Playground Document Bundle Interactable");
            target.layer = GetInteractableLayer();

            Collider collider = target.GetComponent<Collider>();
            if (collider == null)
                collider = Undo.AddComponent<BoxCollider>(target);

            PlaygroundDocumentBundleInteractable interactable =
                target.GetComponent<PlaygroundDocumentBundleInteractable>();
            if (interactable == null)
                interactable = Undo.AddComponent<PlaygroundDocumentBundleInteractable>(target);

            ConfigureInteractable(interactable, assets.Definition);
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
                "Playground Documents",
                "Select at least one scene GameObject to configure as a document bundle interactable.",
                "OK");
            return;
        }

        Debug.Log($"Configured {changedCount} GameObject(s) as document bundle interactables.");
    }

    [MenuItem(MenuRoot + "/Add Document Bundle Interactable To Selected", true)]
    private static bool CanAddDocumentBundleInteractableToSelected()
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

        GameObject cardPrefab = CreateOrUpdateCardPrefab();
        PlaygroundDocumentCardView cardView = cardPrefab != null
            ? cardPrefab.GetComponent<PlaygroundDocumentCardView>()
            : null;

        GameObject ndaDocument = CreateOrUpdateDocumentPrefab(
            NdaPrefabPath,
            "Document_NDA",
            "비밀유지 및 외부접촉 제한 동의서",
            NdaBodyText,
            "서약자: 김성현    소속: 연구부    서명: __________",
            paperFont);

        GameObject employmentDocument = CreateOrUpdateDocumentPrefab(
            EmploymentPrefabPath,
            "Document_EmploymentContract",
            "연구부 입사계약서",
            EmploymentBodyText,
            "계약자: 김성현    담당: 대상자 관찰 및 기록    관리자: __________",
            paperFont);

        GameObject codeTableDocument = CreateOrUpdateDocumentPrefab(
            CodeTablePrefabPath,
            "Document_CodeTable",
            "입사계약서 부속 문서 A",
            CodeTableBodyText,
            "본 문서는 연구부 외부 반출을 금한다.",
            uiFont != null ? uiFont : paperFont);

        PlaygroundDocumentBundleDefinitionSO definition =
            CreateOrLoadAsset<PlaygroundDocumentBundleDefinitionSO>(DefinitionPath);
        ConfigureDefinition(definition, ndaDocument, employmentDocument, codeTableDocument);

        GameObject overlayPrefab = CreateOrUpdateOverlayPrefab(uiFont, cardView);
        GameObject interactablePrefab = CreateOrUpdateInteractablePrefab(definition);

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
            CardPrefab = cardPrefab,
            NdaDocumentPrefab = ndaDocument,
            EmploymentDocumentPrefab = employmentDocument,
            CodeTableDocumentPrefab = codeTableDocument,
            Definition = definition,
            InteractablePrefab = interactablePrefab
        };
    }

    private static GameObject CreateOrUpdateOverlayPrefab(TMP_FontAsset uiFont, PlaygroundDocumentCardView cardView)
    {
        GameObject root = new GameObject(
            "PlaygroundDocumentBundleOverlay",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster),
            typeof(CanvasGroup),
            typeof(PlaygroundDocumentBundleOverlay));
        root.layer = GetLayerOrDefault("UI");

        RectTransform rootRect = root.transform as RectTransform;
        Stretch(rootRect);

        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 4500;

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
            Color.white,
            uiFont);
        RectTransform backdropRect = backdropButton.transform as RectTransform;
        Stretch(backdropRect);
        backdropButton.transition = Selectable.Transition.None;
        Image backdropImage = backdropButton.GetComponent<Image>();

        RectTransform documentRoot = CreateUIObject("DocumentRoot", rootRect);
        Stretch(documentRoot);

        TMP_Text titleText = CreateText(
            "TitleText",
            rootRect,
            "김성현 서류봉투",
            30f,
            TextAlignmentOptions.MidlineLeft,
            Color.white,
            uiFont);
        RectTransform titleRect = titleText.rectTransform;
        titleRect.anchorMin = new Vector2(0.5f, 1f);
        titleRect.anchorMax = new Vector2(0.5f, 1f);
        titleRect.pivot = new Vector2(0f, 1f);
        titleRect.anchoredPosition = new Vector2(-720f, -48f);
        titleRect.sizeDelta = new Vector2(900f, 46f);

        Button closeButton = CreateButtonObject(
            "CloseButton",
            rootRect,
            "X",
            new Color(0.16f, 0.16f, 0.16f, 1f),
            Color.white,
            uiFont);
        RectTransform closeRect = closeButton.transform as RectTransform;
        closeRect.anchorMin = new Vector2(1f, 1f);
        closeRect.anchorMax = new Vector2(1f, 1f);
        closeRect.pivot = new Vector2(0.5f, 0.5f);
        closeRect.anchoredPosition = new Vector2(-58f, -48f);
        closeRect.sizeDelta = new Vector2(52f, 40f);

        TMP_Text hintText = CreateText(
            "HintText",
            rootRect,
            "Click a document to inspect.",
            18f,
            TextAlignmentOptions.Center,
            Color.white,
            uiFont);
        RectTransform hintRect = hintText.rectTransform;
        hintRect.anchorMin = new Vector2(0.5f, 0f);
        hintRect.anchorMax = new Vector2(0.5f, 0f);
        hintRect.pivot = new Vector2(0.5f, 0f);
        hintRect.anchoredPosition = new Vector2(0f, 40f);
        hintRect.sizeDelta = new Vector2(760f, 32f);

        PlaygroundDocumentBundleOverlay overlay = root.GetComponent<PlaygroundDocumentBundleOverlay>();
        SerializedObject serializedOverlay = new SerializedObject(overlay);
        SetObjectReference(serializedOverlay, "canvasGroup", canvasGroup);
        SetObjectReference(serializedOverlay, "documentRoot", documentRoot);
        SetObjectReference(serializedOverlay, "titleText", titleText);
        SetObjectReference(serializedOverlay, "hintText", hintText);
        SetObjectReference(serializedOverlay, "closeButton", closeButton);
        SetObjectReference(serializedOverlay, "backdropButton", backdropButton);
        SetObjectReference(serializedOverlay, "backdropImage", backdropImage);
        SetObjectReference(serializedOverlay, "cardPrefab", cardView);
        SetBool(serializedOverlay, "buildFallbackUI", false);
        SetVector2(serializedOverlay, "referenceResolution", new Vector2(1920f, 1080f));
        SetVector2(serializedOverlay, "normalCardSize", new Vector2(330f, 470f));
        SetVector2(serializedOverlay, "sideCardSize", new Vector2(215f, 305f));
        SetVector2(serializedOverlay, "expandedCardSize", new Vector2(720f, 960f));
        SetFloat(serializedOverlay, "cardSpacing", 405f);
        SetFloat(serializedOverlay, "expandedCardSpacing", 575f);
        SetFloat(serializedOverlay, "normalCardYOffset", -10f);
        SetFloat(serializedOverlay, "expandedCardYOffset", -10f);
        SetFloat(serializedOverlay, "documentContentPadding", 10f);
        serializedOverlay.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = SavePrefab(root, OverlayPrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject CreateOrUpdateCardPrefab()
    {
        GameObject root = new GameObject(
            "PlaygroundDocumentCard",
            typeof(RectTransform),
            typeof(CanvasGroup),
            typeof(Image),
            typeof(Button),
            typeof(PlaygroundDocumentCardView));
        root.layer = GetLayerOrDefault("UI");

        RectTransform rootRect = root.transform as RectTransform;
        rootRect.sizeDelta = new Vector2(330f, 470f);

        CanvasGroup group = root.GetComponent<CanvasGroup>();

        Image background = root.GetComponent<Image>();
        background.color = Color.clear;
        background.raycastTarget = true;

        Button button = root.GetComponent<Button>();
        button.targetGraphic = background;
        button.transition = Selectable.Transition.None;

        RectTransform contentRoot = CreateUIObject("ContentRoot", rootRect);
        Stretch(contentRoot);

        PlaygroundDocumentCardView view = root.GetComponent<PlaygroundDocumentCardView>();
        view.SetReferences(contentRoot, button, group, background);

        GameObject prefab = SavePrefab(root, CardPrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject CreateOrUpdateDocumentPrefab(
        string path,
        string objectName,
        string title,
        string body,
        string footer,
        TMP_FontAsset font)
    {
        GameObject root = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        root.layer = GetLayerOrDefault("UI");

        RectTransform rootRect = root.transform as RectTransform;
        rootRect.sizeDelta = DocumentSize;

        Image paper = root.GetComponent<Image>();
        paper.color = new Color(0.965f, 0.94f, 0.86f, 1f);
        paper.raycastTarget = false;

        TMP_Text titleText = CreateText(
            "Title",
            rootRect,
            title,
            29f,
            TextAlignmentOptions.MidlineLeft,
            new Color(0.08f, 0.075f, 0.065f, 1f),
            font);
        RectTransform titleRect = titleText.rectTransform;
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.offsetMin = new Vector2(52f, -92f);
        titleRect.offsetMax = new Vector2(-52f, -36f);

        TMP_Text bodyText = CreateText(
            "Body",
            rootRect,
            body,
            18f,
            TextAlignmentOptions.TopLeft,
            new Color(0.1f, 0.09f, 0.075f, 1f),
            font);
        bodyText.textWrappingMode = TextWrappingModes.Normal;
        bodyText.lineSpacing = 8f;
        RectTransform bodyRect = bodyText.rectTransform;
        bodyRect.anchorMin = Vector2.zero;
        bodyRect.anchorMax = Vector2.one;
        bodyRect.offsetMin = new Vector2(56f, 112f);
        bodyRect.offsetMax = new Vector2(-56f, -116f);

        TMP_Text footerText = CreateText(
            "Footer",
            rootRect,
            footer,
            15f,
            TextAlignmentOptions.MidlineLeft,
            new Color(0.16f, 0.13f, 0.1f, 1f),
            font);
        RectTransform footerRect = footerText.rectTransform;
        footerRect.anchorMin = new Vector2(0f, 0f);
        footerRect.anchorMax = new Vector2(1f, 0f);
        footerRect.pivot = new Vector2(0.5f, 0f);
        footerRect.offsetMin = new Vector2(56f, 44f);
        footerRect.offsetMax = new Vector2(-56f, 88f);

        GameObject prefab = SavePrefab(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject CreateOrUpdateInteractablePrefab(PlaygroundDocumentBundleDefinitionSO definition)
    {
        GameObject root = GameObject.CreatePrimitive(PrimitiveType.Cube);
        root.name = "ExampleDocumentEnvelopeInteractable";
        root.layer = GetInteractableLayer();
        root.transform.localScale = new Vector3(0.7f, 0.035f, 0.48f);

        PlaygroundDocumentBundleInteractable interactable = root.AddComponent<PlaygroundDocumentBundleInteractable>();
        ConfigureInteractable(interactable, definition);

        GameObject prefab = SavePrefab(root, InteractablePrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static void ConfigureDefinition(
        PlaygroundDocumentBundleDefinitionSO definition,
        GameObject ndaDocument,
        GameObject employmentDocument,
        GameObject codeTableDocument)
    {
        SerializedObject serializedDefinition = new SerializedObject(definition);
        SetString(serializedDefinition, "bundleId", "sung_hyun_envelope_documents");
        SetString(serializedDefinition, "displayName", "김성현 서류봉투");
        SetString(serializedDefinition, "promptText", "서류 확인");

        SerializedProperty documents = serializedDefinition.FindProperty("documentPrefabs");
        if (documents != null)
        {
            documents.arraySize = 3;
            documents.GetArrayElementAtIndex(0).objectReferenceValue = ndaDocument;
            documents.GetArrayElementAtIndex(1).objectReferenceValue = employmentDocument;
            documents.GetArrayElementAtIndex(2).objectReferenceValue = codeTableDocument;
        }

        serializedDefinition.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(definition);
    }

    private static void ConfigureInteractable(
        PlaygroundDocumentBundleInteractable interactable,
        PlaygroundDocumentBundleDefinitionSO definition)
    {
        SerializedObject serializedInteractable = new SerializedObject(interactable);
        SetObjectReference(serializedInteractable, "documentBundle", definition);
        SetObjectReference(serializedInteractable, "documentBundleOverlay", null);
        SetString(serializedInteractable, "promptOverride", string.Empty);
        SetString(serializedInteractable, "displayName", "Sealed Kraft Envelope");
        SetString(serializedInteractable, "promptText", "서류 확인");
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

    private static void SetFloat(SerializedObject serializedObject, string propertyName, float value)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property != null)
            property.floatValue = value;
    }

    private const string NdaBodyText =
@"본인은 {기관명} 연구부 소속 인원으로서 내부 대상자 관리 및 관찰 업무 중 알게 되는 모든 정보를 외부에 누설하지 않을 것을 동의한다.

1. 대상자의 이름, 나이, 성별, 신체 특징, 질병 이력, 처치 내역을 외부에 말하지 않는다.
2. 실험실, 관찰실, 격리 구역의 위치와 출입 절차를 외부에 알리지 않는다.
3. 연구부 내부 문서, 사진, 검체 기록, 면담 기록을 허가 없이 복제하지 않는다.
4. 가족 또는 지인이 본인의 업무 내용을 묻더라도 세부 사항을 설명하지 않는다.
5. 외부 기관, 언론, 수사기관, 의료기관과 접촉할 경우 즉시 상급자에게 보고한다.

본 계약은 소속 변경 또는 퇴소 이후에도 효력을 가진다.";

    private const string EmploymentBodyText =
@"제1조 소속 및 업무
김성현은 {기관명} 연구부 소속으로 배정되며 대상자 관찰, 기록, 분류 코드 작성, 처치 결과 정리를 담당한다.

제2조 기록 관리
연구부 소속 인원은 대상자의 실명 노출을 최소화하기 위해 내부 코드 체계에 따라 모든 관찰 기록을 작성한다.

제3조 자료 보안
대상자의 신체 정보, 건강 이력, 관찰 기록 및 처치 결과는 외부에 공개하거나 개인적으로 보관할 수 없다.

제4조 내부 절차
실험실, 관찰실, 격리 구역의 출입은 연구부 관리자의 승인 아래 진행한다.";

    private const string CodeTableBodyText =
@"연구대상 코드는 총 5자리로 구성한다.

[ D1 D2 D3 D4 D5 ]

D1    담당 연구원의 성씨 영문 이니셜
D2    대상자의 성씨 영문 이니셜
D3    대상자의 분류 사유
D4-D5 대상자의 만 나이

예시:
담당 연구원 김성현 / 대상자 노권태 / 분류 사유 3 / 만 29세
K N 3 2 9  ->  KN329

[분류 사유 코드표]
0  미분류 / 예비 관찰 대상
1  살인 및 살인미수
2  상해 / 폭행 / 감금
3  성범죄
4  아동 / 청소년 대상 범죄
5  마약 / 약물 유통
6  방화 / 폭발물 / 시설 파괴
7  스토킹 / 협박 / 주거침입
8  사기 / 횡령 / 금전 편취
9  내부 고발 / 조직 질서 훼손";

    private sealed class SampleAssets
    {
        public GameObject OverlayPrefab;
        public GameObject CardPrefab;
        public GameObject NdaDocumentPrefab;
        public GameObject EmploymentDocumentPrefab;
        public GameObject CodeTableDocumentPrefab;
        public PlaygroundDocumentBundleDefinitionSO Definition;
        public GameObject InteractablePrefab;
    }
}
#endif
