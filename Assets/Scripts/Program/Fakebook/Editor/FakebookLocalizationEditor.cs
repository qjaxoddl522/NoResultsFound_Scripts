#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;

public sealed class FakebookLocalizationDefinition
{
    public string Key { get; }
    public string Group { get; }
    public string Context { get; }
    public IReadOnlyDictionary<string, string> Values { get; }
    public bool IsDoctrineExcerpt { get; }

    public FakebookLocalizationDefinition(
        string key,
        string group,
        string context,
        string ko,
        string en,
        string ja,
        string zhHans,
        string zhHant,
        bool doctrine = false)
    {
        Key = key;
        Group = group;
        Context = context;
        IsDoctrineExcerpt = doctrine;
        Values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["ko"] = ko,
            ["en"] = en,
            ["ja"] = ja,
            ["zh-Hans"] = zhHans,
            ["zh-Hant"] = zhHant,
        };
    }
}

/// <summary>
/// Owns the Fakebook-only localization table, stable keys, migration and validation.
/// It never writes to the NineoctoCommunityContent source collection.
/// </summary>
public static class FakebookLocalizationSync
{
    public const string TableCollectionName = "Fakebook";
    public const string LocalizationRoot = "Assets/Localization/Programs/Fakebook";
    public const string NineoctoCollectionName = "NineoctoCommunityContent";
    public const string DoctrineTitleKey = "community.post.Angela_38.title";
    public const string DoctrineContentKey = "community.post.Angela_38.content";

    public static readonly string[] LocaleCodes = { "ko", "en", "ja", "zh-Hans", "zh-Hant" };
    public static readonly string[] LocaleLabels = { "한국어", "English", "日本語", "简体中文", "繁體中文" };

    private static readonly Regex TokenRegex =
        new Regex(@"\[\[[^\]]+\]\]|\{\d+\}", RegexOptions.Compiled);
    private static readonly Regex WhitespaceRegex =
        new Regex(@"\s+", RegexOptions.Compiled);

    private static List<FakebookLocalizationDefinition> definitions;
    public static IReadOnlyList<FakebookLocalizationDefinition> Definitions =>
        definitions ?? (definitions = BuildDefinitions());

    private sealed class TextBinding
    {
        public string Key;
        public FakebookText Text;
    }

    [MenuItem("Tools/Fakebook/Sync Localization")]
    public static void SyncProject()
    {
        FakebookContent content = AssetDatabase.LoadAssetAtPath<FakebookContent>(FakebookSetupEditor.ContentPath);
        if (content == null)
            throw new InvalidOperationException("FakebookContent asset is missing: " + FakebookSetupEditor.ContentPath);

        SyncContent(content, true);
        List<string> errors = Validate(content);
        if (errors.Count > 0)
            throw new InvalidOperationException(
                "Fakebook localization sync completed with errors:\n" + string.Join("\n", errors));
        Debug.Log("Fakebook localization synchronized for ko/en/ja/zh-Hans/zh-Hant.");
    }

