#if UNITY_EDITOR
using System;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;
using UnityEngine.UI;

[InitializeOnLoad]
public static class IntroSignaturePadSetupEditor
{
    private const string PrefabPath =
        "Assets/Prefabs/Intro/IntroContractWindow.prefab";
    private const string LocalizationTableName = "IntroContract";
    private const string FontPath = "Assets/Fonts/Galmuri11 SDF.asset";

    private static readonly Color PaperColor =
        new Color32(244, 242, 234, 255);
    private static readonly Color SignatureBackgroundColor =
        new Color32(231, 227, 217, 255);
    private static readonly Color InkColor =
        new Color32(43, 45, 48, 255);
    private static readonly Color MutedInkColor =
        new Color32(83, 87, 91, 150);
    private static readonly Color NavyColor =
        new Color32(19, 55, 89, 255);

    static IntroSignaturePadSetupEditor()
    {
        EditorApplication.update += TryAutomaticMigration;
    }

    [MenuItem("Darkweb/Intro/Migrate Page 4 To Handwritten Signature")]
    public static void MigratePageFour()
    {
        if (!System.IO.File.Exists(PrefabPath))
            return;

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            IntroContractController controller =
                root.GetComponent<IntroContractController>();
            Transform page = FindDescendant(root.transform, "Page4_Signature");
            if (controller == null || page == null)
            {
                Debug.LogError(
                    "Intro signature migration could not find the contract controller or page 4.");
                return;
            }

            IntroSignaturePad signaturePad =
                page.GetComponentInChildren<IntroSignaturePad>(true);
            if (signaturePad == null)
            {
                TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                    FontPath);
                signaturePad = CreateSignaturePad(page, font);
            }

            EnsureDrawingSurfaceRelay(page, signaturePad);
            IntroContractSetupEditor.EnsureNameInputOnPageFour(root);

            RepositionExistingControls(page);

