using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;

public static partial class SimplifiedChineseLocalizationSetup
{
    private const string LocaleCode = "zh-Hans";
    private const string TraditionalLocaleCode = "zh-Hant";
    private const string LocaleAssetPath =
        "Assets/Localization/Chinese Simplified (zh-Hans).asset";
    private const string FontProfilePath =
        "Assets/Resources/Localization/LocalizedFontProfile_ChineseSimplified.asset";
    private const string JapaneseFontProfilePath =
        "Assets/Resources/Localization/LocalizedFontProfile_Japanese.asset";
    private const string PixelFontAssetPath =
        "Assets/Fonts/Chinese/fusion-pixel-12px-monospaced-zh_hans SDF.asset";
    private const string PixelSourceFontPath =
        "Assets/Fonts/Chinese/fusion-pixel-12px-monospaced-zh_hans.otf";
    private const string SerifFontAssetPath =
        "Assets/Fonts/Chinese/SourceHanSerifSC-Regular SDF.asset";
    private const string DodgeProgramPath = "Assets/Data/Program/Dodge 1.7.asset";

    [MenuItem("Tools/Darkweb/Localization/Set Up Simplified Chinese Test Locale")]
    public static void SetUp()
    {
        Locale locale = EnsureLocale();
        EnsureFontProfile();

        ApplyTable("ProgramFiles", ProgramFileTexts);
        ApplyTable("OS", OsTexts);
        ApplyTable("ProgramBrowser", BrowserTexts);
        ApplyTable("ProgramChat", ChatUiTexts);
        ApplyTable("ProgramMusic", MusicTexts);
        ApplyTable("ProgramDiagram", DiagramTexts);
        ApplyTable("ProgramMemoContent", MemoTexts);
        AssignDodgeLocalizedName();

        EditorUtility.SetDirty(locale);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[SimplifiedChineseLocalizationSetup] zh-Hans test localization is ready.");
    }

    [MenuItem("Tools/Darkweb/Localization/Set Up Community Chinese Tables")]
    public static void SetUpCommunityChineseTables()
    {
        ApplyTable("NineoctoCommunity", LocaleCode, CommunitySimplifiedTexts);
        EnsureTable("NineoctoCommunityContent", LocaleCode);
        ApplyTable("NineoctoCommunity", TraditionalLocaleCode, CommunityTraditionalTexts);
        EnsureTable("NineoctoCommunityContent", TraditionalLocaleCode);
        ApplyTable("ProgramBrowser", LocaleCode, CommunityBrowserSimplifiedTexts);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[SimplifiedChineseLocalizationSetup] Community zh-Hans/zh-Hant tables are ready.");
    }

    [MenuItem("Tools/Darkweb/Localization/Set Up Chinese Menus And Settings")]
    public static void SetUpChineseMenusAndSettings()
    {
        ApplyTable("OS", LocaleCode, SettingsSimplifiedTexts);
        ApplyTable("OS", TraditionalLocaleCode, SettingsTraditionalTexts);
        ApplyTable("Title", LocaleCode, TitleSimplifiedTexts);
        ApplyTable("Title", TraditionalLocaleCode, TitleTraditionalTexts);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[SimplifiedChineseLocalizationSetup] Chinese menus and settings are ready.");
    }

    [MenuItem("Tools/Darkweb/Localization/Set Up Traditional Chinese Program Names")]
    public static void SetUpTraditionalChineseProgramNames()
    {
        ApplyTable("ProgramFiles", TraditionalLocaleCode, ProgramFileTraditionalTexts);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[SimplifiedChineseLocalizationSetup] Traditional Chinese program names are ready.");
    }

    [MenuItem("Tools/Darkweb/Localization/Set Up Traditional Chinese Program UI")]
    public static void SetUpTraditionalChineseProgramUi()
    {
        ApplyTable("ProgramBrowser", TraditionalLocaleCode, BrowserTraditionalTexts);
        ApplyTable("ProgramChat", TraditionalLocaleCode, ChatUiTraditionalTexts);
        ApplyTable("ProgramMusic", TraditionalLocaleCode, MusicTraditionalTexts);
        ApplyTable("ProgramDiagram", LocaleCode, DiagramTexts);
        ApplyTable("ProgramDiagram", TraditionalLocaleCode, DiagramTraditionalTexts);
        ApplyTable("OS", TraditionalLocaleCode, NirisTraditionalTexts);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[SimplifiedChineseLocalizationSetup] Traditional Chinese program UI is ready.");
    }

