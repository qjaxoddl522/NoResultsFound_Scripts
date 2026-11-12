using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed partial class FakebookPageController
{
    private FakebookLoginController loginScreen;
    private bool? displayedLogin;
    private int loginCompletedFrame = -1;
    private string renderedFeed, targetPost;
    private float preserveFeedOffset;
    private bool restoreFeedOffset;
    private int feedRestoreFrame;
    private Button flowAction;
    private string flowTarget;
    private readonly Dictionary<string, RectTransform> postBodies = new Dictionary<string, RectTransform>();
    private readonly Dictionary<string, float> postReadTimers = new Dictionary<string, float>();
    private readonly Dictionary<string, float> autoOpenTimers = new Dictionary<string, float>();
    private SavedPhotoConfirmDialog linkConfirmation;
    private bool IsLoggedIn => content.login == null || !content.login.enabled || WebRuntime.Cookies.IsLoggedIn(FakebookProgress.Site);

    private void BuildLogin()
    {
        if (content.login == null || !content.login.enabled) return;
        var root = ui.Rect(contentWrapper, "FakebookLogin", 0, 0, 1440, 900);
        root.gameObject.AddComponent<BrowserOverlayElement>();
        root.gameObject.AddComponent<RectMask2D>();
        loginScreen = root.gameObject.AddComponent<FakebookLoginController>();
        RebuildLoginUi();
    }
    private void RebuildLoginUi()
    {
        if (loginScreen == null) return;
        var loginUi = new FakebookUI(font != null ? font : TMP_Settings.defaultFontAsset, photoEffectTemplate, TextScale);
        loginScreen.Build(loginUi, content.login, CompleteLogin, content.logo);
        loginScreen.Resize(browserScroll?.viewport);
    }
    private void RefreshLogin()
    {
        bool required = !IsLoggedIn;
        if (displayedLogin == required) return;
        displayedLogin = required;
        header.gameObject.SetActive(!required);
        messagesLink.gameObject.SetActive(!required);
        feed.gameObject.SetActive(!required);
        profileScroll.gameObject.SetActive(!required);
        dock.gameObject.SetActive(!required && !view.chatClosed);
        if (loginScreen != null)
        {
            loginScreen.gameObject.SetActive(required);
            if (required) { loginScreen.ReloadDraft(); loginScreen.transform.SetAsLastSibling(); HideIncomingNotification(); StopIncoming(); }
        }
        if (!required) { RenderProfile(); renderedChat = null; RenderChat(); QueueScrollRestore(); }
    }
    private bool LoginHasFocus()
    {
        if (!PageCanRun() || IsLoggedIn || (window != null && manager != null && manager.FocusedWindow != window)
            || EventSystem.current == null || IsEditingTextControl()) return false;
        for (Transform parent = loginScreen.transform; parent != null; parent = parent.parent)
        {
            parent.GetComponents(inputGroups);
            bool stop = false;
            foreach (var group in inputGroups)
            {
                if (!group.isActiveAndEnabled) continue;
                if (!group.interactable || !group.blocksRaycasts) return false;
                stop |= group.ignoreParentGroups;
            }
            if (stop) break;
        }
        return true;
    }
    private void CompleteLogin()
    {
        if (!LoginHasFocus() || !FakebookLoginController.Complete(content.login, FakebookLoginController.ReadDraft())) return;
        loginCompletedFrame = Time.frameCount;
        bool first = string.IsNullOrEmpty(WebsiteSessionState.GetString(FakebookProgress.Site, FakebookProgress.ViewKey));
        if (first) view = new FakebookProgress.ViewState { profileId = content.homeProfileId, chatClosed = true };
        WebRuntime.Cookies.SetLoginSession(FakebookProgress.Site, content.login.accountId, true);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        RefreshLogin();
        PersistView();
    }
    private void BindMentions(TMP_Text label, string text)
    {
        if (text != null && text.Contains("[[steam]]"))
        {
            label.gameObject.AddComponent<FakebookMentionLinks>().BindStoreLink(label, text, content.storeLinkLabel.Resolve(), ConfirmStoreLink);
            return;
        }
        if (text == null || !text.Contains("[[profile:")) return;
        label.gameObject.AddComponent<FakebookMentionLinks>().Bind(label, content, text, id =>
        { if (!Application.isPlaying || CanInteract()) SelectProfile(id); });
    }
    private void ConfirmStoreLink()
    {
        if (Application.isPlaying && !CanInteract()) return;
        linkConfirmation = SavedPhotoConfirmDialog.Show(this, content.externalLinkPrompt.Resolve(),
            () => { if (this != null && isActiveAndEnabled) FakebookExternalLinks.Open(FakebookExternalLinks.StoreUrl); },
            content.externalLinkConfirm.Resolve(), content.externalLinkCancel.Resolve(),
            linkDialogTitleFont, linkDialogPanel, linkDialogButton);
        if (linkConfirmation != null)
            linkConfirmation.AddTitleBar(content.externalLinkTitle.Resolve(), linkDialogTitleBar, linkDialogClose, linkDialogTitleFont);
    }
    private float BuildExternalCard(RectTransform parent, FakebookExternalCard data, float y)
    {
        var title = ui.Text(parent, "StoryTitle", data.title.Resolve(), 22, y, 556, 25, FakebookUI.Blue, true);
        y += title.rectTransform.sizeDelta.y + 14;
        var description = ui.Text(parent, "StoryDescription", data.description.Resolve(), 22, y, 556, 17);
        y += description.rectTransform.sizeDelta.y + 22;
        ui.TextButton(parent, "SteamStore", data.button.Resolve(), 22, y, 320, 44, () =>
        { if (CanInteract()) FakebookExternalLinks.Open(data.url); }, FakebookUI.Blue, Color.white, 18);
        return y + 64;
    }
    private bool AutoOpenPending(FakebookConversation conversation)
        => conversation.autoOpenOnActivation && FakebookProgress.IsActive(conversation, ReadProgress())
            && !ReadProgress().openedEvents.Contains(conversation.id);
    private void TickFlow(float delta)
    {
        if (!CanProgress()) { autoOpenTimers.Clear(); postReadTimers.Clear(); return; }
        if (progressDirty) FakebookProgress.Synchronize(content);
        foreach (var conversation in content.conversations)
        {
            if (conversation == null || !AutoOpenPending(conversation)) continue;
            if (!CanInteract()) continue;
            autoOpenTimers.TryGetValue(conversation.id, out float elapsed);
            elapsed += delta;
            autoOpenTimers[conversation.id] = elapsed;
            if (elapsed < conversation.autoOpenDelay) continue;
            if (!FakebookProgress.ClaimAutoOpen(conversation)) continue;
            // A closed message dock stays closed. Deliver the first DM as an
            // unread notification so the player chooses when to open it.
            bool dockWasOpen = !view.chatClosed;
            if (dockWasOpen) SelectConversation(conversation.id);
            var next = FakebookProgress.Next(conversation, ReadProgress().Conversation(conversation.id), ReadProgress());
            if (next != null && !next.fromPlayer && FakebookProgress.Deliver(conversation, next.id, false))
            {
                PresentIncomingMessage(conversation, next);
                RenderChat();
            }
        }
    }
    private bool CanUseTurn(FakebookConversation conversation, FakebookMessage message, float now)
        => string.IsNullOrEmpty(message.waitForPostId) || now >= GetTurnTiming(conversation, message, now).typingAt;
    private void RefreshFlowAction(FakebookConversation conversation, FakebookMessage pending)
    {
        string postId = pending != null && !string.IsNullOrEmpty(pending.waitForPostId)
            && !ReadProgress().viewedPosts.Contains(pending.waitForPostId) ? pending.waitForPostId
            : pending == null ? conversation.completionCardId : null;
        bool visible = !string.IsNullOrEmpty(postId) && FakebookProgress.IsPublished(content.FindPost(postId), ReadProgress());
        if (!visible && flowAction == null)
        {
            flowTarget = null;
            inputButton.gameObject.SetActive(true);
            sendButton.gameObject.SetActive(true);
            return;
        }
        if (flowAction == null)
            flowAction = ui.TextButton(inputButton.transform.parent, "FlowAction", "", 12, 12, 306, 48,
                () => NavigateToPost(flowTarget), FakebookUI.Blue, Color.white, 16);
        flowTarget = postId;
        flowAction.gameObject.SetActive(visible);
        if (visible)
        {
            flowAction.GetComponentInChildren<TMP_Text>().text = pending == null ? content.viewStoryCard.Resolve() : content.viewNewPost.Resolve();
            inputCaret.gameObject.SetActive(false);
        }
        inputButton.gameObject.SetActive(!visible);
        sendButton.gameObject.SetActive(!visible);
    }
    private string FeedSignature()
    {
        string result = view.profileId;
        foreach (var post in content.posts)
            if (post != null && post.profileId == view.profileId && FakebookProgress.IsPublished(post, ReadProgress())) result += ":" + post.id;
        return result;
    }
    private void RefreshPublishedFeed()
    {
        if (renderedFeed == FeedSignature()) return;
        string anchor = null;
        float relative = 0;
        float offset = browserScroll?.content != null ? browserScroll.content.anchoredPosition.y : 0;
        foreach (var pair in postRects)
            if ((-pair.Value.anchoredPosition.y + pair.Value.rect.height) * ElementScale >= offset - 96 * ElementScale)
            { anchor = pair.Key; relative = offset + pair.Value.anchoredPosition.y * ElementScale; break; }
        RenderProfile();
        preserveFeedOffset = anchor != null && postRects.TryGetValue(anchor, out var rect) ? -rect.anchoredPosition.y * ElementScale + relative : offset;
        restoreFeedOffset = true;
        feedRestoreFrame = Time.frameCount + 2;
    }
    public void NavigateToPost(string id)
    {
        var post = content.FindPost(id);
        if (!IsLoggedIn || !FakebookProgress.IsPublished(post, ReadProgress())) return;
        SelectProfile(post.profileId);
        // The floating conversation can cover the article in small windows.
        // Minimize it while following its "view post" action; the message icon
        // remains available to return to the conversation after reading.
        CloseMessages();
        targetPost = id;
        restoreFeedOffset = false;
        feedRestoreFrame = Time.frameCount + 2;
    }
    private void RestoreFeedTarget()
    {
        if (Time.frameCount < feedRestoreFrame || browserScroll == null || browserScroll.content == null || !IsLoggedIn) return;
        float offset;
        if (targetPost != null && postRects.TryGetValue(targetPost, out var post))
        {
            offset = Mathf.Max(0, (-post.anchoredPosition.y + 16) * ElementScale);
            float range = Mathf.Max(0, browserScroll.content.rect.width - browserScroll.viewport.rect.width);
            browserScroll.horizontalNormalizedPosition = range > 0 ? Mathf.Clamp01((browserScroll.content.rect.width / 2 + FeedOffset * ElementScale - browserScroll.viewport.rect.width / 2) / range) : 0;
            targetPost = null;
        }
        else if (restoreFeedOffset) offset = preserveFeedOffset;
        else return;
        restoreFeedOffset = false;
        browserScroll.StopMovement();
        float height = browserScroll.content.rect.height - browserScroll.viewport.rect.height;
        browserScroll.verticalNormalizedPosition = height > 0 ? 1 - Mathf.Clamp01(offset / height) : 1;
        view.horizontal = browserScroll.horizontalNormalizedPosition;
        view.vertical = browserScroll.verticalNormalizedPosition;
        PersistView();
    }
    private void RecordReadBodies(float delta)
    {
        if (browserScroll?.viewport == null || !CanInteract()) { postReadTimers.Clear(); return; }
        FakebookProgress.MarkViewed(view.profileId, null);
        var read = new List<string>();
        foreach (var pair in postBodies)
        {
            if (ReadProgress().viewedPosts.Contains(pair.Key)) continue;
            if (!BodyIsVisible(pair.Value)) { postReadTimers.Remove(pair.Key); continue; }
            postReadTimers.TryGetValue(pair.Key, out float elapsed);
            elapsed += delta;
            postReadTimers[pair.Key] = elapsed;
            if (elapsed >= .5f) read.Add(pair.Key);
        }
        if (read.Count > 0) FakebookProgress.MarkViewed(null, read);
    }
    private bool BodyIsVisible(RectTransform body)
    {
        if (!body.gameObject.activeInHierarchy || restoringScroll || restoreFeedOffset || targetPost != null) return false;
        var viewport = browserScroll.viewport;
        body.GetWorldCorners(corners);
        Vector3 min = viewport.InverseTransformPoint(corners[0]);
        Vector3 max = viewport.InverseTransformPoint(corners[2]);
        Rect visible = viewport.rect;
        visible.yMax -= 76 * ElementScale;
        var exposed = Rect.MinMaxRect(Mathf.Max(min.x, visible.xMin), Mathf.Max(min.y, visible.yMin),
            Mathf.Min(max.x, visible.xMax), Mathf.Min(max.y, visible.yMax));
        if (exposed.width < Mathf.Min(max.x - min.x, visible.width) - 1
            || exposed.height < Mathf.Min(max.y - min.y, visible.height) - 1) return false;
        if (dock != null && dock.gameObject.activeInHierarchy)
        {
            dock.GetWorldCorners(corners);
            Vector3 dockMin = viewport.InverseTransformPoint(corners[0]);
            Vector3 dockMax = viewport.InverseTransformPoint(corners[2]);
            if (exposed.Overlaps(Rect.MinMaxRect(dockMin.x, dockMin.y, dockMax.x, dockMax.y))) return false;
        }
        return true;
    }
}
