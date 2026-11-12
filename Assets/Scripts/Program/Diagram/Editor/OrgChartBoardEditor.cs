using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(OrgChartBoard))]
public class OrgChartBoardEditor : Editor
{
    private SerializedProperty saveId;
    private SerializedProperty cardRoot;
    private SerializedProperty cards;

    private void OnEnable()
    {
        saveId = serializedObject.FindProperty("saveId");
        cardRoot = serializedObject.FindProperty("cardRoot");
        cards = serializedObject.FindProperty("cards");
    }

    public override void OnInspectorGUI()
    {
        OrgChartBoard board = (OrgChartBoard)target;
        serializedObject.Update();

        EditorGUILayout.LabelField("Program Diagram Table", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(saveId);
        EditorGUILayout.PropertyField(cardRoot);
        EditorGUILayout.PropertyField(cards);
        serializedObject.ApplyModifiedProperties();

        EditorGUILayout.Space(8f);
        if (GUILayout.Button("Collect Rows"))
            ApplyToTargets("Collect Org Chart Rows", selected => selected.Editor_CollectCards());

        DrawValidation(board);
    }

    private static void DrawValidation(OrgChartBoard board)
    {
        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Validation", EditorStyles.boldLabel);
        List<OrgChartBoardValidationIssue> issues = board.ValidateBoard();

        if (issues.Count == 0)
        {
            EditorGUILayout.HelpBox("No validation issues found.", MessageType.Info);
            return;
        }

        for (int i = 0; i < issues.Count; i++)
        {
            OrgChartBoardValidationIssue issue = issues[i];
            MessageType type = issue.Severity == OrgChartBoardValidationSeverity.Error
                ? MessageType.Error
                : issue.Severity == OrgChartBoardValidationSeverity.Warning
                    ? MessageType.Warning
                    : MessageType.Info;

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.HelpBox(issue.Message, type);
                if (issue.Card != null && GUILayout.Button("Select", GUILayout.Width(64f)))
                    Selection.activeObject = issue.Card.gameObject;
            }
        }
    }

    private void ApplyToTargets(string undoName, System.Action<OrgChartBoard> action)
    {
        for (int i = 0; i < targets.Length; i++)
        {
            OrgChartBoard board = targets[i] as OrgChartBoard;
            if (board == null)
                continue;

            Undo.RegisterFullObjectHierarchyUndo(board.gameObject, undoName);
            action(board);
            EditorUtility.SetDirty(board);
        }
    }
}
