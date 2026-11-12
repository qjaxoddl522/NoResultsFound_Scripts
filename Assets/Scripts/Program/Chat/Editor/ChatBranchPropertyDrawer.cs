#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

[CustomPropertyDrawer(typeof(ChatBranch))]
public class ChatBranchPropertyDrawer : PropertyDrawer
{
    private const string BaseFieldLabelClass = "unity-base-field__label";
    private const string BaseFieldInputClass = "unity-base-field__input";
    private const string TextInputClass = "unity-text-input";
    private const string HelpBoxLabelClass = "unity-help-box__label";

    public static event System.Action BranchKindChanged;

    private static readonly List<string> BranchKindLabels = new List<string>
    {
        "입력",
        "사진 전송",
        "조직도 전송",
        "정답 입력"
    };

    private static Color TextColor => EditorGUIUtility.isProSkin
        ? new Color(0.82f, 0.82f, 0.82f, 1f)
        : new Color(0.12f, 0.12f, 0.12f, 1f);
    private static Color BorderColor => EditorGUIUtility.isProSkin
        ? new Color(1f, 1f, 1f, 0.12f)
        : new Color(0f, 0f, 0f, 0.18f);
    private static Color BackgroundColor => EditorGUIUtility.isProSkin
        ? new Color(1f, 1f, 1f, 0.03f)
        : new Color(0.84f, 0.84f, 0.84f, 1f);
    private static Color InputBackgroundColor => EditorGUIUtility.isProSkin
        ? new Color(0.20f, 0.20f, 0.20f, 1f)
        : new Color(0.94f, 0.94f, 0.94f, 1f);
    private static Color InputBorderColor => EditorGUIUtility.isProSkin
        ? new Color(1f, 1f, 1f, 0.08f)
        : new Color(0f, 0f, 0f, 0.16f);
    private static Color HelpBoxBackgroundColor => EditorGUIUtility.isProSkin
        ? new Color(1f, 1f, 1f, 0.05f)
        : new Color(1f, 1f, 1f, 0.72f);

    public override VisualElement CreatePropertyGUI(SerializedProperty property)
    {
        var root = new VisualElement
        {
            style =
            {
                marginTop = 4f,
                marginBottom = 6f,
                paddingLeft = 4f,
                paddingRight = 4f,
                paddingTop = 4f,
                paddingBottom = 4f,
                borderLeftWidth = 1f,
                borderRightWidth = 1f,
                borderTopWidth = 1f,
                borderBottomWidth = 1f,
                borderLeftColor = BorderColor,
                borderRightColor = BorderColor,
                borderTopColor = BorderColor,
                borderBottomColor = BorderColor,
                backgroundColor = BackgroundColor,
                color = TextColor
            }
        };

        SerializedProperty kind = property.FindPropertyRelative("kind");
        int selectedIndex = Mathf.Clamp(kind != null ? kind.enumValueIndex : 0, 0, BranchKindLabels.Count - 1);
        var typeDropdown = new PopupField<string>(BranchKindLabels, selectedIndex) { label = "종류" };
        root.Add(typeDropdown);

        var fieldsRoot = new VisualElement();
        root.Add(fieldsRoot);

        typeDropdown.RegisterValueChangedCallback(evt =>
        {
            if (kind == null)
                return;

            int nextIndex = BranchKindLabels.IndexOf(evt.newValue);

            if (nextIndex < 0)
                nextIndex = 0;

            kind.serializedObject.Update();
            kind.enumValueIndex = nextIndex;
            kind.serializedObject.ApplyModifiedProperties();
            RebuildFields(fieldsRoot, property);
            BranchKindChanged?.Invoke();
        });

        RebuildFields(fieldsRoot, property);
        ApplyTheme(root);
        return root;
    }

