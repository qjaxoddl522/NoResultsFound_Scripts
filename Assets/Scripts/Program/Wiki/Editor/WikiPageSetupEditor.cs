#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;
using UnityEngine.UI;
using UnityEngine.Video;

public static class WikiPageSetupEditor
{
    private const string WikiPagePrefabPath = "Assets/Prefabs/Browser/Page/WikiPage.prefab";
    private const string ResultPrefabPath = "Assets/Prefabs/Browser/Page/Wiki/WikiSearchResultItem.prefab";
    private const string HistoryPrefabPath = "Assets/Prefabs/Browser/Page/Wiki/WikiSearchHistoryItem.prefab";
    private const string CalloutPrefabPath = "Assets/Prefabs/Browser/Page/Wiki/WikiCalloutBlock.prefab";
    private const string DatabasePath = "Assets/Data/Browser/Wiki/WikiDatabase.asset";
    private const string FontPath = "Assets/Fonts/Galmuri11 SDF.asset";
    private const string PlayButtonSpritePath = "Assets/Sprites/UI/UI_Play-button.png";
    private const string LocalizationFolder = "Assets/Localization/Pages/Wiki";
    private const string LocalizationTableName = "WikiUI";

    private static readonly Color PageBackground = new Color32(239, 241, 243, 255);
    private static readonly Color PanelBackground = new Color32(252, 252, 250, 255);
    private static readonly Color SidebarBackground = new Color32(246, 247, 248, 255);
    private static readonly Color BorderColor = new Color32(201, 207, 214, 255);
    private static readonly Color InkColor = new Color32(30, 35, 42, 255);
    private static readonly Color MutedColor = new Color32(100, 108, 118, 255);
    private static readonly Color NavyColor = new Color32(32, 85, 151, 255);
    private static readonly Color NavyPressedColor = new Color32(22, 63, 115, 255);

    private static readonly IReadOnlyDictionary<string, string> KoreanStrings =
        new Dictionary<string, string>
        {
            { "wiki.title", "NIRA DATABASE" },
            { "wiki.random", "랜덤 탐색" },
            { "wiki.search_placeholder", "문서 이름" },
            { "wiki.search_button", "검색" },
            { "wiki.recent_title", "최근 열람 문서" },
            { "wiki.recent_empty", "최근 열람한 문서가 없습니다" },
            { "wiki.back", "← 검색 결과로 돌아가기" },
            { "wiki.result_count", "검색 결과 {0}개" },
            { "wiki.no_results", "검색 결과가 없습니다" },
            { "wiki.references", "참고자료" }
        };

    private static readonly IReadOnlyDictionary<string, string> EnglishStrings =
        new Dictionary<string, string>
        {
            { "wiki.title", "NIRA DATABASE" },
            { "wiki.random", "Random Article" },
            { "wiki.search_placeholder", "Document title" },
            { "wiki.search_button", "Search" },
            { "wiki.recent_title", "Recently Viewed" },
            { "wiki.recent_empty", "No recently viewed documents" },
            { "wiki.back", "← Back to search results" },
            { "wiki.result_count", "{0} search result(s)" },
            { "wiki.no_results", "No search results found" },
            { "wiki.references", "References" }
        };

    private static readonly IReadOnlyDictionary<string, string> JapaneseStrings =
        new Dictionary<string, string>
        {
            { "wiki.title", "NIRA DATABASE" },
            { "wiki.random", "ランダム記事" },
            { "wiki.search_placeholder", "文書名" },
            { "wiki.search_button", "検索" },
            { "wiki.recent_title", "最近閲覧した文書" },
            { "wiki.recent_empty", "最近閲覧した文書はありません" },
            { "wiki.back", "← 検索結果へ戻る" },
            { "wiki.result_count", "検索結果：{0}件" },
            { "wiki.no_results", "検索結果がありません" },
            { "wiki.references", "参考資料" }
        };

    private static readonly IReadOnlyDictionary<string, string> SimplifiedChineseStrings =
        new Dictionary<string, string>
        {
            { "wiki.title", "NIRA DATABASE" },
            { "wiki.random", "随机条目" },
            { "wiki.search_placeholder", "文档名称" },
            { "wiki.search_button", "搜索" },
            { "wiki.recent_title", "最近浏览" },
            { "wiki.recent_empty", "暂无最近浏览的文档" },
            { "wiki.back", "← 返回搜索结果" },
            { "wiki.result_count", "搜索结果：{0}项" },
            { "wiki.no_results", "未找到搜索结果" },
            { "wiki.references", "参考资料" }
        };

    private static readonly IReadOnlyDictionary<string, string> TraditionalChineseStrings =
        new Dictionary<string, string>
        {
            { "wiki.title", "NIRA DATABASE" },
            { "wiki.random", "隨機條目" },
            { "wiki.search_placeholder", "文件名稱" },
            { "wiki.search_button", "搜尋" },
            { "wiki.recent_title", "最近瀏覽" },
            { "wiki.recent_empty", "尚無最近瀏覽的文件" },
            { "wiki.back", "← 返回搜尋結果" },
            { "wiki.result_count", "搜尋結果：{0}項" },
            { "wiki.no_results", "找不到搜尋結果" },
            { "wiki.references", "參考資料" }
        };

    [InitializeOnLoadMethod]
    private static void QueueAutomaticSetup()
    {
        EditorApplication.update -= RunAutomaticSetup;
        EditorApplication.update += RunAutomaticSetup;
    }

    private static void RunAutomaticSetup()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;

        EditorApplication.update -= RunAutomaticSetup;

        try
        {
            if (NeedsSetup())
                SetupWikiPage();

            EnsureDetailVideoOnExistingPrefab();
            EnsureCalloutOnExistingPrefab();
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
    }

