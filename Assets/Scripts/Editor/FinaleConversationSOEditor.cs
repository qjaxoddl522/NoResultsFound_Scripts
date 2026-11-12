#if UNITY_EDITOR
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

[CustomEditor(typeof(FinaleConversationSO))]
public sealed class FinaleConversationSOEditor : Editor
{
    private SerializedProperty dialogueEntries;
    private SerializedProperty minimumSubmissionCount;
    private SerializedProperty minimumTotalCharacterCount;
    private SerializedProperty entryFadeDuration;
    private SerializedProperty blackoutDuration;
    private ReorderableList entryList;

    private void OnEnable()
    {
        dialogueEntries = serializedObject.FindProperty("dialogueEntries");
        minimumSubmissionCount = serializedObject.FindProperty("minimumSubmissionCount");
        minimumTotalCharacterCount = serializedObject.FindProperty("minimumTotalCharacterCount");
        entryFadeDuration = serializedObject.FindProperty("entryFadeDuration");
        blackoutDuration = serializedObject.FindProperty("blackoutDuration");

        entryList = new ReorderableList(serializedObject, dialogueEntries, true, true, true, true)
        {
            drawHeaderCallback = rect => EditorGUI.LabelField(rect, "Dialogue Entries (top to bottom)"),
            drawElementCallback = DrawEntry,
            elementHeightCallback = GetEntryHeight,
            onAddCallback = AddEntry
        };
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        using (new EditorGUI.DisabledScope(true))
            EditorGUILayout.ObjectField("Script", MonoScript.FromScriptableObject((FinaleConversationSO)target), typeof(MonoScript), false);

        EditorGUILayout.HelpBox(
            "Sequence entries play from top to bottom. OnSubmission entries play after the matching free-input count. "
            + "OnCompletion entries play when both completion requirements are met. Drag entries to reorder them.",
            MessageType.Info);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Expand All"))
                SetExpanded(true);
            if (GUILayout.Button("Collapse All"))
                SetExpanded(false);
        }

        entryList.DoLayoutList();

        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("Free Input Completion", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(minimumSubmissionCount);
        EditorGUILayout.PropertyField(minimumTotalCharacterCount);

        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("Scene Timing", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(entryFadeDuration);
        EditorGUILayout.PropertyField(blackoutDuration);

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawEntry(Rect rect, int index, bool isActive, bool isFocused)
    {
        SerializedProperty entry = dialogueEntries.GetArrayElementAtIndex(index);
        rect.y += 2f;
        rect.height = EditorGUI.GetPropertyHeight(entry, true);
        EditorGUI.PropertyField(rect, entry, BuildEntryLabel(entry, index), true);
    }

    private float GetEntryHeight(int index)
    {
        SerializedProperty entry = dialogueEntries.GetArrayElementAtIndex(index);
        return EditorGUI.GetPropertyHeight(entry, true) + 6f;
    }

    private void AddEntry(ReorderableList list)
    {
        int newIndex = dialogueEntries.arraySize;
        dialogueEntries.arraySize++;
        SerializedProperty entry = dialogueEntries.GetArrayElementAtIndex(newIndex);

        entry.FindPropertyRelative("editorLabel").stringValue = $"Dialogue {newIndex + 1:00}";
        entry.FindPropertyRelative("enabled").boolValue = true;
        entry.FindPropertyRelative("execution").enumValueIndex = (int)FinaleEntryExecution.Sequence;
        entry.FindPropertyRelative("submissionIndex").intValue = 1;
        entry.FindPropertyRelative("completionPlayback").enumValueIndex = (int)FinaleCompletionPlayback.Always;
        entry.FindPropertyRelative("speaker").enumValueIndex = (int)FinaleSpeaker.KimSeonghyeon;
        entry.FindPropertyRelative("inputMode").enumValueIndex = (int)FinaleInputMode.Automatic;
        entry.FindPropertyRelative("presentationMode").enumValueIndex = (int)FinalePresentationMode.Typewriter;
        entry.FindPropertyRelative("line").FindPropertyRelative("fallbackKorean").stringValue = string.Empty;
        entry.FindPropertyRelative("repeatUntilCompletion").boolValue = false;
        entry.FindPropertyRelative("countTowardCompletion").boolValue = false;
        entry.FindPropertyRelative("delayBefore").floatValue = 0f;
        entry.FindPropertyRelative("characterInterval").floatValue = 0.045f;
        entry.FindPropertyRelative("holdAfter").floatValue = 2f;
        entry.FindPropertyRelative("subtitleLifetime").floatValue = 8f;
        entry.isExpanded = true;

        list.index = newIndex;
    }

    private static GUIContent BuildEntryLabel(SerializedProperty entry, int index)
    {
        string customLabel = entry.FindPropertyRelative("editorLabel").stringValue;
        string execution = entry.FindPropertyRelative("execution").enumDisplayNames[
            entry.FindPropertyRelative("execution").enumValueIndex];
        string speaker = entry.FindPropertyRelative("speaker").enumDisplayNames[
            entry.FindPropertyRelative("speaker").enumValueIndex];
        string inputMode = entry.FindPropertyRelative("inputMode").enumDisplayNames[
            entry.FindPropertyRelative("inputMode").enumValueIndex];
        string presentation = entry.FindPropertyRelative("presentationMode").enumDisplayNames[
            entry.FindPropertyRelative("presentationMode").enumValueIndex];

        string name = string.IsNullOrWhiteSpace(customLabel)
            ? $"Dialogue {index + 1:00}"
            : customLabel;
        return new GUIContent($"{index + 1:00}. {name}  [{execution} / {speaker} / {inputMode} / {presentation}]");
    }

    private void SetExpanded(bool expanded)
    {
        for (int i = 0; i < dialogueEntries.arraySize; i++)
            dialogueEntries.GetArrayElementAtIndex(i).isExpanded = expanded;
    }
}
#endif
