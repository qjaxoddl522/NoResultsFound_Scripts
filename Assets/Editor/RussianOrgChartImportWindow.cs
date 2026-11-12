using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

public sealed class RussianOrgChartImportWindow : EditorWindow
{
    [SerializeField] private string workbookPath = "";
    private RussianOrgChartImport.Plan plan;
    private TextField fileField, resultField;
    private Button applyButton;

    [MenuItem("Tools/Importer/Russian Org Chart (Excel)")]
    public static void Open() => GetWindow<RussianOrgChartImportWindow>("러시아어 조직도 가져오기");

    public void CreateGUI()
    {
        minSize = new Vector2(720, 500);
        rootVisualElement.Clear();
        rootVisualElement.Add(new HelpBox(
            "Deduction_OrgChart의 러시아어 닉네임·직책 정답만 적용합니다. 엑셀 한국어는 검사 기준에서 제외합니다.\n" +
            "허용 표기를 원문 그대로 적용합니다. 커뮤니티 번역과 정답 판정 방식은 변경하지 않습니다.", HelpBoxMessageType.Info));
        fileField = new TextField("원본 엑셀") { value = workbookPath };
        fileField.RegisterValueChangedCallback(e =>
        {
            workbookPath = e.newValue;
            plan = null;
            applyButton?.SetEnabled(false);
        });
        rootVisualElement.Add(fileField);
        var actions = new VisualElement();
        actions.style.flexDirection = FlexDirection.Row;
        actions.Add(new Button(() =>
        {
            string path = EditorUtility.OpenFilePanel("러시아어 마스터 엑셀 선택", "", "xlsx");
            if (!string.IsNullOrEmpty(path)) fileField.value = path;
        }) { text = "엑셀 선택" });
        actions.Add(new Button(() => Run(() =>
        {
            plan = RussianOrgChartImport.Inspect(workbookPath);
            applyButton.SetEnabled(plan.Errors.Count == 0 && plan.Changes.Count > 0);
            return plan.Report;
        })) { text = "검사 / 변경 내역" });
        applyButton = new Button(() => Run(() =>
        {
            string result = RussianOrgChartImport.Apply(plan);
            plan = null;
            applyButton.SetEnabled(false);
            return result;
        })) { text = "러시아어 적용" };
        applyButton.SetEnabled(false);
        actions.Add(applyButton);
        actions.Add(new Button(() =>
        {
            if (EditorUtility.DisplayDialog("마지막 조직도 가져오기 복원",
                "적용 직전의 조직도 에셋을 복원합니다. 적용 이후 변경된 에셋이 있으면 중단합니다.", "복원", "취소"))
                Run(() =>
                {
                    plan = null;
                    applyButton.SetEnabled(false);
                    return RussianOrgChartImport.RestoreLast();
                });
        }) { text = "마지막 적용 되돌리기" });
        rootVisualElement.Add(actions);
        resultField = new TextField { multiline = true, isReadOnly = true };
        resultField.style.flexGrow = 1;
        resultField.verticalScrollerVisibility = ScrollerVisibility.Auto;
        rootVisualElement.Add(resultField);
    }

    private void Run(Func<string> action)
    {
        try { resultField.value = action(); }
        catch (Exception error)
        {
            plan = null;
            applyButton.SetEnabled(false);
            resultField.value = "중단: " + error.Message;
        }
    }
}