    /// <summary>
    /// Creates missing entries, fills only blank translations, binds every FakebookText,
    /// and preserves edits already made in locale tables.
    /// </summary>
    public static void SyncContent(FakebookContent content, bool saveAssets)
    {
        if (content == null)
            throw new ArgumentNullException(nameof(content));

        StringTableCollection collection = EnsureCollection();
        var tables = new Dictionary<string, StringTable>(StringComparer.OrdinalIgnoreCase);
        foreach (string localeCode in LocaleCodes)
            tables[localeCode] = EnsureTable(collection, localeCode);

        foreach (FakebookLocalizationDefinition definition in Definitions)
        {
            foreach (string localeCode in LocaleCodes)
            {
                StringTable table = tables[localeCode];
                StringTableEntry entry = table.GetEntry(definition.Key);
                if (entry == null)
                {
                    table.AddEntry(definition.Key, definition.Values[localeCode]);
                }
                else if (string.IsNullOrWhiteSpace(entry.Value))
                {
                    entry.Value = definition.Values[localeCode];
                }
            }
        }

        foreach (TextBinding binding in BuildBindings(content))
        {
            SharedTableData.SharedTableEntry sharedEntry = collection.SharedData.GetEntry(binding.Key);
            if (sharedEntry == null)
                throw new InvalidOperationException("Fakebook localization key was not created: " + binding.Key);

            StringTableEntry koreanEntry = tables["ko"].GetEntry(binding.Key);
            if (koreanEntry != null)
                binding.Text.text = koreanEntry.Value;

            binding.Text.localized = new LocalizedString(
                collection.SharedData.TableCollectionNameGuid,
                sharedEntry.Id)
            {
                WaitForCompletion = true
            };
        }

        foreach (StringTable table in tables.Values)
        {
            EditorUtility.SetDirty(table);
            LocalizationEditorSettings.SetPreloadTableFlag(table, true);
        }
        EditorUtility.SetDirty(collection.SharedData);
        EditorUtility.SetDirty(content);

        if (saveAssets)
        {
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
    }

    public static List<string> Validate(FakebookContent content)
    {
        var errors = new List<string>();
        StringTableCollection collection =
            LocalizationEditorSettings.GetStringTableCollection(TableCollectionName);
        if (collection == null)
        {
            errors.Add("Fakebook String Table Collection이 없습니다.");
            return errors;
        }

        foreach (IGrouping<string, FakebookLocalizationDefinition> duplicate in Definitions
                     .GroupBy(value => value.Key, StringComparer.Ordinal)
                     .Where(group => group.Count() > 1))
            errors.Add("중복 Fakebook localization key: " + duplicate.Key);

        var expectedKeys = new HashSet<string>(Definitions.Select(value => value.Key), StringComparer.Ordinal);
        foreach (FakebookLocalizationDefinition definition in Definitions)
        {
            if (!Regex.IsMatch(definition.Key, @"^[a-z0-9][a-z0-9.-]*$", RegexOptions.CultureInvariant))
                errors.Add("불안정한 Fakebook localization key: " + definition.Key);
            string sourceTokens = TokenSignature(definition.Values["ko"]);
            foreach (string localeCode in LocaleCodes)
            {
                StringTable table = collection.GetTable(localeCode) as StringTable;
                if (table == null)
                {
                    errors.Add($"Fakebook에 {localeCode} 테이블이 없습니다.");
                    continue;
                }

                StringTableEntry entry = table.GetEntry(definition.Key);
                if (entry == null || string.IsNullOrWhiteSpace(entry.Value))
                {
                    errors.Add($"번역 누락: {localeCode}/{definition.Key}");
                    continue;
                }

                string translatedTokens = TokenSignature(entry.Value);
                if (!string.Equals(sourceTokens, translatedTokens, StringComparison.Ordinal))
                    errors.Add($"토큰 불일치: {localeCode}/{definition.Key} ({sourceTokens} != {translatedTokens})");
            }
        }

        foreach (SharedTableData.SharedTableEntry sharedEntry in collection.SharedData.Entries)
            if (!expectedKeys.Contains(sharedEntry.Key))
                errors.Add("고아 Fakebook localization key: " + sharedEntry.Key);

        if (content != null)
        {
            foreach (TextBinding binding in BuildBindings(content))
            {
                if (binding.Text == null || binding.Text.localized == null || binding.Text.localized.IsEmpty)
                    errors.Add("LocalizedString 참조 누락: " + binding.Key);
                else
                {
                    TableEntryReference reference = binding.Text.localized.TableEntryReference;
                    SharedTableData.SharedTableEntry referenced = reference.ReferenceType == TableEntryReference.Type.Id
                        ? collection.SharedData.GetEntry(reference.KeyId)
                        : collection.SharedData.GetEntry(reference.Key);
                    if (referenced == null || !string.Equals(referenced.Key, binding.Key, StringComparison.Ordinal))
                        errors.Add("LocalizedString key 불일치: " + binding.Key);
                }
            }
        }

        ValidateDoctrineExcerpt(collection, errors);
        return errors.Distinct().ToList();
    }

    public static string GetValue(string key, string localeCode)
    {
        StringTableCollection collection =
            LocalizationEditorSettings.GetStringTableCollection(TableCollectionName);
        StringTable table = collection?.GetTable(localeCode) as StringTable;
        return table?.GetEntry(key)?.Value ?? string.Empty;
    }

    public static void SetValue(FakebookContent content, string key, string localeCode, string value)
    {
        StringTableCollection collection = EnsureCollection();
        StringTable table = EnsureTable(collection, localeCode);
        StringTableEntry entry = table.GetEntry(key);
        if (entry == null)
            table.AddEntry(key, value ?? string.Empty);
        else
            entry.Value = value ?? string.Empty;

        if (string.Equals(localeCode, "ko", StringComparison.OrdinalIgnoreCase) && content != null)
        {
            Undo.RecordObject(content, "Edit Fakebook Korean localization");
            foreach (TextBinding binding in BuildBindings(content))
                if (string.Equals(binding.Key, key, StringComparison.Ordinal))
                    binding.Text.text = value ?? string.Empty;
            EditorUtility.SetDirty(content);
        }

        EditorUtility.SetDirty(table);
        EditorUtility.SetDirty(collection.SharedData);
    }

    public static StringTableCollection EnsureCollection()
    {
        StringTableCollection collection =
            LocalizationEditorSettings.GetStringTableCollection(TableCollectionName);
        if (collection != null)
            return collection;

        Directory.CreateDirectory(LocalizationRoot);
        AssetDatabase.Refresh();
        var locales = new List<Locale>();
        foreach (string localeCode in LocaleCodes)
        {
            Locale locale = LocalizationEditorSettings.GetLocale(localeCode);
            if (locale == null)
                throw new InvalidOperationException("Localization locale is missing: " + localeCode);
            locales.Add(locale);
        }

        collection = LocalizationEditorSettings.CreateStringTableCollection(
            TableCollectionName,
            LocalizationRoot,
            locales);
        if (collection == null)
            throw new InvalidOperationException("Could not create Fakebook String Table Collection.");
        return collection;
    }

    private static StringTable EnsureTable(StringTableCollection collection, string localeCode)
    {
        StringTable table = collection.GetTable(localeCode) as StringTable;
        if (table != null)
            return table;

        Locale locale = LocalizationEditorSettings.GetLocale(localeCode);
        if (locale == null)
            throw new InvalidOperationException("Localization locale is missing: " + localeCode);
        table = collection.AddNewTable(locale.Identifier) as StringTable;
        if (table == null)
            throw new InvalidOperationException("Could not create Fakebook table for " + localeCode);
        return table;
    }

    private static List<TextBinding> BuildBindings(FakebookContent content)
    {
        var result = new List<TextBinding>();
        void Add(FakebookText text, string key)
        {
            if (text != null)
                result.Add(new TextBinding { Key = key, Text = text });
        }

        Add(content.messages, "ui.messages");
        Add(content.followers, "ui.followers");
        Add(content.messagePlaceholder, "ui.message-placeholder");
        Add(content.readyToSend, "ui.ready-to-send");
        Add(content.typing, "ui.typing");
        Add(content.conversationEnded, "ui.conversation-ended");
        Add(content.emptyFeed, "ui.empty-feed");
        Add(content.emptyMessages, "ui.empty-messages");
        Add(content.sendMessage, "ui.send-message");
        Add(content.profileLabel, "ui.profile");
        Add(content.viewNewPost, "ui.view-new-post");
        Add(content.viewStoryCard, "ui.view-story-card");
        Add(content.storeLinkLabel, "ui.store-link");
        Add(content.externalLinkPrompt, "modal.external-link.prompt");
        Add(content.externalLinkTitle, "modal.external-link.title");
        Add(content.externalLinkConfirm, "modal.external-link.confirm");
        Add(content.externalLinkCancel, "modal.external-link.cancel");

        Add(content.login.tagline, "login.tagline");
        Add(content.login.usernameHint, "login.username-hint");
        Add(content.login.passwordHint, "login.password-hint");
        Add(content.login.loginLabel, "login.submit");

        FakebookProfile official = content.FindProfile(FakebookCollaborationContent.Official);
        if (official != null)
        {
            Add(official.displayName, "profile.collab-nineocto.name");
            if (official.introduction.Count > 0) Add(official.introduction[0], "profile.collab-nineocto.intro.promise");
            if (official.introduction.Count > 1) Add(official.introduction[1], "profile.collab-nineocto.intro.guide");
        }

        FakebookProfile reporter = content.FindProfile(FakebookCollaborationContent.Reporter);
        if (reporter != null)
        {
            Add(reporter.displayName, "profile.deathlion.name");
            if (reporter.introduction.Count > 0) Add(reporter.introduction[0], "profile.deathlion.intro.secrets");
            if (reporter.introduction.Count > 1) Add(reporter.introduction[1], "profile.deathlion.intro.service");
            if (reporter.introduction.Count > 2) Add(reporter.introduction[2], "profile.deathlion.intro.contact");
        }

        foreach (FakebookPost post in content.posts)
        {
            if (post == null) continue;
            Add(post.timestamp, post.id == "collab-channel-opening" ? "time.ten-days-ago" : "time.two-years-ago");
            if (post.id == "collab-cult-doctrine") Add(post.body, "post.collab-cult-doctrine.body");
            if (post.id == "collab-channel-opening") Add(post.body, "post.collab-channel-opening.body");

            for (int index = 0; index < post.comments.Count; index++)
            {
                FakebookComment comment = post.comments[index];
                if (comment == null) continue;
                Add(comment.timestamp, "time.nine-days-ago");
                if (comment.profileId == FakebookCollaborationContent.Reporter)
                    Add(comment.author, "profile.deathlion.name");

                if (post.id == "collab-cult-volunteers")
                    Add(comment.body, "post.collab-cult-volunteers.comment.deathlion.body");
                else if (post.id == "collab-cult-doctrine")
                    Add(comment.body, "post.collab-cult-doctrine.comment.deathlion.body");
                else if (post.id == "collab-channel-opening")
                {
                    Add(comment.author, "post.collab-channel-opening.comment.cho-chunbok.author");
                    Add(comment.body, "post.collab-channel-opening.comment.cho-chunbok.body");
                }
            }

            if (post.externalCard != null)
            {
                Add(post.externalCard.title, "card.story.title");
                Add(post.externalCard.description, "card.story.description");
                Add(post.externalCard.button, "card.story.button");
            }
        }

        FakebookConversation conversation = content.FindConversation(FakebookCollaborationContent.Conversation);
        if (conversation != null)
        {
            Add(conversation.displayName, "profile.deathlion.name");
            foreach (FakebookMessage message in conversation.messages)
                Add(message.body, $"conversation.{FakebookCollaborationContent.Conversation}.message.{message.id}");
        }

        return result;
    }

    private static string TokenSignature(string value)
    {
        return string.Join("|", TokenRegex.Matches(value ?? string.Empty)
            .Cast<Match>()
            .Select(match => match.Value)
            .OrderBy(token => token, StringComparer.Ordinal));
    }

    private static string Normalize(string value)
    {
        return WhitespaceRegex.Replace(value ?? string.Empty, " ").Trim();
    }

    private static void ValidateDoctrineExcerpt(StringTableCollection fakebook, List<string> errors)
    {
        StringTableCollection source =
            LocalizationEditorSettings.GetStringTableCollection(NineoctoCollectionName);
        if (source == null)
        {
            errors.Add("NineoctoCommunityContent 원문 테이블을 찾을 수 없습니다.");
            return;
        }

        foreach (string localeCode in LocaleCodes)
        {
            StringTable sourceTable = source.GetTable(localeCode) as StringTable;
            StringTable targetTable = fakebook.GetTable(localeCode) as StringTable;
            string sourceTitle = Normalize(sourceTable?.GetEntry(DoctrineTitleKey)?.Value);
            string sourceBody = Normalize(sourceTable?.GetEntry(DoctrineContentKey)?.Value);
            string excerpt = targetTable?.GetEntry("post.collab-cult-doctrine.body")?.Value ?? string.Empty;
            string[] segments = Regex.Split(excerpt, @"(?:\r?\n){2,}")
                .Select(Normalize)
                .Where(value => !string.IsNullOrEmpty(value))
                .ToArray();

            if (segments.Length < 3)
            {
                errors.Add($"교리 발췌문 문단 부족: {localeCode}");
                continue;
            }
            if (!string.Equals(segments[0], sourceTitle, StringComparison.Ordinal))
                errors.Add($"교리 제목 원문 불일치: {localeCode}");
            for (int i = 1; i < segments.Length; i++)
                if (!sourceBody.Contains(segments[i], StringComparison.Ordinal))
                    errors.Add($"교리 본문 원문 불일치: {localeCode}/문단 {i + 1}");
        }
    }

    private static List<FakebookLocalizationDefinition> BuildDefinitions()
    {
        var list = new List<FakebookLocalizationDefinition>();
        void Add(string key, string group, string context, string ko, string en, string ja, string hans, string hant, bool doctrine = false)
            => list.Add(new FakebookLocalizationDefinition(key, group, context, ko, en, ja, hans, hant, doctrine));

        Add("ui.messages", "UI", "메시지 패널 제목", "메시지", "Messages", "メッセージ", "消息", "訊息");
        Add("ui.followers", "UI", "프로필 팔로워 수. {0} 유지", "팔로워 {0} 명", "{0} followers", "フォロワー {0}人", "粉丝 {0} 人", "粉絲 {0} 人");
        Add("ui.message-placeholder", "UI", "채팅 입력란", "메시지 입력...", "Type a message...", "メッセージを入力…", "输入消息…", "輸入訊息…");
        Add("ui.ready-to-send", "UI", "전송 가능 상태", "Enter 키로 보내기", "Press Enter to send", "Enterキーで送信", "按 Enter 发送", "按 Enter 傳送");
        Add("ui.typing", "UI", "상대 입력 중", "작성 중...", "Typing...", "入力中…", "正在输入…", "正在輸入…");
        Add("ui.conversation-ended", "UI", "마지막 시스템 말풍선", "* 대화를 종료하였습니다.", "* Conversation ended.", "* 会話を終了しました。", "* 对话已结束。", "* 對話已結束。");
        Add("ui.empty-feed", "UI", "빈 피드", "아직 게시글이 없습니다.", "No posts yet.", "まだ投稿がありません。", "暂无帖子。", "尚無貼文。");
        Add("ui.empty-messages", "UI", "빈 메시지 목록", "아직 대화가 없습니다.", "No conversations yet.", "まだ会話がありません。", "暂无对话。", "尚無對話。");
        Add("ui.send-message", "UI", "메시지 시작", "메시지 보내기", "Send message", "メッセージを送信", "发送消息", "傳送訊息");
        Add("ui.profile", "UI", "프로필 레이블", "프로필", "Profile", "プロフィール", "个人主页", "個人檔案");
        Add("ui.view-new-post", "UI", "비활성 레거시 버튼", "새 게시물 보기", "View new post", "新しい投稿を見る", "查看新帖子", "查看新貼文");
        Add("ui.view-story-card", "UI", "비활성 레거시 버튼", "저승사자의 이야기 보기", "View Grim Reaper's story", "デスライオンの物語を見る", "查看阴间狮子的故事", "查看陰間獅子的故事");
        Add("ui.store-link", "UI", "Steam 주소", FakebookExternalLinks.StoreUrl, FakebookExternalLinks.StoreUrl, FakebookExternalLinks.StoreUrl, FakebookExternalLinks.StoreUrl, FakebookExternalLinks.StoreUrl);
        Add("modal.external-link.prompt", "UI", "외부 링크 확인", "이 링크로 이동하시겠습니까?", "Open this link?", "このリンクを開きますか？", "是否打开此链接？", "是否開啟此連結？");
        Add("modal.external-link.title", "UI", "외부 링크 창 제목", "링크 이동", "Open Link", "リンクを開く", "打开链接", "開啟連結");
        Add("modal.external-link.confirm", "UI", "외부 링크 확인 버튼", "이동", "Open", "移動", "打开", "開啟");
        Add("modal.external-link.cancel", "UI", "외부 링크 취소 버튼", "취소", "Cancel", "キャンセル", "取消", "取消");

        Add("login.tagline", "로그인", "로고 아래 한 줄", "친구, 가족, 유명인과 일상을 공유하고 메시지를 보내세요.", "Share everyday moments and messages with friends, family, and celebrities.", "友達や家族、芸能人と日常を共有し、メッセージを送りましょう。", "与朋友、家人和明星分享日常，互发消息。", "與朋友、家人和明星分享日常，互傳訊息。");
        Add("login.username-hint", "로그인", "아이디 입력 힌트", "아이디", "Username", "ユーザーID", "用户名", "使用者名稱");
        Add("login.password-hint", "로그인", "비밀번호 입력 힌트", "비밀번호", "Password", "パスワード", "密码", "密碼");
        Add("login.submit", "로그인", "로그인 버튼", "로그인", "Log In", "ログイン", "登录", "登入");

        Add("profile.collab-nineocto.name", "프로필", "공식 계정 이름", "아홉개의문어다리교", "NineTentaclism", "九腕タコ教", "九腕章鱼教", "九腕章魚教");
        Add("profile.collab-nineocto.intro.promise", "프로필", "공식 계정 소개 1", "더 나은 빛을 향한 조용한 약속", "A quiet promise toward a brighter light", "よりよい光へ向かう静かな約束", "向着更明亮之光的宁静约定", "朝向更明亮之光的寧靜約定");
        Add("profile.collab-nineocto.intro.guide", "프로필", "공식 계정 소개 2", "새벽을 기다리는 사람들의\n공식 안내처", "The official guide for those\nawaiting the dawn", "夜明けを待つ人々の\n公式案内所", "等待黎明之人的\n官方指引处", "等待黎明之人的\n官方指引處");
        Add("profile.deathlion.name", "프로필", "저승사자 계정 이름", "저승사자", "Grim Reaper", "デスライオン", "阴间狮子", "陰間獅子");
        Add("profile.deathlion.intro.secrets", "프로필", "저승사자 소개 1", "내 친구, 가족, 연예인의 비밀", "Secrets of friends, family, and celebrities", "友人、家族、芸能人の秘密", "朋友、家人和明星的秘密", "朋友、家人和明星的祕密");
        Add("profile.deathlion.intro.service", "프로필", "저승사자 소개 2", "무엇이든 찾아내드립니다", "I'll uncover anything", "何でも暴きます", "什么都能帮你查出来", "什麼都能幫你查出來");
        Add("profile.deathlion.intro.contact", "프로필", "[[steam]] 유지", "제보 문의 : [[steam]]", "Send tips: [[steam]]", "情報提供：[[steam]]", "线索联系：[[steam]]", "線索聯絡：[[steam]]");

        Add("time.two-years-ago", "게시글", "고정 시각", "2년 전", "2 years ago", "2年前", "2年前", "2年前");
        Add("time.nine-days-ago", "게시글", "고정 시각", "9일 전", "9 days ago", "9日前", "9天前", "9天前");
        Add("time.ten-days-ago", "게시글", "고정 시각", "10일 전", "10 days ago", "10日前", "10天前", "10天前");

        Add("post.collab-cult-volunteers.comment.deathlion.body", "게시글", "공식 계정 첫 게시글의 저승사자 댓글",
            "아홉개의 문어다리교와 관련된 사건에 대해 조사중입니다. 당시 교단의 활동에 대해 아시는 분은 제 프로필을 방문해주세요.",
            "I'm investigating an incident connected to NineTentaclism. If you know about the group's activities at the time, please visit my profile.",
            "九腕タコ教に関する事件を調査中です。当時の教団の活動をご存じの方は、私のプロフィールをご覧ください。",
            "我正在调查与九腕章鱼教有关的事件。如果您了解教团当时的活动，请访问我的个人主页。",
            "我正在調查與九腕章魚教有關的事件。如果您了解教團當時的活動，請造訪我的個人檔案。");

        Add("post.collab-cult-doctrine.body", "게시글", "Nineocto 원문 발췌. 의역 금지",
            "문어신은 모든 곳에 존재합니다\n\n세상은 세가지 요소로 이루어져 있습니다.\n흑과 백, 그리고 시간이라는 요소이지요.\n\n그 날이 되는 순간, 모든 시간 속에 있던 문어신이 나타나 백을 흑으로 덮고 세상의 균형을 되찾으려 할 것 입니다.",
            "Deepfather Exists Everywhere\n\nThe world is made of three elements: Black, White, and Time.\n\nThen Deepfather, who exists throughout all Time, will appear, cover White with Black, and restore balance.",
            "タコ神はあらゆる場所に存在します\n\n世界は三つの要素で成り立っています。\n黒と白、そして時間という要素です。\n\nその日が来た瞬間、あらゆる時間の中に存在していたタコ神が現れ、白を黒で覆い、世界の均衡を取り戻そうとされます。",
            "章鱼神存在于一切之中\n\n世界由三种要素构成：黑、白，以及时间。\n\n那一刻，存在于一切时间之中的章鱼神将会显现，以黑覆盖白，恢复世界的平衡。",
            "章魚神存在於一切之中\n\n世界由三種要素構成：黑、白，以及時間。\n\n那一刻，存在於一切時間之中的章魚神將會顯現，以黑覆蓋白，恢復世界的平衡。", true);

        Add("post.collab-cult-doctrine.comment.deathlion.body", "게시글", "교리 게시글의 저승사자 댓글",
            "문어다리교의 교리와 사건 전 기록을 찾고 있습니다. 이 글의 내용이나 교단 사정에 대해 아시는 분은 제 프로필로 오셔서 DM을 보내 주세요. 작은 단서라도 좋습니다.",
            "I'm looking for records of NineTentaclism's doctrine and the events before the incident. If you know anything about this post or the group, visit my profile and send me a DM. Even a small lead helps.",
            "九腕タコ教の教義と事件前の記録を探しています。この投稿の内容や教団の事情をご存じの方は、私のプロフィールからDMを送ってください。小さな手がかりでも構いません。",
            "我正在寻找九腕章鱼教的教义及事发前记录。如果您了解这篇帖子的内容或教团内部情况，请访问我的个人主页并发送私信。再小的线索也可以。",
            "我正在尋找九腕章魚教的教義及事發前記錄。如果您了解這篇貼文的內容或教團內部情況，請造訪我的個人檔案並傳送私訊。再小的線索也可以。");

        Add("post.collab-channel-opening.body", "게시글", "저승사자 첫 게시글",
            "남들이 숨기는 이야기, 대신 찾아드립니다.\n\n혼자 묻어두기 아까운 이야기가 있다면 저의 프로필을 참고해주세요. 작은 제보라도 끝까지 파헤쳐 이곳에 올리겠습니다. 제보자는 철저히 보호됩니다.\n\n팔로우해 두세요. 첫 번째 이야기는 당신의 제보일지 모릅니다.",
            "I uncover the stories others try to hide.\n\nIf you have a story too important to keep buried, check my profile. I'll follow even the smallest tip to the end and post it here. Sources are strictly protected.\n\nFollow me. The first story might come from your tip.",
            "他人が隠す話、代わりに暴きます。\n\n一人で抱えておくには惜しい話があれば、私のプロフィールをご覧ください。小さな情報でも最後まで追い、この場所に投稿します。情報提供者は徹底して守ります。\n\nフォローしておいてください。最初の記事は、あなたの情報かもしれません。",
            "别人藏着不说的事，我替你查。\n\n如果有不该一个人埋在心里的故事，请查看我的个人主页。再小的线索我也会追查到底，并发布在这里。线人身份将受到严格保护。\n\n关注我吧。第一篇故事，也许就来自你的线索。",
            "別人藏著不說的事，我替你查。\n\n如果有不該一個人埋在心裡的故事，請查看我的個人檔案。再小的線索我也會追查到底，並發佈在這裡。線人身分將受到嚴格保護。\n\n追蹤我吧。第一篇故事，也許就來自你的線索。");
        Add("post.collab-channel-opening.comment.cho-chunbok.author", "게시글", "노인 댓글 작성자", "조춘복", "Chunbok", "チョ・チュンボク", "赵春福", "趙春福");
        Add("post.collab-channel-opening.comment.cho-chunbok.body", "게시글", "한국어는 과장된 노년층 인터넷 말투, 다른 언어는 자연스러운 연장자 말투",
            "2년전,,, [[profile:collab-nineocto]] 의식서 사람이 227명이나죽었는데~~ 전부익사!!!끝??? 캬아악~퉷!!! 이게 수사냐.쓰벌... 내식구도 거기 있었어.. 좃..같은~~색희들...즬얼한다...~~!!재수사 해달라는데,,,글쓴양반이 좀파해쳐바줘요... 부탁함미다",
            "Two years ago, 227 people died during a [[profile:collab-nineocto]] ritual, and they closed the case by saying everyone drowned. One of my family members was there. We have kept asking for a new investigation, but no one will listen. Please look into what happened that day.",
            "2年前、[[profile:collab-nineocto]]の儀式で227人もの方が亡くなったのに、全員溺死として捜査は終わりました。私の家族もあの場にいました。何度も再調査をお願いしていますが、聞いてもらえません。どうか、あの日に何があったのか調べてください。",
            "两年前，[[profile:collab-nineocto]]的仪式上有227人死亡，调查却以所有人均为溺亡草草结案。我的家人也在其中。我们一直请求重新调查，但始终没有人愿意听。请您查一查那天究竟发生了什么。",
            "兩年前，[[profile:collab-nineocto]]的儀式上有227人死亡，調查卻以所有人均為溺斃草草結案。我的家人也在其中。我們一直請求重新調查，但始終沒有人願意聽。請您查一查那天究竟發生了什麼。");

        string conversationPrefix = "conversation.collab-227-interview.message.";
        Add(conversationPrefix + "collab-dialogue-v2-01", "채팅", "저승사자", "제 프로필에 방문해 주셔서 감사합니다.", "Thank you for visiting my profile.", "私のプロフィールをご覧いただき、ありがとうございます。", "感谢您访问我的个人主页。", "感謝您造訪我的個人檔案。");
        Add(conversationPrefix + "collab-dialogue-v2-02", "채팅", "저승사자", "혹시 아홉개의문어다리교 사건에 대해 알고 계신 게 있나요?", "Do you happen to know anything about the NineTentaclism incident?", "九腕タコ教の事件について、何かご存じですか？", "请问您了解九腕章鱼教事件吗？", "請問您了解九腕章魚教事件嗎？");
        Add(conversationPrefix + "collab-dialogue-v2-03", "채팅", "플레이어", "아직은 없습니다.", "Not yet.", "今のところは、ありません。", "目前还没有。", "目前還沒有。");
        Add(conversationPrefix + "collab-dialogue-v2-04", "채팅", "플레이어", "저는 종교기록연구원에서 관련 기록을 정리하고 있습니다.", "I'm organizing the related records at the National Institute of Religious Archives.", "私は国立宗教記録院で関連記録を整理しています。", "我正在国家宗教档案研究院整理相关记录。", "我正在國家宗教檔案研究院整理相關記錄。");
        Add(conversationPrefix + "collab-dialogue-v2-05", "채팅", "플레이어", "이 사건에도 숨겨진 비밀이 있다고 생각하나요?", "Do you think this incident has a hidden secret too?", "この事件にも、隠された秘密があると思いますか？", "您认为这起事件也藏着什么秘密吗？", "您認為這起事件也藏著什麼祕密嗎？");
        Add(conversationPrefix + "collab-dialogue-v2-06", "채팅", "저승사자", "있어야겠죠.", "There had better be.", "あるべきでしょうね。", "最好是有吧。", "最好是有吧。");
        Add(conversationPrefix + "collab-dialogue-v2-07", "채팅", "저승사자", "그래야 사람들이 보고 관심을 가질 테니까요.", "That way people will look and take an interest.", "そうでなければ、人は見向きもせず、関心も持ちませんから。", "这样才会有人看，才会有人关注。", "這樣才會有人看，才會有人關注。");
        Add(conversationPrefix + "collab-dialogue-v2-08", "채팅", "저승사자", "그리고 제 팔로워도 늘겠죠.", "And I'll gain followers too.", "それに、私のフォロワーも増えるでしょう。", "而且我的粉丝也会增加。", "而且我的粉絲也會增加。");
        Add(conversationPrefix + "collab-dialogue-v2-09", "채팅", "플레이어", "그게 진실을 밝히는 방법이라고 생각합니까?", "Do you think that's how the truth should be uncovered?", "それが真実を明らかにする方法だと思いますか？", "您认为这就是揭露真相的方法吗？", "您認為這就是揭露真相的方法嗎？");
        Add(conversationPrefix + "collab-dialogue-v2-10", "채팅", "저승사자", "진실이라고 해도 아무도 보지 않으면 묻힐 뿐이니까요.", "Even the truth gets buried if no one looks at it.", "真実でも、誰にも見られなければ埋もれるだけですから。", "就算是真相，如果没人看，也只会被埋没。", "就算是真相，如果沒人看，也只會被埋沒。");
        Add(conversationPrefix + "collab-dialogue-v2-11", "채팅", "저승사자", "확인되는 내용이 있다면 좌측 프로필의 제보 링크로 보내주세요.", "If you confirm anything, send it through the tip link on the profile to the left.", "確認できたことがあれば、左側のプロフィールにある情報提供リンクから送ってください。", "如果确认了什么内容，请通过左侧个人主页的线索链接发给我。", "如果確認了什麼內容，請透過左側個人檔案的線索連結傳給我。");

        Add("card.story.title", "기타", "비활성 외부 카드", "FAKEBOOK — 저승사자의 이야기", "FAKEBOOK — Grim Reaper's Story", "FAKEBOOK ― デスライオンの物語", "FAKEBOOK——阴间狮子的故事", "FAKEBOOK——陰間獅子的故事");
        Add("card.story.description", "기타", "비활성 외부 카드", "사람들의 피드와 메시지 사이에서 시작된 저승사자의 이야기. 원작 게임 FAKEBOOK을 만나 보세요.", "The Grim Reaper's story began between people's feeds and messages. Discover the original game, FAKEBOOK.", "人々のフィードとメッセージの間で始まったデスライオンの物語。原作ゲーム『FAKEBOOK』をお楽しみください。", "阴间狮子的故事始于人们的动态与消息之间。欢迎体验原作游戏《FAKEBOOK》。", "陰間獅子的故事始於人們的動態與訊息之間。歡迎體驗原作遊戲《FAKEBOOK》。");
        Add("card.story.button", "기타", "비활성 외부 카드", "Steam 상점에서 보기 ↗", "View on Steam ↗", "Steamストアで見る ↗", "在 Steam 商店查看 ↗", "前往 Steam 商店查看 ↗");

        return list;
    }
}

public sealed class FakebookLocalizationEditorWindow : EditorWindow
{
    private Vector2 groupScroll;
    private Vector2 contentScroll;
    private string selectedGroup = "UI";
    private int previewLocale;
    private string status = "동기화 후 편집할 수 있습니다.";
    private MessageType statusType = MessageType.Info;