    private static Locale EnsureLocale()
    {
        Locale locale = LocalizationEditorSettings.GetLocale(LocaleCode);
        if (locale != null)
            return locale;

        locale = Locale.CreateLocale(new LocaleIdentifier(LocaleCode));
        locale.name = "Chinese Simplified (zh-Hans)";
        locale.LocaleName = "简体中文 (zh-Hans)";
        AssetDatabase.CreateAsset(locale, LocaleAssetPath);
        LocalizationEditorSettings.AddLocale(locale);
        return locale;
    }

    private static void EnsureFontProfile()
    {
        LocalizedFontProfile profile =
            AssetDatabase.LoadAssetAtPath<LocalizedFontProfile>(FontProfilePath);
        if (profile == null)
        {
            LocalizedFontProfile japanese =
                AssetDatabase.LoadAssetAtPath<LocalizedFontProfile>(JapaneseFontProfilePath);
            if (japanese == null)
                throw new InvalidOperationException($"Missing font profile: {JapaneseFontProfilePath}");

            profile = UnityEngine.Object.Instantiate(japanese);
            profile.name = "LocalizedFontProfile_ChineseSimplified";
            AssetDatabase.CreateAsset(profile, FontProfilePath);
        }

        TMP_FontAsset pixelFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(PixelFontAssetPath);
        TMP_FontAsset serifFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SerifFontAssetPath);
        Font pixelSource = AssetDatabase.LoadAssetAtPath<Font>(PixelSourceFontPath);
        if (pixelFont == null || serifFont == null || pixelSource == null)
            throw new InvalidOperationException("One or more Simplified Chinese font assets are missing.");

        SerializedObject serializedProfile = new SerializedObject(profile);
        serializedProfile.FindProperty("localeCode").stringValue = LocaleCode;
        serializedProfile.FindProperty("defaultSourceFont").objectReferenceValue = pixelSource;

        SerializedProperty mappings = serializedProfile.FindProperty("fontMappings");
        for (int i = 0; i < mappings.arraySize; i++)
        {
            SerializedProperty mapping = mappings.GetArrayElementAtIndex(i);
            TMP_FontAsset baseFont = mapping.FindPropertyRelative("baseFont").objectReferenceValue
                as TMP_FontAsset;
            bool useSerif = baseFont != null
                && baseFont.name.StartsWith("NanumMyeongjo", StringComparison.OrdinalIgnoreCase);
            mapping.FindPropertyRelative("localizedFont").objectReferenceValue =
                useSerif ? serifFont : pixelFont;
        }