    private static bool NeedsSetup()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WikiPagePrefabPath);
        if (prefab == null || FindDescendant(prefab.transform, "RecentDocumentsSidebar") == null)
            return true;

        Transform mainRow = FindDescendant(prefab.transform, "MainRow");
        if (mainRow == null || mainRow.GetComponent<ContentSizeFitter>() != null)
            return true;

        StringTableCollection collection =
            LocalizationEditorSettings.GetStringTableCollection(LocalizationTableName);
        if (collection == null)
            return true;

        return !IsLocalizationTableReady(collection, "ko", KoreanStrings)
            || !IsLocalizationTableReady(collection, "en", EnglishStrings)
            || !IsLocalizationTableReady(collection, "ja", JapaneseStrings)
            || !IsLocalizationTableReady(
                collection,
                "zh-Hans",
                SimplifiedChineseStrings)
            || !IsLocalizationTableReady(
                collection,
                "zh-Hant",
                TraditionalChineseStrings);
    }

    private static bool IsLocalizationTableReady(
        StringTableCollection collection,
        string localeCode,
        IReadOnlyDictionary<string, string> requiredEntries)
    {
        StringTable table = collection.GetTable(new LocaleIdentifier(localeCode)) as StringTable;
        if (table == null)
            return false;

        foreach (string key in requiredEntries.Keys)
        {
            if (table.GetEntry(key) == null)
                return false;
        }

        return true;
    }

    [MenuItem("Darkweb/Wiki/Rebuild Wiki Page Layout")]
    public static void SetupWikiPage()
    {
        EnsureFolder("Assets/Localization/Pages", "Wiki");
        EnsureLocalizationTables();

        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (font == null)
            throw new InvalidOperationException($"Galmuri11 TMP font was not found at {FontPath}.");

        WikiSearchResultItemView resultPrefab = CreateResultPrefab(font);
        WikiSearchHistoryItemView historyPrefab = CreateHistoryPrefab(font);
        WikiCalloutBlockView calloutPrefab = CreateCalloutPrefab(font);
        WikiDatabaseSO database = AssetDatabase.LoadAssetAtPath<WikiDatabaseSO>(DatabasePath);
        if (database == null)
            throw new InvalidOperationException($"Wiki database was not found at {DatabasePath}.");

        CreateWikiPagePrefab(font, database, resultPrefab, historyPrefab, calloutPrefab);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Wiki page layout, item prefabs, and WikiUI localization tables were rebuilt.");
    }

    private static void EnsureLocalizationTables()
    {
        StringTableCollection collection =
            LocalizationEditorSettings.GetStringTableCollection(LocalizationTableName);
        if (collection == null)
        {
            collection = LocalizationEditorSettings.CreateStringTableCollection(
                LocalizationTableName,
                LocalizationFolder);
        }

        if (collection == null)
            throw new InvalidOperationException("Could not create WikiUI string tables.");

        ApplyLocalizationTable(collection, new LocaleIdentifier("ko"), KoreanStrings);
        ApplyLocalizationTable(collection, new LocaleIdentifier("en"), EnglishStrings);
        ApplyLocalizationTable(collection, new LocaleIdentifier("ja"), JapaneseStrings);
        ApplyLocalizationTable(
            collection,
            new LocaleIdentifier("zh-Hans"),
            SimplifiedChineseStrings);
        ApplyLocalizationTable(
            collection,
            new LocaleIdentifier("zh-Hant"),
            TraditionalChineseStrings);
        EditorUtility.SetDirty(collection.SharedData);
    }

    private static void ApplyLocalizationTable(
        StringTableCollection collection,
        LocaleIdentifier localeIdentifier,
        IReadOnlyDictionary<string, string> values)
    {
        StringTable table = collection.GetTable(localeIdentifier) as StringTable;
        if (table == null)
            table = collection.AddNewTable(localeIdentifier) as StringTable;
        if (table == null)
            throw new InvalidOperationException($"Could not create WikiUI table for {localeIdentifier.Code}.");

        foreach (KeyValuePair<string, string> pair in values)
        {
            StringTableEntry entry = table.GetEntry(pair.Key);
            if (entry == null)
                table.AddEntry(pair.Key, pair.Value);
            else
                entry.Value = pair.Value;
        }

        EditorUtility.SetDirty(table);
    }

    private static WikiSearchResultItemView CreateResultPrefab(TMP_FontAsset font)
    {
        GameObject root = CreateUiObject("WikiSearchResultItem", null);
        RectTransform rect = root.GetComponent<RectTransform>();
        SetTopStretch(rect, 82f);

        Image background = root.AddComponent<Image>();
        background.color = new Color32(250, 251, 252, 255);
        Outline outline = root.AddComponent<Outline>();
        outline.effectColor = BorderColor;
        outline.effectDistance = new Vector2(1f, -1f);

        Button button = root.AddComponent<Button>();
        button.targetGraphic = background;
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        SetButtonColors(button, Color.white, new Color32(239, 244, 250, 255), new Color32(226, 235, 246, 255));

        LayoutElement layout = root.AddComponent<LayoutElement>();
        layout.minHeight = 82f;
        layout.preferredHeight = 82f;
        layout.flexibleWidth = 1f;

        VerticalLayoutGroup vertical = root.AddComponent<VerticalLayoutGroup>();
        vertical.padding = new RectOffset(16, 16, 10, 10);
        vertical.spacing = 4f;
        vertical.childAlignment = TextAnchor.UpperLeft;
        vertical.childControlWidth = true;
        vertical.childControlHeight = true;
        vertical.childForceExpandWidth = true;
        vertical.childForceExpandHeight = false;

        TextMeshProUGUI nameText = CreateText(
            "EntryNameText",
            root.transform,
            font,
            "문서 이름",
            21f,
            InkColor,
            FontStyles.Bold,
            TextAlignmentOptions.Left);
        SetTextLayout(nameText, 28f);

        TextMeshProUGUI tagsText = CreateText(
            "TagsText",
            root.transform,
            font,
            "#태그",
            14f,
            NavyColor,
            FontStyles.Normal,
            TextAlignmentOptions.Left);
        SetTextLayout(tagsText, 20f);

        WikiSearchResultItemView view = root.AddComponent<WikiSearchResultItemView>();
        SerializedObject serialized = new SerializedObject(view);
        SetObjectReference(serialized, "button", button);
        SetObjectReference(serialized, "entryNameText", nameText);
        SetObjectReference(serialized, "tagsText", tagsText);
        serialized.ApplyModifiedPropertiesWithoutUndo();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, ResultPrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        return saved.GetComponent<WikiSearchResultItemView>();
    }

    private static WikiSearchHistoryItemView CreateHistoryPrefab(TMP_FontAsset font)
    {
        GameObject root = CreateUiObject("WikiSearchHistoryItem", null);
        RectTransform rect = root.GetComponent<RectTransform>();
        SetTopStretch(rect, 34f);

        Image background = root.AddComponent<Image>();
        background.color = Color.clear;
        Button button = root.AddComponent<Button>();
        button.targetGraphic = background;
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        SetButtonColors(button, Color.white, new Color32(231, 237, 244, 255), new Color32(217, 228, 240, 255));

        LayoutElement layout = root.AddComponent<LayoutElement>();
        layout.minHeight = 34f;
        layout.preferredHeight = 34f;
        layout.flexibleWidth = 1f;

        TextMeshProUGUI queryText = CreateText(
            "QueryText",
            root.transform,
            font,
            "문서 제목",
            14f,
            NavyColor,
            FontStyles.Normal,
            TextAlignmentOptions.Left);
        RectTransform queryRect = queryText.rectTransform;
        queryRect.anchorMin = Vector2.zero;
        queryRect.anchorMax = Vector2.one;
        queryRect.offsetMin = new Vector2(8f, 2f);
        queryRect.offsetMax = new Vector2(-30f, -2f);
        queryText.overflowMode = TextOverflowModes.Ellipsis;
        queryText.textWrappingMode = TextWrappingModes.NoWrap;

        GameObject removeObject = CreateUiObject("RemoveButton", root.transform);
        RectTransform removeRect = removeObject.GetComponent<RectTransform>();
        removeRect.anchorMin = new Vector2(1f, 0.5f);
        removeRect.anchorMax = new Vector2(1f, 0.5f);
        removeRect.pivot = new Vector2(1f, 0.5f);
        removeRect.anchoredPosition = new Vector2(-5f, 0f);
        removeRect.sizeDelta = new Vector2(24f, 24f);

        Image removeImage = removeObject.AddComponent<Image>();
        removeImage.color = Color.clear;
        Button removeButton = removeObject.AddComponent<Button>();
        removeButton.targetGraphic = removeImage;
        removeButton.transition = Selectable.Transition.None;
        removeButton.navigation = new Navigation { mode = Navigation.Mode.None };
        SetButtonColors(removeButton, Color.white, new Color32(229, 232, 236, 255), new Color32(212, 218, 225, 255));

        TextMeshProUGUI removeText = CreateText(
            "Label",
            removeObject.transform,
            font,
            "×",
            15f,
            MutedColor,
            FontStyles.Normal,
            TextAlignmentOptions.Center);
        Stretch(removeText.rectTransform);

        WikiSearchHistoryItemView view = root.AddComponent<WikiSearchHistoryItemView>();
        SerializedObject serialized = new SerializedObject(view);
        SetObjectReference(serialized, "button", button);
        SetObjectReference(serialized, "removeButton", removeButton);
        SetObjectReference(serialized, "queryText", queryText);
        serialized.ApplyModifiedPropertiesWithoutUndo();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, HistoryPrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        return saved.GetComponent<WikiSearchHistoryItemView>();
    }

    private static WikiCalloutBlockView CreateCalloutPrefab(TMP_FontAsset font)
    {
        GameObject root = CreateUiObject("WikiCalloutBlock", null);
        Image background = root.AddComponent<Image>();
        background.color = new Color32(245, 246, 248, 255);
        background.raycastTarget = false;

        LayoutElement rootLayout = root.AddComponent<LayoutElement>();
        rootLayout.minHeight = 56f;
        rootLayout.flexibleWidth = 1f;

        VerticalLayoutGroup layout = root.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(20, 16, 14, 14);
        layout.spacing = 0f;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        GameObject borderObject = CreateUiObject("DashedBorder", root.transform);
        Stretch(borderObject.GetComponent<RectTransform>());
        UIDashedRectangle dashedBorder = borderObject.AddComponent<UIDashedRectangle>();
        dashedBorder.color = BorderColor;
        dashedBorder.raycastTarget = false;
        LayoutElement borderLayout = borderObject.AddComponent<LayoutElement>();
        borderLayout.ignoreLayout = true;
        SerializedObject borderSerialized = new SerializedObject(dashedBorder);
        borderSerialized.FindProperty("thickness").floatValue = 1.5f;
        borderSerialized.FindProperty("dashLength").floatValue = 6f;
        borderSerialized.FindProperty("gapLength").floatValue = 4f;
        borderSerialized.ApplyModifiedPropertiesWithoutUndo();

        GameObject accentObject = CreateUiObject("AccentLine", root.transform);
        RectTransform accentRect = accentObject.GetComponent<RectTransform>();
        accentRect.anchorMin = new Vector2(0f, 0f);
        accentRect.anchorMax = new Vector2(0f, 1f);
        accentRect.pivot = new Vector2(0f, 0.5f);
        accentRect.anchoredPosition = Vector2.zero;
        accentRect.sizeDelta = new Vector2(4f, 0f);
        Image accentLine = accentObject.AddComponent<Image>();
        accentLine.color = NavyColor;
        accentLine.raycastTarget = false;
        LayoutElement accentLayout = accentObject.AddComponent<LayoutElement>();
        accentLayout.ignoreLayout = true;

        TextMeshProUGUI contentText = CreateText(
            "ContentText",
            root.transform,
            font,
            "콜아웃 내용",
            17f,
            InkColor,
            FontStyles.Normal,
            TextAlignmentOptions.TopLeft);
        contentText.textWrappingMode = TextWrappingModes.Normal;
        contentText.lineSpacing = 8f;
        contentText.paragraphSpacing = 8f;
        contentText.overflowMode = TextOverflowModes.Overflow;

        WikiCalloutBlockView view = root.AddComponent<WikiCalloutBlockView>();
        SerializedObject viewSerialized = new SerializedObject(view);
        SetObjectReference(viewSerialized, "contentText", contentText);
        SetObjectReference(viewSerialized, "accentLine", accentLine);
        SetObjectReference(viewSerialized, "dashedBorder", dashedBorder);
        viewSerialized.ApplyModifiedPropertiesWithoutUndo();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, CalloutPrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        return saved.GetComponent<WikiCalloutBlockView>();
    }

    private static void CreateWikiPagePrefab(
        TMP_FontAsset font,
        WikiDatabaseSO database,
        WikiSearchResultItemView resultPrefab,
        WikiSearchHistoryItemView historyPrefab,
        WikiCalloutBlockView calloutPrefab)
    {
        GameObject root = CreateUiObject("WikiPage", null);
        Stretch(root.GetComponent<RectTransform>());
        Image pageBackground = root.AddComponent<Image>();
        pageBackground.color = PageBackground;
        pageBackground.raycastTarget = false;

        WikiPageController controller = root.AddComponent<WikiPageController>();
        ProgramBrowserPageLayout pageLayout = root.AddComponent<ProgramBrowserPageLayout>();

        GameObject contentObject = CreateUiObject("ContentWrapper", root.transform);
        RectTransform content = contentObject.GetComponent<RectTransform>();
        content.anchorMin = new Vector2(0.5f, 1f);
        content.anchorMax = new Vector2(0.5f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = new Vector2(0f, -32f);
        content.sizeDelta = new Vector2(1200f, 0f);

        Image panel = contentObject.AddComponent<Image>();
        panel.color = PanelBackground;
        Outline panelOutline = contentObject.AddComponent<Outline>();
        panelOutline.effectColor = BorderColor;
        panelOutline.effectDistance = new Vector2(1f, -1f);

        VerticalLayoutGroup contentLayout = contentObject.AddComponent<VerticalLayoutGroup>();
        contentLayout.padding = new RectOffset(34, 34, 24, 36);
        contentLayout.spacing = 16f;
        contentLayout.childAlignment = TextAnchor.UpperCenter;
        contentLayout.childControlWidth = true;
        contentLayout.childControlHeight = true;
        contentLayout.childForceExpandWidth = true;
        contentLayout.childForceExpandHeight = false;
        ContentSizeFitter contentFitter = contentObject.AddComponent<ContentSizeFitter>();
        contentFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        GameObject header = CreateUiObject("Header", contentObject.transform);
        LayoutElement headerLayout = header.AddComponent<LayoutElement>();
        headerLayout.minHeight = 48f;
        headerLayout.preferredHeight = 48f;
        HorizontalLayoutGroup headerGroup = header.AddComponent<HorizontalLayoutGroup>();
        headerGroup.spacing = 10f;
        headerGroup.childAlignment = TextAnchor.MiddleLeft;
        headerGroup.childControlWidth = true;
        headerGroup.childControlHeight = true;
        headerGroup.childForceExpandWidth = false;
        headerGroup.childForceExpandHeight = true;

        (Button titleButton, TextMeshProUGUI titleText) = CreateTextButton(
            "TitleButton",
            header.transform,
            font,
            "NIRA DATABASE",
            30f,
            250f,
            46f,
            Color.clear,
            InkColor,
            FontStyles.Bold);

        (Button randomButton, TextMeshProUGUI randomText) = CreateTextButton(
            "RandomButton",
            header.transform,
            font,
            "랜덤 탐색",
            15f,
            112f,
            40f,
            Color.clear,
            NavyColor,
            FontStyles.Normal);

        GameObject spacer = CreateUiObject("HeaderSpacer", header.transform);
        LayoutElement spacerLayout = spacer.AddComponent<LayoutElement>();
        spacerLayout.flexibleWidth = 1f;

        (TMP_InputField searchInput, TextMeshProUGUI searchPlaceholder) = CreateSearchInput(
            "SearchInput",
            header.transform,
            font);

        (Button searchButton, TextMeshProUGUI searchButtonText) = CreateTextButton(
            "SearchButton",
            header.transform,
            font,
            "검색",
            15f,
            82f,
            38f,
            NavyColor,
            Color.white,
            FontStyles.Bold);

        CreateHorizontalDivider("HeaderDivider", contentObject.transform);

        GameObject mainRow = CreateUiObject("MainRow", contentObject.transform);
        HorizontalLayoutGroup mainGroup = mainRow.AddComponent<HorizontalLayoutGroup>();
        mainGroup.spacing = 24f;
        mainGroup.childAlignment = TextAnchor.UpperLeft;
        mainGroup.childControlWidth = true;
        mainGroup.childControlHeight = true;
        mainGroup.childForceExpandWidth = false;
        mainGroup.childForceExpandHeight = false;
        GameObject sidebar = CreateUiObject("RecentDocumentsSidebar", mainRow.transform);
        Image sidebarImage = sidebar.AddComponent<Image>();
        sidebarImage.color = SidebarBackground;
        LayoutElement sidebarLayout = sidebar.AddComponent<LayoutElement>();
        sidebarLayout.minWidth = 210f;
        sidebarLayout.preferredWidth = 210f;
        sidebarLayout.flexibleWidth = 0f;
        sidebarLayout.minHeight = 600f;
        sidebarLayout.preferredHeight = 600f;
        sidebarLayout.flexibleHeight = 0f;
        VerticalLayoutGroup sidebarGroup = sidebar.AddComponent<VerticalLayoutGroup>();
        sidebarGroup.padding = new RectOffset(16, 16, 18, 18);
        sidebarGroup.spacing = 9f;
        sidebarGroup.childAlignment = TextAnchor.UpperLeft;
        sidebarGroup.childControlWidth = true;
        sidebarGroup.childControlHeight = true;
        sidebarGroup.childForceExpandWidth = true;
        sidebarGroup.childForceExpandHeight = false;

        TextMeshProUGUI recentTitle = CreateText(
            "RecentDocumentsTitle",
            sidebar.transform,
            font,
            "최근 열람 문서",
            17f,
            InkColor,
            FontStyles.Bold,
            TextAlignmentOptions.Left);
        SetTextLayout(recentTitle, 28f);
        CreateHorizontalDivider("RecentDivider", sidebar.transform);

        TextMeshProUGUI recentEmpty = CreateText(
            "RecentDocumentsEmpty",
            sidebar.transform,
            font,
            "최근 열람한 문서가 없습니다",
            13f,
            MutedColor,
            FontStyles.Normal,
            TextAlignmentOptions.TopLeft);
        recentEmpty.textWrappingMode = TextWrappingModes.Normal;
        SetTextLayout(recentEmpty, 48f);

        GameObject historyScrollObject = CreateUiObject("RecentDocumentsScrollView", sidebar.transform);
        LayoutElement historyScrollLayout = historyScrollObject.AddComponent<LayoutElement>();
        historyScrollLayout.minHeight = 0f;
        historyScrollLayout.flexibleHeight = 1f;

        GameObject historyViewportObject = CreateUiObject(
            "RecentDocumentsViewport",
            historyScrollObject.transform);
        RectTransform historyViewport = historyViewportObject.GetComponent<RectTransform>();
        historyViewport.anchorMin = Vector2.zero;
        historyViewport.anchorMax = Vector2.one;
        historyViewport.offsetMin = Vector2.zero;
        historyViewport.offsetMax = new Vector2(-12f, 0f);
        Image historyViewportImage = historyViewportObject.AddComponent<Image>();
        historyViewportImage.color = new Color(1f, 1f, 1f, 0.001f);
        historyViewportObject.AddComponent<RectMask2D>();

        GameObject historyRootObject = CreateUiObject("SearchHistoryRoot", historyViewportObject.transform);
        RectTransform historyRoot = historyRootObject.GetComponent<RectTransform>();
        historyRoot.anchorMin = new Vector2(0f, 1f);
        historyRoot.anchorMax = new Vector2(1f, 1f);
        historyRoot.pivot = new Vector2(0.5f, 1f);
        historyRoot.anchoredPosition = Vector2.zero;
        historyRoot.sizeDelta = Vector2.zero;
        VerticalLayoutGroup historyGroup = historyRootObject.AddComponent<VerticalLayoutGroup>();
        historyGroup.spacing = 2f;
        historyGroup.childAlignment = TextAnchor.UpperLeft;
        historyGroup.childControlWidth = true;
        historyGroup.childControlHeight = true;
        historyGroup.childForceExpandWidth = true;
        historyGroup.childForceExpandHeight = false;
        ContentSizeFitter historyFitter = historyRootObject.AddComponent<ContentSizeFitter>();
        historyFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        GameObject scrollbarObject = CreateUiObject(
            "RecentDocumentsScrollbar",
            historyScrollObject.transform);
        RectTransform scrollbarRect = scrollbarObject.GetComponent<RectTransform>();
        scrollbarRect.anchorMin = new Vector2(1f, 0f);
        scrollbarRect.anchorMax = Vector2.one;
        scrollbarRect.pivot = Vector2.one;
        scrollbarRect.anchoredPosition = Vector2.zero;
        scrollbarRect.sizeDelta = new Vector2(10f, 0f);
        Image scrollbarImage = scrollbarObject.AddComponent<Image>();
        scrollbarImage.color = new Color32(220, 224, 230, 255);

        GameObject slidingAreaObject = CreateUiObject("Sliding Area", scrollbarObject.transform);
        RectTransform slidingArea = slidingAreaObject.GetComponent<RectTransform>();
        slidingArea.anchorMin = Vector2.zero;
        slidingArea.anchorMax = Vector2.one;
        slidingArea.offsetMin = new Vector2(1f, 1f);
        slidingArea.offsetMax = new Vector2(-1f, -1f);

        GameObject handleObject = CreateUiObject("Handle", slidingAreaObject.transform);
        RectTransform handleRect = handleObject.GetComponent<RectTransform>();
        handleRect.anchorMin = Vector2.zero;
        handleRect.anchorMax = Vector2.one;
        handleRect.offsetMin = Vector2.zero;
        handleRect.offsetMax = Vector2.zero;
        Image handleImage = handleObject.AddComponent<Image>();
        handleImage.color = new Color32(135, 145, 158, 255);
        Scrollbar scrollbar = scrollbarObject.AddComponent<Scrollbar>();
        scrollbar.targetGraphic = handleImage;
        scrollbar.handleRect = handleRect;
        scrollbar.direction = Scrollbar.Direction.BottomToTop;

        ScrollRect historyScrollRect = historyScrollObject.AddComponent<ScrollRect>();
        historyScrollRect.content = historyRoot;
        historyScrollRect.viewport = historyViewport;
        historyScrollRect.horizontal = false;
        historyScrollRect.vertical = true;
        historyScrollRect.movementType = ScrollRect.MovementType.Clamped;
        historyScrollRect.inertia = true;
        historyScrollRect.scrollSensitivity = 24f;
        historyScrollRect.verticalScrollbar = scrollbar;
        historyScrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        GameObject mainColumn = CreateUiObject("MainColumn", mainRow.transform);
        LayoutElement mainColumnLayout = mainColumn.AddComponent<LayoutElement>();
        mainColumnLayout.minWidth = 0f;
        mainColumnLayout.flexibleWidth = 1f;
        mainColumnLayout.minHeight = 600f;
        VerticalLayoutGroup mainColumnGroup = mainColumn.AddComponent<VerticalLayoutGroup>();
        mainColumnGroup.childAlignment = TextAnchor.UpperLeft;
        mainColumnGroup.childControlWidth = true;
        mainColumnGroup.childControlHeight = true;
        mainColumnGroup.childForceExpandWidth = true;
        mainColumnGroup.childForceExpandHeight = false;
        GameObject resultsSection = CreateUiObject("ResultsSection", mainColumn.transform);
        VerticalLayoutGroup resultsGroup = resultsSection.AddComponent<VerticalLayoutGroup>();
        resultsGroup.spacing = 12f;
        resultsGroup.childAlignment = TextAnchor.UpperLeft;
        resultsGroup.childControlWidth = true;
        resultsGroup.childControlHeight = true;
        resultsGroup.childForceExpandWidth = true;
        resultsGroup.childForceExpandHeight = false;
        LayoutElement resultsLayout = resultsSection.AddComponent<LayoutElement>();
        resultsLayout.minHeight = 600f;

        TextMeshProUGUI statusText = CreateText(
            "StatusText",
            resultsSection.transform,
            font,
            string.Empty,
            18f,
            InkColor,
            FontStyles.Bold,
            TextAlignmentOptions.Left);
        SetTextLayout(statusText, 30f);

        TextMeshProUGUI noResultsText = CreateText(
            "NoResultsText",
            resultsSection.transform,
            font,
            "검색 결과가 없습니다",
            16f,
            MutedColor,
            FontStyles.Normal,
            TextAlignmentOptions.Left);
        SetTextLayout(noResultsText, 32f);

        GameObject resultsRootObject = CreateUiObject("ResultsRoot", resultsSection.transform);
        RectTransform resultsRoot = resultsRootObject.GetComponent<RectTransform>();
        VerticalLayoutGroup resultsRootGroup = resultsRootObject.AddComponent<VerticalLayoutGroup>();
        resultsRootGroup.spacing = 10f;
        resultsRootGroup.childAlignment = TextAnchor.UpperLeft;
        resultsRootGroup.childControlWidth = true;
        resultsRootGroup.childControlHeight = true;
        resultsRootGroup.childForceExpandWidth = true;
        resultsRootGroup.childForceExpandHeight = false;
        GameObject detailSection = CreateUiObject("DetailSection", mainColumn.transform);
        VerticalLayoutGroup detailGroup = detailSection.AddComponent<VerticalLayoutGroup>();
        detailGroup.spacing = 10f;
        detailGroup.childAlignment = TextAnchor.UpperCenter;
        detailGroup.childControlWidth = true;
        detailGroup.childControlHeight = true;
        detailGroup.childForceExpandWidth = true;
        detailGroup.childForceExpandHeight = false;
        (Button backButton, TextMeshProUGUI backText) = CreateTextButton(
            "BackButton",
            detailSection.transform,
            font,
            "← 검색 결과로 돌아가기",
            14f,
            -1f,
            30f,
            Color.clear,
            NavyColor,
            FontStyles.Normal,
            TextAlignmentOptions.Left);

        TextMeshProUGUI detailName = CreateText(
            "DetailNameText",
            detailSection.transform,
            font,
            "문서 이름",
            30f,
            InkColor,
            FontStyles.Bold,
            TextAlignmentOptions.Left);
        SetTextLayout(detailName, 46f);

        TextMeshProUGUI detailTags = CreateText(
            "DetailTagsText",
            detailSection.transform,
            font,
            "#태그",
            14f,
            NavyColor,
            FontStyles.Normal,
            TextAlignmentOptions.Left);
        SetTextLayout(detailTags, 24f);
        CreateHorizontalDivider("DetailDivider", detailSection.transform);

        GameObject imageContainerObject = CreateUiObject("DetailImageContainer", detailSection.transform);
        RectTransform imageContainer = imageContainerObject.GetComponent<RectTransform>();
        LayoutElement imageContainerLayout = imageContainerObject.AddComponent<LayoutElement>();
        imageContainerLayout.minHeight = 360f;
        imageContainerLayout.preferredHeight = 360f;

        GameObject imageObject = CreateUiObject("DetailImage", imageContainerObject.transform);
        RectTransform imageRect = imageObject.GetComponent<RectTransform>();
        imageRect.anchorMin = new Vector2(0.5f, 0.5f);
        imageRect.anchorMax = new Vector2(0.5f, 0.5f);
        imageRect.pivot = new Vector2(0.5f, 0.5f);
        imageRect.anchoredPosition = Vector2.zero;
        imageRect.sizeDelta = new Vector2(620f, 360f);
        Image detailImage = imageObject.AddComponent<Image>();
        detailImage.color = Color.white;
        detailImage.preserveAspect = true;
        detailImage.raycastTarget = true;
        Button detailImageButton = imageObject.AddComponent<Button>();
        detailImageButton.targetGraphic = detailImage;
        detailImageButton.transition = Selectable.Transition.None;
        detailImageButton.navigation = new Navigation { mode = Navigation.Mode.None };
        (RawImage detailVideo, VideoPlayer detailVideoPlayer, Button detailVideoPlayButton) =
            CreateDetailVideo(imageObject.transform, null);

        GameObject captionObject = CreateUiObject("Caption", imageContainerObject.transform);
        RectTransform captionRect = captionObject.GetComponent<RectTransform>();
        captionRect.anchorMin = new Vector2(0.5f, 0f);
        captionRect.anchorMax = new Vector2(0.5f, 0f);
        captionRect.pivot = new Vector2(0.5f, 0f);
        captionRect.anchoredPosition = new Vector2(0f, 30f);
        captionRect.sizeDelta = new Vector2(620f, 30f);
        Image captionBackground = captionObject.AddComponent<Image>();
        captionBackground.color = new Color32(238, 239, 240, 255);
        captionBackground.raycastTarget = false;
        Outline captionOutline = captionObject.AddComponent<Outline>();
        captionOutline.effectColor = BorderColor;
        captionOutline.effectDistance = new Vector2(1f, -1f);

        TextMeshProUGUI captionText = CreateText(
            "Text (TMP)",
            captionObject.transform,
            font,
            string.Empty,
            13f,
            MutedColor,
            FontStyles.Normal,
            TextAlignmentOptions.Left);
        RectTransform captionTextRect = captionText.rectTransform;
        captionTextRect.anchorMin = Vector2.zero;
        captionTextRect.anchorMax = Vector2.one;
        captionTextRect.offsetMin = new Vector2(8f, 3f);
        captionTextRect.offsetMax = new Vector2(-8f, -3f);
        captionText.textWrappingMode = TextWrappingModes.Normal;
        captionText.overflowMode = TextOverflowModes.Overflow;
        captionObject.SetActive(false);

        GameObject detailContentContainerObject = CreateUiObject(
            "DetailContentContainer",
            detailSection.transform);
        RectTransform detailContentRoot = detailContentContainerObject.GetComponent<RectTransform>();
        VerticalLayoutGroup detailContentLayout =
            detailContentContainerObject.AddComponent<VerticalLayoutGroup>();
        detailContentLayout.padding = new RectOffset(60, 60, 0, 0);
        detailContentLayout.spacing = 16f;
        detailContentLayout.childAlignment = TextAnchor.UpperLeft;
        detailContentLayout.childControlWidth = true;
        detailContentLayout.childControlHeight = true;
        detailContentLayout.childForceExpandWidth = true;
        detailContentLayout.childForceExpandHeight = false;

        TextMeshProUGUI detailContent = CreateText(
            "DetailContentText",
            detailContentRoot,
            font,
            "문서 내용",
            17f,
            InkColor,
            FontStyles.Normal,
            TextAlignmentOptions.TopLeft);
        detailContent.textWrappingMode = TextWrappingModes.Normal;
        detailContent.lineSpacing = 12f;
        detailContent.paragraphSpacing = 14f;
        detailContent.overflowMode = TextOverflowModes.Overflow;
        detailContent.gameObject.SetActive(false);

        GameObject referencesDivider = CreateHorizontalDivider("ReferencesDivider", detailSection.transform);
        GameObject referencesSection = CreateUiObject("DetailReferencesSection", detailSection.transform);
        VerticalLayoutGroup referencesLayout = referencesSection.AddComponent<VerticalLayoutGroup>();
        referencesLayout.padding = new RectOffset(0, 0, 10, 0);
        referencesLayout.spacing = 6f;
        referencesLayout.childAlignment = TextAnchor.UpperLeft;
        referencesLayout.childControlWidth = true;
        referencesLayout.childControlHeight = true;
        referencesLayout.childForceExpandWidth = true;
        referencesLayout.childForceExpandHeight = false;

        TextMeshProUGUI referencesTitle = CreateText(
            "DetailReferencesTitleText",
            referencesSection.transform,
            font,
            "참고자료",
            14f,
            new Color32(115, 121, 132, 255),
            FontStyles.Normal,
            TextAlignmentOptions.Left);
        SetTextLayout(referencesTitle, 20f);

        TextMeshProUGUI referencesText = CreateText(
            "DetailReferencesText",
            referencesSection.transform,
            font,
            "위키 운영팀, 「검색 및 문서 분류 지침」",
            13f,
            new Color32(133, 139, 148, 255),
            FontStyles.Normal,
            TextAlignmentOptions.TopLeft);
        referencesText.lineSpacing = 6f;
        referencesText.paragraphSpacing = 4f;
        LayoutElement referencesTextLayout = referencesText.gameObject.AddComponent<LayoutElement>();
        referencesTextLayout.minHeight = 22f;

        detailSection.SetActive(false);
        statusText.gameObject.SetActive(false);
        noResultsText.gameObject.SetActive(false);
        resultsRootObject.SetActive(false);
        imageContainerObject.SetActive(false);

        SerializedObject controllerSerialized = new SerializedObject(controller);
        SetObjectReference(controllerSerialized, "database", database);
        SetObjectReference(controllerSerialized, "resultItemPrefab", resultPrefab);
        SetObjectReference(controllerSerialized, "searchHistoryItemPrefab", historyPrefab);
        controllerSerialized.FindProperty("initialSearchEntryKey").stringValue = "Mass_Death_Incident";
        SetObjectReference(controllerSerialized, "pageTitleButton", titleButton);
        SetObjectReference(controllerSerialized, "pageTitleText", titleText);
        SetObjectReference(controllerSerialized, "randomButton", randomButton);
        SetObjectReference(controllerSerialized, "randomButtonText", randomText);
        SetObjectReference(controllerSerialized, "searchInput", searchInput);
        SetObjectReference(controllerSerialized, "searchPlaceholderText", searchPlaceholder);
        SetObjectReference(controllerSerialized, "searchButton", searchButton);
        SetObjectReference(controllerSerialized, "searchButtonText", searchButtonText);
        SetObjectReference(controllerSerialized, "searchRow", header);
        SetObjectReference(controllerSerialized, "recentDocumentsTitleText", recentTitle);
        SetObjectReference(controllerSerialized, "recentDocumentsEmptyText", recentEmpty);
        SetObjectReference(controllerSerialized, "searchHistoryScrollRect", historyScrollRect);
        SetObjectReference(controllerSerialized, "searchHistoryRoot", historyRoot);
        SetObjectReference(controllerSerialized, "resultsSection", resultsSection);
        SetObjectReference(controllerSerialized, "statusText", statusText);
        SetObjectReference(controllerSerialized, "noResultsTextObject", noResultsText.gameObject);
        SetObjectReference(controllerSerialized, "noResultsText", noResultsText);
        SetObjectReference(controllerSerialized, "resultsRoot", resultsRoot);
        SetObjectReference(controllerSerialized, "detailSection", detailSection);
        SetObjectReference(controllerSerialized, "backButton", backButton);
        SetObjectReference(controllerSerialized, "backButtonText", backText);
        SetObjectReference(controllerSerialized, "detailNameText", detailName);
        SetObjectReference(controllerSerialized, "detailTagsText", detailTags);
        SetObjectReference(controllerSerialized, "detailImageContainer", imageContainer);
        SetObjectReference(controllerSerialized, "detailImage", detailImage);
        SetObjectReference(controllerSerialized, "detailImageButton", detailImageButton);
        SetObjectReference(controllerSerialized, "detailVideo", detailVideo);
        SetObjectReference(controllerSerialized, "detailVideoPlayer", detailVideoPlayer);
        SetObjectReference(controllerSerialized, "detailVideoPlayButton", detailVideoPlayButton);
        SetObjectReference(controllerSerialized, "detailImageCaption", captionObject);
        SetObjectReference(controllerSerialized, "detailImageCaptionText", captionText);
        SetObjectReference(controllerSerialized, "detailContentRoot", detailContentRoot);
        SetObjectReference(controllerSerialized, "detailContentText", detailContent);
        SetObjectReference(controllerSerialized, "detailCalloutPrefab", calloutPrefab);
        SetObjectReference(controllerSerialized, "detailReferencesDivider", referencesDivider);
        SetObjectReference(controllerSerialized, "detailReferencesSection", referencesSection);
        SetObjectReference(controllerSerialized, "detailReferencesTitleText", referencesTitle);
        SetObjectReference(controllerSerialized, "detailReferencesText", referencesText);
        SetObjectReference(controllerSerialized, "contentWrapper", content);
        controllerSerialized.FindProperty("maxSearchHistoryItems").intValue = 0;
        controllerSerialized.FindProperty("detailImageMaxWidth").floatValue = 620f;
        controllerSerialized.FindProperty("detailImageMaxHeight").floatValue = 360f;
        controllerSerialized.FindProperty("detailImageVerticalPadding").floatValue = 30f;
        controllerSerialized.FindProperty("detailImageCaptionMinHeight").floatValue = 30f;
        controllerSerialized.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject layoutSerialized = new SerializedObject(pageLayout);
        SetObjectReference(layoutSerialized, "contentWrapper", content);
        layoutSerialized.FindProperty("minimumContentWidth").floatValue = 1200f;
        layoutSerialized.FindProperty("maximumContentWidth").floatValue = 1200f;
        layoutSerialized.FindProperty("horizontalAlignment").enumValueIndex = 1;
        layoutSerialized.FindProperty("updateContinuously").boolValue = true;
        layoutSerialized.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, WikiPagePrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
    }

    private static void EnsureDetailVideoOnExistingPrefab()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WikiPagePrefabPath);
        if (prefab == null)
            return;

        Transform prefabVideo = FindDescendant(prefab.transform, "DetailVideo");
        if (prefabVideo != null && prefabVideo.GetSiblingIndex() == 0)
            return;

        GameObject root = PrefabUtility.LoadPrefabContents(WikiPagePrefabPath);
        try
        {
            WikiPageController controller = root.GetComponent<WikiPageController>();
            Transform imageTransform = FindDescendant(root.transform, "DetailImage");
            if (controller == null || imageTransform == null)
                return;

            Transform videoTransform = FindDescendant(root.transform, "DetailVideo");
            RawImage detailVideo;
            VideoPlayer detailVideoPlayer;
            Button detailVideoPlayButton;
            if (videoTransform == null)
            {
                VolFxUIDitherEffect sourceEffect = imageTransform.GetComponent<VolFxUIDitherEffect>();
                (detailVideo, detailVideoPlayer, detailVideoPlayButton) =
                    CreateDetailVideo(imageTransform, sourceEffect);
                videoTransform = detailVideo.transform;
            }
            else
            {
                detailVideo = videoTransform.GetComponent<RawImage>();
                detailVideoPlayer = videoTransform.GetComponent<VideoPlayer>();
                detailVideoPlayButton = videoTransform.GetComponentInChildren<Button>(true);
            }

            videoTransform.SetSiblingIndex(0);

            SerializedObject serialized = new SerializedObject(controller);
            SetObjectReference(serialized, "detailVideo", detailVideo);
            SetObjectReference(serialized, "detailVideoPlayer", detailVideoPlayer);
            SetObjectReference(serialized, "detailVideoPlayButton", detailVideoPlayButton);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, WikiPagePrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    [MenuItem("Darkweb/Wiki/Ensure Wiki Callout Prototype")]
    public static void EnsureCalloutPrototype()
    {
        EnsureCalloutOnExistingPrefab();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Wiki callout prefab and WikiPage references are ready.");
    }

    private static void EnsureCalloutOnExistingPrefab()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WikiPagePrefabPath);
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (prefab == null || font == null)
            return;

        GameObject calloutPrefabObject =
            AssetDatabase.LoadAssetAtPath<GameObject>(CalloutPrefabPath);
        WikiCalloutBlockView calloutPrefab = calloutPrefabObject != null
            ? calloutPrefabObject.GetComponent<WikiCalloutBlockView>()
            : null;
        if (calloutPrefab == null)
            calloutPrefab = CreateCalloutPrefab(font);

        WikiPageController prefabController = prefab.GetComponent<WikiPageController>();
        Transform prefabContentRoot = FindDescendant(prefab.transform, "DetailContentContainer");
        Transform prefabText = FindDescendant(prefab.transform, "DetailContentText");
        VerticalLayoutGroup prefabLayout = prefabContentRoot != null
            ? prefabContentRoot.GetComponent<VerticalLayoutGroup>()
            : null;
        if (prefabController != null && prefabContentRoot != null && prefabText != null)
        {
            SerializedObject prefabSerialized = new SerializedObject(prefabController);
            bool referencesReady =
                prefabSerialized.FindProperty("detailContentRoot").objectReferenceValue
                    == prefabContentRoot.GetComponent<RectTransform>()
                && prefabSerialized.FindProperty("detailContentText").objectReferenceValue
                    == prefabText.GetComponent<TMP_Text>()
                && prefabSerialized.FindProperty("detailCalloutPrefab").objectReferenceValue
                    == calloutPrefab;
            bool layoutReady = prefabLayout != null
                && Mathf.Approximately(prefabLayout.spacing, 16f)
                && !prefabText.gameObject.activeSelf
                && prefabText.GetComponent<LayoutElement>() == null;
            if (referencesReady && layoutReady)
                return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(WikiPagePrefabPath);
        try
        {
            WikiPageController controller = root.GetComponent<WikiPageController>();
            Transform detailSection = FindDescendant(root.transform, "DetailSection");
            Transform contentTextTransform = FindDescendant(root.transform, "DetailContentText");
            if (controller == null || detailSection == null || contentTextTransform == null)
                return;

            Transform contentRootTransform = FindDescendant(root.transform, "DetailContentContainer");
            if (contentRootTransform == null)
            {
                int targetSiblingIndex = contentTextTransform.GetSiblingIndex();
                GameObject contentRootObject = CreateUiObject(
                    "DetailContentContainer",
                    detailSection);
                contentRootTransform = contentRootObject.transform;
                contentRootTransform.SetSiblingIndex(targetSiblingIndex);
                contentTextTransform.SetParent(contentRootTransform, false);
            }

            VerticalLayoutGroup contentLayout =
                contentRootTransform.GetComponent<VerticalLayoutGroup>();
            if (contentLayout == null)
                contentLayout = contentRootTransform.gameObject.AddComponent<VerticalLayoutGroup>();
            contentLayout.padding = new RectOffset(60, 60, 0, 0);
            contentLayout.spacing = 16f;
            contentLayout.childAlignment = TextAnchor.UpperLeft;
            contentLayout.childControlWidth = true;
            contentLayout.childControlHeight = true;
            contentLayout.childForceExpandWidth = true;
            contentLayout.childForceExpandHeight = false;

            LayoutElement legacyTextLayout = contentTextTransform.GetComponent<LayoutElement>();
            if (legacyTextLayout != null)
                UnityEngine.Object.DestroyImmediate(legacyTextLayout);
            contentTextTransform.gameObject.SetActive(false);

            SerializedObject serialized = new SerializedObject(controller);
            SetObjectReference(
                serialized,
                "detailContentRoot",
                contentRootTransform.GetComponent<RectTransform>());
            SetObjectReference(serialized, "detailContentText", contentTextTransform.GetComponent<TMP_Text>());
            SetObjectReference(serialized, "detailCalloutPrefab", calloutPrefab);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, WikiPagePrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static (RawImage Video, VideoPlayer Player, Button PlayButton) CreateDetailVideo(
        Transform parent,
        VolFxUIDitherEffect sourceEffect)
    {
        GameObject videoObject = CreateUiObject("DetailVideo", parent);
        videoObject.transform.SetSiblingIndex(0);
        Stretch(videoObject.GetComponent<RectTransform>());
        RawImage video = videoObject.AddComponent<RawImage>();
        video.color = Color.white;
        video.raycastTarget = false;

        VideoPlayer player = videoObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.isLooping = false;
        player.source = VideoSource.VideoClip;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.audioOutputMode = VideoAudioOutputMode.Direct;
        player.waitForFirstFrame = true;
        player.skipOnDrop = true;

        VolFxUIDitherEffect videoEffect = videoObject.AddComponent<VolFxUIDitherEffect>();
        if (sourceEffect != null)
            videoEffect.CopySettingsFrom(sourceEffect);

        GameObject playButtonObject = CreateUiObject("PlayButton", videoObject.transform);
        RectTransform playButtonRect = playButtonObject.GetComponent<RectTransform>();
        playButtonRect.anchorMin = new Vector2(0.5f, 0.5f);
        playButtonRect.anchorMax = new Vector2(0.5f, 0.5f);
        playButtonRect.pivot = new Vector2(0.5f, 0.5f);
        playButtonRect.anchoredPosition = Vector2.zero;
        playButtonRect.sizeDelta = new Vector2(70f, 70f);

        Image playButtonImage = playButtonObject.AddComponent<Image>();
        playButtonImage.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(PlayButtonSpritePath);
        playButtonImage.color = Color.white;
        playButtonImage.raycastTarget = true;

        Button playButton = playButtonObject.AddComponent<Button>();
        playButton.targetGraphic = playButtonImage;
        playButton.transition = Selectable.Transition.None;
        playButton.navigation = new Navigation { mode = Navigation.Mode.None };
        SetButtonColors(
            playButton,
            Color.white,
            Color.white,
            new Color(0.78f, 0.78f, 0.78f, 1f));

        videoObject.SetActive(false);
        return (video, player, playButton);
    }

    private static (TMP_InputField Input, TextMeshProUGUI Placeholder) CreateSearchInput(
        string name,
        Transform parent,
        TMP_FontAsset font)
    {
        GameObject root = CreateUiObject(name, parent);
        Image background = root.AddComponent<Image>();
        background.color = Color.white;
        Outline outline = root.AddComponent<Outline>();
        outline.effectColor = BorderColor;
        outline.effectDistance = new Vector2(1f, -1f);

        LayoutElement layout = root.AddComponent<LayoutElement>();
        layout.minWidth = 390f;
        layout.preferredWidth = 390f;
        layout.minHeight = 38f;
        layout.preferredHeight = 38f;

        TMP_InputField input = root.AddComponent<TMP_InputField>();
        input.transition = Selectable.Transition.None;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.contentType = TMP_InputField.ContentType.Standard;
        input.navigation = new Navigation { mode = Navigation.Mode.None };
        input.selectionColor = new Color32(88, 133, 185, 120);

        GameObject viewportObject = CreateUiObject("Text Area", root.transform);
        RectTransform viewport = viewportObject.GetComponent<RectTransform>();
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = new Vector2(12f, 4f);
        viewport.offsetMax = new Vector2(-12f, -4f);
        viewportObject.AddComponent<RectMask2D>();

        TextMeshProUGUI placeholder = CreateText(
            "Placeholder",
            viewportObject.transform,
            font,
            "문서 이름",
            15f,
            new Color32(144, 150, 158, 255),
            FontStyles.Normal,
            TextAlignmentOptions.Left);
        Stretch(placeholder.rectTransform);
        placeholder.textWrappingMode = TextWrappingModes.NoWrap;

        TextMeshProUGUI text = CreateText(
            "Text",
            viewportObject.transform,
            font,
            string.Empty,
            15f,
            InkColor,
            FontStyles.Normal,
            TextAlignmentOptions.Left);
        Stretch(text.rectTransform);
        text.textWrappingMode = TextWrappingModes.NoWrap;

        input.textViewport = viewport;
        input.textComponent = text;
        input.placeholder = placeholder;
        return (input, placeholder);
    }

    private static (Button Button, TextMeshProUGUI Label) CreateTextButton(
        string name,
        Transform parent,
        TMP_FontAsset font,
        string label,
        float fontSize,
        float preferredWidth,
        float preferredHeight,
        Color backgroundColor,
        Color textColor,
        FontStyles fontStyle,
        TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        GameObject root = CreateUiObject(name, parent);
        Image image = root.AddComponent<Image>();
        image.color = backgroundColor;
        Button button = root.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };

        if (backgroundColor.a > 0.01f)
        {
            SetButtonColors(button, Color.white, new Color32(225, 235, 247, 255), NavyPressedColor);
            Outline outline = root.AddComponent<Outline>();
            outline.effectColor = backgroundColor == NavyColor ? NavyPressedColor : BorderColor;
            outline.effectDistance = new Vector2(1f, -1f);
        }
        else
        {
            SetButtonColors(button, Color.white, new Color32(235, 240, 246, 255), new Color32(220, 230, 241, 255));
        }

        LayoutElement layout = root.AddComponent<LayoutElement>();
        if (preferredWidth > 0f)
        {
            layout.minWidth = preferredWidth;
            layout.preferredWidth = preferredWidth;
        }
        else
        {
            layout.flexibleWidth = 1f;
        }
        layout.minHeight = preferredHeight;
        layout.preferredHeight = preferredHeight;

        TextMeshProUGUI text = CreateText(
            "Label",
            root.transform,
            font,
            label,
            fontSize,
            textColor,
            fontStyle,
            alignment);
        Stretch(text.rectTransform);
        text.margin = alignment == TextAlignmentOptions.Left
            ? new Vector4(2f, 0f, 2f, 0f)
            : Vector4.zero;
        return (button, text);
    }

    private static TextMeshProUGUI CreateText(
        string name,
        Transform parent,
        TMP_FontAsset font,
        string value,
        float fontSize,
        Color color,
        FontStyles fontStyle,
        TextAlignmentOptions alignment)
    {
        GameObject gameObject = CreateUiObject(name, parent);
        TextMeshProUGUI text = gameObject.AddComponent<TextMeshProUGUI>();
        text.font = font;
        text.fontSharedMaterial = font.material;
        text.text = value;
        text.fontSize = fontSize;
        text.color = color;
        text.fontStyle = fontStyle;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.richText = true;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Overflow;
        return text;
    }

    private static void SetTextLayout(TMP_Text text, float preferredHeight)
    {
        LayoutElement layout = text.gameObject.AddComponent<LayoutElement>();
        layout.minHeight = preferredHeight;
        layout.preferredHeight = preferredHeight;
        layout.flexibleWidth = 1f;
    }

    private static GameObject CreateHorizontalDivider(string name, Transform parent)
    {
        GameObject divider = CreateUiObject(name, parent);
        Image image = divider.AddComponent<Image>();
        image.color = BorderColor;
        image.raycastTarget = false;
        LayoutElement layout = divider.AddComponent<LayoutElement>();
        layout.minHeight = 1f;
        layout.preferredHeight = 1f;
        layout.flexibleWidth = 1f;
        return divider;
    }

    private static GameObject CreateUiObject(string name, Transform parent)
    {
        GameObject gameObject = new GameObject(name, typeof(RectTransform));
        gameObject.layer = 5;
        if (parent != null)
            gameObject.transform.SetParent(parent, false);
        return gameObject;
    }

    private static void SetTopStretch(RectTransform rect, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(0f, height);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.zero;
    }

    private static void SetButtonColors(Button button, Color normal, Color highlighted, Color pressed)
    {
        ColorBlock colors = button.colors;
        colors.normalColor = normal;
        colors.highlightedColor = highlighted;
        colors.pressedColor = pressed;
        colors.selectedColor = highlighted;
        colors.disabledColor = new Color(0.75f, 0.75f, 0.75f, 0.5f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
    }

    private static void SetObjectReference(SerializedObject serialized, string propertyName, UnityEngine.Object value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property == null)
            throw new InvalidOperationException($"Serialized property '{propertyName}' was not found on {serialized.targetObject}.");
        property.objectReferenceValue = value;
    }

    private static void EnsureFolder(string parent, string child)
    {
        string path = $"{parent}/{child}";
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder(parent, child);
    }

    private static Transform FindDescendant(Transform root, string name)
    {
        if (root == null)
            return null;

        Transform[] descendants = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < descendants.Length; i++)
        {
            if (descendants[i].name == name)
                return descendants[i];
        }

        return null;
    }
}

[CustomPropertyDrawer(typeof(WikiRegisteredLocaleAttribute))]
public sealed class WikiRegisteredLocaleDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        IReadOnlyList<Locale> locales = LocalizationEditorSettings.GetLocales();
        string[] labels = new string[locales.Count + 1];
        labels[0] = "None";

        Locale current = property.objectReferenceValue as Locale;
        int selectedIndex = 0;
        for (int i = 0; i < locales.Count; i++)
        {
            Locale locale = locales[i];
            string code = locale != null ? locale.Identifier.Code : string.Empty;
            labels[i + 1] = locale != null ? $"{locale.LocaleName} [{code}]" : "Missing Locale";
            if (locale == current)
                selectedIndex = i + 1;
        }

        EditorGUI.BeginProperty(position, label, property);
        Rect popupPosition = EditorGUI.PrefixLabel(position, label);
        int nextIndex = EditorGUI.Popup(popupPosition, selectedIndex, labels);
        property.objectReferenceValue = nextIndex > 0 ? locales[nextIndex - 1] : null;
        EditorGUI.EndProperty();
    }
}
#endif