    [MenuItem("Tools/Fakebook/Localization Editor")]
    public static void Open()
    {
        GetWindow<FakebookLocalizationEditorWindow>("Fakebook Localization").minSize = new Vector2(900, 560);
    }

    private void OnGUI()
    {
        FakebookContent content = AssetDatabase.LoadAssetAtPath<FakebookContent>(FakebookSetupEditor.ContentPath);
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        if (GUILayout.Button("전체 동기화", EditorStyles.toolbarButton, GUILayout.Width(90)))
        {
            try
            {
                FakebookLocalizationSync.SyncContent(content, true);
                SetValidationStatus(content);
            }
            catch (Exception exception)
            {
                status = exception.Message;
                statusType = MessageType.Error;
            }
        }
        if (GUILayout.Button("검증", EditorStyles.toolbarButton, GUILayout.Width(60)))
            SetValidationStatus(content);
        if (GUILayout.Button("저장", EditorStyles.toolbarButton, GUILayout.Width(60)))
        {
            List<string> errors = FakebookLocalizationSync.Validate(content);
            if (errors.Count > 0)
            {
                status = "검증 오류로 저장하지 않았습니다.\n" + string.Join("\n", errors);
                statusType = MessageType.Error;
            }
            else
            {
                AssetDatabase.SaveAssets();
                status = "검증 후 저장했습니다.";
                statusType = MessageType.Info;
            }
        }
        GUILayout.FlexibleSpace();
        previewLocale = EditorGUILayout.Popup(previewLocale, FakebookLocalizationSync.LocaleLabels, EditorStyles.toolbarPopup, GUILayout.Width(110));
        EditorGUILayout.EndHorizontal();

        if (content == null)
        {
            EditorGUILayout.HelpBox("FakebookContent asset을 찾을 수 없습니다.", MessageType.Error);
            return;
        }

        EditorGUILayout.HelpBox(status, statusType);
        EditorGUILayout.BeginHorizontal();
        DrawGroups();
        DrawEntries(content);
        EditorGUILayout.EndHorizontal();
    }

