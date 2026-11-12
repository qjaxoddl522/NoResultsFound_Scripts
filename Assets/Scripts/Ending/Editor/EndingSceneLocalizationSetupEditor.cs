using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;

public static class EndingSceneLocalizationSetupEditor
{
    public const string TableName = "EndingScene";
    public const string TableFolder = "Assets/Localization/Ending";

    private const string ChoiceTableName = "EndingChoiceUI";
    private const string ChoiceTableFolder = "Assets/Localization/EndingChoice";

    private const string SealReportPath =
        "Assets/Data/Ending/EndingSealReport.asset";
    private const string DisclosureReportPath =
        "Assets/Data/Ending/EndingDisclosureReport.asset";
    private const string SealEpiloguePath =
        "Assets/Data/Ending/EndingSealEpilogue.asset";
    private const string DisclosureEpiloguePath =
        "Assets/Data/Ending/EndingDisclosureEpilogue.asset";
    private const string FinaleConversationPath =
        "Assets/Data/Finale/FinaleConversation.asset";
    private const string EndCardPrefabPath =
        "Assets/Prefabs/Ending/EndingEpilogueEndCardScreen.prefab";
    private const string ThankYouPrefabPath =
        "Assets/Prefabs/Ending/EndingEpilogueThankYouScreen.prefab";
    private const string EndingPanelPrefabPath =
        "Assets/Prefabs/Legacy/Ending/EndingPanelCanvas.prefab";
    private const string EndingEssentialPrefabPath =
        "Assets/Ending/Controller/EndingEssential.prefab";
    private const string EpilogueV2MarkerKey =
        "ending.disclosure.epilogue.v2.centered.paragraph.3";

    [InitializeOnLoadMethod]
    private static void CreateMissingTableAfterReload()
    {
        EditorApplication.delayCall += () =>
        {
            StringTableCollection collection =
                LocalizationEditorSettings.GetStringTableCollection(TableName);
            StringTableCollection choiceCollection =
                LocalizationEditorSettings.GetStringTableCollection(ChoiceTableName);
            if (collection == null
                || collection.SharedData.GetEntry(EpilogueV2MarkerKey) == null
                || collection.GetTable("zh-Hans") == null
                || collection.GetTable("zh-Hant") == null
                || choiceCollection == null
                || choiceCollection.GetTable("zh-Hans") == null
                || choiceCollection.GetTable("zh-Hant") == null)
            {
                RebuildEndingSceneTable();
            }
        };
    }

    [MenuItem("Tools/Darkweb/Localization/Sync Ending Scene Table")]
    public static void RebuildEndingSceneTable()
    {
        try
        {
            StringTableCollection collection = EnsureCollection();
            var korean = new Dictionary<string, string>(StringComparer.Ordinal);
            var english = new Dictionary<string, string>(StringComparer.Ordinal);
            var japanese = new Dictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, string> simplifiedChinese = CreateSimplifiedChinese();
            Dictionary<string, string> traditionalChinese = CreateTraditionalChinese();

            AddReport(korean, english, "ending.seal.report", SealReportPath);
            AddReport(korean, english, "ending.disclosure.report", DisclosureReportPath);
            AddEpilogue(korean, english, japanese, "ending.seal.epilogue.v2", SealEpiloguePath);
            AddEpilogue(korean, english, japanese, "ending.disclosure.epilogue.v2", DisclosureEpiloguePath);
            AddOutro(korean, english, "ending.outro.end", EndCardPrefabPath);
            AddOutro(korean, english, "ending.outro.thanks", ThankYouPrefabPath);
            AddFinaleConversation(korean, english);

            korean["ending.progress"] = "당신은 진실의 {0}%까지 도달했습니다";
            english["ending.progress"] = "You reached {0}% of the truth.";
            korean["ending.simple.starved"] = "당신은 굶어 죽었습니다.";
            english["ending.simple.starved"] = "You starved.";
            korean["ending.simple.exhausted"] = "당신은 탈진해 쓰러졌습니다.";
            english["ending.simple.exhausted"] = "You collapsed from exhaustion.";

            ApplyTable(collection, "ko", korean, korean, overwriteExisting: true);
            ApplyTable(collection, "en", english, korean, overwriteExisting: true);
            ApplyTable(collection, "ja", japanese, english, overwriteExisting: false);
            OverwriteExistingLocalizedEntries(collection, "ja", japanese);
            ApplyTable(
                collection,
                "zh-Hans",
                simplifiedChinese,
                korean,
                overwriteExisting: true);
            ApplyTable(
                collection,
                "zh-Hant",
                traditionalChinese,
                korean,
                overwriteExisting: true);

            SyncEndingChoiceUiTables();

            BindLocalizedReferences(collection.SharedData.TableCollectionNameGuid);

            EditorUtility.SetDirty(collection.SharedData);
            AssetDatabase.SaveAssets();
            Debug.Log(
                $"[{nameof(EndingSceneLocalizationSetupEditor)}] Synced {TableName} "
                + $"with {korean.Count} entries.");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
    }

    private static StringTableCollection EnsureCollection()
    {
        StringTableCollection collection =
            LocalizationEditorSettings.GetStringTableCollection(TableName);
        if (collection != null)
            return collection;

        var locales = new List<Locale>();
        AddLocale(locales, "ko");
        AddLocale(locales, "en");
        AddLocale(locales, "ja");
        AddLocale(locales, "zh-Hans");
        AddLocale(locales, "zh-Hant");
        collection = LocalizationEditorSettings.CreateStringTableCollection(
            TableName,
            TableFolder,
            locales);
        if (collection == null)
            throw new InvalidOperationException($"Could not create {TableName} table collection.");

        return collection;
    }

    private static void SyncEndingChoiceUiTables()
    {
        StringTableCollection collection =
            LocalizationEditorSettings.GetStringTableCollection(ChoiceTableName);
        if (collection == null)
        {
            var locales = new List<Locale>();
            AddLocale(locales, "ko");
            AddLocale(locales, "en");
            AddLocale(locales, "ja");
            AddLocale(locales, "zh-Hans");
            AddLocale(locales, "zh-Hant");
            collection = LocalizationEditorSettings.CreateStringTableCollection(
                ChoiceTableName,
                ChoiceTableFolder,
                locales);
        }

        if (collection == null)
            throw new InvalidOperationException(
                $"Could not create {ChoiceTableName} table collection.");

        var simplified = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["choice_a"] = "默许",
            ["choice_b"] = "告发",
            ["result_a"] = "选择A的临时结果。",
            ["result_b"] = "选择B的临时结果。",
            ["confirm"] = "确认"
        };
        var traditional = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["choice_a"] = "默許",
            ["choice_b"] = "告發",
            ["result_a"] = "選擇A的暫時結果。",
            ["result_b"] = "選擇B的暫時結果。",
            ["confirm"] = "確認"
        };

