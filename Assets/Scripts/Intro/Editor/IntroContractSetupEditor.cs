#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class IntroContractSetupEditor
{
    private const string IntroPrefabFolder = "Assets/Prefabs/Intro";
    private const string IntroPrefabPath =
        IntroPrefabFolder + "/IntroContractWindow.prefab";
    private const string IntroScenePath =
        "Assets/Scenes/IntroSignatureScene.unity";
    private const string LocalizationFolder = "Assets/Localization/Intro";
    private const string LocalizationTableName = "IntroContract";
    private const string LogoSourcePath =
        "Assets/Sprites/Gameplay/NIRALogo.png";
    private const string LogoDerivedPath =
        "Assets/Sprites/Gameplay/NIRALogo_Seal.png";

    private static readonly Color PaperColor =
        new Color32(244, 242, 234, 255);
    private static readonly Color InkColor =
        new Color32(43, 45, 48, 255);
    private static readonly Color MutedInkColor =
        new Color32(83, 87, 91, 255);
    private static readonly Color NavyColor =
        new Color32(19, 55, 89, 255);
    private static readonly Color TealColor =
        new Color32(20, 137, 145, 255);
    private static readonly Color ErrorColor =
        new Color32(157, 38, 49, 255);

    private static readonly Vector2 NameLabelPosition = new Vector2(-141.4f, -145f);
    private static readonly Vector2 NameInputPosition = new Vector2(97.5f, -145f);

    private static readonly Dictionary<string, string> KoreanStrings =
        new Dictionary<string, string>
        {
            { "intro.institute_name", "국립종교기록연구원" },
            { "intro.institute_acronym", "NIRA" },
            { "intro.page1.collection", string.Empty },
            { "intro.page1.title", "아홉개의 문어다리교\n기록물 정리·기술 업무 위촉계약서" },
            { "intro.page1.body", string.Empty },
            { "intro.page2.collection", string.Empty },
            { "intro.page2.title", "위촉 목적 및 업무 대상" },
            {
                "intro.page2.body",
                "국립종교기록연구원은 아홉개의 문어다리교와 관련된 기록물을 장기간 보존하고 체계적으로 관리하기 위해 기록물 정리·기술 담당자를 위촉한다.\n\n\n" +
                "가. 위촉 직무: 기록물 정리·기술 담당자\n\n" +
                "나. 대상 기록: 아홉개의 문어다리교 관련 기록물\n\n" +
                "다. 기록 유형: 교단 내부 문서, 연구 자료, 온라인 커뮤니티 기록, 이미지·음향 자료 및 기타 이관된 기록물\n\n" +
                "라. 업무 환경: 연구원이 제공하는 전용 디지털 기록 단말\n\n\n\n" +
                "계약자는 연구원이 허용한 범위 안에서만 지정된 기록물을 열람하고 취급하여야 한다."
            },
            { "intro.page3.collection", string.Empty },
            { "intro.page3.title", "업무 수행 및 보안 준수 사항" },
            {
                "intro.page3.body",
                "1. 지정 기록물의 배열·기술 및 색인을 작성한다.\n\n" +
                "2. 디지털 기록 데이터베이스를 검색하고 문서에 등장하는 키워드·인물·사건을 자료 간 교차검증한다.\n\n" +
                "3. 확인된 사실과 추정을 구분하고 조사 결과를 연구원이 지정한 보고서 형식으로 제출한다.\n\n" +
                "4. 업무 중 확인한 개인정보 및 비공개 정보를 외부에 공개하지 않는다.\n\n" +
                "5. 원본 기록물을 무단 반출·복제·변조·훼손하거나 접근 권한을 타인과 공유하지 않는다.\n\n" +
                "6. 기록의 누락·오류 또는 훼손이 확인된 경우 즉시 연구원에 보고한다.\n\n" +
                "※ 기록 정리에는 <b>최소 처리 원칙</b>을 적용한다. 자료를 이용하는 데 필요한 최소한의 정리만 수행하고, 과도한 분류나 수정을 피한다."
            },
            { "intro.page4.collection", string.Empty },
            { "intro.page4.title", "계약 확인 및 전자서명" },
            {
                "intro.page4.body",
                "본인은 본 계약서에 기재된 위촉 목적, 업무 범위 및 보안 준수 사항을 모두 확인하였다.\n\n" +
                "본인은 지정 컬렉션을 성실히 정리·기술하고, 기록을 통해 확인한 사실에 근거하여 조사 보고서를 작성할 것에 동의한다. 또한 연구원의 승인 없이 기록물 또는 업무 중 취득한 정보를 외부에 공개하거나 이용하지 않는다.\n\n" +
                "아래 성명 입력은 본 계약에 대한 전자서명과 동일한 효력을 가지며, ‘서명 및 제출’을 선택하는 즉시 위촉 조건에 동의한 것으로 본다."
            },
            { "intro.name_label", "계약자 성명" },
            { "intro.name_placeholder", "이름을 입력하십시오" },
            { "intro.sign_submit", "서명 및 제출" },
            { "intro.name_required", "계약자 성명을 입력해 주십시오." },
            {
                "intro.name_invalid",
                "이름은 1~16자로 입력하고 <, > 및 줄바꿈은 사용할 수 없습니다."
            },
            { "intro.save_failed", "저장에 실패했습니다. 다시 제출해 주십시오." },
            { "intro.continue_failed", "게임을 시작할 수 없습니다. 다시 제출해 주십시오." }
        };

    private static readonly Dictionary<string, string> EnglishStrings =
        new Dictionary<string, string>
        {
            { "intro.institute_name", "National Institute of Religious Archives" },
            { "intro.institute_acronym", "NIRA" },
            {
                "intro.page1.collection",
                string.Empty
            },
            {
                "intro.page1.title",
                "NineTentaclism\nRecords Arrangement and Description Appointment Agreement"
            },
            { "intro.page1.body", string.Empty },
            { "intro.page2.collection", string.Empty },
            { "intro.page2.title", "Purpose of Appointment and Assigned Records" },
            {
                "intro.page2.body",
                "The National Institute of Religious Archives appoints a records arrangement and description officer to preserve and systematically manage records related to NineTentaclism.\n\n\n" +
                "a. Position: Records Arrangement and Description Officer\n\n" +
                "b. Assigned Records: Records related to NineTentaclism\n\n" +
                "c. Record Types: Internal documents, research materials, online community records, images, audio, and other transferred records\n\n" +
                "d. Work Environment: A dedicated digital records terminal provided by NIRA\n\n\n\n" +
                "The contractor shall access and handle designated records only within the authority granted by NIRA."
            },
            { "intro.page3.collection", string.Empty },
            { "intro.page3.title", "Work Procedures and Security Requirements" },
            {
                "intro.page3.body",
                "1. Arrange, describe, and index the designated records.\n\n" +
                "2. Search the digital records database and cross-reference keywords, people, and events found in documents against other materials.\n\n" +
                "3. Separate verified facts from assumptions and submit findings in the report format specified by NIRA.\n\n" +
                "4. Do not disclose personal or restricted information discovered during the work.\n\n" +
                "5. Do not remove, copy, alter, damage, or share access to original records without authorization.\n\n" +
                "6. Report missing, incorrect, or damaged records to NIRA immediately.\n\n" +
                "※ Apply the <b>minimal processing principle</b> when organizing records. Perform only the organization necessary to make the materials usable, and avoid excessive classification or alteration."
            },
            { "intro.page4.collection", string.Empty },
            { "intro.page4.title", "Acknowledgement and Electronic Signature" },
            {
                "intro.page4.body",
                "I acknowledge the purpose of this appointment, the assigned scope of work, and all security requirements stated in this agreement.\n\n" +
                "I agree to arrange and describe the assigned collection faithfully and to prepare investigation reports based only on facts verified through the records. I shall not disclose or use any record or information obtained during the work without authorization from NIRA.\n\n" +
                "Entering my name below constitutes my electronic signature. Selecting “Sign and Submit” confirms my acceptance of these terms."
            },
            { "intro.name_label", "Contractor Name" },
            { "intro.name_placeholder", "Enter your name" },
            { "intro.sign_submit", "Sign and Submit" },
            { "intro.name_required", "Enter the contractor's name." },
            {
                "intro.name_invalid",
                "Enter 1–16 characters. Line breaks, <, and > are not allowed."
            },
            { "intro.save_failed", "The save failed. Please submit again." },
            { "intro.continue_failed", "The game could not be started. Please submit again." }
        };

    private static readonly Dictionary<string, string> SimplifiedChineseStrings =
        new Dictionary<string, string>
        {
            { "intro.window_title", "合同" },
            { "intro.document_title", "档案整理与著录业务委托合同" },
            {
                "intro.contract_body",
                "国家宗教档案研究院委托下列受托人整理并著录九腕章鱼教档案。\n\n" +
                "受托人应对指定档案进行排序、著录并编制索引，不得泄露工作中获知的个人信息或非公开信息。\n\n" +
                "未经授权，受托人不得带出、复制、篡改或损毁原始档案，并应按研究院规定的报告格式提交调查结果。\n\n" +
                "本人已阅读并同意上述条款。"
            },
            { "intro.name_label", "受托人姓名" },
            { "intro.name_placeholder", "请输入姓名" },
            { "intro.submit", "提交" },
            { "intro.name_required", "请输入受托人姓名。" },
            { "intro.name_invalid", "姓名须为1至16个字符，且不得使用换行、< 或 >。" },
            { "intro.save_failed", "保存失败，请重新提交。" },
            { "intro.continue_failed", "无法启动游戏，请重新提交。" },
            { "intro.institute_name", "国家宗教档案研究院" },
            { "intro.institute_acronym", "NIRA" },
            { "intro.page1.collection", string.Empty },
            { "intro.page1.title", "九腕章鱼教\n档案整理与著录业务委托合同" },
            { "intro.page1.body", string.Empty },
            { "intro.page2.collection", string.Empty },
            { "intro.page2.title", "委托目的与工作对象" },
            {
                "intro.page2.body",
                "国家宗教档案研究院为长期保存并系统管理与九腕章鱼教有关的档案，特委托一名档案整理与著录人员。\n\n\n" +
                "a. 委托职务：档案整理与著录人员\n\n" +
                "b. 对象档案：与九腕章鱼教有关的档案\n\n" +
                "c. 档案类型：教团内部文件、研究资料、网络社区记录、图像与音频资料及其他移交档案\n\n" +
                "d. 工作环境：研究院提供的专用数字档案终端\n\n\n\n" +
                "受托人仅可在研究院授权范围内查阅和处理指定档案。"
            },
            { "intro.page3.collection", string.Empty },
            { "intro.page3.title", "工作执行与保密要求" },
            {
                "intro.page3.body",
                "1. 对指定档案进行排序、著录并编制索引。\n\n" +
                "2. 检索数字档案数据库，对文件中出现的关键词、人物和事件与其他资料进行交叉核验。\n\n" +
                "3. 区分已确认的事实与推测，并按照研究院指定的报告格式提交调查结果。\n\n" +
                "4. 不得向外界披露工作中获知的个人信息和非公开信息。\n\n" +
                "5. 未经授权，不得带出、复制、篡改、损毁原始档案，也不得与他人共享访问权限。\n\n" +
                "6. 发现档案缺失、错误或损坏时，应立即向研究院报告。\n\n" +
                "※ 整理档案时应遵循<b>最少处理原则</b>。仅进行使用资料所必需的最低限度整理，避免过度分类或修改。"
            },
            { "intro.page4.collection", string.Empty },
            { "intro.page4.title", "合同确认与电子签名" },
            {
                "intro.page4.body",
                "本人已确认本合同所述的委托目的、工作范围及全部保密要求。\n\n" +
                "本人同意认真整理并著录指定档案，并仅根据档案中核实的事实撰写调查报告。未经研究院批准，不得向外界披露或使用任何档案或工作中获得的信息。\n\n" +
                "下方亲笔签名与电子签名具有同等效力。选择“签名并提交”即表示本人接受上述委托条件。"
            },
            { "intro.sign_submit", "签名并提交" },
            { "intro.signature_prompt", "（请在此签名）" },
            { "intro.signature_clear", "清除签名" },
            { "intro.signature_done", "完成" },
            { "intro.signature_required", "请提供签名。" },
            { "intro.signature_incomplete", "请再补充一些签名笔迹。" }
        };

    private static readonly Dictionary<string, string> TraditionalChineseStrings =
        new Dictionary<string, string>
        {
            { "intro.window_title", "合約書" },
            { "intro.document_title", "檔案整理與著錄業務委託合約書" },
            {
                "intro.contract_body",
                "國家宗教檔案研究院委託下列受託人整理並著錄九腕章魚教檔案。\n\n" +
                "受託人應對指定檔案進行排序、著錄並編製索引，不得洩露工作中得知的個人資料或非公開資訊。\n\n" +
                "未經授權，受託人不得攜出、複製、竄改或損毀原始檔案，並應依研究院規定的報告格式提交調查結果。\n\n" +
                "本人已閱讀並同意上述條款。"
            },
            { "intro.name_label", "受託人姓名" },
            { "intro.name_placeholder", "請輸入姓名" },
            { "intro.submit", "提交" },
            { "intro.name_required", "請輸入受託人姓名。" },
            { "intro.name_invalid", "姓名須為1至16個字元，且不得使用換行、< 或 >。" },
            { "intro.save_failed", "儲存失敗，請重新提交。" },
            { "intro.continue_failed", "無法啟動遊戲，請重新提交。" },
            { "intro.institute_name", "國家宗教檔案研究院" },
            { "intro.institute_acronym", "NIRA" },
            { "intro.page1.collection", string.Empty },
            { "intro.page1.title", "九腕章魚教\n檔案整理與著錄業務委託合約書" },
            { "intro.page1.body", string.Empty },
            { "intro.page2.collection", string.Empty },
            { "intro.page2.title", "委託目的與工作對象" },
            {
                "intro.page2.body",
                "國家宗教檔案研究院為長期保存並有系統地管理與九腕章魚教有關的檔案，特委託一名檔案整理與著錄人員。\n\n\n" +
                "a. 委託職務：檔案整理與著錄人員\n\n" +
                "b. 對象檔案：與九腕章魚教有關的檔案\n\n" +
                "c. 檔案類型：教團內部文件、研究資料、網路社群記錄、影像與音訊資料及其他移交檔案\n\n" +
                "d. 工作環境：研究院提供的專用數位檔案終端機\n\n\n\n" +
                "受託人僅可在研究院授權範圍內查閱及處理指定檔案。"
            },
            { "intro.page3.collection", string.Empty },
            { "intro.page3.title", "工作執行與保密規範" },
            {
                "intro.page3.body",
                "1. 對指定檔案進行排序、著錄並編製索引。\n\n" +
                "2. 檢索數位檔案資料庫，將文件中出現的關鍵字、人物與事件和其他資料進行交叉核驗。\n\n" +
                "3. 區分已確認的事實與推測，並依研究院指定的報告格式提交調查結果。\n\n" +
                "4. 不得對外披露工作中得知的個人資料及非公開資訊。\n\n" +
                "5. 未經授權，不得攜出、複製、竄改、損毀原始檔案，亦不得與他人共享存取權限。\n\n" +
                "6. 發現檔案缺漏、錯誤或損壞時，應立即向研究院報告。\n\n" +
                "※ 整理檔案時應遵循<b>最少處理原則</b>。僅進行使用資料所必需的最低限度整理，避免過度分類或修改。"
            },
            { "intro.page4.collection", string.Empty },
            { "intro.page4.title", "合約確認與電子簽名" },
            {
                "intro.page4.body",
                "本人已確認本合約所載的委託目的、工作範圍及全部保密規範。\n\n" +
                "本人同意盡責整理並著錄指定檔案，且僅依檔案中核實的事實撰寫調查報告。未經研究院核准，不得對外披露或使用任何檔案或工作中取得的資訊。\n\n" +
                "下方親筆簽名與電子簽名具有同等效力。選擇「簽名並提交」即表示本人接受上述委託條件。"
            },
            { "intro.sign_submit", "簽名並提交" },
            { "intro.signature_prompt", "（請在此簽名）" },
            { "intro.signature_clear", "清除簽名" },
            { "intro.signature_done", "完成" },
            { "intro.signature_required", "請提供簽名。" },
            { "intro.signature_incomplete", "請再補充一些簽名筆跡。" }
        };

    [MenuItem("Darkweb/Intro/Setup Contract Intro")]
    public static void SetupIntroContract()
    {
        EnsureFolder("Assets/Prefabs", "Intro");
        EnsureFolder("Assets/Localization", "Intro");

        EnsureLocalizationTables();
        IntroSignaturePadSetupEditor.EnsureLocalization();
        Sprite logo = EnsureDerivedLogoSprite();
        GameObject prefab = CreateIndependentContractPrefab(logo);
        SetupIntroScene(prefab);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log(
            "Four-page IntroSignature contract setup completed. " +
            "ProgramReport assets were not modified.");
    }

    [MenuItem("Darkweb/Intro/Capture Contract Preview")]
    public static void CaptureIntroPreview()
    {
        const int width = 1920;
        const int height = 1080;

        Scene scene = EditorSceneManager.OpenScene(
            IntroScenePath,
            OpenSceneMode.Single);
        Canvas canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>(
            FindObjectsInactive.Include);
        if (canvas == null)
            throw new InvalidOperationException("IntroSignatureScene Canvas is missing.");

        GameObject cameraObject = new GameObject(
            "IntroContractPreviewCamera",
            typeof(Camera));
        SceneManager.MoveGameObjectToScene(cameraObject, scene);
        Camera camera = cameraObject.GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.transform.position = new Vector3(0f, 0f, -10f);

        RenderMode originalRenderMode = canvas.renderMode;
        Camera originalWorldCamera = canvas.worldCamera;
        float originalPlaneDistance = canvas.planeDistance;
        RenderTexture renderTexture = new RenderTexture(
            width,
            height,
            24,
            RenderTextureFormat.ARGB32);
        Texture2D screenshot = new Texture2D(
            width,
            height,
            TextureFormat.RGB24,
            false);
        RenderTexture previousActive = RenderTexture.active;

        try
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
            camera.targetTexture = renderTexture;

            IntroContractPageView[] pageViews =
                UnityEngine.Object.FindObjectsByType<IntroContractPageView>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None);
            Array.Sort(
                pageViews,
                (left, right) => string.CompareOrdinal(left.name, right.name));

            Transform previousTransform = FindDescendant(
                canvas.transform,
                "PreviousPageButton");
            Transform nextTransform = FindDescendant(
                canvas.transform,
                "NextPageButton");

            for (int pageIndex = 0; pageIndex < pageViews.Length; pageIndex++)
            {
                for (int i = 0; i < pageViews.Length; i++)
                    pageViews[i].gameObject.SetActive(i == pageIndex);

                if (previousTransform != null)
                    previousTransform.gameObject.SetActive(pageIndex > 0);
                if (nextTransform != null)
                {
                    nextTransform.gameObject.SetActive(
                        pageIndex < pageViews.Length - 1);
                }

                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = renderTexture;
                screenshot.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                screenshot.Apply();

                string outputPath = Path.GetFullPath(Path.Combine(
                    Application.dataPath,
                    "..",
                    "Logs",
                    $"IntroContractPreview_Page{pageIndex + 1}.png"));
                Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
                File.WriteAllBytes(outputPath, screenshot.EncodeToPNG());

                if (pageIndex == 0)
                {
                    string compatibilityPath = Path.Combine(
                        Path.GetDirectoryName(outputPath),
                        "IntroContractPreview.png");
                    File.WriteAllBytes(compatibilityPath, screenshot.EncodeToPNG());
                }

                Debug.Log($"Intro contract preview saved to {outputPath}");
            }
        }
        finally
        {
            canvas.renderMode = originalRenderMode;
            canvas.worldCamera = originalWorldCamera;
            canvas.planeDistance = originalPlaneDistance;
            camera.targetTexture = null;
            RenderTexture.active = previousActive;
            UnityEngine.Object.DestroyImmediate(cameraObject);
            UnityEngine.Object.DestroyImmediate(renderTexture);
            UnityEngine.Object.DestroyImmediate(screenshot);
        }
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
            throw new InvalidOperationException("Could not create IntroContract string tables.");

        ApplyLocalizationTable(
            collection,
            new LocaleIdentifier("ko"),
            KoreanStrings);
        ApplyLocalizationTable(
            collection,
            new LocaleIdentifier("en"),
            EnglishStrings);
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
        {
            throw new InvalidOperationException(
                $"Could not create {localeIdentifier.Code} IntroContract table.");
        }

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

    private static Sprite EnsureDerivedLogoSprite()
    {
        string sourceFullPath = Path.GetFullPath(LogoSourcePath);
        if (!File.Exists(sourceFullPath))
        {
            Debug.LogWarning(
                $"NIRA logo source not found at {LogoSourcePath}. " +
                "The contract will be generated without a seal.");
            return null;
        }

        Texture2D source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        Texture2D derived = null;
        try
        {
            if (!ImageConversion.LoadImage(source, File.ReadAllBytes(sourceFullPath), false))
                throw new InvalidOperationException("Could not decode NIRALogo.png.");

            const int outputSize = 512;
            derived = new Texture2D(
                outputSize,
                outputSize,
                TextureFormat.RGBA32,
                false);

            int sourceCenterX = source.width / 2;
            int sourceCenterY = Mathf.RoundToInt(source.height * 0.5435f);
            int startX = sourceCenterX - outputSize / 2;
            int startY = sourceCenterY - outputSize / 2;
            float center = (outputSize - 1) * 0.5f;
            float opaqueRadius = outputSize * 0.458f;
            float transparentRadius = outputSize * 0.470f;
            Color32[] output = new Color32[outputSize * outputSize];

            for (int y = 0; y < outputSize; y++)
            {
                for (int x = 0; x < outputSize; x++)
                {
                    int sourceX = Mathf.Clamp(startX + x, 0, source.width - 1);
                    int sourceY = Mathf.Clamp(startY + y, 0, source.height - 1);
                    Color sampled = source.GetPixel(sourceX, sourceY);
                    float distance = Vector2.Distance(
                        new Vector2(x, y),
                        new Vector2(center, center));
                    float mask = 1f - Mathf.InverseLerp(
                        opaqueRadius,
                        transparentRadius,
                        distance);
                    sampled.a *= Mathf.Clamp01(mask);
                    output[y * outputSize + x] = sampled;
                }
            }

            derived.SetPixels32(output);
            derived.Apply(false, false);
            File.WriteAllBytes(
                Path.GetFullPath(LogoDerivedPath),
                derived.EncodeToPNG());
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(source);
            if (derived != null)
                UnityEngine.Object.DestroyImmediate(derived);
        }

        AssetDatabase.ImportAsset(
            LogoDerivedPath,
            ImportAssetOptions.ForceSynchronousImport |
            ImportAssetOptions.ForceUpdate);
        TextureImporter importer = AssetImporter.GetAtPath(LogoDerivedPath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 512;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(LogoDerivedPath);
    }

    private static GameObject CreateIndependentContractPrefab(Sprite logo)
    {
        Scene previewScene = EditorSceneManager.NewPreviewScene();
        try
        {
            GameObject root = new GameObject(
                "IntroContractWindow",
                typeof(RectTransform));
            SceneManager.MoveGameObjectToScene(root, previewScene);
            RectTransform rootRect = root.GetComponent<RectTransform>();
            SetCenteredRect(rootRect, Vector2.zero, new Vector2(1100f, 1000f));

            GameObject viewportObject = new GameObject(
                "PagesViewport",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            viewportObject.layer = LayerMask.NameToLayer("UI");
            viewportObject.transform.SetParent(root.transform, false);
            RectTransform viewportRect = viewportObject.GetComponent<RectTransform>();
            SetCenteredRect(viewportRect, Vector2.zero, new Vector2(760f, 960f));
            Image viewportImage = viewportObject.GetComponent<Image>();
            viewportImage.color = new Color(1f, 1f, 1f, 0.001f);
            viewportImage.raycastTarget = false;

            TMP_FontAsset titleFont = LoadFont("Assets/Fonts/Galmuri11 SDF.asset");
            TMP_FontAsset bodyFont = titleFont;
            TMP_FontAsset boldFont = titleFont;

            IntroContractPageView[] pages = new IntroContractPageView[4];
            pages[0] = BuildCoverPage(
                viewportObject.transform,
                logo,
                titleFont,
                bodyFont,
                boldFont);
            pages[1] = BuildBodyPage(
                viewportObject.transform,
                2,
                logo,
                titleFont,
                bodyFont,
                boldFont,
                false,
                out _,
                out _,
                out _,
                out _,
                out _,
                out _);
            pages[2] = BuildBodyPage(
                viewportObject.transform,
                3,
                logo,
                titleFont,
                bodyFont,
                boldFont,
                false,
                out _,
                out _,
                out _,
                out _,
                out _,
                out _);
            pages[3] = BuildBodyPage(
                viewportObject.transform,
                4,
                logo,
                titleFont,
                bodyFont,
                boldFont,
                true,
                out TMP_Text nameLabel,
                out TMP_InputField nameInput,
                out TMP_Text namePlaceholder,
                out Button submitButton,
                out TMP_Text submitText,
                out TMP_Text validationText);
            IntroSignaturePad signaturePad =
                pages[3].GetComponentInChildren<IntroSignaturePad>(true);

            Button previousButton = CreateArrowButton(
                "PreviousPageButton",
                root.transform,
                new Vector2(-445f, 0f),
                "◀",
                boldFont);
            Button nextButton = CreateArrowButton(
                "NextPageButton",
                root.transform,
                new Vector2(445f, 0f),
                "▶",
                boldFont);

            for (int i = 0; i < pages.Length; i++)
                pages[i].gameObject.SetActive(i == 0);
            previousButton.gameObject.SetActive(false);
            nextButton.gameObject.SetActive(true);

            IntroContractController controller =
                root.AddComponent<IntroContractController>();
            SerializedObject serializedController = new SerializedObject(controller);
            SetObjectReference(serializedController, "pageViewport", viewportRect);
            SetObjectReferenceArray(serializedController, "pages", pages);
            SetObjectReference(serializedController, "previousButton", previousButton);
            SetObjectReference(serializedController, "nextButton", nextButton);
            serializedController.FindProperty("entranceDelay").floatValue = 0.12f;
            serializedController.FindProperty("entranceDuration").floatValue = 0.7f;
            serializedController.FindProperty("entranceOffsetY").floatValue = 1150f;
            serializedController.FindProperty("entranceCurve").animationCurveValue =
                AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
            serializedController.FindProperty("pageTransitionDuration").floatValue = 0.18f;
            serializedController.FindProperty("pageReinsertDuration").floatValue = 0.28f;
            serializedController.FindProperty("pageSlideDistance").floatValue = 440f;
            serializedController.FindProperty("pagePullOutCurve").animationCurveValue =
                AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
            serializedController.FindProperty("pageReinsertCurve").animationCurveValue =
                AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
            SetObjectReference(serializedController, "signaturePad", signaturePad);
            SetObjectReference(serializedController, "nameLabelText", nameLabel);
            SetObjectReference(serializedController, "nameInput", nameInput);
            SetObjectReference(
                serializedController,
                "namePlaceholderText",
                namePlaceholder);
            SetObjectReference(serializedController, "submitButton", submitButton);
            SetObjectReference(serializedController, "submitButtonText", submitText);
            SetObjectReference(serializedController, "validationText", validationText);
            serializedController.ApplyModifiedPropertiesWithoutUndo();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, IntroPrefabPath);
            if (saved == null)
                throw new InvalidOperationException("Could not save IntroContractWindow prefab.");

            return saved;
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(previewScene);
        }
    }

    private static IntroContractPageView BuildCoverPage(
        Transform parent,
        Sprite logo,
        TMP_FontAsset titleFont,
        TMP_FontAsset bodyFont,
        TMP_FontAsset boldFont)
    {
        GameObject page = CreatePaperPage("Page1_Cover", parent);

        Image seal = CreateImage(
            "NiraSeal",
            page.transform,
            logo,
            new Vector2(0f, 215f),
            new Vector2(230f, 230f));
        seal.preserveAspect = true;

        TMP_Text institute = CreateText(
            "InstituteName",
            page.transform,
            titleFont,
            31f,
            NavyColor,
            TextAlignmentOptions.Center,
            new Vector2(0f, 380f),
            new Vector2(600f, 54f));
        institute.text = KoreanStrings["intro.institute_name"];
        institute.enableAutoSizing = true;
        institute.fontSizeMin = 23f;
        institute.fontSizeMax = 31f;

        CreateRule(page.transform, "UpperNavyRule", 66f, 590f, 4f, NavyColor);
        CreateRule(page.transform, "UpperTealRule", 58f, 590f, 2f, TealColor);

        TMP_Text collection = CreateText(
            "CollectionTitle",
            page.transform,
            boldFont,
            22f,
            MutedInkColor,
            TextAlignmentOptions.Center,
            new Vector2(0f, 22f),
            new Vector2(600f, 46f));
        collection.text = KoreanStrings["intro.page1.collection"];
        collection.enableAutoSizing = true;
        collection.fontSizeMin = 17f;
        collection.fontSizeMax = 22f;

        TMP_Text title = CreateText(
            "DocumentTitle",
            page.transform,
            titleFont,
            37f,
            InkColor,
            TextAlignmentOptions.Center,
            new Vector2(0f, -86f),
            new Vector2(610f, 130f));
        title.text = KoreanStrings["intro.page1.title"];
        title.enableAutoSizing = true;
        title.fontSizeMin = 25f;
        title.fontSizeMax = 37f;

        CreateRule(page.transform, "LowerNavyRule", -176f, 590f, 4f, NavyColor);
        CreateRule(page.transform, "LowerTealRule", -184f, 590f, 2f, TealColor);

        TMP_Text acronym = CreateText(
            "InstituteAcronym",
            page.transform,
            bodyFont,
            18f,
            MutedInkColor,
            TextAlignmentOptions.Center,
            new Vector2(0f, -346f),
            new Vector2(220f, 34f));
        acronym.text = "NIRA";
        acronym.characterSpacing = 10f;

        TMP_Text pageNumber = CreatePageNumber(page.transform, bodyFont, 1);
        return ConfigurePageView(
            page,
            IntroContractPageType.Cover,
            institute,
            acronym,
            collection,
            title,
            null,
            pageNumber);
    }

    private static IntroContractPageView BuildBodyPage(
        Transform parent,
        int pageNumber,
        Sprite logo,
        TMP_FontAsset titleFont,
        TMP_FontAsset bodyFont,
        TMP_FontAsset boldFont,
        bool signaturePage,
        out TMP_Text nameLabel,
        out TMP_InputField nameInput,
        out TMP_Text placeholder,
        out Button submitButton,
        out TMP_Text submitText,
        out TMP_Text validationText)
    {
        GameObject page = CreatePaperPage(
            signaturePage ? "Page4_Signature" : $"Page{pageNumber}_Body",
            parent);

        Image seal = CreateImage(
            "HeaderSeal",
            page.transform,
            logo,
            new Vector2(-281f, 389f),
            new Vector2(72f, 72f));
        seal.preserveAspect = true;

        TMP_Text institute = CreateText(
            "InstituteName",
            page.transform,
            boldFont,
            21f,
            NavyColor,
            TextAlignmentOptions.MidlineLeft,
            new Vector2(35f, 405f),
            new Vector2(520f, 34f));
        institute.text = KoreanStrings["intro.institute_name"];
        institute.enableAutoSizing = true;
        institute.fontSizeMin = 16f;
        institute.fontSizeMax = 21f;

        TMP_Text acronym = CreateText(
            "InstituteAcronym",
            page.transform,
            bodyFont,
            13f,
            MutedInkColor,
            TextAlignmentOptions.MidlineLeft,
            new Vector2(35f, 377f),
            new Vector2(520f, 25f));
        acronym.text = "NIRA";
        acronym.characterSpacing = 7f;

        CreateRule(page.transform, "HeaderNavyRule", 345f, 600f, 4f, NavyColor);
        CreateRule(page.transform, "HeaderTealRule", 338f, 600f, 2f, TealColor);

        string titleKey = $"intro.page{pageNumber}.title";
        TMP_Text title = CreateText(
            "SectionTitle",
            page.transform,
            titleFont,
            29f,
            InkColor,
            TextAlignmentOptions.MidlineLeft,
            new Vector2(0f, 290f),
            new Vector2(600f, 58f));
        title.text = KoreanStrings[titleKey];
        title.enableAutoSizing = true;
        title.fontSizeMin = 22f;
        title.fontSizeMax = 29f;

        string bodyKey = $"intro.page{pageNumber}.body";
        Vector2 bodyPosition = signaturePage
            ? new Vector2(0f, 92f)
            : new Vector2(0f, -28f);
        Vector2 bodySize = signaturePage
            ? new Vector2(600f, 330f)
            : new Vector2(600f, 520f);
        TMP_Text body = CreateText(
            "DocumentBody",
            page.transform,
            bodyFont,
            signaturePage ? 19f : 20f,
            InkColor,
            TextAlignmentOptions.TopLeft,
            bodyPosition,
            bodySize);
        body.text = KoreanStrings[bodyKey];
        body.richText = string.Equals(bodyKey, "intro.page3.body", StringComparison.Ordinal);
        body.enableAutoSizing = true;
        body.fontSizeMin = signaturePage ? 15f : 15.5f;
        body.fontSizeMax = signaturePage ? 19f : 20f;
        body.lineSpacing = 5f;
        body.paragraphSpacing = 9f;
        body.overflowMode = TextOverflowModes.Truncate;

        TMP_Text numberText = CreatePageNumber(page.transform, bodyFont, pageNumber);
        IntroContractPageView view = ConfigurePageView(
            page,
            signaturePage
                ? IntroContractPageType.Signature
                : IntroContractPageType.Body,
            institute,
            acronym,
            null,
            title,
            body,
            numberText);

        nameLabel = null;
        nameInput = null;
        placeholder = null;
        submitButton = null;
        submitText = null;
        validationText = null;

        if (!signaturePage)
            return view;

        CreateRule(page.transform, "SignatureRule", -103f, 600f, 2f, NavyColor);
        CreateContractorNameControls(
            page.transform,
            bodyFont,
            out nameLabel,
            out nameInput,
            out placeholder);
        IntroSignaturePadSetupEditor.CreateSignaturePad(page.transform, bodyFont);

        validationText = CreateText(
            "ValidationText",
            page.transform,
            bodyFont,
            14f,
            ErrorColor,
            TextAlignmentOptions.MidlineLeft,
            new Vector2(0f, -268f),
            new Vector2(600f, 24f));
        validationText.text = string.Empty;

        submitButton = CreateTextButton(
            "SignAndSubmitButton",
            page.transform,
            new Vector2(0f, -310f),
            new Vector2(210f, 54f),
            KoreanStrings["intro.sign_submit"],
            boldFont,
            out submitText);
        return view;
    }

    public static bool EnsureNameInputOnPageFour(GameObject root)
    {
        if (root == null)
            return false;

        IntroContractController controller =
            root.GetComponent<IntroContractController>();
        Transform page = FindDescendant(root.transform, "Page4_Signature");
        if (controller == null || page == null)
            return false;

        bool changed = false;
        TMP_Text nameLabel = null;
        Transform labelTransform = FindDescendant(page, "NameLabel");
        if (labelTransform != null)
            nameLabel = labelTransform.GetComponent<TMP_Text>();

        TMP_InputField nameInput = null;
        Transform inputTransform = FindDescendant(page, "NameInput");
        if (inputTransform != null)
            nameInput = inputTransform.GetComponent<TMP_InputField>();

        TMP_Text placeholder = nameInput != null
            ? nameInput.placeholder as TMP_Text
            : null;

        if (nameLabel == null || nameInput == null || placeholder == null)
        {
            if (nameLabel != null)
                UnityEngine.Object.DestroyImmediate(nameLabel.gameObject);
            if (nameInput != null)
                UnityEngine.Object.DestroyImmediate(nameInput.gameObject);

            TMP_FontAsset font = LoadFont("Assets/Fonts/Galmuri11 SDF.asset");
            CreateContractorNameControls(
                page,
                font,
                out nameLabel,
                out nameInput,
                out placeholder);
            changed = true;
        }

        Transform signature = FindDescendant(page, "SignatureInput");
        if (changed && signature != null)
        {
            int signatureIndex = signature.GetSiblingIndex();
            nameLabel.transform.SetSiblingIndex(signatureIndex);
            nameInput.transform.SetSiblingIndex(signatureIndex + 1);
        }

        SerializedObject serialized = new SerializedObject(controller);
        changed |= SetObjectReferenceIfDifferent(
            serialized,
            "nameLabelText",
            nameLabel);
        changed |= SetObjectReferenceIfDifferent(
            serialized,
            "nameInput",
            nameInput);
        changed |= SetObjectReferenceIfDifferent(
            serialized,
            "namePlaceholderText",
            placeholder);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return changed;
    }

    private static void CreateContractorNameControls(
        Transform page,
        TMP_FontAsset font,
        out TMP_Text nameLabel,
        out TMP_InputField nameInput,
        out TMP_Text placeholder)
    {
        nameLabel = CreateText(
            "NameLabel",
            page,
            font,
            18f,
            InkColor,
            TextAlignmentOptions.MidlineRight,
            NameLabelPosition,
            new Vector2(208f, 48f));
        nameLabel.text = KoreanStrings["intro.name_label"];

        nameInput = CreateNameInput(
            page,
            font,
            NameInputPosition,
            new Vector2(180f, 48f),
            out TextMeshProUGUI placeholderText);
        placeholder = placeholderText;
    }

    private static GameObject CreatePaperPage(string name, Transform parent)
    {
        GameObject page = new GameObject(
            name,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Outline));
        page.layer = LayerMask.NameToLayer("UI");
        page.transform.SetParent(parent, false);
        SetCenteredRect(
            page.GetComponent<RectTransform>(),
            Vector2.zero,
            new Vector2(700f, 940f));

        Image paper = page.GetComponent<Image>();
        paper.color = PaperColor;
        paper.raycastTarget = true;

        Outline outline = page.GetComponent<Outline>();
        outline.effectColor = new Color(0.1f, 0.12f, 0.14f, 0.8f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);
        outline.useGraphicAlpha = true;
        return page;
    }

    private static IntroContractPageView ConfigurePageView(
        GameObject page,
        IntroContractPageType type,
        TMP_Text institute,
        TMP_Text acronym,
        TMP_Text collection,
        TMP_Text title,
        TMP_Text body,
        TMP_Text pageNumber)
    {
        IntroContractPageView view = page.AddComponent<IntroContractPageView>();
        SerializedObject serialized = new SerializedObject(view);
        serialized.FindProperty("pageType").enumValueIndex = (int)type;
        SetObjectReference(serialized, "pageRect", page.GetComponent<RectTransform>());
        SetObjectReference(serialized, "instituteNameText", institute);
        SetObjectReference(serialized, "instituteAcronymText", acronym);
        SetObjectReference(serialized, "collectionText", collection);
        SetObjectReference(serialized, "titleText", title);
        SetObjectReference(serialized, "bodyText", body);
        SetObjectReference(serialized, "pageNumberText", pageNumber);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return view;
    }

    private static TMP_Text CreatePageNumber(
        Transform parent,
        TMP_FontAsset font,
        int pageNumber)
    {
        TMP_Text text = CreateText(
            "PageNumber",
            parent,
            font,
            14f,
            MutedInkColor,
            TextAlignmentOptions.Center,
            new Vector2(0f, -438f),
            new Vector2(120f, 28f));
        text.text = $"{pageNumber} / 4";
        return text;
    }

    private static TMP_InputField CreateNameInput(
        Transform parent,
        TMP_FontAsset font,
        Vector2 position,
        Vector2 size,
        out TextMeshProUGUI placeholderText)
    {
        GameObject inputObject = new GameObject(
            "NameInput",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(TMP_InputField));
        inputObject.layer = LayerMask.NameToLayer("UI");
        inputObject.transform.SetParent(parent, false);
        RectTransform inputRect = inputObject.GetComponent<RectTransform>();
        SetCenteredRect(inputRect, position, size);
        inputRect.pivot = new Vector2(0.5f, 0f);
        inputRect.anchoredPosition = new Vector2(
            position.x,
            position.y - size.y * 0.5f);

        Image background = inputObject.GetComponent<Image>();
        background.color = new Color32(251, 250, 245, 255);

        GameObject textAreaObject = new GameObject(
            "TextArea",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(RectMask2D));
        textAreaObject.layer = inputObject.layer;
        textAreaObject.transform.SetParent(inputObject.transform, false);
        RectTransform textAreaRect = textAreaObject.GetComponent<RectTransform>();
        SetStretch(textAreaRect, 12f, 12f, 7f, 7f);
        Image textAreaImage = textAreaObject.GetComponent<Image>();
        textAreaImage.color = new Color(1f, 1f, 1f, 0.001f);
        textAreaImage.raycastTarget = false;

        placeholderText = CreateText(
            "Placeholder",
            textAreaObject.transform,
            font,
            17f,
            new Color(0.32f, 0.33f, 0.34f, 0.55f),
            TextAlignmentOptions.BottomLeft,
            Vector2.zero,
            Vector2.zero) as TextMeshProUGUI;
        SetFullStretch(placeholderText.rectTransform);
        placeholderText.text = KoreanStrings["intro.name_placeholder"];
        placeholderText.fontStyle = FontStyles.Italic;

        TextMeshProUGUI inputText = CreateText(
            "Text",
            textAreaObject.transform,
            font,
            18f,
            InkColor,
            TextAlignmentOptions.BottomLeft,
            Vector2.zero,
            Vector2.zero) as TextMeshProUGUI;
        SetFullStretch(inputText.rectTransform);

        GameObject underlineObject = new GameObject(
            "Underline",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        underlineObject.layer = inputObject.layer;
        underlineObject.transform.SetParent(inputObject.transform, false);
        RectTransform underlineRect = underlineObject.GetComponent<RectTransform>();
        underlineRect.anchorMin = new Vector2(0f, 0f);
        underlineRect.anchorMax = new Vector2(1f, 0f);
        underlineRect.pivot = new Vector2(0.5f, 0f);
        underlineRect.offsetMin = Vector2.zero;
        underlineRect.offsetMax = new Vector2(0f, 2f);
        Image underline = underlineObject.GetComponent<Image>();
        underline.color = NavyColor;
        underline.raycastTarget = false;

        TMP_InputField input = inputObject.GetComponent<TMP_InputField>();
        input.targetGraphic = background;
        input.textViewport = textAreaRect;
        input.textComponent = inputText;
        input.placeholder = placeholderText;
        input.lineType = TMP_InputField.LineType.MultiLineNewline;
        input.contentType = TMP_InputField.ContentType.Standard;
        input.characterLimit = 0;
        input.richText = false;
        input.customCaretColor = true;
        input.caretColor = InkColor;
        input.selectionColor = new Color(0.1f, 0.42f, 0.58f, 0.35f);
        input.caretWidth = 2;
        input.navigation = new Navigation { mode = Navigation.Mode.None };
        return input;
    }

    private static Button CreateArrowButton(
        string name,
        Transform parent,
        Vector2 position,
        string glyph,
        TMP_FontAsset font)
    {
        GameObject buttonObject = new GameObject(
            name,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button),
            typeof(IntroButtonHoverScale));
        buttonObject.layer = LayerMask.NameToLayer("UI");
        buttonObject.transform.SetParent(parent, false);
        SetCenteredRect(
            buttonObject.GetComponent<RectTransform>(),
            position,
            new Vector2(66f, 92f));

        Image image = buttonObject.GetComponent<Image>();
        image.color = new Color(0.075f, 0.16f, 0.24f, 0.94f);
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.colors = CreateButtonColors();

        TMP_Text text = CreateText(
            "Arrow",
            buttonObject.transform,
            font,
            28f,
            Color.white,
            TextAlignmentOptions.Center,
            Vector2.zero,
            Vector2.zero);
        SetFullStretch(text.rectTransform);
        text.text = glyph;
        return button;
    }

    private static Button CreateTextButton(
        string name,
        Transform parent,
        Vector2 position,
        Vector2 size,
        string label,
        TMP_FontAsset font,
        out TMP_Text labelText)
    {
        GameObject buttonObject = new GameObject(
            name,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button),
            typeof(IntroButtonHoverScale));
        buttonObject.layer = LayerMask.NameToLayer("UI");
        buttonObject.transform.SetParent(parent, false);
        SetCenteredRect(buttonObject.GetComponent<RectTransform>(), position, size);

        Image image = buttonObject.GetComponent<Image>();
        image.color = NavyColor;
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.colors = CreateButtonColors();

        labelText = CreateText(
            "Label",
            buttonObject.transform,
            font,
            18f,
            Color.white,
            TextAlignmentOptions.Center,
            Vector2.zero,
            Vector2.zero);
        SetFullStretch(labelText.rectTransform);
        labelText.text = label;
        labelText.enableAutoSizing = true;
        labelText.fontSizeMin = 14f;
        labelText.fontSizeMax = 18f;
        return button;
    }

    private static ColorBlock CreateButtonColors()
    {
        ColorBlock colors = ColorBlock.defaultColorBlock;
        colors.normalColor = Color.white;
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.64f, 0.86f, 0.88f, 1f);
        colors.selectedColor = Color.white;
        colors.disabledColor = Color.white;
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        return colors;
    }

    private static Image CreateImage(
        string name,
        Transform parent,
        Sprite sprite,
        Vector2 position,
        Vector2 size)
    {
        GameObject imageObject = new GameObject(
            name,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        imageObject.layer = LayerMask.NameToLayer("UI");
        imageObject.transform.SetParent(parent, false);
        SetCenteredRect(imageObject.GetComponent<RectTransform>(), position, size);
        Image image = imageObject.GetComponent<Image>();
        image.sprite = sprite;
        image.color = Color.white;
        image.raycastTarget = false;
        return image;
    }

    private static void CreateRule(
        Transform parent,
        string name,
        float y,
        float width,
        float height,
        Color color)
    {
        GameObject ruleObject = new GameObject(
            name,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        ruleObject.layer = LayerMask.NameToLayer("UI");
        ruleObject.transform.SetParent(parent, false);
        SetCenteredRect(
            ruleObject.GetComponent<RectTransform>(),
            new Vector2(0f, y),
            new Vector2(width, height));
        Image image = ruleObject.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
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
        GameObject textObject = new GameObject(
            name,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        textObject.layer = LayerMask.NameToLayer("UI");
        textObject.transform.SetParent(parent, false);
        SetCenteredRect(textObject.GetComponent<RectTransform>(), position, size);

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.font = font != null ? font : TMP_Settings.defaultFontAsset;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.richText = false;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Overflow;
        return text;
    }

    private static TMP_FontAsset LoadFont(string path)
    {
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        return font != null ? font : TMP_Settings.defaultFontAsset;
    }

    private static void SetupIntroScene(GameObject contractPrefab)
    {
        Scene scene = EditorSceneManager.OpenScene(
            IntroScenePath,
            OpenSceneMode.Single);

        IntroSceneController introSceneController =
            UnityEngine.Object.FindFirstObjectByType<IntroSceneController>(
                FindObjectsInactive.Include);
        if (introSceneController == null)
            throw new InvalidOperationException("IntroSceneController is missing.");

        IntroSceneAutoCompleteTemp[] autoCompleteComponents =
            UnityEngine.Object.FindObjectsByType<IntroSceneAutoCompleteTemp>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
        for (int i = 0; i < autoCompleteComponents.Length; i++)
            UnityEngine.Object.DestroyImmediate(autoCompleteComponents[i]);

        DestroySceneObjectIfPresent("IntroContractCanvas");
        DestroySceneObjectIfPresent("IntroEventSystem");

        GameObject canvasObject = new GameObject(
            "IntroContractCanvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        SceneManager.MoveGameObjectToScene(canvasObject, scene);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler canvasScaler = canvasObject.GetComponent<CanvasScaler>();
        canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
        canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        canvasScaler.matchWidthOrHeight = 0.5f;

        GameObject backgroundObject = new GameObject(
            "Background",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        backgroundObject.layer = LayerMask.NameToLayer("UI");
        backgroundObject.transform.SetParent(canvasObject.transform, false);
        SetFullStretch(backgroundObject.GetComponent<RectTransform>());
        Image background = backgroundObject.GetComponent<Image>();
        background.color = Color.black;
        background.raycastTarget = true;

        GameObject contractInstance =
            PrefabUtility.InstantiatePrefab(contractPrefab, scene) as GameObject;
        if (contractInstance == null)
            throw new InvalidOperationException("Could not instantiate Intro contract.");
        contractInstance.transform.SetParent(canvasObject.transform, false);
        SetCenteredRect(
            contractInstance.GetComponent<RectTransform>(),
            Vector2.zero,
            new Vector2(1100f, 1000f));

        GameObject fadeObject = new GameObject(
            "FadeToBlack",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(CanvasGroup));
        fadeObject.layer = LayerMask.NameToLayer("UI");
        fadeObject.transform.SetParent(canvasObject.transform, false);
        SetFullStretch(fadeObject.GetComponent<RectTransform>());
        Image fadeImage = fadeObject.GetComponent<Image>();
        fadeImage.color = Color.black;
        fadeImage.raycastTarget = true;
        CanvasGroup fadeGroup = fadeObject.GetComponent<CanvasGroup>();
        fadeGroup.alpha = 0f;
        fadeGroup.blocksRaycasts = false;
        fadeGroup.interactable = false;

        IntroContractController contractController =
            contractInstance.GetComponent<IntroContractController>();
        if (contractController == null)
            throw new InvalidOperationException("IntroContractController is missing.");

        SerializedObject serializedController = new SerializedObject(contractController);
        SetObjectReference(
            serializedController,
            "introSceneController",
            introSceneController);
        SetObjectReference(serializedController, "fadeCanvasGroup", fadeGroup);
        serializedController.FindProperty("fadeDuration").floatValue = 0.4f;
        serializedController.ApplyModifiedPropertiesWithoutUndo();

        GameObject eventSystemObject = new GameObject(
            "IntroEventSystem",
            typeof(EventSystem),
            typeof(InputSystemUIInputModule));
        SceneManager.MoveGameObjectToScene(eventSystemObject, scene);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void DestroySceneObjectIfPresent(string objectName)
    {
        GameObject existing = GameObject.Find(objectName);
        if (existing != null)
            UnityEngine.Object.DestroyImmediate(existing);
    }

    private static Transform FindDescendant(Transform root, string objectName)
    {
        Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < transforms.Length; i++)
        {
            if (transforms[i].name == objectName)
                return transforms[i];
        }

        return null;
    }

    private static void SetObjectReference(
        SerializedObject serializedObject,
        string propertyName,
        UnityEngine.Object value)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property == null)
        {
            throw new InvalidOperationException(
                $"Serialized property '{propertyName}' was not found.");
        }

        property.objectReferenceValue = value;
    }

    private static bool SetObjectReferenceIfDifferent(
        SerializedObject serializedObject,
        string propertyName,
        UnityEngine.Object value)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property == null)
            throw new InvalidOperationException(
                $"Serialized property '{propertyName}' was not found.");

        if (property.objectReferenceValue == value)
            return false;

        property.objectReferenceValue = value;
        return true;
    }

    private static void SetObjectReferenceArray<T>(
        SerializedObject serializedObject,
        string propertyName,
        IReadOnlyList<T> values)
        where T : UnityEngine.Object
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property == null)
        {
            throw new InvalidOperationException(
                $"Serialized property '{propertyName}' was not found.");
        }

        property.arraySize = values.Count;
        for (int i = 0; i < values.Count; i++)
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    private static void SetCenteredRect(
        RectTransform rect,
        Vector2 position,
        Vector2 size)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        rect.localScale = Vector3.one;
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

    private static void EnsureFolder(string parent, string folderName)
    {
        string path = parent + "/" + folderName;
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder(parent, folderName);
    }
}
#endif