    private void DrawGroups()
    {
        string[] groups = FakebookLocalizationSync.Definitions.Select(value => value.Group).Distinct().ToArray();
        EditorGUILayout.BeginVertical(GUILayout.Width(170));
        EditorGUILayout.LabelField("분류", EditorStyles.boldLabel);
        groupScroll = EditorGUILayout.BeginScrollView(groupScroll);
        foreach (string group in groups)
        {
            GUIStyle style = string.Equals(selectedGroup, group, StringComparison.Ordinal)
                ? EditorStyles.miniButtonMid
                : EditorStyles.miniButton;
            if (GUILayout.Button(group, style, GUILayout.Height(28)))
                selectedGroup = group;
        }
        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
    }

    private void DrawEntries(FakebookContent content)
    {
        EditorGUILayout.BeginVertical();
        contentScroll = EditorGUILayout.BeginScrollView(contentScroll);
        foreach (FakebookLocalizationDefinition definition in FakebookLocalizationSync.Definitions)
        {
            if (!string.Equals(definition.Group, selectedGroup, StringComparison.Ordinal))
                continue;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(definition.Key, EditorStyles.boldLabel);
            EditorGUILayout.LabelField(definition.Context, EditorStyles.wordWrappedMiniLabel);
            UnityEngine.Object previewObject = FindPreviewObject(content, definition.Key);
            if (previewObject != null)
                EditorGUILayout.ObjectField("관련 이미지", previewObject, previewObject.GetType(), false);
            if (definition.IsDoctrineExcerpt)
                EditorGUILayout.HelpBox("NineoctoCommunityContent 원문 발췌입니다. 검증 시 원문과의 일치 여부를 확인합니다.", MessageType.Info);

            for (int i = 0; i < FakebookLocalizationSync.LocaleCodes.Length; i++)
            {
                string localeCode = FakebookLocalizationSync.LocaleCodes[i];
                string value = FakebookLocalizationSync.GetValue(definition.Key, localeCode);
                EditorGUI.BeginChangeCheck();
                string next = EditorGUILayout.TextArea(
                    value,
                    GUILayout.MinHeight(Mathf.Clamp(38 + value.Count(character => character == '\n') * 13, 38, 130)));
                Rect labelRect = GUILayoutUtility.GetLastRect();
                labelRect.width = 78;
                labelRect.height = EditorGUIUtility.singleLineHeight;
                GUI.Label(labelRect, FakebookLocalizationSync.LocaleLabels[i], EditorStyles.miniBoldLabel);
                if (EditorGUI.EndChangeCheck())
                {
                    FakebookLocalizationSync.SetValue(content, definition.Key, localeCode, next);
                    status = $"변경됨: {localeCode}/{definition.Key}";
                    statusType = MessageType.Info;
                }
            }

            string preview = FakebookLocalizationSync.GetValue(
                definition.Key,
                FakebookLocalizationSync.LocaleCodes[Mathf.Clamp(previewLocale, 0, FakebookLocalizationSync.LocaleCodes.Length - 1)]);
            EditorGUILayout.LabelField("미리보기", EditorStyles.miniBoldLabel);
            EditorGUILayout.SelectableLabel(preview, EditorStyles.wordWrappedLabel, GUILayout.MinHeight(32));
            EditorGUILayout.EndVertical();
        }
        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
    }

