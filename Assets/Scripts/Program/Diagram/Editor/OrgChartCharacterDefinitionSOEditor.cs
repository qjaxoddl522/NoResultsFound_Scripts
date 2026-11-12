using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;

[CustomEditor(typeof(OrgChartCharacterDefinitionSO))]
public sealed class OrgChartCharacterDefinitionSOEditor : Editor
{
    private SerializedProperty definitionId;
    private SerializedProperty localeAnswers;

    private void OnEnable()
    {
        definitionId = serializedObject.FindProperty("definitionId");
        localeAnswers = serializedObject.FindProperty("localeAnswers");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        IReadOnlyList<Locale> projectLocales = LocalizationEditorSettings.GetLocales();
        AddMissingLocales(projectLocales);

        EditorGUILayout.PropertyField(definitionId, new GUIContent("Definition ID"));
        EditorGUILayout.Space(6f);
        EditorGUILayout.HelpBox(
            "Project Locales are added automatically. Element 0 is displayed after a correct answer; later elements are additional accepted answers.",
            MessageType.Info);

        for (int i = 0; i < localeAnswers.arraySize; i++)
        {
            SerializedProperty answerSet = localeAnswers.GetArrayElementAtIndex(i);
            SerializedProperty localeProperty = answerSet.FindPropertyRelative("locale");
            SerializedProperty nicknameAnswers = answerSet.FindPropertyRelative("nicknameAnswers");
            SerializedProperty roleAnswers = answerSet.FindPropertyRelative("roleAnswers");
            Locale locale = localeProperty.objectReferenceValue as Locale;

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField(GetLocaleLabel(locale), EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.PropertyField(localeProperty);

            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(nicknameAnswers, new GUIContent("Nickname Answers"), true);
            EditorGUILayout.PropertyField(roleAnswers, new GUIContent("Role Answers"), true);
            EditorGUI.indentLevel--;

            if (locale == null || !ContainsLocale(projectLocales, locale))
            {
                EditorGUILayout.HelpBox(
                    "This Locale is no longer registered in the project. Its answers are preserved.",
                    MessageType.Warning);
            }
        }

        serializedObject.ApplyModifiedProperties();
    }

    private void AddMissingLocales(IReadOnlyList<Locale> projectLocales)
    {
        for (int i = 0; i < projectLocales.Count; i++)
        {
            Locale locale = projectLocales[i];
            if (locale == null || ContainsSerializedLocale(locale))
                continue;

            int index = localeAnswers.arraySize;
            localeAnswers.arraySize++;
            SerializedProperty answerSet = localeAnswers.GetArrayElementAtIndex(index);
            answerSet.FindPropertyRelative("locale").objectReferenceValue = locale;
            answerSet.FindPropertyRelative("nicknameAnswers").arraySize = 0;
            answerSet.FindPropertyRelative("roleAnswers").arraySize = 0;
        }
    }

    private bool ContainsSerializedLocale(Locale locale)
    {
        for (int i = 0; i < localeAnswers.arraySize; i++)
        {
            Object storedLocale = localeAnswers.GetArrayElementAtIndex(i)
                .FindPropertyRelative("locale")
                .objectReferenceValue;
            if (storedLocale == locale)
                return true;
        }

        return false;
    }

    private static bool ContainsLocale(IReadOnlyList<Locale> locales, Locale targetLocale)
    {
        for (int i = 0; i < locales.Count; i++)
        {
            if (locales[i] == targetLocale)
                return true;
        }

        return false;
    }

    private static string GetLocaleLabel(Locale locale)
    {
        return locale == null
            ? "Missing Locale"
            : $"{locale.LocaleName} [{locale.Identifier.Code}]";
    }
}
