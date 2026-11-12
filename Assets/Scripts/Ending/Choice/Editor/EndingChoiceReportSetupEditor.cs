#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class EndingChoiceReportSetupEditor
{
    private const string EndingScenePath = "Assets/Scenes/EndingChoiceScene.unity";
    private const string DataFolder = "Assets/Data/Ending";
    private const string SealDataPath = DataFolder + "/EndingSealReport.asset";
    private const string DisclosureDataPath = DataFolder + "/EndingDisclosureReport.asset";

    private static readonly string[] KoreanStages =
    {
        "문서 분류를 확인하는 중...",
        "기록 형식을 검사하는 중...",
        "처분 데이터를 패킷으로 변환하는 중...",
        "원격 기록 서버에 연결하는 중...",
        "기록을 전송하는 중...",
        "서버 응답을 기다리는 중..."
    };

    private static readonly string[] EnglishStages =
    {
        "Checking document classification...",
        "Validating record format...",
        "Converting disposition data into packets...",
        "Connecting to the remote records server...",
        "Transmitting records...",
        "Waiting for server response..."
    };

    [MenuItem("Tools/Darkweb/Ending/Setup Ending Reports")]
    public static void EnsureAssetsAndAssignScene()
    {
        EnsureFolder(DataFolder);
        EndingChoiceReportDataSO seal = EnsureReportData(
            SealDataPath,
            "ending_seal_report",
            CreateSealKorean(),
            CreateSealEnglish());
        EndingChoiceReportDataSO disclosure = EnsureReportData(
            DisclosureDataPath,
            "ending_disclosure_report",
            CreateDisclosureKorean(),
            CreateDisclosureEnglish());

        Scene scene = EditorSceneManager.OpenScene(EndingScenePath, OpenSceneMode.Single);
        EndingChoiceSceneController controller = null;
        EndingChoiceReportScreen reportScreen = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            controller = root.GetComponentInChildren<EndingChoiceSceneController>(true);
            reportScreen = root.GetComponentInChildren<EndingChoiceReportScreen>(true);
            if (controller != null)
                break;
        }

        if (controller == null)
        {
            throw new InvalidOperationException(
                $"No EndingChoiceSceneController found in {EndingScenePath}");
        }
        if (reportScreen == null)
        {
            throw new InvalidOperationException(
                $"No scene-placed EndingChoiceReportScreen found in {EndingScenePath}");
        }

        SerializedObject serialized = new SerializedObject(controller);
        serialized.FindProperty("sealReportData").objectReferenceValue = seal;
        serialized.FindProperty("disclosureReportData").objectReferenceValue = disclosure;
        serialized.FindProperty("endingReportScreen").objectReferenceValue = reportScreen;
        serialized.FindProperty("completedReportHoldDuration").floatValue = 5f;
        serialized.FindProperty("completedReportFadeOutDuration").floatValue = 3f;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(controller);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
    }

    public static void SetupFromCommandLine()
    {
        EnsureAssetsAndAssignScene();
    }

    private static EndingChoiceReportDataSO EnsureReportData(
        string path,
        string id,
        EndingChoiceReportDataSO.LocalizedDocument korean,
        EndingChoiceReportDataSO.LocalizedDocument english)
    {
        EndingChoiceReportDataSO existing =
            AssetDatabase.LoadAssetAtPath<EndingChoiceReportDataSO>(path);
        if (existing != null)
            return existing;

        EndingChoiceReportDataSO asset =
            ScriptableObject.CreateInstance<EndingChoiceReportDataSO>();
        asset.Editor_Configure(id, korean, english);
        AssetDatabase.CreateAsset(asset, path);
        EditorUtility.SetDirty(asset);
        return asset;
    }

    private static EndingChoiceReportDataSO.LocalizedDocument CreateSealKorean()
    {
        return CreateDocument(
            "사건 기록 봉인 처분서",
            @"<b>처분 결정</b>

국립종교기록연구원은 아홉개의 문어다리교 집단 사망 사건과 관련하여 확보된 조사 기록 전부를 비공개 보존 대상으로 지정한다. 해당 기록은 심해고로 이관하며 외부 기관과 언론에 제공하지 않는다.

<b>보호 대상</b>

서현주의 수용음 피해 기록과 현재 소재, 후속치료 대상자 3명의 인체실험 기록, 벨루네마 보락스의 제작법 및 음향 반응 자료를 봉인한다. 서현주에게는 기록 봉인 사실을 제한적으로 통지한다.

<b>공식 기록의 유지</b>

유족의 재조사 요청은 증거 불충분으로 기각된다. 김성현, 송무열, 정다정에게 이어지는 원료 반출 및 바꿔치기 경위는 공개되지 않으며, 사망자 227명은 기존 기록과 같이 사고 사망자로 남는다.

<b>계약 처리</b>

계약자의 기록 열람 권한과 정리·기술 업무는 유지한다.",
            "기록 봉인 전송",
            KoreanStages,
            "봉인 처리가 완료되었습니다.");
    }

    private static EndingChoiceReportDataSO.LocalizedDocument CreateSealEnglish()
    {
        return CreateDocument(
            "Order to Seal Case Records",
            @"<b>Disposition</b>

The National Institute of Religious Archives designates all investigative materials concerning the mass death incident of the Church of the Nine Octopus Legs as sealed records. The materials shall be transferred to the Deep Repository and withheld from external authorities and the press.

<b>Protected Records</b>

The sealed materials include records of the harm suffered by Seo Hyeonju through the Acceptance Tone, her current whereabouts, the human experimentation involving three follow-up treatment patients, and the production and acoustic-response data of Velunema Vorax. Seo Hyeonju shall receive limited notice that the records have been sealed.

<b>Official Record</b>

The families' request for reinvestigation shall be denied for insufficient evidence. The chain connecting Kim Seonghyeon, Song Muyeol, and Jeong Dajeong to the removal and replacement of the material shall remain undisclosed. The 227 victims shall remain officially recorded as accidental deaths.

<b>Contract Status</b>

The contractor's archive access and records arrangement duties shall remain in effect.",
            "RECORD SEAL TRANSMISSION",
            EnglishStages,
            "The records have been sealed.");
    }

    private static EndingChoiceReportDataSO.LocalizedDocument CreateDisclosureKorean()
    {
        return CreateDocument(
            "사건 기록 외부 이관서",
            @"<b>이관 결정</b>

국립종교기록연구원에 보관된 아홉개의 문어다리교 집단 사망 사건의 조사 기록 전부를 외부 수사기관에 이관하고 공식 재조사를 요청한다. 기존의 집단 익사 결론은 재검토 대상으로 지정한다.

<b>이관 범위</b>

이관 자료에는 벨루네마 보락스의 먹물주 혼입 경위, 교단의 기생충 연구, 수용음 악용, 후속치료 대상자 3명의 인체실험 기록을 포함한다. 유족에게 조사 결과를 통지하고 세 사람을 실종자가 아닌 피해자로 재분류할 것을 요청한다.

<b>피해 기록의 공개</b>

사건의 인과관계를 보존하기 위해 서현주가 수용음을 이용한 성폭력의 피해자였다는 기록과 벨루네마 보락스 제작 기록도 함께 이관한다. 기록이 단편적으로 공개될 경우 서현주가 227명의 사망을 계획한 인물로 오인될 위험이 있다.

<b>계약 처리</b>

본 이관은 연구원의 승인을 받지 않은 비공개 기록 반출로 기록한다. 계약자의 위촉을 해지하고 기록 유출 경위에 대한 조사를 개시한다.",
            "기록 외부 이관",
            KoreanStages,
            "외부 이관이 완료되었습니다.");
    }

    private static EndingChoiceReportDataSO.LocalizedDocument CreateDisclosureEnglish()
    {
        return CreateDocument(
            "External Transfer of Case Records",
            @"<b>Transfer Decision</b>

All investigative records concerning the mass death incident of the Church of the Nine Octopus Legs shall be transferred from the National Institute of Religious Archives to an external investigative authority. An official reinvestigation is requested, and the existing mass-drowning conclusion shall be reviewed.

<b>Scope of Transfer</b>

The transferred materials include the replacement of Velunema Pallidum with Velunema Vorax in the Ink Wine, the cult's parasite research, the misuse of the Acceptance Tone, and the human experimentation involving three follow-up treatment patients. The findings shall be disclosed to the victims' families, and the three patients shall be recognized as victims.

<b>Disclosure of Victim Records</b>

To preserve the complete chain of events, the transfer shall also include records identifying Seo Hyeonju as a victim of sexual assault committed through the use of the Acceptance Tone, together with records of her creation of Velunema Vorax. Partial reporting may cause her to be falsely portrayed as the architect of the 227 deaths.

<b>Contract Status</b>

This transfer shall be recorded as an unauthorized disclosure of restricted records. The contractor's appointment shall be terminated, and an investigation into the disclosure shall begin.",
            "EXTERNAL RECORD TRANSFER",
            EnglishStages,
            "The records have been transferred.");
    }

    private static EndingChoiceReportDataSO.LocalizedDocument CreateDocument(
        string title,
        string body,
        string transmissionTitle,
        IReadOnlyList<string> stages,
        string completionMessage)
    {
        var document = new EndingChoiceReportDataSO.LocalizedDocument();
        document.Editor_Configure(
            title,
            body,
            transmissionTitle,
            stages,
            completionMessage);
        return document;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
        string name = System.IO.Path.GetFileName(path);
        if (!string.IsNullOrEmpty(parent))
            EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }
}
#endif