        ApplyTable(collection, "zh-Hans", simplified, simplified, overwriteExisting: true);
        ApplyTable(collection, "zh-Hant", traditional, traditional, overwriteExisting: true);
        EditorUtility.SetDirty(collection.SharedData);
    }

    private static void AddLocale(List<Locale> locales, string localeCode)
    {
        Locale locale = LocalizationEditorSettings.GetLocale(localeCode);
        if (locale == null)
            throw new InvalidOperationException($"Locale '{localeCode}' is not registered.");

        locales.Add(locale);
    }

    private static Dictionary<string, string> CreateSimplifiedChinese()
    {
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["ending.disclosure.epilogue.slide.1.paragraph.1"] =
                "‘警方决定重查九腕章鱼教集体死亡事件’",
            ["ending.disclosure.epilogue.slide.1.paragraph.2"] =
                "‘九腕章鱼教死亡事件……已获得新的嫌疑人线索’",
            ["ending.disclosure.epilogue.slide.1.paragraph.3"] =
                "现在人们会知道，我曾把三个人送上实验台。",
            ["ending.disclosure.epilogue.slide.2.paragraph.1"] =
                "‘九腕章鱼教死亡事件嫌疑人确认为30多岁徐姓女性’",
            ["ending.disclosure.epilogue.slide.2.paragraph.2"] =
                "‘九腕章鱼教嫌疑人被传唤……涉嫌杀害3人’",
            ["ending.disclosure.epilogue.slide.3.paragraph.1"] =
                "‘九腕章鱼教发现性剥削证据……取得受害者证词，凶手为已故赵春生’",
            ["ending.disclosure.epilogue.slide.3.paragraph.2"] =
                "那天我并不在场，也不知道为什么所有人都死了。",
            ["ending.disclosure.epilogue.slide.3.paragraph.3"] =
                "没有人想要杀死227人。",
            ["ending.disclosure.epilogue.slide.3.paragraph.4"] =
                "所以他们每个人大概都相信自己不是杀人凶手。",
            ["ending.disclosure.epilogue.slide.4.paragraph.1"] =
                "但你没有允许他们用这个借口。",
            ["ending.disclosure.epilogue.slide.4.paragraph.2"] =
                "恭喜你。现在世人有了凶手的名字，案件也将再次变得简单。",

            ["ending.disclosure.epilogue.v2.centered.paragraph.1"] =
                "{playerName}，多亏了你，九腕章鱼教的一切真相都已揭晓。",
            ["ending.disclosure.epilogue.v2.centered.paragraph.2"] =
                "遗属们再也不会含冤了。",
            ["ending.disclosure.epilogue.v2.centered.paragraph.3"] =
                "感谢你的付出。",
            ["ending.disclosure.epilogue.v2.slide.1.paragraph.1"] =
                "‘警方决定重查九腕章鱼教集体死亡事件’",
            ["ending.disclosure.epilogue.v2.slide.1.paragraph.2"] =
                "‘九腕章鱼教死亡事件……已获得新的嫌疑人线索’",
            ["ending.disclosure.epilogue.v2.slide.2.paragraph.1"] =
                "‘九腕章鱼教死亡事件嫌疑人确认为30多岁徐姓女性’",
            ["ending.disclosure.epilogue.v2.slide.2.paragraph.2"] =
                "‘九腕章鱼教嫌疑人被传唤……涉嫌杀害3人’",
            ["ending.disclosure.epilogue.v2.slide.3.paragraph.1"] =
                "‘九腕章鱼教发现性剥削证据……取得受害者证词，凶手为已故赵春生’",
            ["ending.disclosure.epilogue.v2.slide.3.paragraph.2"] =
                "‘揭开九腕章鱼教事件真相的{playerName}获表彰……遗属称“谢谢”’",

            ["ending.disclosure.report.title"] = "案件记录对外移交书",
            ["ending.disclosure.report.body"] =
                "<b>移交决定</b>\n\n" +
                "将国家宗教档案研究院保管的九腕章鱼教集体死亡事件全部调查记录移交外部调查机构，并请求正式重启调查。将原有的集体溺亡结论列为重新审查对象。\n\n" +
                "<b>移交范围</b>\n\n" +
                "移交资料包括贝卢内玛·沃拉克斯混入墨酒的经过、教团的寄生虫研究、对容纳音的滥用，以及针对3名后续治疗对象的人体实验记录。向遗属通报调查结果，并请求将这三人从失踪者重新归类为受害者。\n\n" +
                "<b>受害记录的公开</b>\n\n" +
                "为保留事件的因果关系，一并移交徐宁曾是利用容纳音实施的性暴力受害者这一记录，以及贝卢内玛·沃拉克斯的制作记录。若记录被片面公开，徐宁可能会被误认为策划227人死亡的人物。\n\n" +
                "<b>合同处理</b>\n\n" +
                "本次移交记为未经研究院批准擅自带出非公开记录。解除合同人员的委任，并开始调查记录外泄的经过。",
            ["ending.disclosure.report.transmission.title"] = "记录对外移交",
            ["ending.disclosure.report.transmission.stage.1"] = "正在确认文档分类……",
            ["ending.disclosure.report.transmission.stage.2"] = "正在检查记录格式……",
            ["ending.disclosure.report.transmission.stage.3"] = "正在将处置数据转换为数据包……",
            ["ending.disclosure.report.transmission.stage.4"] = "正在连接远程记录服务器……",
            ["ending.disclosure.report.transmission.stage.5"] = "正在传输记录……",
            ["ending.disclosure.report.transmission.stage.6"] = "正在等待服务器响应……",
            ["ending.disclosure.report.transmission.complete"] = "对外移交已完成。",

            ["ending.outro.end"] = "完",
            ["ending.outro.thanks"] = "感谢游玩。",
            ["ending.progress"] = "你已抵达真相的{0}%",

            ["ending.seal.epilogue.slide.1.paragraph.1"] =
                "真相消失了，只剩下谎言。",
            ["ending.seal.epilogue.slide.1.paragraph.2"] =
                "死者的怨念与遗属的怨恨",
            ["ending.seal.epilogue.slide.1.paragraph.3"] =
                "如今已无处可达。",
            ["ending.seal.epilogue.slide.2.paragraph.1"] =
                "案件再次被掩埋，",
            ["ending.seal.epilogue.slide.2.paragraph.2"] =
                "她的名字，以及那一天的真相，都将从记录中消失。",
            ["ending.seal.epilogue.slide.3.paragraph.1"] =
                "然而，一束微光照进了一个人的生命。",
            ["ending.seal.epilogue.slide.3.paragraph.2"] =
                "曾有人理解她。",
            ["ending.seal.epilogue.slide.3.paragraph.3"] =
                "曾有人帮助她。",
            ["ending.seal.epilogue.slide.4.paragraph.1"] =
                "这一个微小的事实",
            ["ending.seal.epilogue.slide.4.paragraph.2"] =
                "或许成了她继续活下去的理由。",
            ["ending.seal.epilogue.slide.4.paragraph.3"] =
                "因为有时，人活着所依靠的并非真相，而是希望……",
            ["ending.seal.epilogue.slide.4.paragraph.4"] =
                "活着所依靠的并非真相，而是希望……",

            ["ending.seal.epilogue.v2.centered.paragraph.1"] =
                "曾有人理解她。",
            ["ending.seal.epilogue.v2.centered.paragraph.2"] =
                "曾有人向她伸出援手。",
            ["ending.seal.epilogue.v2.centered.paragraph.3"] =
                "这一个微小的事实",
            ["ending.seal.epilogue.v2.centered.paragraph.4"] =
                "或许成了她继续活下去的理由。",
            ["ending.seal.epilogue.v2.centered.paragraph.5"] =
                "有时，人活着所依靠的并非真相，而是希望。",
            ["ending.seal.epilogue.v2.slide.1.paragraph.1"] =
                "真相消失了，只剩下谎言。",
            ["ending.seal.epilogue.v2.slide.1.paragraph.2"] =
                "死者的怨念与遗属的怨恨——",
            ["ending.seal.epilogue.v2.slide.1.paragraph.3"] =
                "如今已无处可达。",
            ["ending.seal.epilogue.v2.slide.2.paragraph.1"] =
                "案件再次被掩埋，",
            ["ending.seal.epilogue.v2.slide.2.paragraph.2"] =
                "她的名字，以及那一天的真相，都将从记录中消失。",
            ["ending.seal.epilogue.v2.slide.2.paragraph.3"] =
                "然而，一束微光已经照进了一个人的生命。",

            ["ending.seal.report.title"] = "案件记录封存处分书",
            ["ending.seal.report.body"] =
                "<b>处置决定</b>\n\n" +
                "国家宗教档案研究院将九腕章鱼教集体死亡事件相关的全部调查记录指定为非公开保存资料。相关记录移交至深海库，不向外部机构及媒体提供。\n\n" +
                "<b>保护对象</b>\n\n" +
                "封存徐宁遭受容纳音侵害的记录及其目前下落、3名后续治疗对象的人体实验记录，以及贝卢内玛·沃拉克斯的制作方法与声音反应资料。仅向徐宁有限告知记录已被封存一事。\n\n" +
                "<b>维持官方记录</b>\n\n" +
                "以证据不足为由驳回遗属的重查请求。不公开由金磊、宋志明、郑晓燕相连的原料外运及调包经过，227名死者仍依照原有记录列为意外死亡。\n\n" +
                "<b>合同处理</b>\n\n" +
                "维持合同人员的记录查阅权限及整理、著录工作。",
            ["ending.seal.report.transmission.title"] = "记录封存传输",
            ["ending.seal.report.transmission.stage.1"] = "正在确认文档分类……",
            ["ending.seal.report.transmission.stage.2"] = "正在检查记录格式……",
            ["ending.seal.report.transmission.stage.3"] = "正在将处置数据转换为数据包……",
            ["ending.seal.report.transmission.stage.4"] = "正在连接远程记录服务器……",
            ["ending.seal.report.transmission.stage.5"] = "正在传输记录……",
            ["ending.seal.report.transmission.stage.6"] = "正在等待服务器响应……",
            ["ending.seal.report.transmission.complete"] = "封存处理已完成。",

            ["ending.simple.starved"] = "你因饥饿而死。",
            ["ending.simple.exhausted"] = "你因精疲力竭而倒下。",

            ["finale.dialogue.01"] = "醒了啊。",
            ["finale.dialogue.02"] = "你……",
            ["finale.dialogue.03"] = "说点什么吧。",
            ["finale.dialogue.05"] = "嗯。我在听。",
            ["finale.dialogue.06"] = "继续说。",
            ["finale.dialogue.07"] = "已经够了。",
            ["finale.dialogue.08"] = "你说什么？",
            ["finale.dialogue.09"] = "……",
            ["finale.dialogue.10"] = "现在说对不起已经没用了。",
            ["finale.dialogue.11"] = "这会永远重复下去。"
        };
    }

    private static Dictionary<string, string> CreateTraditionalChinese()
    {
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["ending.disclosure.epilogue.slide.1.paragraph.1"] =
                "『警方決定重查九腕章魚教集體死亡事件』",
            ["ending.disclosure.epilogue.slide.1.paragraph.2"] =
                "『九腕章魚教死亡事件……已取得新的嫌疑人線索』",
            ["ending.disclosure.epilogue.slide.1.paragraph.3"] =
                "現在人們會知道，我曾把三個人送上實驗臺。",
            ["ending.disclosure.epilogue.slide.2.paragraph.1"] =
                "『九腕章魚教死亡事件嫌疑人確認為30多歲徐姓女性』",
            ["ending.disclosure.epilogue.slide.2.paragraph.2"] =
                "『九腕章魚教嫌疑人遭傳喚……涉嫌殺害3人』",
            ["ending.disclosure.epilogue.slide.3.paragraph.1"] =
                "『九腕章魚教發現性剝削證據……取得受害者證詞，兇手為已故趙春生』",
            ["ending.disclosure.epilogue.slide.3.paragraph.2"] =
                "那天我並不在場，也不知道為什麼所有人都死了。",
            ["ending.disclosure.epilogue.slide.3.paragraph.3"] =
                "沒有人想要殺死227人。",
            ["ending.disclosure.epilogue.slide.3.paragraph.4"] =
                "所以他們每個人大概都相信自己不是殺人兇手。",
            ["ending.disclosure.epilogue.slide.4.paragraph.1"] =
                "但你沒有允許他們用這個藉口。",
            ["ending.disclosure.epilogue.slide.4.paragraph.2"] =
                "恭喜你。現在世人有了兇手的名字，案件也將再次變得簡單。",

            ["ending.disclosure.epilogue.v2.centered.paragraph.1"] =
                "{playerName}，多虧了你，九腕章魚教的一切真相都已揭曉。",
            ["ending.disclosure.epilogue.v2.centered.paragraph.2"] =
                "罹難者家屬們再也不會蒙受冤屈了。",
            ["ending.disclosure.epilogue.v2.centered.paragraph.3"] =
                "感謝你的付出。",
            ["ending.disclosure.epilogue.v2.slide.1.paragraph.1"] =
                "『警方決定重查九腕章魚教集體死亡事件』",
            ["ending.disclosure.epilogue.v2.slide.1.paragraph.2"] =
                "『九腕章魚教死亡事件……已取得新的嫌疑人線索』",
            ["ending.disclosure.epilogue.v2.slide.2.paragraph.1"] =
                "『九腕章魚教死亡事件嫌疑人確認為30多歲徐姓女性』",
            ["ending.disclosure.epilogue.v2.slide.2.paragraph.2"] =
                "『九腕章魚教嫌疑人遭傳喚……涉嫌殺害3人』",
            ["ending.disclosure.epilogue.v2.slide.3.paragraph.1"] =
                "『九腕章魚教發現性剝削證據……取得受害者證詞，兇手為已故趙春生』",
            ["ending.disclosure.epilogue.v2.slide.3.paragraph.2"] =
                "『揭開九腕章魚教事件真相的{playerName}獲表揚……罹難者家屬表示「謝謝」』",

            ["ending.disclosure.report.title"] = "案件記錄對外移交書",
            ["ending.disclosure.report.body"] =
                "<b>移交決定</b>\n\n" +
                "將國家宗教檔案研究院保管的九腕章魚教集體死亡事件全部調查記錄移交外部調查機構，並請求正式重啟調查。將原有的集體溺斃結論列為重新審查對象。\n\n" +
                "<b>移交範圍</b>\n\n" +
                "移交資料包括貝盧內瑪·沃拉克斯混入墨酒的經過、教團的寄生蟲研究、對容納音的濫用，以及針對3名後續治療對象的人體實驗記錄。向罹難者家屬通報調查結果，並請求將這三人從失蹤者重新歸類為受害者。\n\n" +
                "<b>受害記錄的公開</b>\n\n" +
                "為保留事件的因果關係，一併移交徐寧曾是利用容納音實施的性暴力受害者這一記錄，以及貝盧內瑪·沃拉克斯的製作記錄。若記錄被片面公開，徐寧可能會被誤認為策劃227人死亡的人物。\n\n" +
                "<b>合約處理</b>\n\n" +
                "本次移交記為未經研究院批准擅自攜出非公開記錄。解除合約人員的委任，並開始調查記錄外洩的經過。",
            ["ending.disclosure.report.transmission.title"] = "記錄對外移交",
            ["ending.disclosure.report.transmission.stage.1"] = "正在確認文件分類……",
            ["ending.disclosure.report.transmission.stage.2"] = "正在檢查記錄格式……",
            ["ending.disclosure.report.transmission.stage.3"] = "正在將處置資料轉換為資料封包……",
            ["ending.disclosure.report.transmission.stage.4"] = "正在連線至遠端記錄伺服器……",
            ["ending.disclosure.report.transmission.stage.5"] = "正在傳輸記錄……",
            ["ending.disclosure.report.transmission.stage.6"] = "正在等待伺服器回應……",
            ["ending.disclosure.report.transmission.complete"] = "對外移交已完成。",

            ["ending.outro.end"] = "完",
            ["ending.outro.thanks"] = "感謝遊玩。",
            ["ending.progress"] = "你已抵達真相的{0}%",

            ["ending.seal.epilogue.slide.1.paragraph.1"] =
                "真相消失了，只剩下謊言。",
            ["ending.seal.epilogue.slide.1.paragraph.2"] =
                "死者的怨念與罹難者家屬的怨恨",
            ["ending.seal.epilogue.slide.1.paragraph.3"] =
                "如今已無處可達。",
            ["ending.seal.epilogue.slide.2.paragraph.1"] =
                "案件再次被掩埋，",
            ["ending.seal.epilogue.slide.2.paragraph.2"] =
                "她的名字，以及那一天的真相，都將從記錄中消失。",
            ["ending.seal.epilogue.slide.3.paragraph.1"] =
                "然而，一束微光照進了一個人的生命。",
            ["ending.seal.epilogue.slide.3.paragraph.2"] =
                "曾有人理解她。",
            ["ending.seal.epilogue.slide.3.paragraph.3"] =
                "曾有人幫助她。",
            ["ending.seal.epilogue.slide.4.paragraph.1"] =
                "這一個微小的事實",
            ["ending.seal.epilogue.slide.4.paragraph.2"] =
                "或許成了她繼續活下去的理由。",
            ["ending.seal.epilogue.slide.4.paragraph.3"] =
                "因為有時，人活著所依靠的並非真相，而是希望……",
            ["ending.seal.epilogue.slide.4.paragraph.4"] =
                "活著所依靠的並非真相，而是希望……",

            ["ending.seal.epilogue.v2.centered.paragraph.1"] =
                "曾有人理解她。",
            ["ending.seal.epilogue.v2.centered.paragraph.2"] =
                "曾有人向她伸出援手。",
            ["ending.seal.epilogue.v2.centered.paragraph.3"] =
                "這一個微小的事實",
            ["ending.seal.epilogue.v2.centered.paragraph.4"] =
                "或許成了她繼續活下去的理由。",
            ["ending.seal.epilogue.v2.centered.paragraph.5"] =
                "有時，人活著所依靠的並非真相，而是希望。",
            ["ending.seal.epilogue.v2.slide.1.paragraph.1"] =
                "真相消失了，只剩下謊言。",
            ["ending.seal.epilogue.v2.slide.1.paragraph.2"] =
                "死者的怨念與罹難者家屬的怨恨——",
            ["ending.seal.epilogue.v2.slide.1.paragraph.3"] =
                "如今已無處可達。",
            ["ending.seal.epilogue.v2.slide.2.paragraph.1"] =
                "案件再次被掩埋，",
            ["ending.seal.epilogue.v2.slide.2.paragraph.2"] =
                "她的名字，以及那一天的真相，都將從記錄中消失。",
            ["ending.seal.epilogue.v2.slide.2.paragraph.3"] =
                "然而，一束微光已經照進了一個人的生命。",

            ["ending.seal.report.title"] = "案件記錄封存處分書",
            ["ending.seal.report.body"] =
                "<b>處置決定</b>\n\n" +
                "國家宗教檔案研究院將九腕章魚教集體死亡事件相關的全部調查記錄指定為非公開保存資料。相關記錄移交至深海庫，不向外部機構及媒體提供。\n\n" +
                "<b>保護對象</b>\n\n" +
                "封存徐寧遭受容納音侵害的記錄及其目前下落、3名後續治療對象的人體實驗記錄，以及貝盧內瑪·沃拉克斯的製作方法與聲音反應資料。僅向徐寧有限告知記錄已被封存一事。\n\n" +
                "<b>維持官方記錄</b>\n\n" +
                "以證據不足為由駁回罹難者家屬的重查請求。不公開由金磊、宋志明、鄭曉燕相連的原料外運及調包經過，227名死者仍依照原有記錄列為意外死亡。\n\n" +
                "<b>合約處理</b>\n\n" +
                "維持合約人員的記錄查閱權限及整理、著錄工作。",
            ["ending.seal.report.transmission.title"] = "記錄封存傳輸",
            ["ending.seal.report.transmission.stage.1"] = "正在確認文件分類……",
            ["ending.seal.report.transmission.stage.2"] = "正在檢查記錄格式……",
            ["ending.seal.report.transmission.stage.3"] = "正在將處置資料轉換為資料封包……",
            ["ending.seal.report.transmission.stage.4"] = "正在連線至遠端記錄伺服器……",
            ["ending.seal.report.transmission.stage.5"] = "正在傳輸記錄……",
            ["ending.seal.report.transmission.stage.6"] = "正在等待伺服器回應……",
            ["ending.seal.report.transmission.complete"] = "封存處理已完成。",

            ["ending.simple.starved"] = "你因飢餓而死。",
            ["ending.simple.exhausted"] = "你因精疲力竭而倒下。",

            ["finale.dialogue.01"] = "醒了啊。",
            ["finale.dialogue.02"] = "你……",
            ["finale.dialogue.03"] = "說點什麼吧。",
            ["finale.dialogue.05"] = "嗯。我在聽。",
            ["finale.dialogue.06"] = "繼續說。",
            ["finale.dialogue.07"] = "已經夠了。",
            ["finale.dialogue.08"] = "你說什麼？",
            ["finale.dialogue.09"] = "……",
            ["finale.dialogue.10"] = "現在說對不起已經沒用了。",
            ["finale.dialogue.11"] = "這會永遠重複下去。"
        };
    }

    private static void AddReport(
        IDictionary<string, string> korean,
        IDictionary<string, string> english,
        string prefix,
        string assetPath)
    {
        EndingChoiceReportDataSO report =
            AssetDatabase.LoadAssetAtPath<EndingChoiceReportDataSO>(assetPath);
        if (report == null)
            throw new InvalidOperationException($"Ending report is missing: {assetPath}");

        AddDocument(korean, prefix, report.Korean);
        AddDocument(english, prefix, report.English);
    }

    private static void AddDocument(
        IDictionary<string, string> values,
        string prefix,
        EndingChoiceReportDataSO.LocalizedDocument document)
    {
        if (document == null)
            return;

        values[prefix + ".title"] = document.LegacyTitle;
        values[prefix + ".body"] = document.LegacyBody;
        values[prefix + ".transmission.title"] = document.LegacyTransmissionTitle;
        for (int i = 0; i < document.LegacyTransmissionStages.Count; i++)
        {
            values[$"{prefix}.transmission.stage.{i + 1}"] =
                document.LegacyTransmissionStages[i] ?? string.Empty;
        }

        values[prefix + ".transmission.complete"] = document.LegacyCompletionMessage;
    }

    private static void AddEpilogue(
        IDictionary<string, string> korean,
        IDictionary<string, string> english,
        IDictionary<string, string> japanese,
        string prefix,
        string assetPath)
    {
        EndingEpilogueSequenceSO sequence =
            AssetDatabase.LoadAssetAtPath<EndingEpilogueSequenceSO>(assetPath);
        if (sequence == null)
            throw new InvalidOperationException($"Ending epilogue is missing: {assetPath}");

        for (int slideIndex = 0; slideIndex < sequence.Slides.Count; slideIndex++)
        {
            EndingEpilogueSlide slide = sequence.Slides[slideIndex];
            if (slide?.Paragraphs == null)
                continue;

            for (int paragraphIndex = 0;
                 paragraphIndex < slide.Paragraphs.Count;
                 paragraphIndex++)
            {
                EndingEpilogueParagraph paragraph = slide.Paragraphs[paragraphIndex];
                if (paragraph == null)
                    continue;

                string key = $"{prefix}.slide.{slideIndex + 1}.paragraph.{paragraphIndex + 1}";
                korean[key] = paragraph.Korean;
                english[key] = paragraph.English;
                japanese[key] = paragraph.Japanese;
            }
        }

        for (int paragraphIndex = 0;
             paragraphIndex < sequence.CenteredParagraphs.Count;
             paragraphIndex++)
        {
            EndingEpilogueParagraph paragraph =
                sequence.CenteredParagraphs[paragraphIndex];
            if (paragraph == null)
                continue;

            string key = $"{prefix}.centered.paragraph.{paragraphIndex + 1}";
            korean[key] = paragraph.Korean;
            english[key] = paragraph.English;
            japanese[key] = paragraph.Japanese;
        }
    }

    private static void AddOutro(
        IDictionary<string, string> korean,
        IDictionary<string, string> english,
        string key,
        string prefabPath)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        EndingEpilogueOutroScreen screen =
            prefab != null ? prefab.GetComponent<EndingEpilogueOutroScreen>() : null;
        if (screen == null)
            throw new InvalidOperationException($"Ending outro screen is missing: {prefabPath}");

        korean[key] = screen.Editor_LegacyKoreanText;
        english[key] = screen.Editor_LegacyEnglishText;
    }

    private static void AddFinaleConversation(
        IDictionary<string, string> korean,
        IDictionary<string, string> english)
    {
        FinaleConversationSO conversation =
            AssetDatabase.LoadAssetAtPath<FinaleConversationSO>(FinaleConversationPath);
        if (conversation?.DialogueEntries == null)
            return;

        for (int i = 0; i < conversation.DialogueEntries.Count; i++)
        {
            FinaleDialogueEntry entry = conversation.DialogueEntries[i];
            string text = entry?.Line?.FallbackKorean ?? string.Empty;
            if (string.IsNullOrWhiteSpace(text))
                continue;

            string key = $"finale.dialogue.{i + 1:00}";
            korean[key] = text;
            english[key] = string.Empty;
        }
    }

    private static void ApplyTable(
        StringTableCollection collection,
        string localeCode,
        IReadOnlyDictionary<string, string> primary,
        IReadOnlyDictionary<string, string> fallback,
        bool overwriteExisting)
    {
        StringTable table = collection.GetTable(localeCode) as StringTable;
        if (table == null)
            table = collection.AddNewTable(new LocaleIdentifier(localeCode)) as StringTable;
        if (table == null)
            throw new InvalidOperationException($"Could not create {localeCode} {TableName} table.");

        var keys = new HashSet<string>(fallback.Keys, StringComparer.Ordinal);
        keys.UnionWith(primary.Keys);
        foreach (string key in keys)
        {
            primary.TryGetValue(key, out string localized);
            fallback.TryGetValue(key, out string fallbackValue);
            string value = !string.IsNullOrWhiteSpace(localized)
                ? localized
                : fallbackValue ?? string.Empty;
            StringTableEntry tableEntry = table.GetEntry(key);
            if (tableEntry == null)
                table.AddEntry(key, value);
            else if (overwriteExisting)
                tableEntry.Value = value;
        }

        EditorUtility.SetDirty(table);
    }

    private static void OverwriteExistingLocalizedEntries(
        StringTableCollection collection,
        string localeCode,
        IReadOnlyDictionary<string, string> localizedValues)
    {
        StringTable table = collection.GetTable(localeCode) as StringTable;
        if (table == null)
            return;

        foreach (KeyValuePair<string, string> pair in localizedValues)
        {
            if (string.IsNullOrWhiteSpace(pair.Value))
                continue;

            StringTableEntry entry = table.GetEntry(pair.Key);
            if (entry != null)
                entry.Value = pair.Value;
        }

        EditorUtility.SetDirty(table);
    }

    private static void BindLocalizedReferences(Guid tableGuid)
    {
        BindReport(tableGuid, "ending.seal.report", SealReportPath);
        BindReport(tableGuid, "ending.disclosure.report", DisclosureReportPath);
        BindEpilogue(tableGuid, "ending.seal.epilogue.v2", SealEpiloguePath);
        BindEpilogue(tableGuid, "ending.disclosure.epilogue.v2", DisclosureEpiloguePath);
        BindOutro(tableGuid, "ending.outro.end", EndCardPrefabPath);
        BindOutro(tableGuid, "ending.outro.thanks", ThankYouPrefabPath);
        BindFinaleConversation(tableGuid);
        BindEndingPanel(tableGuid);
        BindSimpleEndings(tableGuid);
    }

    private static void BindReport(Guid tableGuid, string prefix, string assetPath)
    {
        EndingChoiceReportDataSO report =
            AssetDatabase.LoadAssetAtPath<EndingChoiceReportDataSO>(assetPath);
        if (report == null)
            return;

        report.Editor_ConfigureLocalization(tableGuid, prefix);
        EditorUtility.SetDirty(report);
    }

    private static void BindEpilogue(Guid tableGuid, string prefix, string assetPath)
    {
        EndingEpilogueSequenceSO sequence =
            AssetDatabase.LoadAssetAtPath<EndingEpilogueSequenceSO>(assetPath);
        if (sequence == null)
            return;

        sequence.Editor_ConfigureLocalization(tableGuid, prefix);
        EditorUtility.SetDirty(sequence);
    }

    private static void BindOutro(Guid tableGuid, string key, string prefabPath)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        EndingEpilogueOutroScreen screen =
            prefab != null ? prefab.GetComponent<EndingEpilogueOutroScreen>() : null;
        if (screen == null)
            return;

        screen.Editor_ConfigureLocalization(tableGuid, key);
        EditorUtility.SetDirty(screen);
        EditorUtility.SetDirty(prefab);
    }

    private static void BindFinaleConversation(Guid tableGuid)
    {
        FinaleConversationSO conversation =
            AssetDatabase.LoadAssetAtPath<FinaleConversationSO>(FinaleConversationPath);
        if (conversation?.DialogueEntries == null)
            return;

        for (int i = 0; i < conversation.DialogueEntries.Count; i++)
        {
            FinaleDialogueEntry entry = conversation.DialogueEntries[i];
            if (entry?.Line == null || string.IsNullOrWhiteSpace(entry.Line.FallbackKorean))
                continue;

            entry.Line.Editor_ConfigureLocalization(tableGuid, $"finale.dialogue.{i + 1:00}");
        }

        EditorUtility.SetDirty(conversation);
    }

    private static void BindEndingPanel(Guid tableGuid)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EndingPanelPrefabPath);
        EndingPanelController panel =
            prefab != null ? prefab.GetComponent<EndingPanelController>() : null;
        if (panel == null)
            return;

        panel.Editor_ConfigureLocalization(tableGuid, "ending.progress");
        EditorUtility.SetDirty(panel);
        EditorUtility.SetDirty(prefab);
    }

    private static void BindSimpleEndings(Guid tableGuid)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EndingEssentialPrefabPath);
        if (prefab == null)
            return;

        SimpleTextEndingSequenceController[] endings =
            prefab.GetComponentsInChildren<SimpleTextEndingSequenceController>(true);
        for (int i = 0; i < endings.Length; i++)
        {
            SimpleTextEndingSequenceController ending = endings[i];
            string legacy = ending.Editor_LegacyEndingMessage;
            string key = legacy.IndexOf("starved", StringComparison.OrdinalIgnoreCase) >= 0
                ? "ending.simple.starved"
                : "ending.simple.exhausted";
            ending.Editor_ConfigureLocalization(tableGuid, key);
            EditorUtility.SetDirty(ending);
        }

        EditorUtility.SetDirty(prefab);
    }
}
