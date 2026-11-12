#if UNITY_EDITOR
using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class FakebookSetupEditor
{
    public const string ContentPath = "Assets/Data/Browser/Fakebook/FakebookContent.asset";
    public const string PrefabPath = "Assets/Prefabs/Browser/Page/FakebookPage.prefab";
    public const string SitePath = "Assets/Data/Browser/Address/Fakebook.asset";

    private static VolFxUIDitherEffect CreatePhotoEffectTemplate(Transform parent)
    {
        var template = new GameObject("FakebookPhotoEffectTemplate", typeof(RectTransform));
        template.SetActive(false);
        template.transform.SetParent(parent, false);
        template.layer = parent.gameObject.layer;
        template.GetComponent<RectTransform>().sizeDelta = Vector2.one;
        template.AddComponent<Image>().raycastTarget = false;
        var effect = template.AddComponent<VolFxUIDitherEffect>();
        var settings = new SerializedObject(effect);
        settings.FindProperty("paletteSource").enumValueIndex = (int)VolFxUIDitherPaletteSource.Preset;
        settings.FindProperty("palettePreset").enumValueIndex = (int)VolFxUIDitherPalettePreset.Windows95_256;
        settings.FindProperty("pattern").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(
            "Assets/VolFx/VolFx/Runtime/Passes/Lib/Dither/Data/Pattern/dither-pattern-a.png");
        settings.FindProperty("paletteGamma").enumValueIndex = (int)VolFx.DitherPass.LutGenerator.Gamma.average;
        settings.FindProperty("impact").floatValue = 1f;
        settings.FindProperty("ditherPower").floatValue = .501f;
        settings.FindProperty("pixelate").boolValue = true;
        settings.FindProperty("verticalPixels").intValue = 276;
        settings.FindProperty("sampling").enumValueIndex = (int)VolFxUIDitherSampling.Soft4Tap;
        settings.FindProperty("prefilterStrength").floatValue = 1f;
        settings.FindProperty("monochromeEnabled").boolValue = false;
        settings.ApplyModifiedPropertiesWithoutUndo();
        return effect;
    }

    [MenuItem("Tools/Fakebook/Create Missing Assets")]
    public static void EnsureAssets()
    {
        Directory.CreateDirectory("Assets/Data/Browser/Fakebook");
        var content = AssetDatabase.LoadAssetAtPath<FakebookContent>(ContentPath);
        if (content == null)
        {
            content = ScriptableObject.CreateInstance<FakebookContent>();
            FakebookCollaborationContent.Populate(content);
            AssetDatabase.CreateAsset(content, ContentPath);
        }
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
        {
            var root = new GameObject("FakebookPage", typeof(RectTransform));
            root.layer = LayerMask.NameToLayer("UI");
            try
            {
                var rect = root.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0, 1);
                rect.anchorMax = Vector2.one;
                rect.pivot = new Vector2(0, 1);
                rect.sizeDelta = new Vector2(0, 900);
                var wrapper = new GameObject("ContentWrapper", typeof(RectTransform)).GetComponent<RectTransform>();
                wrapper.SetParent(root.transform, false);
                wrapper.gameObject.layer = root.layer;
                wrapper.anchorMin = wrapper.anchorMax = wrapper.pivot = new Vector2(.5f, 1);
                wrapper.sizeDelta = new Vector2(FakebookPageController.MinimumDocumentWidth, 900);
                var layout = root.AddComponent<ProgramBrowserPageLayout>();
                var serialized = new SerializedObject(layout);
                serialized.FindProperty("contentWrapper").objectReferenceValue = wrapper;
                serialized.FindProperty("minimumContentWidth").floatValue = FakebookPageController.MinimumDocumentWidth;
                serialized.FindProperty("maximumContentWidth").floatValue = 0;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var page = root.AddComponent<FakebookPageController>();
                page.content = content;
                page.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/Pretendard-Medium SDF.asset");
                var pageSerialized = new SerializedObject(page);
                pageSerialized.FindProperty("contentWrapper").objectReferenceValue = wrapper;
                pageSerialized.FindProperty("photoEffectTemplate").objectReferenceValue = CreatePhotoEffectTemplate(root.transform);
                pageSerialized.FindProperty("linkDialogPanel").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/UI_Button.png");
                pageSerialized.FindProperty("linkDialogButton").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/UI_Button.png");
                pageSerialized.FindProperty("linkDialogTitleBar").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/UI_Draggable.png");
                pageSerialized.FindProperty("linkDialogClose").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/UI_CloseButton.png");
                pageSerialized.FindProperty("linkDialogTitleFont").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/Galmuri11 SDF.asset");
                pageSerialized.ApplyModifiedPropertiesWithoutUndo();
                prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
        var site = AssetDatabase.LoadAssetAtPath<ProgramBrowserSiteData>(SitePath);
        if (site == null)
        {
            site = ScriptableObject.CreateInstance<ProgramBrowserSiteData>();
            site.name = "Fakebook";
            var serialized = new SerializedObject(site);
            serialized.FindProperty("address").stringValue = FakebookProgress.Site;
            serialized.FindProperty("icon").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Gameplay/Fakebook_AppIcon.png");
            serialized.FindProperty("favoriteIconEffectTemplate").objectReferenceValue =
                prefab.GetComponentInChildren<VolFxUIDitherEffect>(true);
            serialized.FindProperty("pagePrefab").objectReferenceValue = prefab;
            serialized.FindProperty("addToFavoritesOnFirstVisit").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(site, SitePath);
        }
        var catalog = AssetDatabase.LoadAssetAtPath<ProgramBrowserSiteCatalog>("Assets/Data/Browser/BrowserSiteCatalog.asset");
        var catalogSerialized = new SerializedObject(catalog);
        var sites = catalogSerialized.FindProperty("sites");
        bool registered = false;
        for (int i = 0; i < sites.arraySize; i++)
            registered |= sites.GetArrayElementAtIndex(i).objectReferenceValue == site;
        if (!registered)
        {
            sites.InsertArrayElementAtIndex(sites.arraySize);
            sites.GetArrayElementAtIndex(sites.arraySize - 1).objectReferenceValue = site;
            catalogSerialized.ApplyModifiedPropertiesWithoutUndo();
        }
        AssetDatabase.SaveAssetIfDirty(content);
        AssetDatabase.SaveAssetIfDirty(site);
        AssetDatabase.SaveAssetIfDirty(catalog);
        FakebookLocalizationSync.SyncContent(content, true);
    }

    public static void PopulateDemo(FakebookContent data)
    {
        data.profiles.Add(new FakebookProfile
        {
            id = "archive", displayName = "기록하는 사람", followerCount = 76, conversationId = "hello",
            introduction = { "작은 일상을 기록합니다.", "사진과 이야기, 그리고 새로운 만남.", "가끔은 메시지로 안부를 전해요." }
        });
        data.posts.Add(new FakebookPost
        {
            id = "first-note", profileId = "archive", timestamp = "방금",
            body = "새로운 곳에서 첫 인사를 남깁니다.\n잠깐 들렀다가 가도 좋아요. 반갑습니다!",
            comments = {
                new FakebookComment { author = "오랜 친구", body = "여기서 보니까 더 반갑네!" },
                new FakebookComment { author = "기록하는 사람", profileId = "archive", body = "천천히 둘러보고 가요." }
            }
        });
        data.posts.Add(new FakebookPost
        {
            id = "postcard", profileId = "archive", timestamp = "어제", placeholderImage = true,
            body = "가끔은 아무 일도 없는 하루가 오래 기억에 남는다.\n오늘의 풍경 한 장.",
            comments = {
                new FakebookComment { author = "오랜 친구", body = "색이 참 좋다. 다음엔 같이 가자." },
                new FakebookComment { author = "새로운 이웃", body = "조용히 쉬어 가고 싶은 곳이네요." }
            }
        });
        data.posts.Add(new FakebookPost
        {
            id = "weekend", profileId = "archive", timestamp = "3일 전",
            body = "책상 위를 정리하다가 예전에 써 둔 메모를 찾았다.\n잊었다고 생각한 것도 어딘가에는 남아 있구나.",
            comments = { new FakebookComment { author = "오랜 친구", body = "어떤 메모였는데?" } }
        });
        data.conversations.Add(new FakebookConversation
        {
            id = "hello", displayName = "기록하는 사람", messages = {
                Message("welcome", false, "안녕하세요! 들러 주셨네요."),
                Message("look-around", false, "피드는 천천히 둘러보셔도 좋아요."),
                Message("greeting", true, "안녕하세요. 잠깐 구경하러 왔어요."),
                Message("photo", false, "마음에 드는 이야기가 있었나요?"),
                Message("answer", true, "풍경 사진이 기억에 남네요."),
                Message("goodbye", false, "반가웠어요. 다음에 또 이야기해요!")
            }
        });
        data.conversations.Add(new FakebookConversation
        {
            id = "friend", displayName = "오랜 친구", avatarColor = new Color32(139, 173, 155, 255), messages = {
                Message("hello", false, "여기서 만나니까 새롭네."),
                Message("reply", true, "그러게. 잘 지냈어?"),
                Message("later", false, "잘 지냈지. 다음에 또 안부 전할게!")
            }
        });
        data.conversations.Add(new FakebookConversation
        {
            id = "fakebook", displayName = "페이크북", avatarColor = new Color32(77, 91, 255, 255), messages = {
                Message("welcome", false, "페이크북에 오신 것을 환영합니다."),
                Message("reply", true, "반갑습니다!"),
                Message("bye", false, "당신의 이야기를 기다릴게요.")
            }
        });
        AppendDemoConversations(data);
    }

    private static void AppendDemoConversations(FakebookContent data)
    {
        string[][] exchanges = {
            new[] { "아, 가기 전에 하나만 더 이야기해도 될까요?", "오늘 산책하다가 작은 가게를 하나 발견했어요. 골목 끝에 있어서 그냥 지나칠 뻔했죠.", "어떤 가게였는지 궁금하네요." },
            new[] { "오래된 책과 엽서를 파는 곳이었어요.", "문을 열자 작은 종이 울리고, 창가에는 고양이 한 마리가 낮잠을 자고 있었어요.", "이야기만 들어도 조용하고 편안한 곳 같아요." },
            new[] { "가게 주인이 마음에 드는 엽서를 골라 보라고 했어요.", "바다 그림도 있었고, 비 오는 거리 사진도 있었어요. 한참 고민하다가 아주 평범한 동네 풍경을 골랐죠.", "평범한 풍경이 오래 기억에 남을 때도 있죠." },
            new[] { "맞아요. 엽서 뒷면에 짧게 메모도 남겼어요.", "오늘은 조금 천천히 걸었다.\n별일은 없었지만 좋은 하루였다.\n이렇게 세 줄을 적었어요.", "나중에 다시 읽으면 오늘 기분이 떠오르겠네요." },
            new[] { "가게에서 나와서는 근처 공원으로 갔어요.", "벤치에 앉아 있으니 아이들이 비눗방울을 날리고 있었어요. 햇빛에 반짝이다가 사라지는 모습이 예뻤어요.", "사진으로 남겨 두고 싶은 장면이네요." },
            new[] { "몇 장 찍어 봤는데 생각처럼 쉽지는 않더라고요.", "한 장은 나무만 찍혔고, 다른 한 장은 손가락에 가렸어요. 그래도 마지막 사진에는 작은 비눗방울이 담겼어요.", "마지막 사진이 제일 마음에 들 것 같아요." },
            new[] { "집에 돌아와서 사진을 정리했어요.", "비슷해 보여도 자세히 보면 다 달라서 쉽게 지우기가 어렵더라고요. 결국 폴더 이름만 바꾸고 전부 남겨 뒀어요.", "저도 그런 사진이 많아요. 가끔 다시 보면 재미있죠." },
            new[] { "다음에는 다른 골목으로 걸어 볼까 해요.", "지도에서 길을 정하지 않고 걷다가 마음에 드는 곳에서 쉬려고요. 비가 오면 가까운 카페에 들어가도 좋겠고요.", "새로운 곳을 발견하면 또 이야기해 주세요." },
            new[] { "그럴게요. 오늘 이야기를 오래 들어 주셨네요.", "별것 아닌 하루였는데 이렇게 이야기하고 나니 좋은 기억이 더 늘어난 기분이에요. 다음에 또 소식 전할게요.", "덕분에 저도 즐거웠어요. 다음에 또 만나요." }
        };
        foreach (var conversation in data.conversations)
            for (int i = 0; i < exchanges.Length; i++)
                for (int line = 0; line < 3; line++)
                    conversation.messages.Add(Message($"extra-{i + 1:00}-{line + 1}", line == 2, exchanges[i][line]));
    }
    private static FakebookMessage Message(string id, bool player, string body)
        => new FakebookMessage { id = id, fromPlayer = player, body = body };

    [MenuItem("Tools/Fakebook/Render Light Theme Previews")]
    public static void RenderPreview()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Render Fakebook previews outside Play Mode.");
        FakebookPreviewRenderer.RenderPreviews();
    }

    [MenuItem("Tools/Fakebook/Render Light Theme Previews", true)]
    [MenuItem("Tools/Fakebook/Create Missing Assets", true)]
    private static bool CanEditAssets() => !EditorApplication.isPlayingOrWillChangePlaymode;

    private static void RenderSize(int width, int height, bool conversation, string output, bool typing = false)
    {
        var previousScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        RenderTexture texture = null;
        Texture2D capture = null;
        var previous = RenderTexture.active;
        var savedWeb = WebRuntime.ExportSnapshot();
        try
        {
            WebsiteSessionState.ClearSite(FakebookProgress.Site);
            var cameraObject = new GameObject("PreviewCamera", typeof(Camera));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraObject, scene);
            var camera = cameraObject.GetComponent<Camera>();
            camera.cameraType = CameraType.Game;
            camera.scene = scene;
            camera.orthographic = true;
            camera.orthographicSize = height / 2f;
            camera.transform.position = new Vector3(width / 2f, -height / 2f, -10);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.white;
            texture = new RenderTexture(width, height, 24);
            camera.targetTexture = texture;
            var canvasObject = new GameObject("PreviewCanvas", typeof(RectTransform), typeof(Canvas));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(canvasObject, scene);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            var canvasRect = (RectTransform)canvas.transform;
            canvasRect.pivot = new Vector2(0, 1);
            canvasRect.sizeDelta = new Vector2(width, height);
            canvasRect.localScale = Vector3.one;
            canvasRect.position = Vector3.zero;
            // The shared SDF font is the same asset used by the game; no preview
            // font atlases or materials are created or written to disk.
            var previewFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/Pretendard-Medium SDF.asset");
            var ui = new FakebookUI(previewFont);
            var viewport = ui.Rect(canvasRect, "BrowserViewport", 0, 0, width, height);
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = ui.Rect(viewport, "Content", 0, 0, Mathf.Max(width, FakebookPageController.MinimumDocumentWidth), height);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var pageObject = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            pageObject.transform.SetParent(scroll.content, false);
            var pageRect = (RectTransform)pageObject.transform;
            pageRect.sizeDelta = new Vector2(0, height);
            pageObject.GetComponent<ProgramBrowserPageLayout>().ApplyLayoutNow();
            var page = pageObject.GetComponent<FakebookPageController>();
            page.font = previewFont;
            if (!conversation)
                foreach (var contact in page.content.conversations)
                {
                    var next = FakebookProgress.Next(contact, FakebookProgress.Read().Conversation(contact.id));
                    if (next != null && !next.fromPlayer) FakebookProgress.Deliver(contact, next.id, false);
                }
            page.Initialize();
            pageRect.sizeDelta = new Vector2(0, page.DocumentHeight);
            scroll.content.sizeDelta = new Vector2(Mathf.Max(width, FakebookPageController.MinimumDocumentWidth), page.DocumentHeight);
            var overlay = ui.Rect(viewport, "Overlay", 0, 0, Mathf.Max(width, FakebookPageController.MinimumDocumentWidth), height);
            foreach (var element in pageObject.GetComponentsInChildren<BrowserOverlayElement>()) element.Mount(overlay);
            if (conversation && page.content.conversations.Count > 0)
            {
                WebsiteSessionState.ClearSite(FakebookProgress.Site);
                var contact = page.content.conversations[0];
                foreach (var message in contact.messages)
                {
                    if (typing && message.fromPlayer)
                    {
                        // Show the player's turn before the first keystroke.
                        break;
                    }
                    if (message.fromPlayer) FakebookProgress.Type(contact, 10000);
                    FakebookProgress.Deliver(contact, message.id, message.fromPlayer);
                }
                page.SelectConversation(contact.id);
                if (typing)
                    typeof(FakebookPageController).GetMethod("RefreshTypingIndicators",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                        .Invoke(page, new object[] { Time.time + .51f });
                scroll.horizontalNormalizedPosition = 1;
                overlay.anchoredPosition = new Vector2(width - Mathf.Max(width, FakebookPageController.MinimumDocumentWidth), 0);
                var chatScroll = overlay.Find("MessageDock/ChatScroll").GetComponent<ScrollRect>();
                chatScroll.verticalNormalizedPosition = 0;
            }
            Canvas.ForceUpdateCanvases();
            foreach (var region in canvas.GetComponentsInChildren<ScrollRect>())
                if (region.verticalScrollbar != null)
                    region.verticalScrollbar.gameObject.SetActive(region.content.rect.height > region.viewport.rect.height + 1);
            foreach (var graphic in canvas.GetComponentsInChildren<Graphic>())
            {
                if (graphic is TMP_Text text) text.ForceMeshUpdate();
                graphic.Rebuild(CanvasUpdate.PreRender);
            }
            camera.Render();
            RenderTexture.active = texture;
            capture = new Texture2D(width, height, TextureFormat.RGB24, false);
            capture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            capture.Apply();
            File.WriteAllBytes(output, capture.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            if (capture != null) UnityEngine.Object.DestroyImmediate(capture);
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(previousScene);
            EditorSceneManager.CloseScene(scene, true);
            if (texture != null) UnityEngine.Object.DestroyImmediate(texture);
            WebRuntime.ImportSnapshot(savedWeb);
        }
    }
}
#endif