    private static void RebuildFields(VisualElement root, SerializedProperty property)
    {
        root.Clear();

        SerializedProperty kind = property.FindPropertyRelative("kind");
        SerializedProperty delay = property.FindPropertyRelative("delay");
        SerializedProperty choices = property.FindPropertyRelative("choices");
        SerializedProperty pictureRoutes = property.FindPropertyRelative("pictureRoutes");
        SerializedProperty textAnswer = property.FindPropertyRelative("textAnswer");
        ChatBranchKind branchKind = kind != null ? (ChatBranchKind)kind.enumValueIndex : ChatBranchKind.Choice;

        root.Add(new PropertyField(delay, "분기 지연(초)"));

        switch (branchKind)
        {
            case ChatBranchKind.PictureSubmission:
                root.Add(new PropertyField(pictureRoutes, "특정 사진들"));
                root.Add(new HelpBox("배열의 각 사진마다 포트가 하나씩 생기고, 추가로 '기타' 포트가 생깁니다. 플레이어는 사진만 전송합니다.", HelpBoxMessageType.Info));
                break;

            case ChatBranchKind.OrgChartSubmission:
                root.Add(new HelpBox("그래프에서 '정답' 포트와 '오답' 포트를 연결하세요. 현재까지 공개된 조직도 정보가 정답인지로만 판정합니다.", HelpBoxMessageType.Info));
                break;

            case ChatBranchKind.TextAnswer:
                root.Add(new PropertyField(textAnswer, "정답 입력"));
                root.Add(new HelpBox("플레이어가 Accepted Answers 중 하나를 직접 입력하면, Suffix Text는 이후 아무 글자 입력으로 자동 타이핑됩니다. 백스페이스로 직접 입력과 접미사 모두 지울 수 있습니다.", HelpBoxMessageType.Info));
                break;

            default:
                root.Add(new PropertyField(choices, "조건별 입력 텍스트"));
                root.Add(new HelpBox("플레이어가 고르는 버튼은 만들지 않습니다. 조건이 맞는 첫 번째 텍스트가 자동 입력 대상이 되고, 조건 없는 항목은 기본값으로 사용됩니다.", HelpBoxMessageType.Info));
                break;
        }

        ApplyTheme(root);
    }

    private static void ApplyTheme(VisualElement root)
    {
        root.Query<Label>().ForEach(label => label.style.color = TextColor);
        root.Query<VisualElement>(className: BaseFieldLabelClass).ForEach(label => label.style.color = TextColor);
        root.Query<VisualElement>(className: BaseFieldInputClass).ForEach(ApplyInputTheme);
        root.Query<VisualElement>(className: TextInputClass).ForEach(ApplyInputTheme);
        root.Query<HelpBox>().ForEach(ApplyHelpBoxTheme);
        root.Query<Label>(className: HelpBoxLabelClass).ForEach(label => label.style.color = TextColor);
        root.schedule.Execute(() =>
        {
            root.Query<Label>().ForEach(label => label.style.color = TextColor);
            root.Query<VisualElement>(className: BaseFieldLabelClass).ForEach(label => label.style.color = TextColor);
            root.Query<VisualElement>(className: BaseFieldInputClass).ForEach(ApplyInputTheme);
            root.Query<VisualElement>(className: TextInputClass).ForEach(ApplyInputTheme);
            root.Query<HelpBox>().ForEach(ApplyHelpBoxTheme);
            root.Query<Label>(className: HelpBoxLabelClass).ForEach(label => label.style.color = TextColor);
        }).ExecuteLater(0);
    }

    private static void ApplyInputTheme(VisualElement input)
    {
        input.style.backgroundColor = InputBackgroundColor;
        input.style.borderLeftColor = InputBorderColor;
        input.style.borderRightColor = InputBorderColor;
        input.style.borderTopColor = InputBorderColor;
        input.style.borderBottomColor = InputBorderColor;
        input.style.color = TextColor;
    }

    private static void ApplyHelpBoxTheme(HelpBox helpBox)
    {
        helpBox.style.backgroundColor = HelpBoxBackgroundColor;
        helpBox.style.color = TextColor;
        helpBox.style.borderLeftColor = InputBorderColor;
        helpBox.style.borderRightColor = InputBorderColor;
        helpBox.style.borderTopColor = InputBorderColor;
        helpBox.style.borderBottomColor = InputBorderColor;
    }
}
#endif
