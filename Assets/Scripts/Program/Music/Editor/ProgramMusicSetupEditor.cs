using System;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;
using UnityEngine.UI;

public static class ProgramMusicSetupEditor
{
    private const string ProgramPrefabPath = "Assets/Prefabs/Program/ProgramMusic.prefab";
    private const string RowPrefabPath = "Assets/Prefabs/Program/Music/MusicTrackListItem.prefab";
    private const string DataRoot = "Assets/Data/Program/Music";
    private const string TrackRoot = DataRoot + "/Tracks";
    private const string LibraryPath = DataRoot + "/DefaultMusicLibrary.asset";
    private const string TitleTrackPath = TrackRoot + "/TitleTheme.asset";
    private const string HorrorTrackPath = TrackRoot + "/NoResultsHorror.asset";
    private const string LocalizationRoot = "Assets/Localization/Programs/Music";
    private const string LocalizationTableName = "ProgramMusic";
    private const string ButtonSpritePath = "Assets/Sprites/UI/UI_Button.png";
    private const string FontGuid = "1de668b91d911154e8c5356485dff521";

    private static readonly Color PanelColor = new Color32(232, 225, 210, 255);
    private static readonly Color InsetColor = PanelColor;
    private static readonly Color Navy = new Color32(0, 0, 128, 255);

    private sealed class LocalizationRefs
    {
        public Guid TableGuid;
        public readonly Dictionary<string, long> EntryIds = new Dictionary<string, long>();

        public LocalizedString Get(string key)
        {
            return new LocalizedString(TableGuid, EntryIds[key]);
        }
    }

    [InitializeOnLoadMethod]
    private static void ScheduleAutoSetup()
    {
        EditorApplication.delayCall += AutoSetup;
    }

    [MenuItem("Tools/Darkweb/Music/Rebuild Music Program")]
    public static void RebuildMusicProgram()
    {
        EnsureSetup(true);
        Debug.Log("Music Player: ProgramMusic assets rebuilt and verified.");
    }

    private static void AutoSetup()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            return;

