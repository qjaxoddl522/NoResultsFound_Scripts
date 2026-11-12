#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

[CustomPropertyDrawer(typeof(ChatChoice))]
public class ChatChoicePropertyDrawer : PropertyDrawer
{
    private const string BaseFieldLabelClass = "unity-base-field__label";
    private const string BaseFieldInputClass = "unity-base-field__input";
    private const string TextInputClass = "unity-text-input";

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

        root.Add(new PropertyField(property.FindPropertyRelative("choiceId"), "응답 Id"));
        root.Add(new PropertyField(property.FindPropertyRelative("text"), "입력 텍스트"));
        root.Add(new PropertyField(property.FindPropertyRelative("conditions"), "조건"));
        root.Add(new PropertyField(
            property.FindPropertyRelative("deferInputUntilConditionsMet"),
            "조건 충족 전 입력 숨김"));
        root.Add(new HelpBox(
            "조건이 맞으면 이 텍스트가 자동 입력됩니다. 조건이 있는 항목은 그래프에 성공/실패 포트가 생기며, 실패 시 텍스트를 전송하지 않고 실패 포트로 이동합니다.",
            HelpBoxMessageType.Info));

        ApplyTheme(root);
        return root;
    }

    private static void ApplyTheme(VisualElement root)
    {
        root.Query<Label>().ForEach(label => label.style.color = TextColor);
        root.Query<VisualElement>(className: BaseFieldLabelClass).ForEach(label => label.style.color = TextColor);
        root.Query<VisualElement>(className: BaseFieldInputClass).ForEach(ApplyInputTheme);
        root.Query<VisualElement>(className: TextInputClass).ForEach(ApplyInputTheme);
        root.schedule.Execute(() =>
        {
            root.Query<Label>().ForEach(label => label.style.color = TextColor);
            root.Query<VisualElement>(className: BaseFieldLabelClass).ForEach(label => label.style.color = TextColor);
            root.Query<VisualElement>(className: BaseFieldInputClass).ForEach(ApplyInputTheme);
            root.Query<VisualElement>(className: TextInputClass).ForEach(ApplyInputTheme);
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
}
#endif