        serializedProfile.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(profile);
    }

    private static void ApplyTable(string collectionName, IReadOnlyDictionary<string, string> values)
    {
        ApplyTable(collectionName, LocaleCode, values);
    }

    private static void ApplyTable(
        string collectionName,
        string localeCode,
        IReadOnlyDictionary<string, string> values)
    {
        StringTable table = EnsureTable(collectionName, localeCode);
        StringTableCollection collection =
            LocalizationEditorSettings.GetStringTableCollection(collectionName);

        foreach (KeyValuePair<string, string> pair in values)
        {
            SharedTableData.SharedTableEntry sharedEntry = collection.SharedData.GetEntry(pair.Key)
                ?? collection.SharedData.AddKey(pair.Key);
            if (sharedEntry == null)
                throw new InvalidOperationException($"Could not add key '{pair.Key}' to {collectionName}.");

            StringTableEntry entry = table.GetEntry(sharedEntry.Id);
            if (entry == null)
                table.AddEntry(sharedEntry.Id, pair.Value);
            else
                entry.Value = pair.Value;
        }

        EditorUtility.SetDirty(collection.SharedData);
        EditorUtility.SetDirty(table);
        LocalizationEditorSettings.EditorEvents.RaiseCollectionModified(collection, collection);
    }

    private static StringTable EnsureTable(string collectionName, string localeCode)
    {
        StringTableCollection collection =
            LocalizationEditorSettings.GetStringTableCollection(collectionName);
        if (collection == null)
            throw new InvalidOperationException($"Missing String Table Collection: {collectionName}");

        if (LocalizationEditorSettings.GetLocale(localeCode) == null)
            throw new InvalidOperationException($"Missing Locale: {localeCode}");

        LocaleIdentifier localeIdentifier = new LocaleIdentifier(localeCode);
        StringTable table = collection.GetTable(localeIdentifier) as StringTable;
        if (table == null)
            table = collection.AddNewTable(localeIdentifier) as StringTable;
        if (table == null)
            throw new InvalidOperationException(
                $"Could not create {localeCode} table: {collectionName}");

        EditorUtility.SetDirty(collection.SharedData);
        EditorUtility.SetDirty(table);
        LocalizationEditorSettings.EditorEvents.RaiseCollectionModified(collection, collection);
        return table;
    }

    private static void AssignDodgeLocalizedName()
    {
        OSProgramDefinition program =
            AssetDatabase.LoadAssetAtPath<OSProgramDefinition>(DodgeProgramPath);
        StringTableCollection collection =
            LocalizationEditorSettings.GetStringTableCollection("ProgramFiles");
        SharedTableData.SharedTableEntry entry = collection?.SharedData.GetEntry("Dodge");
        if (program == null || collection == null || entry == null)
            throw new InvalidOperationException("Could not configure the Dodge localized display name.");

        SerializedObject serializedProgram = new SerializedObject(program);
        SerializedProperty localizedName = serializedProgram.FindProperty("localizedDisplayName");
        localizedName.FindPropertyRelative("m_TableReference")
            .FindPropertyRelative("m_TableCollectionName").stringValue =
            $"GUID:{collection.SharedData.TableCollectionNameGuid}";
        SerializedProperty entryReference = localizedName.FindPropertyRelative("m_TableEntryReference");
        entryReference.FindPropertyRelative("m_KeyId").longValue = entry.Id;
        entryReference.FindPropertyRelative("m_Key").stringValue = string.Empty;
        serializedProgram.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(program);
    }

    private static readonly IReadOnlyDictionary<string, string> ProgramFileTexts =
        new Dictionary<string, string>
        {
            ["Browser"] = "互联网",
            ["Chat"] = "聊天",
            ["FileExplorer"] = "存储空间",
            ["Memo"] = "记事本",
            ["Root"] = "磁盘",
            ["Downloads"] = "下载",
            ["Diagram"] = "NIRIS 组织图",
            ["Zmail"] = "Zmail",
            ["Report"] = "NIRIS",
            ["Music"] = "音乐",
            ["ImageViewer"] = "图片查看器",
            ["Dodge"] = "Dodge 1.7"
        };

    private static readonly IReadOnlyDictionary<string, string> ProgramFileTraditionalTexts =
        new Dictionary<string, string>
        {
            ["Browser"] = "網際網路",
            ["Chat"] = "聊天",
            ["FileExplorer"] = "儲存空間",
            ["Memo"] = "記事本",
            ["Root"] = "磁碟機",
            ["Downloads"] = "下載",
            ["Diagram"] = "NIRIS 組織圖",
            ["Zmail"] = "Zmail",
            ["Report"] = "NIRIS",
            ["Music"] = "音樂",
            ["ImageViewer"] = "圖片檢視器",
            ["Dodge"] = "Dodge 1.7"
        };

    private static readonly IReadOnlyDictionary<string, string> CommunitySimplifiedTexts =
        new Dictionary<string, string>
        {
            ["ui.deletion_history"] = "删除记录",
            ["ui.login.password_placeholder"] = "密码",
            ["ui.login.submit"] = "登录",
            ["ui.login.title"] = "九腕章鱼教",
            ["ui.login.username_placeholder"] = "ID",
            ["ui.community.title"] = "九腕章鱼教社区",
            ["ui.login.description"] = "这座被九条触手笼罩的殿堂，浸染于墨水与面具的戒律之中，被称为陆地上最虔诚的章鱼面具信徒之家。切勿轻率踏入这片水域。",
            ["ui.community.warning"] = "切勿轻率踏入这片水域",
            ["ui.search.placeholder"] = "输入搜索词...",
            ["ui.search.option.content"] = "帖子内容",
            ["ui.search.option.author"] = "作者",
            ["ui.search.no_results"] = "未找到结果。",
            ["error.login.invalid"] = "ID或密码错误。",
            ["error.login.id_required"] = "请输入ID。",
            ["error.login.password_required"] = "请输入密码。",
            ["error.login.invalid_attempts"] = "ID或密码错误。（{0}/{1}）",
            ["error.login.locked"] = "密码错误次数过多，账号已停用。",
            ["error.login.already_locked"] = "此账号已锁定。请联系管理员。",
            ["ui.moderation.both"] = "管理员：{0} / 原因：{1}",
            ["ui.moderation.handler"] = "管理员：{0}",
            ["ui.moderation.reason"] = "原因：{0}"
        };

    private static readonly IReadOnlyDictionary<string, string> CommunityTraditionalTexts =
        new Dictionary<string, string>
        {
            ["ui.deletion_history"] = "刪除記錄",
            ["ui.login.password_placeholder"] = "密碼",
            ["ui.login.submit"] = "登入",
            ["ui.login.title"] = "九腕章魚教",
            ["ui.login.username_placeholder"] = "ID",
            ["ui.community.title"] = "九腕章魚教社群",
            ["ui.login.description"] = "這座被九條觸手籠罩的殿堂，浸染於墨水與面具的戒律之中，被稱為陸地上最虔誠的章魚面具信徒之家。切勿輕率踏入這片水域。",
            ["ui.community.warning"] = "切勿輕率踏入這片水域",
            ["ui.search.placeholder"] = "輸入搜尋詞...",
            ["ui.search.option.content"] = "貼文內容",
            ["ui.search.option.author"] = "作者",
            ["ui.search.no_results"] = "找不到結果。",
            ["error.login.invalid"] = "ID或密碼錯誤。",
            ["error.login.id_required"] = "請輸入ID。",
            ["error.login.password_required"] = "請輸入密碼。",
            ["error.login.invalid_attempts"] = "ID或密碼錯誤。（{0}/{1}）",
            ["error.login.locked"] = "密碼錯誤次數過多，帳號已停用。",
            ["error.login.already_locked"] = "此帳號已鎖定。請聯絡管理員。",
            ["ui.moderation.both"] = "管理員：{0} / 原因：{1}",
            ["ui.moderation.handler"] = "管理員：{0}",
            ["ui.moderation.reason"] = "原因：{0}"
        };

    private static readonly IReadOnlyDictionary<string, string> SettingsSimplifiedTexts =
        new Dictionary<string, string>
        {
            ["settings.title"] = "系统设置",
            ["settings.language"] = "语言",
            ["settings.graphics"] = "图形",
            ["settings.monitor_effect"] = "显示器效果",
            ["settings.display_mode"] = "显示模式",
            ["settings.frame_rate"] = "帧率限制",
            ["settings.vsync"] = "垂直同步",
            ["settings.audio"] = "音频",
            ["settings.action.close"] = "[ 关闭 ]",
            ["settings.audio.master_volume"] = "主音量",
            ["settings.audio.bgm_volume"] = "背景音乐",
            ["settings.audio.sfx_volume"] = "音效",
            ["settings.display.fullscreen"] = "全屏",
            ["settings.display.borderless"] = "无边框窗口",
            ["settings.display.windowed"] = "窗口模式",
            ["settings.language_header"] = "语言 / Language"
        };

    private static readonly IReadOnlyDictionary<string, string> CommunityBrowserSimplifiedTexts =
        new Dictionary<string, string>
        {
            ["site.selcatnetenin.com.name"] = "九腕章鱼教社区",
            ["site.nineocto.com.name"] = "欢迎来到九腕章鱼教"
        };

    private static readonly IReadOnlyDictionary<string, string> SettingsTraditionalTexts =
        new Dictionary<string, string>
        {
            ["settings.title"] = "系統設定",
            ["settings.language"] = "語言",
            ["settings.graphics"] = "圖形",
            ["settings.monitor_effect"] = "螢幕效果",
            ["settings.display_mode"] = "顯示模式",
            ["settings.frame_rate"] = "幀率限制",
            ["settings.vsync"] = "垂直同步",
            ["settings.audio"] = "音訊",
            ["settings.action.close"] = "[ 關閉 ]",
            ["settings.audio.master_volume"] = "主音量",
            ["settings.audio.bgm_volume"] = "背景音樂",
            ["settings.audio.sfx_volume"] = "音效",
            ["settings.display.fullscreen"] = "全螢幕",
            ["settings.display.borderless"] = "無邊框視窗",
            ["settings.display.windowed"] = "視窗模式",
            ["settings.language_header"] = "語言 / Language"
        };

    private static readonly IReadOnlyDictionary<string, string> TitleSimplifiedTexts =
        new Dictionary<string, string>
        {
            ["title.new_game"] = "新游戏",
            ["title.load"] = "载入游戏",
            ["title.settings"] = "设置",
            ["title.quit"] = "退出游戏",
            ["title.credits"] = "制作人员",
            ["title.back"] = "返回",
            ["pause.continue"] = "继续",
            ["pause.save"] = "保存",
            ["pause.return_title"] = "返回标题画面",
            ["pause.confirm_title"] = "要返回标题画面吗？\n当前进度将会保存。",
            ["pause.confirm_quit"] = "要退出游戏吗？\n当前进度将会保存。",
            ["pause.yes"] = "是",
            ["pause.no"] = "否",
            ["title.confirm_new_game"] = "要开始新游戏吗？\n现有存档数据将被覆盖。",
            ["title.select_language"] = "选择语言",
            ["title.confirm_language"] = "确认",
            ["title.reset_data"] = "重置数据",
            ["title.confirm_reset_data"] = "所有存档数据都将被删除。\n此操作无法撤销。\n要重置数据吗？",
            ["title.reset"] = "重置",
            ["title.cancel"] = "取消",
            ["title.reset_data_complete"] = "数据已重置。",
            ["title.reset_data_failed"] = "数据重置失败。"
        };

    private static readonly IReadOnlyDictionary<string, string> TitleTraditionalTexts =
        new Dictionary<string, string>
        {
            ["title.new_game"] = "開始新遊戲",
            ["title.load"] = "載入遊戲",
            ["title.settings"] = "設定",
            ["title.quit"] = "離開遊戲",
            ["title.credits"] = "製作人員",
            ["title.back"] = "返回",
            ["pause.continue"] = "繼續",
            ["pause.save"] = "儲存",
            ["pause.return_title"] = "返回標題畫面",
            ["pause.confirm_title"] = "要返回標題畫面嗎？\n目前進度將會儲存。",
            ["pause.confirm_quit"] = "要離開遊戲嗎？\n目前進度將會儲存。",
            ["pause.yes"] = "是",
            ["pause.no"] = "否",
            ["title.confirm_new_game"] = "要開始新遊戲嗎？\n現有的存檔資料將會被覆蓋。",
            ["title.select_language"] = "選擇語言",
            ["title.confirm_language"] = "確認",
            ["title.reset_data"] = "重置資料",
            ["title.confirm_reset_data"] = "所有存檔資料都將被刪除。\n此操作無法復原。\n要重置資料嗎？",
            ["title.reset"] = "重置",
            ["title.cancel"] = "取消",
            ["title.reset_data_complete"] = "資料已重置。",
            ["title.reset_data_failed"] = "資料重置失敗。"
        };

    private static readonly IReadOnlyDictionary<string, string> OsTexts =
        new Dictionary<string, string>
        {
            ["clock.am"] = "上午",
            ["clock.pm"] = "下午",
            ["clock.date_format"] = "yyyy-MM-dd",
            ["settings.title"] = "系统设置",
            ["settings.language"] = "语言",
            ["settings.graphics"] = "图形",
            ["settings.monitor_effect"] = "显示器效果",
            ["settings.display_mode"] = "显示模式",
            ["settings.frame_rate"] = "帧率限制",
            ["settings.vsync"] = "垂直同步",
            ["settings.audio"] = "音频",
            ["settings.action.close"] = "[ 关闭 ]",
            ["settings.audio.master_volume"] = "主音量",
            ["settings.audio.bgm_volume"] = "背景音乐",
            ["settings.audio.sfx_volume"] = "音效",
            ["settings.display.fullscreen"] = "全屏",
            ["settings.display.borderless"] = "无边框窗口",
            ["settings.display.windowed"] = "窗口模式",
            ["start.menu_button"] = "菜单",
            ["start.control_panel"] = "控制面板",
            ["start.shutdown"] = "关机",
            ["start.control_panel_unavailable"] = "控制面板尚未就绪。",
            ["document.action.submit"] = "提交",
            ["document.action.confirm"] = "确认",
            ["document.empty.title"] = "没有收到的文档",
            ["document.loading.receiving_update"] = "正在接收更新…",
            ["document.report.preview"] = "报告正文和空白栏位将显示在此处。",
            ["document.report.transmission.title"] = "发送 NIRIS 报告",
            ["document.transmission.check_inputs"] = "正在检查 NIRIS 输入项目...",
            ["document.report.transmission.check_format"] = "正在验证报告格式...",
            ["document.report.transmission.packetize"] = "正在转换报告数据...",
            ["document.transmission.connecting"] = "正在连接 NIRIS 中央记录服务器...",
            ["document.report.transmission.sending"] = "正在发送报告数据包...",
            ["document.transmission.waiting_response"] = "正在等待 NIRIS 服务器响应...",
            ["document.report.transmission.success"] = "报告已登记到 NIRIS 中央记录服务器。",
            ["document.diagram.header.department"] = "部门",
            ["document.diagram.header.baptismal_name"] = "洗礼名",
            ["document.diagram.header.photo"] = "照片",
            ["document.diagram.header.role"] = "职务",
            ["document.diagram.header.id"] = "ID",
            ["document.diagram.transmission.title"] = "发送 NIRIS 组织图",
            ["document.diagram.transmission.check_format"] = "正在验证组织图格式...",
            ["document.diagram.transmission.organize_people"] = "正在整理人物数据...",
            ["document.diagram.transmission.sending"] = "正在发送组织图数据包...",
            ["document.diagram.transmission.success"] = "组织图已登记到 NIRIS 中央记录服务器。",
            ["document.feedback.insufficient_evidence"] = "现有证据还不足以提交。",
            ["document.feedback.inaccurate_diagram_person"] = "似乎还有人物信息不准确。",
            ["document.empty.description"] = "新文档到达后将显示在此处。",
            ["notification.title"] = "通知",
            ["settings.language_header"] = "语言 / Language"
        };

    private static readonly IReadOnlyDictionary<string, string> BrowserTexts =
        new Dictionary<string, string>
        {
            ["site.curiositykilledthecat.com.name"] = "好奇害死猫",
            ["site.veil.market.mos.name"] = "帷幕市场",
            ["site.records.local.name"] = "实验记录",
            ["site.mysteric.com.name"] = "神秘探索社区",
            ["site.selcatnetenin.com.name"] = "九腕章鱼教社区",
            ["site.nineocto.com.name"] = "欢迎来到九腕章鱼教",
            ["site.ransomware.com.name"] = "勒索软件",
            ["site.form.link_io3uoi0f0sd.name"] = "问卷",
            ["site.form.link_ne2303jkfk.name"] = "问卷",
            ["site.form.link_qpo0913oxz.name"] = "问卷",
            ["site.zmail.com.name"] = "ZMail",
            ["toolbar.back"] = "后退",
            ["toolbar.forward"] = "前进",
            ["toolbar.favorite"] = "收藏夹",
            ["empty_page.title"] = "互联网浏览器",
            ["empty_page.guide"] = "请在地址栏中输入网址，\n或从收藏夹中选择页面。",
            ["site.wiki.com.name"] = "数据库",
            ["site.experiment_not.name"] = "实验记录",
            ["site.records.local.wrongip.name"] = "实验记录",
            ["site.records.local.noip.name"] = "实验记录",
            ["favorite.community.name"] = "社区",
            ["favorite.official.name"] = "官方网站",
            ["favorite.database.name"] = "数据库"
        };

    private static readonly IReadOnlyDictionary<string, string> BrowserTraditionalTexts =
        new Dictionary<string, string>
        {
            ["site.curiositykilledthecat.com.name"] = "好奇害死貓",
            ["site.veil.market.mos.name"] = "帷幕市場",
            ["site.records.local.name"] = "實驗記錄",
            ["site.mysteric.com.name"] = "神祕探索社群",
            ["site.selcatnetenin.com.name"] = "九腕章魚教社群",
            ["site.nineocto.com.name"] = "歡迎來到九腕章魚教",
            ["site.ransomware.com.name"] = "勒索軟體",
            ["site.form.link_io3uoi0f0sd.name"] = "問卷",
            ["site.form.link_ne2303jkfk.name"] = "問卷",
            ["site.form.link_qpo0913oxz.name"] = "問卷",
            ["site.zmail.com.name"] = "ZMail",
            ["toolbar.back"] = "上一頁",
            ["toolbar.forward"] = "下一頁",
            ["toolbar.favorite"] = "我的最愛",
            ["empty_page.title"] = "網際網路瀏覽器",
            ["empty_page.guide"] = "請在網址列輸入網址，\n或從我的最愛中選擇頁面。",
            ["site.wiki.com.name"] = "資料庫",
            ["site.experiment_not.name"] = "實驗記錄",
            ["site.records.local.wrongip.name"] = "實驗記錄",
            ["site.records.local.noip.name"] = "實驗記錄",
            ["favorite.community.name"] = "社群",
            ["favorite.official.name"] = "官方網站",
            ["favorite.database.name"] = "資料庫"
        };

    private static readonly IReadOnlyDictionary<string, string> ChatUiTexts =
        new Dictionary<string, string>
        {
            ["ui.org_chart_upload"] = "上传组织图",
            ["ui.search"] = "搜索",
            ["ui.friend_list"] = "好友列表",
            ["ui.friend_id_placeholder"] = "请输入 ID",
            ["ui.request_sent"] = "请求已发送",
            ["ui.online"] = "在线",
            ["ui.copied"] = "已复制！",
            ["ui.no_search_results"] = "没有搜索结果。",
            ["ui.contact_typing_format"] = "{0} 正在输入",
            ["ui.player_typing"] = "正在撰写回复",
            ["profile.basic.display_name"] = "负责人",
            ["ui.input_button.input"] = "输入",
            ["ui.input_button.send"] = "发送"
        };

    private static readonly IReadOnlyDictionary<string, string> ChatUiTraditionalTexts =
        new Dictionary<string, string>
        {
            ["ui.org_chart_upload"] = "上傳組織圖",
            ["ui.search"] = "搜尋",
            ["ui.friend_list"] = "好友列表",
            ["ui.friend_id_placeholder"] = "請輸入 ID",
            ["ui.request_sent"] = "請求已傳送",
            ["ui.online"] = "上線",
            ["ui.copied"] = "已複製！",
            ["ui.no_search_results"] = "找不到搜尋結果。",
            ["ui.contact_typing_format"] = "{0} 正在輸入",
            ["ui.player_typing"] = "正在撰寫回覆",
            ["profile.basic.display_name"] = "負責人",
            ["ui.input_button.input"] = "輸入",
            ["ui.input_button.send"] = "傳送"
        };

    private static readonly IReadOnlyDictionary<string, string> MusicTexts =
        new Dictionary<string, string>
        {
            ["ProgramName"] = "音乐",
            ["Library"] = "音乐库",
            ["Playlist"] = "播放列表",
            ["NowPlaying"] = "正在播放",
            ["Add"] = "添加",
            ["Remove"] = "移除",
            ["Clear"] = "全部清除",
            ["EmptyLibrary"] = "音乐库为空。",
            ["EmptyPlaylist"] = "播放列表为空。",
            ["NoTrack"] = "未选择音乐",
            ["TrackTitleTheme"] = "标题主题曲",
            ["TrackNoResultsHorror"] = "无搜索结果（恐怖）",
            ["AddAll"] = "全部添加"
        };

    private static readonly IReadOnlyDictionary<string, string> MusicTraditionalTexts =
        new Dictionary<string, string>
        {
            ["ProgramName"] = "音樂",
            ["Library"] = "音樂庫",
            ["Playlist"] = "播放清單",
            ["NowPlaying"] = "正在播放",
            ["Add"] = "新增",
            ["Remove"] = "移除",
            ["Clear"] = "全部清除",
            ["EmptyLibrary"] = "音樂庫是空的。",
            ["EmptyPlaylist"] = "播放清單是空的。",
            ["NoTrack"] = "未選擇音樂",
            ["TrackTitleTheme"] = "標題主題曲",
            ["TrackNoResultsHorror"] = "無搜尋結果（恐怖）",
            ["AddAll"] = "全部新增"
        };

    private static readonly IReadOnlyDictionary<string, string> DiagramTexts =
        new Dictionary<string, string>
        {
            ["document.diagram.card.salp.display_name"] = "萨尔夫",
            ["document.diagram.card.salp.department"] = "传教部",
            ["document.diagram.card.coelacanth.display_name"] = "腔棘鱼",
            ["document.diagram.card.coelacanth.department"] = "仪式部",
            ["document.diagram.card.orca.display_name"] = "奥尔卡",
            ["document.diagram.card.orca.department"] = "医疗部",
            ["document.diagram.card.angela.display_name"] = "安吉拉",
            ["document.diagram.card.angela.department"] = "传教部",
            ["document.diagram.card.makor.display_name"] = "马科尔",
            ["document.diagram.card.makor.department"] = "医疗部"
        };

    private static readonly IReadOnlyDictionary<string, string> DiagramTraditionalTexts =
        new Dictionary<string, string>
        {
            ["document.diagram.card.salp.display_name"] = "薩爾夫",
            ["document.diagram.card.salp.department"] = "傳教部",
            ["document.diagram.card.coelacanth.display_name"] = "腔棘魚",
            ["document.diagram.card.coelacanth.department"] = "儀式部",
            ["document.diagram.card.orca.display_name"] = "奧爾卡",
            ["document.diagram.card.orca.department"] = "醫療部",
            ["document.diagram.card.angela.display_name"] = "安吉拉",
            ["document.diagram.card.angela.department"] = "傳教部",
            ["document.diagram.card.makor.display_name"] = "馬科爾",
            ["document.diagram.card.makor.department"] = "醫療部"
        };

    private static readonly IReadOnlyDictionary<string, string> NirisTraditionalTexts =
        new Dictionary<string, string>
        {
            ["document.action.submit"] = "提交",
            ["document.action.confirm"] = "確認",
            ["document.empty.title"] = "沒有收到的文件",
            ["document.loading.receiving_update"] = "正在接收更新……",
            ["document.report.preview"] = "報告正文和空白欄位將顯示於此。",
            ["document.report.transmission.title"] = "傳送 NIRIS 報告",
            ["document.transmission.check_inputs"] = "正在檢查 NIRIS 輸入項目……",
            ["document.report.transmission.check_format"] = "正在驗證報告格式……",
            ["document.report.transmission.packetize"] = "正在轉換報告資料……",
            ["document.transmission.connecting"] = "正在連線至 NIRIS 中央記錄伺服器……",
            ["document.report.transmission.sending"] = "正在傳送報告資料封包……",
            ["document.transmission.waiting_response"] = "正在等待 NIRIS 伺服器回應……",
            ["document.report.transmission.success"] = "報告已登錄至 NIRIS 中央記錄伺服器。",
            ["document.diagram.header.department"] = "部門",
            ["document.diagram.header.baptismal_name"] = "教名",
            ["document.diagram.header.photo"] = "照片",
            ["document.diagram.header.role"] = "職務",
            ["document.diagram.header.id"] = "ID",
            ["document.diagram.transmission.title"] = "傳送 NIRIS 組織圖",
            ["document.diagram.transmission.check_format"] = "正在驗證組織圖格式……",
            ["document.diagram.transmission.organize_people"] = "正在整理人物資料……",
            ["document.diagram.transmission.sending"] = "正在傳送組織圖資料封包……",
            ["document.diagram.transmission.success"] = "組織圖已登錄至 NIRIS 中央記錄伺服器。",
            ["document.feedback.insufficient_evidence"] = "目前的證據還不足以提交。",
            ["document.feedback.inaccurate_diagram_person"] = "似乎仍有人物資訊不正確。",
            ["document.empty.description"] = "新文件抵達後將顯示於此。",
            ["notification.title"] = "通知"
        };

    private static readonly IReadOnlyDictionary<string, string> MemoTexts =
        new Dictionary<string, string>
        {
            ["taetae_fit(1)"] = "taetae_fit(1)",
            ["taetae_fit(1)_Content"] = "【简体中文显示测试】\n第一份备忘录内容可以正常显示。",
            ["taetae_fit(2)"] = "taetae_fit(2)",
            ["taetae_fit(2)_Content"] = "【简体中文显示测试】\n第二份备忘录内容可以正常显示。",
            ["taetae_fit(3)"] = "taetae_fit(3)",
            ["taetae_fit(3)_Content"] = "【简体中文显示测试】\n第三份备忘录内容可以正常显示。",
            ["taetae_fit(4)"] = "taetae_fit(4)",
            ["taetae_fit(4)_Content"] = "【简体中文显示测试】\n第四份备忘录内容可以正常显示。"
        };
}