    private static UnityEngine.Object FindPreviewObject(FakebookContent content, string key)
    {
        if (key.Contains("collab-nineocto", StringComparison.Ordinal))
        {
            FakebookProfile profile = content.FindProfile(FakebookCollaborationContent.Official);
            if (key.StartsWith("profile.", StringComparison.Ordinal)) return profile?.avatar;
        }
        if (key.Contains("deathlion", StringComparison.Ordinal)
            || key.Contains("collab-227-interview", StringComparison.Ordinal))
        {
            FakebookProfile profile = content.FindProfile(FakebookCollaborationContent.Reporter);
            if (key.StartsWith("profile.", StringComparison.Ordinal)
                || key.StartsWith("conversation.", StringComparison.Ordinal)) return profile?.avatar;
        }
        foreach (FakebookPost post in content.posts)
            if (post != null && key.Contains(post.id, StringComparison.Ordinal) && post.image != null)
                return post.image;
        return null;
    }

    private void SetValidationStatus(FakebookContent content)
    {
        List<string> errors = FakebookLocalizationSync.Validate(content);
        status = errors.Count == 0 ? "검증 통과: 5개 언어의 Fakebook 번역과 참조가 정상입니다." : string.Join("\n", errors);
        statusType = errors.Count == 0 ? MessageType.Info : MessageType.Error;
        Repaint();
    }
}
#endif
