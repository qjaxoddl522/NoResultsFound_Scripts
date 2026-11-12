#if UNITY_EDITOR
using System;

using System.IO;

using System.Reflection;

using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class FakebookPreviewRenderer
{
    private WebRuntimeSnapshot saved;
    private FakebookContent data;
    private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    public void PreparePreview()
    {
        saved = WebRuntime.ExportSnapshot();
        WebsiteSessionState.ClearSite(FakebookProgress.Site);
        data = ScriptableObject.CreateInstance<FakebookContent>();
        data.hideFlags = HideFlags.HideAndDontSave;
        FakebookCollaborationContent.Populate(data);
    }
    public void RestoreState()
    { WebRuntime.ImportSnapshot(saved); UnityEngine.Object.DestroyImmediate(data); }
    private FakebookConversation Chat => data.conversations[0];
    private static object Call(FakebookPageController page, string name, params object[] args)
        => typeof(FakebookPageController).GetMethod(name, Private).Invoke(page, args);
    private static T Field<T>(FakebookPageController page, string name) => (T)typeof(FakebookPageController).GetField(name, Private).GetValue(page);
    private static void Set(FakebookPageController page, string name, object value) => typeof(FakebookPageController).GetField(name, Private).SetValue(page, value);
    private void Visit() { FakebookProgress.MarkViewed(FakebookCollaborationContent.Reporter, null); FakebookProgress.Synchronize(data); }
    private void DeliverUntilGate()
    {
        Visit();
        while (true)
        {
            var next = FakebookProgress.Next(Chat, FakebookProgress.Read().Conversation(Chat.id));
            if (next == null) break;
            if (next.fromPlayer) FakebookProgress.Type(Chat, 10000);
            if (!FakebookProgress.Deliver(Chat, next.id, next.fromPlayer)) throw new InvalidOperationException("Could not prepare the completed conversation preview.");
        }
        FakebookProgress.Synchronize(data);
    }
    private void Login() => WebRuntime.Cookies.SetLoginSession(FakebookProgress.Site, data.login.accountId, true);
    private void WithPage(int width, int height, Action<FakebookPageController> render)
    {
        var host = new GameObject("FakebookPreview", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup), typeof(ScrollRect));
        var previousEvents = EventSystem.current;
        GameObject events = previousEvents == null ? new GameObject("FakebookEvents", typeof(EventSystem)) : null;
        if (events != null) { typeof(EventSystem).GetMethod("OnEnable", Private).Invoke(events.GetComponent<EventSystem>(), null); EventSystem.current = events.GetComponent<EventSystem>(); }
        var selected = EventSystem.current.currentSelectedGameObject;
        try
        {
            var ui = new FakebookUI(AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/Pretendard-Medium SDF.asset"));
            var viewport = (RectTransform)host.transform;
            viewport.pivot = new Vector2(0, 1); viewport.sizeDelta = new Vector2(width, height);
            var scroll = host.GetComponent<ScrollRect>(); scroll.viewport = viewport;
            scroll.content = ui.Rect(viewport, "Content", 0, 0, Mathf.Max(width, FakebookPageController.MinimumDocumentWidth), height);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FakebookSetupEditor.PrefabPath);
            var page = UnityEngine.Object.Instantiate(prefab, scroll.content).GetComponent<FakebookPageController>();
            page.content = data; page.Initialize(); Set(page, "manager", null);
            ((RectTransform)page.transform).sizeDelta = new Vector2(0, page.DocumentHeight);
            scroll.content.sizeDelta = new Vector2(Mathf.Max(width, FakebookPageController.MinimumDocumentWidth), page.DocumentHeight);
            var overlay = ui.Rect(viewport, "Overlay", 0, 0, Mathf.Max(width, FakebookPageController.MinimumDocumentWidth), height);
            foreach (var element in page.GetComponentsInChildren<BrowserOverlayElement>(true)) element.Mount(overlay);
            Canvas.ForceUpdateCanvases(); Call(page, "ResizeOverlays");
            render(page);
        }
        finally
        {
            EventSystem.current.SetSelectedGameObject(selected);
            UnityEngine.Object.DestroyImmediate(host);
            if (events != null) { typeof(EventSystem).GetMethod("OnDisable", Private).Invoke(events.GetComponent<EventSystem>(), null); UnityEngine.Object.DestroyImmediate(events); }
            if (previousEvents != null) EventSystem.current = previousEvents;
        }
    }
    public static void RenderPreviews()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Render outside Play Mode.");
        Directory.CreateDirectory("Temp/Fakebook");
        foreach (string stage in new[] { "login", "official", "dm", "complete", "link" })
            foreach (int width in new[] { 900, 1920 })
            {
                var renderer = new FakebookPreviewRenderer(); renderer.PreparePreview();
                try { renderer.RenderStage(stage, width, width == 900 ? 470 : 950); }
                finally { renderer.RestoreState(); }
            }
    }
    private void RenderStage(string stage, int width, int height)
    {
        var previousScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        RenderTexture previous = RenderTexture.active;
        RenderTexture texture = null;
        Texture2D capture = null;
        try
        {
            if (stage != "login") Login();
            if (stage == "dm") { Visit(); FakebookProgress.ClaimAutoOpen(Chat); FakebookProgress.Deliver(Chat, Chat.messages[0].id, false); }
            if (stage == "complete") DeliverUntilGate();
            WithPage(width, height, page => {
                var canvas = page.GetComponentInParent<Canvas>();
                var camera = new GameObject("FakebookPreviewCamera", typeof(Camera)).GetComponent<Camera>();
                camera.cameraType = CameraType.Game; camera.scene = scene; camera.orthographic = true;
                camera.orthographicSize = height / 2f; camera.transform.position = new Vector3(width / 2f, -height / 2f, -10);
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.white;
                canvas.renderMode = RenderMode.WorldSpace; canvas.worldCamera = camera; canvas.transform.position = Vector3.zero;
                ((RectTransform)canvas.transform).localScale = Vector3.one;
                if (stage != "login" && stage != "official")
                {
                    page.SelectProfile(FakebookCollaborationContent.Reporter);
                    page.SelectConversation(Chat.id);
                    if (stage == "dm") Call(page, "RefreshTypingIndicators", Time.time + .51f);
                    if (stage == "complete") Call(page, "RefreshConversationEndedNotice", float.MaxValue);
                    var scroll = Field<ScrollRect>(page, "browserScroll");
                    float x = width == 900 && stage == "dm" ? width - FakebookPageController.MinimumDocumentWidth : width == 900 ? (width - FakebookPageController.MinimumDocumentWidth) / 2f : 0;
                    scroll.content.anchoredPosition = new Vector2(x, 0);
                    var overlay = (RectTransform)canvas.transform.Find("Overlay");
                    overlay.anchoredPosition = new Vector2(x, 0);
                }
                Set(page, "restoringScroll", false);
                var browserScroll = Field<ScrollRect>(page, "browserScroll");
                ((RectTransform)page.transform).sizeDelta = new Vector2(0, page.DocumentHeight);
                browserScroll.content.sizeDelta = new Vector2(Mathf.Max(width, FakebookPageController.MinimumDocumentWidth), page.DocumentHeight);
                Call(page, "ResizeOverlays");
                if (stage == "link") Call(page, "ConfirmStoreLink");
                Canvas.ForceUpdateCanvases();
                if (stage == "complete") Field<ScrollRect>(page, "chatScroll").verticalNormalizedPosition = 0;
                foreach (var graphic in canvas.GetComponentsInChildren<Graphic>())
                { if (graphic is TMP_Text text) text.ForceMeshUpdate(); graphic.Rebuild(CanvasUpdate.PreRender); }
                texture = new RenderTexture(width, height, 24); camera.targetTexture = texture; camera.Render();
                RenderTexture.active = texture;
                capture = new Texture2D(width, height, TextureFormat.RGB24, false);
                capture.ReadPixels(new Rect(0, 0, width, height), 0, 0); capture.Apply();
                File.WriteAllBytes($"Temp/Fakebook/collab-{stage}-{width}.png", capture.EncodeToPNG());
            });
        }
        finally
        {
            RenderTexture.active = previous;
            if (capture != null) UnityEngine.Object.DestroyImmediate(capture);
            if (texture != null) UnityEngine.Object.DestroyImmediate(texture);
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(previousScene);
            EditorSceneManager.CloseScene(scene, true);
        }
    }
}
#endif