            SerializedObject controllerSerialized = new SerializedObject(controller);
            controllerSerialized.FindProperty("signaturePad").objectReferenceValue =
                signaturePad;
            controllerSerialized.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        EnsureLocalization();
        AssetDatabase.SaveAssets();
        Debug.Log(
            "IntroSignature page 4 now uses a handwritten signature pad. "
            + "Pages 1-3 were left unchanged.");
    }

    public static IntroSignaturePad CreateSignaturePad(
        Transform page,
        TMP_FontAsset font)
    {
        GameObject compact = CreateUiObject(
            "SignatureInput",
            page,
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Outline),
            typeof(Button),
            typeof(IntroSignaturePad));
        SetCenteredRect(
            compact.GetComponent<RectTransform>(),
            new Vector2(0f, -180f),
            new Vector2(600f, 150f));

        Image compactBackground = compact.GetComponent<Image>();
        compactBackground.color = SignatureBackgroundColor;
        compactBackground.raycastTarget = true;
        Outline compactOutline = compact.GetComponent<Outline>();
        compactOutline.effectColor = NavyColor;
        compactOutline.effectDistance = new Vector2(1f, -1f);

        Button compactButton = compact.GetComponent<Button>();
        compactButton.targetGraphic = compactBackground;
        compactButton.transition = Selectable.Transition.ColorTint;
        compactButton.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock compactColors = compactButton.colors;
        compactColors.normalColor = Color.white;
        compactColors.highlightedColor = Color.white;
        compactColors.pressedColor = new Color(0.88f, 0.89f, 0.84f, 1f);
        compactColors.selectedColor = Color.white;
        compactColors.disabledColor = Color.white;
        compactButton.colors = compactColors;

        RawImage compactPreview = CreateRawImage(
            "SignaturePreview",
            compact.transform,
            Vector2.zero,
            Vector2.zero);
        // The saved signature texture is 1024x256 (4:1). Keep both the
        // compact document preview and expanded drawing surface at 4:1 so
        // completing the signature never stretches the handwriting.
        SetStretch(compactPreview.rectTransform, 12f, 12f, 3f, 3f);
        compactPreview.raycastTarget = false;

        TMP_Text compactPrompt = CreateText(
            "SignaturePrompt",
            compact.transform,
            font,
            17f,
            MutedInkColor,
            TextAlignmentOptions.Center,
            Vector2.zero,
            Vector2.zero);
        SetFullStretch(compactPrompt.rectTransform);
        compactPrompt.text = "서명해 주세요.";
        compactPrompt.raycastTarget = false;

        GameObject expandedRoot = CreateUiObject(
            "ExpandedSignatureEditor",
            page,
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(CanvasGroup),
            typeof(IntroSignatureOutsideClickArea));
        SetFullStretch(expandedRoot.GetComponent<RectTransform>());
        Image blocker = expandedRoot.GetComponent<Image>();
        blocker.color = new Color(0.08f, 0.09f, 0.09f, 0.16f);
        blocker.raycastTarget = true;
        CanvasGroup expandedGroup = expandedRoot.GetComponent<CanvasGroup>();

        GameObject panel = CreateUiObject(
            "SignatureEditorPanel",
            expandedRoot.transform,
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Outline));
        RectTransform panelRect = panel.GetComponent<RectTransform>();
        SetCenteredRect(
            panelRect,
            new Vector2(0f, -70f),
            new Vector2(640f, 300f));
        Image panelImage = panel.GetComponent<Image>();
        panelImage.color = PaperColor;
        panelImage.raycastTarget = true;
        Outline panelOutline = panel.GetComponent<Outline>();
        panelOutline.effectColor = new Color(0.08f, 0.1f, 0.12f, 0.75f);
        panelOutline.effectDistance = new Vector2(2f, -2f);

        GameObject drawingBackground = CreateUiObject(
            "DrawingBackground",
            panel.transform,
            typeof(CanvasRenderer),
            typeof(Image));
        SetCenteredRect(
            drawingBackground.GetComponent<RectTransform>(),
            new Vector2(0f, 35f),
            new Vector2(580f, 145f));
        Image drawingBackgroundImage = drawingBackground.GetComponent<Image>();
        drawingBackgroundImage.color = SignatureBackgroundColor;
        drawingBackgroundImage.raycastTarget = false;

        GameObject drawingObject = CreateUiObject(
            "DrawingSurface",
            panel.transform,
            typeof(CanvasRenderer),
            typeof(RawImage),
            typeof(IntroSignatureDrawingSurface));
        RectTransform drawingRect = drawingObject.GetComponent<RectTransform>();
        SetCenteredRect(
            drawingRect,
            new Vector2(0f, 35f),
            new Vector2(580f, 145f));
        RawImage drawingPreview = drawingObject.GetComponent<RawImage>();
        drawingPreview.color = Color.white;
        drawingPreview.raycastTarget = true;

        TMP_Text expandedPrompt = CreateText(
            "SignaturePrompt",
            panel.transform,
            font,
            18f,
            MutedInkColor,
            TextAlignmentOptions.Center,
            new Vector2(0f, 35f),
            new Vector2(580f, 145f));
        expandedPrompt.text = "서명해 주세요.";
        expandedPrompt.raycastTarget = false;

        GameObject cursorObject = CreateUiObject(
            "InkCursor",
            drawingObject.transform,
            typeof(CanvasRenderer),
            typeof(Image));
        RectTransform cursorRect = cursorObject.GetComponent<RectTransform>();
        cursorRect.anchorMin = cursorRect.anchorMax = new Vector2(0.5f, 0.5f);
        cursorRect.pivot = new Vector2(0.5f, 0.5f);
        cursorRect.sizeDelta = new Vector2(8f, 8f);
        Image inkCursor = cursorObject.GetComponent<Image>();
        inkCursor.color = Color.black;
        inkCursor.raycastTarget = false;
        cursorObject.SetActive(false);

        Button clearButton = CreateTextButton(
            "ClearSignatureButton",
            panel.transform,
            new Vector2(90f, -85f),
            new Vector2(178f, 48f),
            "다시 서명",
            font,
            out TMP_Text clearText);
        Button doneButton = CreateTextButton(
            "DoneSignatureButton",
            panel.transform,
            new Vector2(250f, -85f),
            new Vector2(120f, 48f),
            "완료",
            font,
            out TMP_Text doneText);

        IntroSignaturePad pad = compact.GetComponent<IntroSignaturePad>();
        SerializedObject padSerialized = new SerializedObject(pad);
        SetReference(padSerialized, "compactButton", compactButton);
        SetReference(padSerialized, "compactPreview", compactPreview);
        SetReference(padSerialized, "compactPrompt", compactPrompt);
        SetReference(padSerialized, "expandedRoot", expandedRoot);
        SetReference(padSerialized, "expandedCanvasGroup", expandedGroup);
        SetReference(padSerialized, "expandedPanel", panelRect);
        SetReference(padSerialized, "drawingRect", drawingRect);
        SetReference(padSerialized, "drawingPreview", drawingPreview);
        SetReference(padSerialized, "expandedPrompt", expandedPrompt);
        SetReference(padSerialized, "inkCursor", inkCursor);
        SetReference(padSerialized, "clearButton", clearButton);
        SetReference(padSerialized, "clearButtonText", clearText);
        SetReference(padSerialized, "doneButton", doneButton);
        SetReference(padSerialized, "doneButtonText", doneText);
        padSerialized.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject relaySerialized = new SerializedObject(
            drawingObject.GetComponent<IntroSignatureDrawingSurface>());
        SetReference(relaySerialized, "signaturePad", pad);
        relaySerialized.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject outsideClickSerialized = new SerializedObject(
            expandedRoot.GetComponent<IntroSignatureOutsideClickArea>());
        SetReference(outsideClickSerialized, "signaturePad", pad);
        SetReference(outsideClickSerialized, "protectedPanel", panelRect);
        outsideClickSerialized.ApplyModifiedPropertiesWithoutUndo();

        expandedRoot.transform.SetAsLastSibling();
        expandedRoot.SetActive(false);
        return pad;
    }

    public static void EnsureLocalization()
    {
        StringTableCollection collection =
            LocalizationEditorSettings.GetStringTableCollection(
                LocalizationTableName);
        if (collection == null)
            return;

        ApplyLocalizedValues(
            collection,
            new LocaleIdentifier("ko"),
            "아래에 직접 작성한 서명은 본 계약에 대한 전자서명과 동일한 효력을 가지며, ‘서명 및 제출’을 선택하는 즉시 위촉 조건에 동의한 것으로 본다.",
            "서명해 주세요.",
            "다시 서명",
            "완료",
            "서명을 입력해 주세요.",
            "서명을 더 작성해야 함.");
        ApplyLocalizedValues(
            collection,
            new LocaleIdentifier("en"),
            "The signature written below has the same effect as an electronic signature. Selecting “Sign and Submit” confirms acceptance of the appointment terms.",
            "Please sign here.",
            "Clear Signature",
            "Done",
            "Please provide your signature.",
            "Please add a little more to your signature.");
    }

    private static void ApplyLocalizedValues(
        StringTableCollection collection,
        LocaleIdentifier locale,
        string finalParagraph,
        string prompt,
        string clear,
        string done,
        string required,
        string incomplete)
    {
        StringTable table = collection.GetTable(locale) as StringTable;
        if (table == null)
            return;

        StringTableEntry bodyEntry = table.GetEntry("intro.page4.body");
        if (bodyEntry != null)
        {
            string current = bodyEntry.Value ?? string.Empty;
            bool containsLegacyNameInstruction =
                current.IndexOf("성명 입력", StringComparison.Ordinal) >= 0
                || current.IndexOf(
                    "Entering my name",
                    StringComparison.OrdinalIgnoreCase) >= 0;
            if (containsLegacyNameInstruction)
            {
                int paragraphStart = current.LastIndexOf(
                    "\n\n",
                    StringComparison.Ordinal);
                bodyEntry.Value = paragraphStart >= 0
                    ? current.Substring(0, paragraphStart + 2) + finalParagraph
                    : finalParagraph;
            }
        }

        SetEntry(table, "intro.signature_prompt", prompt);
        SetEntry(table, "intro.signature_clear", clear);
        SetEntry(table, "intro.signature_done", done);
        SetEntry(table, "intro.signature_required", required);
        SetEntry(table, "intro.signature_incomplete", incomplete);
        EditorUtility.SetDirty(table);
        EditorUtility.SetDirty(collection.SharedData);
    }

    private static void SetEntry(StringTable table, string key, string value)
    {
        StringTableEntry entry = table.GetEntry(key);
        if (entry == null)
            table.AddEntry(key, value);
    }

    private static void TryAutomaticMigration()
    {
        if (EditorApplication.isCompiling
            || EditorApplication.isUpdating
            || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        EditorApplication.update -= TryAutomaticMigration;

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
            return;

        bool hasSignaturePad =
            prefab.GetComponentInChildren<IntroSignaturePad>(true) != null;
        bool hasDrawingRelay =
            prefab.GetComponentInChildren<IntroSignatureDrawingSurface>(true) != null;
        if (hasSignaturePad && hasDrawingRelay)
        {
            EnsureNameInputOnExistingPrefab();
            return;
        }

        MigratePageFour();
    }

    private static void EnsureNameInputOnExistingPrefab()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            if (IntroContractSetupEditor.EnsureNameInputOnPageFour(root))
            {
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                AssetDatabase.SaveAssets();
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void EnsureDrawingSurfaceRelay(
        Transform page,
        IntroSignaturePad signaturePad)
    {
        Transform drawingSurface = FindDescendant(page, "DrawingSurface");
        if (drawingSurface == null)
            throw new InvalidOperationException("DrawingSurface");

        GameObject drawingObject = drawingSurface.gameObject;
        GameObjectUtility.RemoveMonoBehavioursWithMissingScript(drawingObject);

        IntroSignatureDrawingSurface relay =
            drawingObject.GetComponent<IntroSignatureDrawingSurface>();
        if (relay == null)
            relay = drawingObject.AddComponent<IntroSignatureDrawingSurface>();

        SerializedObject relaySerialized = new SerializedObject(relay);
        SetReference(relaySerialized, "signaturePad", signaturePad);
        relaySerialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void RepositionExistingControls(Transform page)
    {
        Transform validation = FindDescendant(page, "ValidationText");
        if (validation is RectTransform validationRect)
        {
            validationRect.anchoredPosition = new Vector2(0f, -268f);
            validationRect.sizeDelta = new Vector2(600f, 24f);
        }

        Transform submit = FindDescendant(page, "SignAndSubmitButton");
        if (submit is RectTransform submitRect)
            submitRect.anchoredPosition = new Vector2(0f, -310f);
    }

    private static Transform FindDescendant(Transform root, string name)
    {
        if (root == null)
            return null;
        if (root.name == name)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindDescendant(root.GetChild(i), name);
            if (found != null)
                return found;
        }
        return null;
    }

    private static GameObject CreateUiObject(
        string name,
        Transform parent,
        params Type[] components)
    {
        Type[] allComponents = new Type[components.Length + 1];
        allComponents[0] = typeof(RectTransform);
        Array.Copy(components, 0, allComponents, 1, components.Length);
        GameObject gameObject = new GameObject(name, allComponents);
        gameObject.layer = LayerMask.NameToLayer("UI");
        gameObject.transform.SetParent(parent, false);
        return gameObject;
    }

    private static RawImage CreateRawImage(
        string name,
        Transform parent,
        Vector2 position,
        Vector2 size)
    {
        GameObject gameObject = CreateUiObject(
            name,
            parent,
            typeof(CanvasRenderer),
            typeof(RawImage));
        SetCenteredRect(gameObject.GetComponent<RectTransform>(), position, size);
        return gameObject.GetComponent<RawImage>();
    }

    private static TMP_Text CreateText(
        string name,
        Transform parent,
        TMP_FontAsset font,
        float fontSize,
        Color color,
        TextAlignmentOptions alignment,
        Vector2 position,
        Vector2 size)
    {
        GameObject gameObject = CreateUiObject(
            name,
            parent,
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        SetCenteredRect(gameObject.GetComponent<RectTransform>(), position, size);
        TextMeshProUGUI text = gameObject.GetComponent<TextMeshProUGUI>();
        text.font = font;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        return text;
    }

    private static Button CreateTextButton(
        string name,
        Transform parent,
        Vector2 position,
        Vector2 size,
        string label,
        TMP_FontAsset font,
        out TMP_Text text)
    {
        GameObject gameObject = CreateUiObject(
            name,
            parent,
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button),
            typeof(IntroButtonHoverScale));
        SetCenteredRect(gameObject.GetComponent<RectTransform>(), position, size);
        Image image = gameObject.GetComponent<Image>();
        image.color = NavyColor;
        Button button = gameObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = Color.white;
        colors.selectedColor = Color.white;
        colors.disabledColor = Color.white;
        button.colors = colors;

        text = CreateText(
            "Text",
            gameObject.transform,
            font,
            16f,
            Color.white,
            TextAlignmentOptions.Center,
            Vector2.zero,
            Vector2.zero);
        SetFullStretch(text.rectTransform);
        text.text = label;
        return button;
    }

    private static void SetReference(
        SerializedObject serialized,
        string propertyName,
        UnityEngine.Object value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property == null)
            throw new InvalidOperationException(propertyName);
        property.objectReferenceValue = value;
    }

    private static void SetCenteredRect(
        RectTransform rect,
        Vector2 position,
        Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        rect.localScale = Vector3.one;
    }

    private static void SetFullStretch(RectTransform rect)
    {
        SetStretch(rect, 0f, 0f, 0f, 0f);
    }

    private static void SetStretch(
        RectTransform rect,
        float left,
        float right,
        float bottom,
        float top)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
        rect.localScale = Vector3.one;
    }
}
#endif
