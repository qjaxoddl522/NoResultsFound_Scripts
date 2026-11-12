using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(OrgChartCard))]
public class OrgChartCardEditor : Editor
{
    private SerializedProperty definition;
    private SerializedProperty portrait;
    private SerializedProperty inputCaretBlinkRate;
    private SerializedProperty correctAnswerCellColor;
    private SerializedProperty portraitImage;
    private SerializedProperty nameText;
    private SerializedProperty departmentText;
    private SerializedProperty nicknameInput;
    private SerializedProperty roleInput;
    private bool showUiReferences;

    private void OnEnable()
    {
        definition = serializedObject.FindProperty("definition");
        portrait = serializedObject.FindProperty("portrait");
        inputCaretBlinkRate = serializedObject.FindProperty("inputCaretBlinkRate");
        correctAnswerCellColor = serializedObject.FindProperty("correctAnswerCellColor");
        portraitImage = serializedObject.FindProperty("portraitImage");
        nameText = serializedObject.FindProperty("nameText");
        departmentText = serializedObject.FindProperty("departmentText");
        nicknameInput = serializedObject.FindProperty("nicknameInput");
        roleInput = serializedObject.FindProperty("roleInput");
    }

    public override void OnInspectorGUI()
    {
        OrgChartCard card = (OrgChartCard)target;
        serializedObject.Update();

        EditorGUILayout.LabelField("Person Row Data", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(definition, new GUIContent("Character Definition"));
        EditorGUILayout.PropertyField(portrait);

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Input Settings", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(inputCaretBlinkRate, new GUIContent("Caret Blink Rate"));
        EditorGUILayout.PropertyField(correctAnswerCellColor, new GUIContent("Correct Answer Cell Color"));

        EditorGUILayout.Space(8f);
        showUiReferences = EditorGUILayout.Foldout(showUiReferences, "UI References", true);
        if (showUiReferences)
        {
            EditorGUILayout.PropertyField(portraitImage);
            EditorGUILayout.PropertyField(nameText);
            EditorGUILayout.PropertyField(departmentText);
            EditorGUILayout.PropertyField(nicknameInput);
            EditorGUILayout.PropertyField(roleInput);
        }

        serializedObject.ApplyModifiedProperties();

        DrawValidation(card);
    }

    private static void DrawValidation(OrgChartCard card)
    {
        bool hasIssue = false;
        foreach (string message in card.GetValidationMessages())
        {
            hasIssue = true;
            EditorGUILayout.HelpBox(message, MessageType.Warning);
        }

        if (!hasIssue)
            EditorGUILayout.HelpBox("No validation issues found for this row.", MessageType.Info);
    }

}
