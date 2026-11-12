using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;

[CustomEditor(typeof(LocalizedFontProfile))]
public sealed class LocalizedFontProfileEditor : Editor
{
    private SerializedProperty localeCode;

    private void OnEnable()
    {
        localeCode = serializedObject.FindProperty("localeCode");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUI.BeginDisabledGroup(true);
        EditorGUILayout.ObjectField(
            "Script",
            MonoScript.FromScriptableObject((LocalizedFontProfile)target),
            typeof(LocalizedFontProfile),
            false);
        EditorGUI.EndDisabledGroup();

        DrawLocalePopup();
        DrawPropertiesExcluding(serializedObject, "m_Script", "localeCode");

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawLocalePopup()
    {
        List<Locale> locales = GetProjectLocales();
        if (locales.Count == 0)
        {
            EditorGUILayout.HelpBox(
                "No Locale is registered in the project's Localization Settings.",
                MessageType.Warning);
            return;
        }

        string currentCode = localeCode.stringValue;
        int currentIndex = FindLocaleIndex(locales, currentCode);
        bool currentLocaleIsMissing = currentIndex < 0;
        int optionOffset = currentLocaleIsMissing ? 1 : 0;
        string[] labels = new string[locales.Count + optionOffset];

        if (currentLocaleIsMissing)
            labels[0] = $"Missing Locale [{currentCode}]";

        for (int i = 0; i < locales.Count; i++)
            labels[i + optionOffset] = GetLocaleLabel(locales[i]);

        int displayedIndex = currentLocaleIsMissing ? 0 : currentIndex;
        EditorGUI.BeginChangeCheck();
        int selectedIndex = EditorGUILayout.Popup("Target Locale", displayedIndex, labels);
        if (EditorGUI.EndChangeCheck() && selectedIndex >= optionOffset)
            localeCode.stringValue = locales[selectedIndex - optionOffset].Identifier.Code;

        if (currentLocaleIsMissing)
        {
            EditorGUILayout.HelpBox(
                $"Locale '{currentCode}' is not currently registered. Add it to Localization Settings "
                + "or select one of the registered Locales above.",
                MessageType.Warning);
        }
    }

    private static List<Locale> GetProjectLocales()
    {
        List<Locale> result = new List<Locale>();
        HashSet<string> codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        IReadOnlyList<Locale> projectLocales = LocalizationEditorSettings.GetLocales();

        for (int i = 0; i < projectLocales.Count; i++)
        {
            Locale locale = projectLocales[i];
            if (locale == null)
                continue;

            string code = locale.Identifier.Code;
            if (!string.IsNullOrWhiteSpace(code) && codes.Add(code))
                result.Add(locale);
        }

        return result;
    }

    private static int FindLocaleIndex(IReadOnlyList<Locale> locales, string localeCode)
    {
        for (int i = 0; i < locales.Count; i++)
        {
            if (string.Equals(
                    locales[i].Identifier.Code,
                    localeCode,
                    StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return -1;
    }

    private static string GetLocaleLabel(Locale locale)
    {
        string code = locale.Identifier.Code;
        return string.IsNullOrWhiteSpace(locale.LocaleName)
            ? code
            : $"{locale.LocaleName} [{code}]";
    }
}
