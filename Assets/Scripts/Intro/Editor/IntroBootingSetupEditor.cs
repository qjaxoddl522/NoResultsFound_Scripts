#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class IntroBootingSetupEditor
{
    private const string ScenePath = "Assets/Scenes/IntroBootingScene.unity";
    private const string SignatureScenePath =
        "Assets/Scenes/IntroSignatureScene.unity";
    private const string PrefabFolder = "Assets/Prefabs/Intro";
    private const string PrefabPath =
        PrefabFolder + "/IntroBootingScreen.prefab";
    private const string DataFolder = "Assets/Data/Intro";
    private const string SequencePath =
        DataFolder + "/IntroBootSequence.asset";
    private const string FontPath =
        "Assets/Fonts/NanumGothicCoding-Regular SDF.asset";
    private const string KingstoneLogoPath =
        "Assets/Sprites/Gameplay/KingstoneLogo.png";
    private const string MonitorCrtProfilePath =
        "Assets/Data/Monitor/MonitorCRT_Playground.asset";
    private const string MonitorCrtMaterialPath =
        "Assets/Materials/MonitorCRTDisplay.mat";
    private const string ChatProgramPath = "Assets/Data/Program/Chat.asset";
    private const string ChatScenarioPath =
        "Assets/Data/Chat/IntroChat.asset";
    private const string SoundEssentialsPath =
        "Assets/Sounds/SoundEssentials.prefab";
    private const string OSDesktopPrefabPath =
        "Assets/Prefabs/OS/OSDesktop.prefab";

    private static readonly Color32 BackgroundColor =
        new Color32(1, 8, 22, 255);
    private static readonly Color32 TextColor =
        new Color32(111, 236, 247, 255);
    private static readonly Color32 StatusColor =
        new Color32(117, 255, 228, 255);
    private static readonly Color32 FieldColor =
        new Color32(9, 27, 41, 240);
    private static readonly Color32 InputFieldNormalColor =
        new Color32(255, 255, 255, 255);
    private static readonly Color32 FieldSelectedColor =
        new Color32(251, 255, 201, 255);
    private static readonly Color32 FieldSelectedTextColor =
        new Color32(0, 0, 0, 255);
    private static readonly Color32 ErrorColor =
        new Color32(255, 104, 104, 255);

    [MenuItem("Darkweb/Intro/Setup Booting Intro")]
    public static void SetupBootingIntro()
    {
        EnsureFolder(PrefabFolder);
        EnsureFolder(DataFolder);

        IntroBootSequenceSO sequence = CreateOrUpdateSequence();
        GameObject prefab = CreateOrReplacePrefab(sequence);
        CreateOrReplaceScene(prefab, sequence);
        UpdateSignatureScene();
        UpdateBuildSettings();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log(
            "IntroBootingScene, its prefab, and boot sequence were created.");
    }

    public static void SetupBootingIntroBatch()
    {
        SetupBootingIntro();
    }

    [MenuItem("Darkweb/Intro/Capture Booting Previews")]
    public static void CaptureBootingPreviews()
    {
        Scene scene = EditorSceneManager.OpenScene(
            ScenePath,
            OpenSceneMode.Single);
        if (!scene.IsValid())
            throw new InvalidOperationException("IntroBootingScene is invalid.");

        IntroBootingSceneController controller =
            UnityEngine.Object.FindFirstObjectByType<
                IntroBootingSceneController>(
                FindObjectsInactive.Include);
        Camera camera = Camera.main;
        if (controller == null || camera == null)
        {
            throw new InvalidOperationException(
                "Booting preview references are missing.");
        }

        string logsFolder = Path.GetFullPath("Logs");
        Directory.CreateDirectory(logsFolder);

        controller.EditorPopulateAllBootLogs();
        CaptureCamera(
            camera,
            Path.Combine(logsFolder, "IntroBootingPreview.png"),
            1920,
            1080);
        CaptureCamera(
            camera,
            Path.Combine(
                logsFolder,
                "IntroBootingPreview1280x720.png"),
            1280,
            720);

        controller.EditorShowLoginImmediate();
        CaptureCamera(
            camera,
            Path.Combine(logsFolder, "IntroLoginPreview.png"),
            1920,
            1080);
        CaptureCamera(
            camera,
            Path.Combine(
                logsFolder,
                "IntroLoginPreview1280x720.png"),
            1280,
            720);

        Debug.Log("Booting previews were written to the Logs folder.");
    }

    public static void CaptureBootingPreviewsBatch()
    {
        CaptureBootingPreviews();
    }

    private static IntroBootSequenceSO CreateOrUpdateSequence()
    {
        IntroBootSequenceSO sequence =
            AssetDatabase.LoadAssetAtPath<IntroBootSequenceSO>(SequencePath);
        if (sequence == null)
        {
            sequence = ScriptableObject.CreateInstance<IntroBootSequenceSO>();
            AssetDatabase.CreateAsset(sequence, SequencePath);
            sequence.ReplaceEntries(CreateDefaultEntries());
            EditorUtility.SetDirty(sequence);
        }
        else if (sequence.Entries == null || sequence.Entries.Count == 0)
        {
            sequence.ReplaceEntries(CreateDefaultEntries());
            EditorUtility.SetDirty(sequence);
        }

        return sequence;
    }

    private static List<IntroBootSequenceSO.Entry> CreateDefaultEntries()
    {
        return new List<IntroBootSequenceSO.Entry>
        {
            Entry("KINGSTONE MODULAR BIOS v3.8.14", "", 0.32f),
            Entry("Copyright (C) 1991-1995 Kingstone Systems", "", 0.18f),
            Entry("", "", 0.16f),
            Entry("Main Processor : NIRA Virtual Processing Unit", "", 0.20f),
            Entry("Memory Test    : 65536K", "", 0.18f),
            Entry("Archive Bus    : NAR Secure Storage Controller", "", 0.22f),
            Entry("", "", 0.20f),
            Entry("Storage Devices:", "", 0.25f),
            Entry("  CHANNEL 0 : /dev/nar0              SYSTEM", "", 0.13f),
            Entry("  CHANNEL 1 : /archive/religions     RECORDS", "", 0.13f),
            Entry("  CHANNEL 2 : /archive/restricted    SEALED", "", 0.18f),
            Entry("", "", 0.20f),
            Entry("Archive Services:", "", 0.25f),
            Entry("  secure.intranet.link", "", 0.18f),
            Entry("  restricted.metadata.index", "", 0.20f),
            Entry("  cross-reference.engine", "", 0.20f),
            Entry("  operator.authentication", "", 0.24f),
            Entry("", "", 0.20f),
            Entry("TERMINAL ID      : NIRA-09-ARCHIVE", "", 0.24f),
            Entry("CONNECTION STATUS: SECURE", "", 0.24f),
            Entry("AWAITING OPERATOR AUTHENTICATION...", "", 0f)
        };
    }

    private static IntroBootSequenceSO.Entry Entry(
        string message,
        string status,
        float delay)
    {
        return new IntroBootSequenceSO.Entry(message, status, delay);
    }

    private static GameObject CreateOrReplacePrefab(
        IntroBootSequenceSO sequence)
    {
        TMP_FontAsset font =
            AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (font == null)
            font = TMP_Settings.defaultFontAsset;

        GameObject soundEssentials =
            AssetDatabase.LoadAssetAtPath<GameObject>(SoundEssentialsPath);
        if (soundEssentials == null)
        {
            throw new InvalidOperationException(
                "Boot audio assets are missing. Verify SoundEssentials.");
        }

        GameObject root = new GameObject(
            "IntroBootingScreen",
            typeof(RectTransform),
            typeof(IntroBootingSceneController),
            typeof(OSCursorController));
        root.layer = LayerMask.NameToLayer("UI");
        SetFullStretch(root.GetComponent<RectTransform>());
        ConfigureOSCursor(root.GetComponent<OSCursorController>());

        Image background = CreateImage(
            "Background",
            root.transform,
            BackgroundColor);
        SetFullStretch(background.rectTransform);
        background.raycastTarget = true;

        CreateBootLogUI(
            root.transform,
            font,
            out GameObject bootRoot,
            out ScrollRect scrollRect,
            out RectTransform content,
            out IntroBootLogRow rowTemplate);
        Image bootLogo = CreateBootLogo(root.transform);
        CreateLoginUI(
            root.transform,
            font,
            out GameObject loginRoot,
            out Image logo,
            out GameObject credentialRoot,
            out IntroScriptedCredentialField userField,
            out IntroScriptedCredentialField passwordField,
            out TMP_Text userIdLabelText,
            out TMP_Text passwordLabelText,
            out Button loginButton,
            out TMP_Text loginButtonText,
            out TMP_Text errorText,
            out GameObject loadingRoot,
            out TMP_Text loadingText,
            out IntroLoadingSpinnerGraphic spinner);

        Image blackout = CreateImage(
            "Blackout",
            root.transform,
            Color.black);
        SetFullStretch(blackout.rectTransform);
        blackout.raycastTarget = true;
        blackout.gameObject.SetActive(false);

        IntroBootingSceneController controller =
            root.GetComponent<IntroBootingSceneController>();
        SerializedObject serialized = new SerializedObject(controller);
        serialized.FindProperty(
            "bootLogRandomDelayMultiplierMin").floatValue = 0.8f;
        serialized.FindProperty(
            "bootLogRandomDelayMultiplierMax").floatValue = 1.25f;
        SetReference(serialized, "soundEssentialsPrefab", soundEssentials);
        serialized.FindProperty(
            "computerStartupFadeInDuration").floatValue = 0.15f;
        serialized.FindProperty(
            "computerStartupFadeOutDuration").floatValue = 1.5f;
        SetReference(serialized, "bootSequence", sequence);
        SetReference(serialized, "bootLogRoot", bootRoot);
        SetReference(serialized, "bootLogoImage", bootLogo);
        SetReference(serialized, "bootScrollRect", scrollRect);
        SetReference(serialized, "bootLogContent", content);
        SetReference(serialized, "bootLogRowTemplate", rowTemplate);
        SetReference(serialized, "loginScreenRoot", loginRoot);
        SetReference(serialized, "logoImage", logo);
        SetReference(serialized, "credentialRoot", credentialRoot);
        SetReference(serialized, "userIdField", userField);
        SetReference(serialized, "passwordField", passwordField);
        SetReference(serialized, "userIdLabelText", userIdLabelText);
        SetReference(serialized, "passwordLabelText", passwordLabelText);
        SetReference(serialized, "loginButton", loginButton);
        SetReference(serialized, "loginButtonText", loginButtonText);
        SetReference(serialized, "loadErrorText", errorText);
        SetReference(serialized, "loadingRoot", loadingRoot);
        SetReference(serialized, "loadingSpinner", spinner);
        SetReference(serialized, "loadingText", loadingText);
        SetReference(serialized, "blackoutRoot", blackout.gameObject);
        SetReference(
            serialized,
            "monitorCrtProfile",
            AssetDatabase.LoadAssetAtPath<MonitorCRTProfileSO>(
                MonitorCrtProfilePath));
        SetReference(
            serialized,
            "monitorCrtMaterialTemplate",
            AssetDatabase.LoadAssetAtPath<Material>(
                MonitorCrtMaterialPath));
        serialized.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        return prefab;
    }

    private static Image CreateBootLogo(Transform parent)
    {
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(
            KingstoneLogoPath);
        if (sprite == null)
        {
            throw new InvalidOperationException(
                $"Kingstone boot logo is missing at '{KingstoneLogoPath}'.");
        }

        Image logo = CreateImage(
            "KingstoneBootLogo",
            parent,
            Color.white);
        logo.sprite = sprite;
        logo.preserveAspect = true;
        logo.raycastTarget = false;

        RectTransform rect = logo.rectTransform;
        rect.anchorMin = Vector2.one;
        rect.anchorMax = Vector2.one;
        rect.pivot = Vector2.one;
        rect.anchoredPosition = new Vector2(-65f, -45f);
        rect.sizeDelta = new Vector2(420f, 240f);
        rect.localScale = Vector3.one;
        return logo;
    }

    private static void CreateBootLogUI(
        Transform parent,
        TMP_FontAsset font,
        out GameObject bootRoot,
        out ScrollRect scrollRect,
        out RectTransform content,
        out IntroBootLogRow rowTemplate)
    {
        bootRoot = new GameObject(
            "BootLogRoot",
            typeof(RectTransform),
            typeof(ScrollRect));
        bootRoot.layer = LayerMask.NameToLayer("UI");
        bootRoot.transform.SetParent(parent, false);
        RectTransform bootRect = bootRoot.GetComponent<RectTransform>();
        bootRect.anchorMin = new Vector2(0.075f, 0.06f);
        bootRect.anchorMax = new Vector2(0.62f, 0.94f);
        bootRect.offsetMin = Vector2.zero;
        bootRect.offsetMax = Vector2.zero;

        GameObject viewportObject = new GameObject(
            "Viewport",
            typeof(RectTransform),
            typeof(RectMask2D));
        viewportObject.layer = LayerMask.NameToLayer("UI");
        viewportObject.transform.SetParent(bootRoot.transform, false);
        RectTransform viewport = viewportObject.GetComponent<RectTransform>();
        SetFullStretch(viewport);

        GameObject contentObject = new GameObject(
            "Content",
            typeof(RectTransform),
            typeof(VerticalLayoutGroup),
            typeof(ContentSizeFitter));
        contentObject.layer = LayerMask.NameToLayer("UI");
        contentObject.transform.SetParent(viewport, false);
        content = contentObject.GetComponent<RectTransform>();
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;

        VerticalLayoutGroup layout =
            contentObject.GetComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.spacing = 1f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter =
            contentObject.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scrollRect = bootRoot.GetComponent<ScrollRect>();
        scrollRect.content = content;
        scrollRect.viewport = viewport;
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        scrollRect.inertia = false;
        scrollRect.scrollSensitivity = 0f;

        rowTemplate = CreateBootLogRow(content, font);
        rowTemplate.gameObject.SetActive(false);
    }

    private static IntroBootLogRow CreateBootLogRow(
        Transform parent,
        TMP_FontAsset font)
    {
        GameObject rowObject = new GameObject(
            "BootLogRowTemplate",
            typeof(RectTransform),
            typeof(LayoutElement),
            typeof(IntroBootLogRow));
        rowObject.layer = LayerMask.NameToLayer("UI");
        rowObject.transform.SetParent(parent, false);
        RectTransform rowRect = rowObject.GetComponent<RectTransform>();
        rowRect.sizeDelta = new Vector2(0f, 38f);

        LayoutElement layout = rowObject.GetComponent<LayoutElement>();
        layout.preferredHeight = 38f;
        layout.flexibleWidth = 1f;

        TMP_Text message = CreateText(
            "Message",
            rowObject.transform,
            font,
            30f,
            TextColor,
            TextAlignmentOptions.MidlineLeft);
        RectTransform messageRect = message.rectTransform;
        messageRect.anchorMin = new Vector2(0f, 0f);
        messageRect.anchorMax = Vector2.one;
        messageRect.offsetMin = Vector2.zero;
        messageRect.offsetMax = Vector2.zero;
        message.textWrappingMode = TextWrappingModes.NoWrap;
        message.overflowMode = TextOverflowModes.Overflow;

        TMP_Text status = CreateText(
            "Status",
            rowObject.transform,
            font,
            30f,
            StatusColor,
            TextAlignmentOptions.MidlineRight);
        RectTransform statusRect = status.rectTransform;
        statusRect.anchorMin = new Vector2(0.83f, 0f);
        statusRect.anchorMax = Vector2.one;
        statusRect.offsetMin = Vector2.zero;
        statusRect.offsetMax = Vector2.zero;
        status.textWrappingMode = TextWrappingModes.NoWrap;
        status.gameObject.SetActive(false);

        IntroBootLogRow row = rowObject.GetComponent<IntroBootLogRow>();
        SerializedObject serialized = new SerializedObject(row);
        SetReference(serialized, "messageText", message);
        SetReference(serialized, "statusText", status);
        SetReference(serialized, "layoutElement", layout);
        serialized.FindProperty("normalHeight").floatValue = 38f;
        serialized.FindProperty("blankHeight").floatValue = 20f;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return row;
    }

    private static void CreateLoginUI(
        Transform parent,
        TMP_FontAsset font,
        out GameObject loginRoot,
        out Image logo,
        out GameObject credentialRoot,
        out IntroScriptedCredentialField userField,
        out IntroScriptedCredentialField passwordField,
        out TMP_Text userIdLabelText,
        out TMP_Text passwordLabelText,
        out Button loginButton,
        out TMP_Text loginButtonText,
        out TMP_Text errorText,
        out GameObject loadingRoot,
        out TMP_Text loadingText,
        out IntroLoadingSpinnerGraphic spinner)
    {
        loginRoot = new GameObject(
            "LoginScreenRoot",
            typeof(RectTransform));
        loginRoot.layer = LayerMask.NameToLayer("UI");
        loginRoot.transform.SetParent(parent, false);
        SetFullStretch(loginRoot.GetComponent<RectTransform>());

        logo = CreateImage(
            "LogoSlot",
            loginRoot.transform,
            Color.white);
        SetCenteredRect(
            logo.rectTransform,
            new Vector2(0f, 255f),
            new Vector2(300f, 300f));
        logo.preserveAspect = true;
        logo.raycastTarget = false;
        logo.sprite = null;
        logo.enabled = false;

        credentialRoot = new GameObject(
            "CredentialRoot",
            typeof(RectTransform));
        credentialRoot.layer = LayerMask.NameToLayer("UI");
        credentialRoot.transform.SetParent(loginRoot.transform, false);
        SetFullStretch(credentialRoot.GetComponent<RectTransform>());

        userIdLabelText = CreateCredentialLabel(
            credentialRoot.transform,
            font,
            "UserIdLabel",
            "USER ID",
            25f);
        userField = CreateCredentialField(
            credentialRoot.transform,
            font,
            "UserIdField",
            new Vector2(70f, -5f),
            false);

        passwordLabelText = CreateCredentialLabel(
            credentialRoot.transform,
            font,
            "PasswordLabel",
            "PASSWORD",
            -68f);
        passwordField = CreateCredentialField(
            credentialRoot.transform,
            font,
            "PasswordField",
            new Vector2(70f, -98f),
            true);

        loginButton = CreateButton(
            "LoginButton",
            credentialRoot.transform,
            font,
            "LOGIN",
            new Vector2(0f, -215f),
            new Vector2(180f, 60f),
            out loginButtonText);
        loginButton.interactable = false;
        loginButton.gameObject.AddComponent<OSCursorHint>()
            .SetCursorType(OSCursorType.Hand);

        errorText = CreateText(
            "LoadErrorText",
            credentialRoot.transform,
            font,
            26f,
            ErrorColor,
            TextAlignmentOptions.Center);
        SetCenteredRect(
            errorText.rectTransform,
            new Vector2(0f, -300f),
            new Vector2(760f, 44f));
        errorText.text = "LOAD FAILED — RETRY";
        errorText.gameObject.SetActive(false);

        loadingRoot = new GameObject(
            "LoadingRoot",
            typeof(RectTransform));
        loadingRoot.layer = LayerMask.NameToLayer("UI");
        loadingRoot.transform.SetParent(loginRoot.transform, false);
        SetFullStretch(loadingRoot.GetComponent<RectTransform>());

        loadingText = CreateText(
            "LoadingText",
            loadingRoot.transform,
            font,
            38f,
            TextColor,
            TextAlignmentOptions.Center);
        SetCenteredRect(
            loadingText.rectTransform,
            new Vector2(0f, -45f),
            new Vector2(500f, 58f));
        loadingText.text = "LOADING...";

        GameObject spinnerObject = new GameObject(
            "LoadingSpinner",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(IntroLoadingSpinnerGraphic));
        spinnerObject.layer = LayerMask.NameToLayer("UI");
        spinnerObject.transform.SetParent(loadingRoot.transform, false);
        SetCenteredRect(
            spinnerObject.GetComponent<RectTransform>(),
            new Vector2(0f, -135f),
            new Vector2(90f, 90f));
        spinner = spinnerObject.GetComponent<IntroLoadingSpinnerGraphic>();
        spinner.color = TextColor;
        spinner.raycastTarget = false;

        loginRoot.SetActive(false);
        credentialRoot.SetActive(false);
        loadingRoot.SetActive(false);
    }

    private static TMP_Text CreateCredentialLabel(
        Transform parent,
        TMP_FontAsset font,
        string objectName,
        string label,
        float y)
    {
        TMP_Text text = CreateText(
            objectName,
            parent,
            font,
            34f,
            TextColor,
            TextAlignmentOptions.MidlineRight);
        SetCenteredRect(
            text.rectTransform,
            new Vector2(-330f, y),
            new Vector2(220f, 64f));
        text.text = label;
        return text;
    }

    private static IntroScriptedCredentialField CreateCredentialField(
        Transform parent,
        TMP_FontAsset font,
        string objectName,
        Vector2 anchoredPosition,
        bool password)
    {
        GameObject fieldObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Outline),
            typeof(Button),
            typeof(IntroScriptedCredentialField));
        fieldObject.layer = LayerMask.NameToLayer("UI");
        fieldObject.transform.SetParent(parent, false);
        SetCenteredRect(
            fieldObject.GetComponent<RectTransform>(),
            anchoredPosition,
            new Vector2(520f, 64f));

        Image image = fieldObject.GetComponent<Image>();
        image.color = InputFieldNormalColor;
        image.raycastTarget = true;

        Outline outline = fieldObject.GetComponent<Outline>();
        outline.effectColor = new Color32(74, 211, 230, 225);
        outline.effectDistance = new Vector2(2f, -2f);

        Button button = fieldObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;
        fieldObject.AddComponent<OSCursorHint>()
            .SetCursorType(OSCursorType.Text);

        TMP_Text value = CreateText(
            "Value",
            fieldObject.transform,
            font,
            36f,
            TextColor,
            TextAlignmentOptions.MidlineLeft);
        value.rectTransform.anchorMin = Vector2.zero;
        value.rectTransform.anchorMax = Vector2.one;
        value.rectTransform.offsetMin = new Vector2(18f, 2f);
        value.rectTransform.offsetMax = new Vector2(-18f, -2f);
        value.textWrappingMode = TextWrappingModes.NoWrap;

        IntroScriptedCredentialField field =
            fieldObject.GetComponent<IntroScriptedCredentialField>();
        SerializedObject serialized = new SerializedObject(field);
        serialized.FindProperty("mode").enumValueIndex = password ? 1 : 0;
        serialized.FindProperty("targetText").stringValue =
            password ? string.Empty : "zzangdolgames";
        serialized.FindProperty("targetCharacterCount").intValue = 8;
        SetReference(serialized, "valueText", value);
        SetReference(serialized, "selectionButton", button);
        SetReference(serialized, "fieldGraphic", image);
        serialized.FindProperty("normalColor").colorValue =
            InputFieldNormalColor;
        serialized.FindProperty("selectedColor").colorValue =
            FieldSelectedColor;
        serialized.FindProperty("completeColor").colorValue =
            InputFieldNormalColor;
        serialized.FindProperty("normalTextColor").colorValue =
            FieldSelectedTextColor;
        serialized.FindProperty("selectedTextColor").colorValue =
            FieldSelectedTextColor;
        serialized.FindProperty("cursorText").stringValue = "|";
        serialized.FindProperty("cursorBlinkInterval").floatValue = 0.45f;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return field;
    }

    private static void ConfigureOSCursor(OSCursorController target)
    {
        GameObject osDesktop = AssetDatabase.LoadAssetAtPath<GameObject>(
            OSDesktopPrefabPath);
        OSCursorController source = osDesktop != null
            ? osDesktop.GetComponent<OSCursorController>()
            : null;
        if (source == null || target == null)
        {
            throw new InvalidOperationException(
                "OS cursor configuration could not be loaded from OSDesktop.prefab.");
        }

        SerializedObject sourceSerialized = new SerializedObject(source);
        SerializedObject targetSerialized = new SerializedObject(target);
        string[] sharedProperties =
        {
            "arrowSprite",
            "handSprite",
            "textSprite",
            "busySprite",
            "busyAnimationSprites",
            "resizeHorizontalSprite",
            "resizeVerticalSprite",
            "resizeDiagonalNWSESprite",
            "resizeDiagonalNESWSprite",
            "arrowHotspot",
            "handHotspot",
            "textHotspot",
            "busyHotspot",
            "resizeHorizontalHotspot",
            "resizeVerticalHotspot",
            "resizeDiagonalNWSEHotspot",
            "resizeDiagonalNESWHotspot",
            "pixelSnap",
            "clampToCanvas",
            "hideSystemCursorWhileShown",
            "cursorSize",
            "busyAnimationFps"
        };

        for (int i = 0; i < sharedProperties.Length; i++)
        {
            SerializedProperty sourceProperty =
                sourceSerialized.FindProperty(sharedProperties[i]);
            if (sourceProperty != null)
                targetSerialized.CopyFromSerializedProperty(sourceProperty);
        }

        targetSerialized.FindProperty("targetCanvas").objectReferenceValue = null;
        targetSerialized.FindProperty("cursorRoot").objectReferenceValue = null;
        targetSerialized.FindProperty("cursorImage").objectReferenceValue = null;
        targetSerialized.FindProperty("showOnEnable").boolValue = false;
        targetSerialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Button CreateButton(
        string objectName,
        Transform parent,
        TMP_FontAsset font,
        string label,
        Vector2 anchoredPosition,
        Vector2 size,
        out TMP_Text text)
    {
        GameObject buttonObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Outline),
            typeof(Button));
        buttonObject.layer = LayerMask.NameToLayer("UI");
        buttonObject.transform.SetParent(parent, false);
        SetCenteredRect(
            buttonObject.GetComponent<RectTransform>(),
            anchoredPosition,
            size);

        Image image = buttonObject.GetComponent<Image>();
        image.color = FieldColor;
        Outline outline = buttonObject.GetComponent<Outline>();
        outline.effectColor = new Color32(74, 211, 230, 225);
        outline.effectDistance = new Vector2(2f, -2f);

        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.2f, 1.2f, 1.2f, 1f);
        colors.pressedColor = new Color(0.75f, 0.9f, 0.95f, 1f);
        colors.disabledColor = new Color(0.35f, 0.45f, 0.5f, 0.65f);
        colors.colorMultiplier = 1f;
        button.colors = colors;

        text = CreateText(
            "Text",
            buttonObject.transform,
            font,
            34f,
            TextColor,
            TextAlignmentOptions.Center);
        SetFullStretch(text.rectTransform);
        text.text = label;
        return button;
    }

    private static TMP_Text CreateText(
        string objectName,
        Transform parent,
        TMP_FontAsset font,
        float fontSize,
        Color color,
        TextAlignmentOptions alignment)
    {
        GameObject textObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        textObject.layer = LayerMask.NameToLayer("UI");
        textObject.transform.SetParent(parent, false);

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.font = font != null ? font : TMP_Settings.defaultFontAsset;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        return text;
    }

    private static Image CreateImage(
        string objectName,
        Transform parent,
        Color color)
    {
        GameObject imageObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        imageObject.layer = LayerMask.NameToLayer("UI");
        imageObject.transform.SetParent(parent, false);
        Image image = imageObject.GetComponent<Image>();
        image.color = color;
        return image;
    }

    private static void CreateOrReplaceScene(
        GameObject prefab,
        IntroBootSequenceSO sequence)
    {
        Scene scene = EditorSceneManager.NewScene(
            NewSceneSetup.EmptyScene,
            NewSceneMode.Single);
        scene.name = "IntroBootingScene";

        GameObject cameraObject = new GameObject(
            "Booting Camera",
            typeof(Camera),
            typeof(AudioListener),
            typeof(UniversalAdditionalCameraData));
        SceneManager.MoveGameObjectToScene(cameraObject, scene);
        cameraObject.tag = "MainCamera";
        Camera camera = cameraObject.GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = BackgroundColor;
        camera.orthographic = true;
        camera.orthographicSize = 5f;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 100f;
        camera.transform.position = new Vector3(0f, 0f, -10f);

        UniversalAdditionalCameraData cameraData =
            cameraObject.GetComponent<UniversalAdditionalCameraData>();
        cameraData.SetRenderer(-1);
        cameraData.renderPostProcessing = false;
        cameraData.volumeLayerMask = 0;

        GameObject canvasObject = new GameObject(
            "IntroBootingCanvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        SceneManager.MoveGameObjectToScene(canvasObject, scene);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 1f;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode =
            CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        GameObject instance =
            PrefabUtility.InstantiatePrefab(prefab, scene) as GameObject;
        if (instance == null)
            throw new InvalidOperationException("Could not create boot UI.");
        instance.transform.SetParent(canvasObject.transform, false);
        SetFullStretch(instance.GetComponent<RectTransform>());

        IntroBootingSceneController controller =
            instance.GetComponent<IntroBootingSceneController>();
        SerializedObject serialized = new SerializedObject(controller);
        SetReference(serialized, "bootSequence", sequence);
        SetReference(
            serialized,
            "introChatProgram",
            AssetDatabase.LoadAssetAtPath<OSProgramDefinition>(
                ChatProgramPath));
        SetReference(
            serialized,
            "introChatScenario",
            AssetDatabase.LoadAssetAtPath<ChatScenarioSO>(
                ChatScenarioPath));
        serialized.FindProperty("playgroundSceneName").stringValue =
            "OS";
        serialized.FindProperty(
            "fallbackComputerIntroBlackHoldDuration").floatValue = 0.2f;
        serialized.FindProperty(
            "chatIntroBackgroundColor").colorValue = Color.black;
        serialized.FindProperty(
            "chatIntroAppearDelay").floatValue = 0f;
        serialized.FindProperty("bootLogStartDelay").floatValue = 1f;
        serialized.FindProperty(
            "bootLogRandomDelayMultiplierMin").floatValue = 0.8f;
        serialized.FindProperty(
            "bootLogRandomDelayMultiplierMax").floatValue = 1.25f;
        serialized.FindProperty("lastLogHoldDuration").floatValue = 1f;
        serialized.FindProperty("blackoutHoldDuration").floatValue = 1.5f;
        serialized.FindProperty("loginLoadingDuration").floatValue = 1.5f;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        GameObject eventSystem = new GameObject(
            "IntroBootingEventSystem",
            typeof(EventSystem),
            typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
        SceneManager.MoveGameObjectToScene(eventSystem, scene);

        EditorSceneManager.SaveScene(scene, ScenePath);
    }

    private static void UpdateSignatureScene()
    {
        Scene scene = EditorSceneManager.OpenScene(
            SignatureScenePath,
            OpenSceneMode.Single);
        IntroSceneController controller =
            UnityEngine.Object.FindFirstObjectByType<IntroSceneController>(
                FindObjectsInactive.Include);
        if (controller == null)
        {
            throw new InvalidOperationException(
                "IntroSceneController is missing from IntroSignatureScene.");
        }

        SerializedObject serialized = new SerializedObject(controller);
        serialized.FindProperty("bootingSceneName").stringValue =
            "IntroBootingScene";
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void UpdateBuildSettings()
    {
        List<EditorBuildSettingsScene> scenes =
            new List<EditorBuildSettingsScene>(
                EditorBuildSettings.scenes);
        scenes.RemoveAll(scene =>
            string.Equals(
                scene.path,
                ScenePath,
                StringComparison.OrdinalIgnoreCase));

        int signatureIndex = scenes.FindIndex(scene =>
            string.Equals(
                scene.path,
                SignatureScenePath,
                StringComparison.OrdinalIgnoreCase));
        int insertIndex = signatureIndex >= 0
            ? signatureIndex + 1
            : Mathf.Min(1, scenes.Count);
        scenes.Insert(
            insertIndex,
            new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    private static void CaptureCamera(
        Camera camera,
        string outputPath,
        int width,
        int height)
    {
        RenderTexture renderTexture = new RenderTexture(
            width,
            height,
            24,
            RenderTextureFormat.ARGB32);
        RenderTexture previousTarget = camera.targetTexture;
        RenderTexture previousActive = RenderTexture.active;

        try
        {
            camera.targetTexture = renderTexture;
            camera.Render();
            RenderTexture.active = renderTexture;

            Texture2D texture = new Texture2D(
                width,
                height,
                TextureFormat.RGBA32,
                false);
            texture.ReadPixels(
                new Rect(0f, 0f, width, height),
                0,
                0);
            texture.Apply();
            File.WriteAllBytes(outputPath, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
        }
        finally
        {
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            renderTexture.Release();
            UnityEngine.Object.DestroyImmediate(renderTexture);
        }
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
        string name = Path.GetFileName(path);
        if (string.IsNullOrEmpty(parent) || string.IsNullOrEmpty(name))
        {
            throw new InvalidOperationException(
                $"Could not create folder '{path}'.");
        }

        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }

    private static void SetReference(
        SerializedObject serializedObject,
        string propertyName,
        UnityEngine.Object value)
    {
        SerializedProperty property =
            serializedObject.FindProperty(propertyName);
        if (property == null)
        {
            throw new InvalidOperationException(
                $"Serialized property '{propertyName}' was not found.");
        }

        property.objectReferenceValue = value;
    }

    private static void SetFullStretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
    }

    private static void SetCenteredRect(
        RectTransform rect,
        Vector2 anchoredPosition,
        Vector2 size)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;
        rect.localScale = Vector3.one;
    }
}
#endif