        try
        {
            EnsureSetup(false);
        }
        catch (Exception exception)
        {
            Debug.LogError($"Music Player automatic setup failed: {exception}");
        }
    }

    private static void EnsureSetup(bool forceUiRebuild)
    {
        EnsureFolder("Assets/Localization", "Programs");
        EnsureFolder("Assets/Localization/Programs", "Music");
        EnsureFolder("Assets/Data/Program", "Music");
        EnsureFolder(DataRoot, "Tracks");
        EnsureFolder("Assets/Prefabs/Program", "Music");

        LocalizationRefs localization = EnsureLocalization();
        MusicLibrarySO library = EnsureSampleLibrary(localization);
        MusicTrackListItemView rowPrefab = EnsureRowPrefab();

        GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ProgramPrefabPath);
        bool hasController = prefabAsset != null && prefabAsset.GetComponent<ProgramMusicController>() != null;
        if (forceUiRebuild || !hasController)
            RebuildProgramPrefab(library, rowPrefab, localization);

        EnsureLibraryActionButtons(localization);

        AssetDatabase.SaveAssets();
    }

    private static void EnsureLibraryActionButtons(LocalizationRefs localization)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(ProgramPrefabPath);
        if (root == null)
            return;

        bool changed = false;
        try
        {
            Transform libraryPanel = FindDescendant(root.transform, "LibraryPanel");
            Transform addTransform = libraryPanel != null
                ? FindDescendant(libraryPanel, "AddButton")
                : null;
            if (libraryPanel == null || addTransform == null)
                return;

            Transform addAllTransform = FindDescendant(libraryPanel, "AddAllButton");
            if (addAllTransform == null)
            {
                SetRect(
                    addTransform.GetComponent<RectTransform>(),
                    Vector2.zero,
                    new Vector2(0.5f, 0f),
                    new Vector2(8f, 8f),
                    new Vector2(-4f, 48f));

                GameObject addAllObject = UnityEngine.Object.Instantiate(
                    addTransform.gameObject,
                    libraryPanel,
                    false);
                addAllObject.name = "AddAllButton";
                addAllTransform = addAllObject.transform;
                SetRect(
                    addAllObject.GetComponent<RectTransform>(),
                    new Vector2(0.5f, 0f),
                    new Vector2(1f, 0f),
                    new Vector2(4f, 8f),
                    new Vector2(-8f, 48f));

                TMP_Text label = addAllObject.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    label.text = "ADD ALL";
                    MusicLocalizedText localized = label.GetComponent<MusicLocalizedText>();
                    if (localized != null)
                    {
                        SetPrivateField(localized, "value", localization.Get("AddAll"));
                        SetPrivateField(localized, "fallback", "ADD ALL");
                    }
                }
                changed = true;
            }

            Button addAllButton = addAllTransform != null
                ? addAllTransform.GetComponent<Button>()
                : null;
            ProgramMusicController controller = root.GetComponent<ProgramMusicController>();
            if (controller != null && addAllButton != null)
            {
                SerializedObject serializedController = new SerializedObject(controller);
                SerializedProperty addAllProperty = serializedController.FindProperty("addAllButton");
                if (addAllProperty != null && addAllProperty.objectReferenceValue != addAllButton)
                {
                    addAllProperty.objectReferenceValue = addAllButton;
                    serializedController.ApplyModifiedPropertiesWithoutUndo();
                    changed = true;
                }
            }

            if (changed)
                PrefabUtility.SaveAsPrefabAsset(root, ProgramPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static LocalizationRefs EnsureLocalization()
    {
        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(LocalizationTableName);
        if (collection == null)
        {
            var locales = new List<UnityEngine.Localization.Locale>();
            UnityEngine.Localization.Locale englishLocale = LocalizationEditorSettings.GetLocale("en");
            UnityEngine.Localization.Locale koreanLocale = LocalizationEditorSettings.GetLocale("ko");
            if (englishLocale != null)
                locales.Add(englishLocale);
            if (koreanLocale != null)
                locales.Add(koreanLocale);
            collection = LocalizationEditorSettings.CreateStringTableCollection(
                LocalizationTableName,
                LocalizationRoot,
                locales);
        }

        if (collection == null)
            throw new InvalidOperationException("Could not create ProgramMusic localization collection.");

        StringTable englishTable = EnsureTable(collection, "en");
        StringTable koreanTable = EnsureTable(collection, "ko");

        var english = new Dictionary<string, string>
        {
            { "ProgramName", "Music" },
            { "Library", "MUSIC LIBRARY" },
            { "Playlist", "PLAYLIST" },
            { "NowPlaying", "NOW PLAYING" },
            { "Add", "ADD" },
            { "AddAll", "ADD ALL" },
            { "Remove", "REMOVE" },
            { "Clear", "CLEAR ALL" },
            { "EmptyLibrary", "No music is registered." },
            { "EmptyPlaylist", "The playlist is empty." },
            { "NoTrack", "No track selected" },
            { "TrackTitleTheme", "Title Theme" },
            { "TrackNoResultsHorror", "No Results (Horror)" },
        };
        var korean = new Dictionary<string, string>
        {
            { "AddAll", "모두 추가" },
            { "ProgramName", "음악" },
            { "Library", "음악 보관함" },
            { "Playlist", "재생목록" },
            { "NowPlaying", "현재 재생" },
            { "Add", "추가" },
            { "Remove", "제거" },
            { "Clear", "전체 삭제" },
            { "EmptyLibrary", "등록된 음악이 없습니다." },
            { "EmptyPlaylist", "재생목록이 비어 있습니다." },
            { "NoTrack", "선택한 음악 없음" },
            { "TrackTitleTheme", "타이틀 테마" },
            { "TrackNoResultsHorror", "검색 실패 (공포)" },
        };

        foreach (KeyValuePair<string, string> pair in english)
        {
            SetTableEntry(englishTable, pair.Key, pair.Value);
            SetTableEntry(koreanTable, pair.Key, korean[pair.Key]);
        }

        EditorUtility.SetDirty(englishTable);
        EditorUtility.SetDirty(koreanTable);
        EditorUtility.SetDirty(collection.SharedData);
        LocalizationEditorSettings.SetPreloadTableFlag(englishTable, true);
        LocalizationEditorSettings.SetPreloadTableFlag(koreanTable, true);

        var refs = new LocalizationRefs { TableGuid = collection.SharedData.TableCollectionNameGuid };
        foreach (string key in english.Keys)
        {
            SharedTableData.SharedTableEntry entry = collection.SharedData.GetEntry(key);
            if (entry == null)
                throw new InvalidOperationException($"ProgramMusic localization key was not created: {key}");
            refs.EntryIds[key] = entry.Id;
        }

        return refs;
    }

    private static StringTable EnsureTable(StringTableCollection collection, string localeCode)
    {
        StringTable table = collection.GetTable(localeCode) as StringTable;
        if (table != null)
            return table;

        UnityEngine.Localization.Locale locale = LocalizationEditorSettings.GetLocale(localeCode);
        if (locale == null)
            throw new InvalidOperationException($"Localization locale is missing: {localeCode}");

        return collection.AddNewTable(locale.Identifier) as StringTable;
    }

    private static void SetTableEntry(StringTable table, string key, string value)
    {
        StringTableEntry entry = table.GetEntry(key);
        if (entry == null)
            table.AddEntry(key, value);
        else if (!string.Equals(entry.Value, value, StringComparison.Ordinal))
            entry.Value = value;
    }

    private static MusicLibrarySO EnsureSampleLibrary(LocalizationRefs localization)
    {
        MusicTrackSO title = EnsureTrack(
            TitleTrackPath,
            "sample.title-theme",
            localization.Get("TrackTitleTheme"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/BGM_Title.mp3"));
        MusicTrackSO horror = EnsureTrack(
            HorrorTrackPath,
            "sample.no-results-horror",
            localization.Get("TrackNoResultsHorror"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/BGM_NoResultsFound_horror.wav"));

        MusicLibrarySO library = AssetDatabase.LoadAssetAtPath<MusicLibrarySO>(LibraryPath);
        if (library != null)
            return library;

        library = ScriptableObject.CreateInstance<MusicLibrarySO>();
        AssetDatabase.CreateAsset(library, LibraryPath);

        // Seed the two sample tracks only when the library is created for the
        // first time. Existing libraries are user-authored data and must never
        // be resized or overwritten during script reloads or automatic setup.
        SerializedObject serialized = new SerializedObject(library);
        SerializedProperty tracks = serialized.FindProperty("tracks");
        tracks.arraySize = 2;
        tracks.GetArrayElementAtIndex(0).objectReferenceValue = title;
        tracks.GetArrayElementAtIndex(1).objectReferenceValue = horror;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(library);
        return library;
    }

    private static MusicTrackSO EnsureTrack(
        string path,
        string id,
        LocalizedString title,
        AudioClip clip)
    {
        MusicTrackSO track = AssetDatabase.LoadAssetAtPath<MusicTrackSO>(path);
        if (track == null)
        {
            track = ScriptableObject.CreateInstance<MusicTrackSO>();
            AssetDatabase.CreateAsset(track, path);
        }

        SetPrivateField(track, "trackId", id);
        SetPrivateField(track, "localizedTitle", title);
        SetPrivateField(track, "audioClip", clip);
        SetPrivateField(track, "volume", 1f);
        EditorUtility.SetDirty(track);
        return track;
    }

    private static MusicTrackListItemView EnsureRowPrefab()
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(RowPrefabPath);
        if (existing != null)
        {
            MusicTrackListItemView existingView = existing.GetComponent<MusicTrackListItemView>();
            if (existingView != null)
                return existingView;
        }

        GameObject row = new GameObject("MusicTrackListItem", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        RectTransform rect = row.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(0f, 34f);
        Image background = row.GetComponent<Image>();
        background.color = PanelColor;
        LayoutElement layout = row.GetComponent<LayoutElement>();
        layout.preferredHeight = 34f;
        layout.flexibleWidth = 1f;

        TMP_Text status = CreateText("Status", rect, "", 16f, TextAlignmentOptions.Center);
        SetRect(status.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(24f, 0f));
        TMP_Text title = CreateText("Title", rect, "Track", 16f, TextAlignmentOptions.MidlineLeft);
        SetRect(title.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(26f, 0f), new Vector2(-70f, 0f));
        TMP_Text duration = CreateText("Duration", rect, "00:00", 16f, TextAlignmentOptions.MidlineRight);
        SetRect(duration.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-68f, 0f), new Vector2(-8f, 0f));

        MusicTrackListItemView view = row.AddComponent<MusicTrackListItemView>();
        SetPrivateField(view, "background", background);
        SetPrivateField(view, "titleText", title);
        SetPrivateField(view, "durationText", duration);
        SetPrivateField(view, "statusText", status);
        SetPrivateField(view, "normalColor", PanelColor);

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(row, RowPrefabPath);
        UnityEngine.Object.DestroyImmediate(row);
        return saved.GetComponent<MusicTrackListItemView>();
    }

    private static void RebuildProgramPrefab(
        MusicLibrarySO library,
        MusicTrackListItemView rowPrefab,
        LocalizationRefs localization)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(ProgramPrefabPath);
        if (root == null)
            throw new InvalidOperationException("ProgramMusic prefab could not be loaded.");

        try
        {
            Transform content = FindDescendant(root.transform, "Content");
            if (content == null)
                throw new InvalidOperationException("ProgramMusic prefab has no Content transform.");

            Transform oldUi = content.Find("MusicUI");
            if (oldUi != null)
                UnityEngine.Object.DestroyImmediate(oldUi.gameObject);

            ProgramMusicController oldController = root.GetComponent<ProgramMusicController>();
            if (oldController != null)
                UnityEngine.Object.DestroyImmediate(oldController);

            Sprite buttonSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ButtonSpritePath);
            RectTransform uiRoot = CreateRect("MusicUI", content, Vector2.zero, Vector2.one, new Vector2(8f, 8f), new Vector2(-8f, -8f));
            Image uiBackground = uiRoot.gameObject.AddComponent<Image>();
            uiBackground.color = PanelColor;

            RectTransform libraryPanel = CreatePanel("LibraryPanel", uiRoot, buttonSprite);
            SetRect(libraryPanel, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(300f, 0f));
            TMP_Text libraryHeader = CreateTopLabel("LibraryHeader", libraryPanel, "MUSIC LIBRARY", 8f, 8f, 8f, 28f, 18f, TextAlignmentOptions.MidlineLeft);
            AddLocalization(libraryHeader, localization.Get("Library"), "MUSIC LIBRARY");
            CreateScrollView("LibraryScroll", libraryPanel, 8f, 8f, 42f, 58f, out RectTransform libraryRowsRoot, out TMP_Text libraryEmpty);
            AddLocalization(libraryEmpty, localization.Get("EmptyLibrary"), "No music is registered.");
            Button addButton = CreateBottomButton("AddButton", libraryPanel, buttonSprite, "ADD", 8f, 8f, 8f, 40f, out TMP_Text addLabel);
            SetRect(addButton.GetComponent<RectTransform>(), Vector2.zero, new Vector2(0.5f, 0f), new Vector2(8f, 8f), new Vector2(-4f, 48f));
            AddLocalization(addLabel, localization.Get("Add"), "ADD");
            Button addAllButton = CreateBottomButton("AddAllButton", libraryPanel, buttonSprite, "ADD ALL", 0f, 8f, 8f, 40f, out TMP_Text addAllLabel);
            SetRect(addAllButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(1f, 0f), new Vector2(4f, 8f), new Vector2(-8f, 48f));
            AddLocalization(addAllLabel, localization.Get("AddAll"), "ADD ALL");

            RectTransform rightPanel = CreatePanel("RightPanel", uiRoot, buttonSprite);
            SetRect(rightPanel, new Vector2(0f, 0f), Vector2.one, new Vector2(310f, 0f), Vector2.zero);

            RectTransform controlsPanel = CreatePanel("PlaybackPanel", rightPanel, buttonSprite);
            SetTopRect(controlsPanel, 0f, 0f, 0f, 205f);
            TMP_Text nowHeader = CreateTopLabel("NowPlayingHeader", controlsPanel, "NOW PLAYING", 10f, 10f, 6f, 28f, 18f, TextAlignmentOptions.MidlineLeft);
            AddLocalization(nowHeader, localization.Get("NowPlaying"), "NOW PLAYING");

            RectTransform nowInset = CreateInset("NowPlayingInset", controlsPanel);
            SetTopRect(nowInset, 10f, 10f, 38f, 40f);
            TMP_Text nowPlaying = CreateText("TrackTitle", nowInset, "No track selected", 18f, TextAlignmentOptions.MidlineLeft);
            SetRect(nowPlaying.rectTransform, Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-10f, 0f));

            TMP_Text elapsed = CreateTopLabel("Elapsed", controlsPanel, "00:00", 10f, 0f, 84f, 30f, 16f, TextAlignmentOptions.MidlineLeft);
            SetRect(elapsed.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f, -114f), new Vector2(66f, -84f));
            TMP_Text total = CreateText("Total", controlsPanel, "00:00", 16f, TextAlignmentOptions.MidlineRight);
            SetRect(total.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-66f, -114f), new Vector2(-10f, -84f));
            Slider seek = CreateSlider("Seek", controlsPanel, buttonSprite);
            SetRect(seek.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(72f, -108f), new Vector2(-72f, -90f));
            MusicSeekBar seekBar = seek.gameObject.AddComponent<MusicSeekBar>();

            const float buttonGap = 8f;
            float buttonWidth = 82f;
            float buttonStart = 10f;
            Button previous = CreateTopButton("PreviousButton", controlsPanel, buttonSprite, "|<", buttonStart, 0f, 126f, buttonWidth, 50f, out _);
            Button playPause = CreateTopButton("PlayPauseButton", controlsPanel, buttonSprite, ">", buttonStart + (buttonWidth + buttonGap), 0f, 126f, buttonWidth, 50f, out TMP_Text playGlyph);
            Button stop = CreateTopButton("StopButton", controlsPanel, buttonSprite, "[]", buttonStart + (buttonWidth + buttonGap) * 2f, 0f, 126f, buttonWidth, 50f, out _);
            Button next = CreateTopButton("NextButton", controlsPanel, buttonSprite, ">|", buttonStart + (buttonWidth + buttonGap) * 3f, 10f, 126f, buttonWidth, 50f, out _);

            RectTransform playlistPanel = CreatePanel("PlaylistPanel", rightPanel, buttonSprite);
            SetRect(playlistPanel, Vector2.zero, Vector2.one, new Vector2(0f, 0f), new Vector2(0f, -215f));
            TMP_Text playlistHeader = CreateTopLabel("PlaylistHeader", playlistPanel, "PLAYLIST", 8f, 8f, 6f, 28f, 18f, TextAlignmentOptions.MidlineLeft);
            AddLocalization(playlistHeader, localization.Get("Playlist"), "PLAYLIST");
            CreateScrollView("PlaylistScroll", playlistPanel, 8f, 8f, 38f, 58f, out RectTransform playlistRowsRoot, out TMP_Text playlistEmpty);
            AddLocalization(playlistEmpty, localization.Get("EmptyPlaylist"), "The playlist is empty.");
            Button remove = CreateBottomButton("RemoveButton", playlistPanel, buttonSprite, "REMOVE", 8f, 0f, 8f, 40f, out TMP_Text removeLabel);
            SetRect(remove.GetComponent<RectTransform>(), Vector2.zero, Vector2.zero, new Vector2(8f, 8f), new Vector2(170f, 48f));
            AddLocalization(removeLabel, localization.Get("Remove"), "REMOVE");
            Button clear = CreateBottomButton("ClearButton", playlistPanel, buttonSprite, "CLEAR ALL", 0f, 8f, 8f, 40f, out TMP_Text clearLabel);
            SetRect(clear.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-170f, 8f), new Vector2(-8f, 48f));
            AddLocalization(clearLabel, localization.Get("Clear"), "CLEAR ALL");

            ProgramMusicController controller = root.AddComponent<ProgramMusicController>();
            SetPrivateField(controller, "library", library);
            SetPrivateField(controller, "rowPrefab", rowPrefab);
            SetPrivateField(controller, "libraryRowsRoot", libraryRowsRoot);
            SetPrivateField(controller, "libraryEmptyText", libraryEmpty);
            SetPrivateField(controller, "addButton", addButton);
            SetPrivateField(controller, "addAllButton", addAllButton);
            SetPrivateField(controller, "nowPlayingText", nowPlaying);
            SetPrivateField(controller, "elapsedText", elapsed);
            SetPrivateField(controller, "totalText", total);
            SetPrivateField(controller, "seekSlider", seek);
            SetPrivateField(controller, "seekBar", seekBar);
            SetPrivateField(controller, "previousButton", previous);
            SetPrivateField(controller, "playPauseButton", playPause);
            SetPrivateField(controller, "playPauseGlyph", playGlyph);
            SetPrivateField(controller, "stopButton", stop);
            SetPrivateField(controller, "nextButton", next);
            SetPrivateField(controller, "playlistRowsRoot", playlistRowsRoot);
            SetPrivateField(controller, "playlistEmptyText", playlistEmpty);
            SetPrivateField(controller, "removeButton", remove);
            SetPrivateField(controller, "clearButton", clear);
            SetPrivateField(controller, "noTrackText", localization.Get("NoTrack"));
            SetPrivateField(controller, "noTrackFallback", "No track selected");

            PrefabUtility.SaveAsPrefabAsset(root, ProgramPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static RectTransform CreatePanel(string name, Transform parent, Sprite sprite)
    {
        RectTransform rect = CreateRect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = PanelColor;
        image.sprite = sprite;
        image.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
        return rect;
    }

    private static RectTransform CreateInset(string name, Transform parent)
    {
        RectTransform rect = CreateRect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = InsetColor;
        Outline outline = rect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(70, 70, 70, 255);
        outline.effectDistance = new Vector2(-2f, 2f);
        return rect;
    }

    private static void CreateScrollView(
        string name,
        Transform parent,
        float left,
        float right,
        float top,
        float bottom,
        out RectTransform content,
        out TMP_Text emptyText)
    {
        RectTransform frame = CreateInset(name, parent);
        SetRect(frame, Vector2.zero, Vector2.one, new Vector2(left, bottom), new Vector2(-right, -top));

        RectTransform viewport = CreateRect("Viewport", frame, Vector2.zero, Vector2.one, new Vector2(3f, 3f), new Vector2(-19f, -3f));
        Image viewportImage = viewport.gameObject.AddComponent<Image>();
        viewportImage.color = PanelColor;
        Mask mask = viewport.gameObject.AddComponent<Mask>();
        mask.showMaskGraphic = true;

        content = CreateRect("Rows", viewport, new Vector2(0f, 1f), Vector2.one, Vector2.zero, Vector2.zero);
        content.pivot = new Vector2(0.5f, 1f);
        VerticalLayoutGroup layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 1f;
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        layout.childForceExpandWidth = true;
        ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        ScrollRect scroll = frame.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 28f;
        scroll.verticalScrollbar = CreateVerticalScrollbar(frame);
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

        emptyText = CreateText("Empty", viewport, "Empty", 15f, TextAlignmentOptions.Center);
        SetRect(emptyText.rectTransform, Vector2.zero, Vector2.one, new Vector2(10f, 10f), new Vector2(-10f, -10f));
    }

    private static Scrollbar CreateVerticalScrollbar(Transform parent)
    {
        Sprite buttonSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ButtonSpritePath);

        RectTransform root = CreateRect(
            "VerticalScrollbar",
            parent,
            new Vector2(1f, 0f),
            Vector2.one,
            new Vector2(-19f, 3f),
            new Vector2(-3f, -3f));

        Image background = root.gameObject.AddComponent<Image>();
        background.color = new Color32(224, 224, 224, 255);
        background.sprite = buttonSprite;
        background.type = buttonSprite != null ? Image.Type.Sliced : Image.Type.Simple;

        RectTransform slidingArea = CreateRect(
            "Sliding Area",
            root,
            Vector2.zero,
            Vector2.one,
            new Vector2(2f, 2f),
            new Vector2(-2f, -2f));
        RectTransform handle = CreateRect(
            "Handle",
            slidingArea,
            Vector2.zero,
            Vector2.one,
            Vector2.zero,
            Vector2.zero);

        Image handleImage = handle.gameObject.AddComponent<Image>();
        handleImage.color = new Color32(192, 192, 192, 255);
        handleImage.sprite = buttonSprite;
        handleImage.type = buttonSprite != null ? Image.Type.Sliced : Image.Type.Simple;

        Scrollbar scrollbar = root.gameObject.AddComponent<Scrollbar>();
        scrollbar.handleRect = handle;
        scrollbar.targetGraphic = handleImage;
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.value = 1f;
        scrollbar.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = scrollbar.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color32(245, 245, 245, 255);
        colors.pressedColor = new Color32(200, 200, 200, 255);
        colors.selectedColor = Color.white;
        colors.disabledColor = Color.white;
        colors.fadeDuration = 0f;
        scrollbar.colors = colors;
        return scrollbar;
    }

    private static Slider CreateSlider(string name, Transform parent, Sprite buttonSprite)
    {
        RectTransform root = CreateRect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Slider slider = root.gameObject.AddComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = 0f;
        slider.transition = Selectable.Transition.ColorTint;
        ColorBlock sliderColors = slider.colors;
        sliderColors.normalColor = Color.white;
        sliderColors.highlightedColor = new Color32(245, 245, 245, 255);
        sliderColors.pressedColor = new Color32(200, 200, 200, 255);
        sliderColors.selectedColor = Color.white;
        sliderColors.disabledColor = new Color32(200, 200, 200, 255);
        sliderColors.fadeDuration = 0f;
        slider.colors = sliderColors;

        RectTransform background = CreateRect("Background", root, new Vector2(0f, 0.35f), new Vector2(1f, 0.65f), Vector2.zero, Vector2.zero);
        Image backgroundImage = background.gameObject.AddComponent<Image>();
        backgroundImage.color = new Color32(70, 70, 70, 255);

        RectTransform fillArea = CreateRect("Fill Area", root, new Vector2(0f, 0.35f), new Vector2(1f, 0.65f), new Vector2(2f, 2f), new Vector2(-2f, -2f));
        RectTransform fill = CreateRect("Fill", fillArea, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Image fillImage = fill.gameObject.AddComponent<Image>();
        fillImage.color = Navy;

        RectTransform handleArea = CreateRect("Handle Slide Area", root, Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, 0f));
        RectTransform handle = CreateRect("Handle", handleArea, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(-8f, -3f), new Vector2(8f, 3f));
        Image handleImage = handle.gameObject.AddComponent<Image>();
        handleImage.color = Color.white;
        handleImage.sprite = buttonSprite;
        handleImage.type = buttonSprite != null ? Image.Type.Sliced : Image.Type.Simple;

        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImage;
        slider.direction = Slider.Direction.LeftToRight;
        return slider;
    }

    private static Button CreateTopButton(
        string name,
        Transform parent,
        Sprite sprite,
        string label,
        float left,
        float right,
        float top,
        float width,
        float height,
        out TMP_Text text)
    {
        RectTransform rect = CreateRect(name, parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(left, -top - height), new Vector2(left + width, -top));
        return FinishButton(rect, sprite, label, out text);
    }

    private static Button CreateBottomButton(
        string name,
        Transform parent,
        Sprite sprite,
        string label,
        float left,
        float right,
        float bottom,
        float height,
        out TMP_Text text)
    {
        RectTransform rect = CreateRect(name, parent, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(left, bottom), new Vector2(-right, bottom + height));
        return FinishButton(rect, sprite, label, out text);
    }

    private static Button FinishButton(RectTransform rect, Sprite sprite, string label, out TMP_Text text)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = Color.white;
        image.sprite = sprite;
        image.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color32(225, 225, 225, 255);
        colors.pressedColor = new Color32(150, 150, 150, 255);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color32(165, 165, 165, 255);
        colors.fadeDuration = 0f;
        button.colors = colors;
        text = CreateText("Label", rect, label, 17f, TextAlignmentOptions.Center);
        SetRect(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(4f, 2f), new Vector2(-4f, -2f));
        return button;
    }

    private static TMP_Text CreateTopLabel(
        string name,
        Transform parent,
        string text,
        float left,
        float right,
        float top,
        float height,
        float fontSize,
        TextAlignmentOptions alignment)
    {
        TMP_Text label = CreateText(name, parent, text, fontSize, alignment);
        SetTopRect(label.rectTransform, left, right, top, height);
        return label;
    }

    private static TMP_Text CreateText(
        string name,
        Transform parent,
        string value,
        float fontSize,
        TextAlignmentOptions alignment)
    {
        RectTransform rect = CreateRect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.black;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
        string fontPath = AssetDatabase.GUIDToAssetPath(FontGuid);
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fontPath);
        if (font != null)
            text.font = font;
        return text;
    }

    private static void AddLocalization(TMP_Text text, LocalizedString value, string fallback)
    {
        MusicLocalizedText localizer = text.gameObject.AddComponent<MusicLocalizedText>();
        SetPrivateField(localizer, "target", text);
        SetPrivateField(localizer, "value", value);
        SetPrivateField(localizer, "fallback", fallback);
    }

    private static RectTransform CreateRect(
        string name,
        Transform parent,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 offsetMin,
        Vector2 offsetMax)
    {
        GameObject gameObject = new GameObject(name, typeof(RectTransform));
        RectTransform rect = gameObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        SetRect(rect, anchorMin, anchorMax, offsetMin, offsetMax);
        return rect;
    }

    private static void SetRect(
        RectTransform rect,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 offsetMin,
        Vector2 offsetMax)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;
    }

    private static void SetTopRect(RectTransform rect, float left, float right, float top, float height)
    {
        SetRect(rect, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(left, -top - height), new Vector2(-right, -top));
    }

    private static Transform FindDescendant(Transform root, string name)
    {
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

    private static void EnsureFolder(string parent, string child)
    {
        string path = parent + "/" + child;
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder(parent, child);
    }

    private static void SetPrivateField(object target, string fieldName, object value)
    {
        FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        if (field == null)
            throw new MissingFieldException(target.GetType().Name, fieldName);
        field.SetValue(target, value);
    }
}
