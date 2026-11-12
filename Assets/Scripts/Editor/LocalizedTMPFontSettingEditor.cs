using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;

[CustomEditor(typeof(LocalizedTMPFontSetting))]
public sealed class LocalizedTMPFontSettingEditor : Editor
{
    private const string KoreanLanguageCode = "ko";

    private SerializedProperty localeFontSizes;

    private void OnEnable()
    {
        localeFontSizes = serializedObject.FindProperty("localeFontSizes");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        List<Locale> locales = GetNonKoreanLocales();
        SynchronizeLocaleEntries(locales);

        EditorGUILayout.LabelField("Locale Text Styles", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Korean uses the TMP component's original font size, character spacing and Wrap Mix. " +
            "Other locales can optionally override character spacing and Wrap Mix. " +
            "Wrap Mix: 0 distributes extra space between words; 1 distributes it between characters " +
            "(Justified / Flush alignment).",
            MessageType.Info);

        if (locales.Count == 0)
        {
            EditorGUILayout.LabelField("No additional locales are configured.", EditorStyles.miniLabel);
        }
        else
        {
            for (int i = 0; i < localeFontSizes.arraySize; i++)
            {
                SerializedProperty entry = localeFontSizes.GetArrayElementAtIndex(i);
                SerializedProperty localeCode = entry.FindPropertyRelative("localeCode");
                SerializedProperty fontSize = entry.FindPropertyRelative("fontSize");
                SerializedProperty overrideCharacterSpacing = entry.FindPropertyRelative("overrideCharacterSpacing");
                SerializedProperty characterSpacing = entry.FindPropertyRelative("characterSpacing");
                SerializedProperty overrideWrapMix = entry.FindPropertyRelative("overrideWrapMix");
                SerializedProperty wrapMix = entry.FindPropertyRelative("wrapMix");
                Locale locale = FindLocale(locales, localeCode.stringValue);
                string localeLabel = GetLocaleLabel(locale, localeCode.stringValue);

                EditorGUILayout.Space(2f);
                EditorGUILayout.LabelField(localeLabel, EditorStyles.boldLabel);
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(fontSize, new GUIContent("Font Size"));
                EditorGUILayout.PropertyField(
                    overrideCharacterSpacing,
                    new GUIContent("Override Character Spacing"));
                if (overrideCharacterSpacing.boolValue)
                    EditorGUILayout.PropertyField(characterSpacing, new GUIContent("Character Spacing"));
                EditorGUILayout.PropertyField(overrideWrapMix, new GUIContent("Override Wrap Mix"));
                if (overrideWrapMix.boolValue)
                    EditorGUILayout.Slider(wrapMix, 0f, 1f, new GUIContent("Wrap Mix (W <-> C)"));
                EditorGUI.indentLevel--;
            }
        }

        bool changed = serializedObject.ApplyModifiedProperties();
        if (changed && Application.isPlaying)
        {
            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] is LocalizedTMPFontSetting component)
                    component.Refresh();
            }
        }
    }

    private void SynchronizeLocaleEntries(List<Locale> locales)
    {
        if (locales.Count == 0 || HasSameLocaleOrder(locales))
            return;

        Dictionary<string, float> existingSizes = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, bool> existingSpacingOverrides = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, float> existingSpacings = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, bool> existingWrapMixOverrides = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, float> existingWrapMixes = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < localeFontSizes.arraySize; i++)
        {
            SerializedProperty entry = localeFontSizes.GetArrayElementAtIndex(i);
            string localeCode = entry.FindPropertyRelative("localeCode").stringValue;
            if (!string.IsNullOrEmpty(localeCode) && !existingSizes.ContainsKey(localeCode))
            {
                existingSizes.Add(localeCode, entry.FindPropertyRelative("fontSize").floatValue);
                existingSpacingOverrides.Add(
                    localeCode,
                    entry.FindPropertyRelative("overrideCharacterSpacing").boolValue);
                existingSpacings.Add(
                    localeCode,
                    entry.FindPropertyRelative("characterSpacing").floatValue);
                existingWrapMixOverrides.Add(localeCode, entry.FindPropertyRelative("overrideWrapMix").boolValue);
                existingWrapMixes.Add(localeCode, entry.FindPropertyRelative("wrapMix").floatValue);
            }
        }

        localeFontSizes.arraySize = locales.Count;
        float defaultFontSize = GetTargetFontSize();
        float defaultCharacterSpacing = GetTargetCharacterSpacing();
        float defaultWrapMix = GetTargetWrapMix();
        for (int i = 0; i < locales.Count; i++)
        {
            string localeCode = locales[i].Identifier.Code;
            SerializedProperty entry = localeFontSizes.GetArrayElementAtIndex(i);
            entry.FindPropertyRelative("localeCode").stringValue = localeCode;
            entry.FindPropertyRelative("fontSize").floatValue = existingSizes.TryGetValue(localeCode, out float existingSize)
                ? existingSize
                : defaultFontSize;
            entry.FindPropertyRelative("overrideCharacterSpacing").boolValue =
                existingSpacingOverrides.TryGetValue(localeCode, out bool existingSpacingOverride)
                && existingSpacingOverride;
            entry.FindPropertyRelative("characterSpacing").floatValue =
                existingSpacings.TryGetValue(localeCode, out float existingSpacing)
                    ? existingSpacing
                    : defaultCharacterSpacing;
            entry.FindPropertyRelative("overrideWrapMix").boolValue =
                existingWrapMixOverrides.TryGetValue(localeCode, out bool existingWrapMixOverride)
                && existingWrapMixOverride;
            entry.FindPropertyRelative("wrapMix").floatValue =
                existingWrapMixes.TryGetValue(localeCode, out float existingWrapMix)
                    ? existingWrapMix
                    : defaultWrapMix;
        }
    }

    private float GetTargetFontSize()
    {
        LocalizedTMPFontSetting component = target as LocalizedTMPFontSetting;
        TMP_Text text = component != null ? component.GetComponent<TMP_Text>() : null;
        if (text == null)
            return 18f;

        float configuredFontSize = text.enableAutoSizing && text.fontSizeMax > 0f
            ? text.fontSizeMax
            : text.fontSize;
        return Mathf.Max(1f, configuredFontSize);
    }

    private float GetTargetCharacterSpacing()
    {
        LocalizedTMPFontSetting component = target as LocalizedTMPFontSetting;
        TMP_Text text = component != null ? component.GetComponent<TMP_Text>() : null;
        return text != null ? text.characterSpacing : 0f;
    }

    private float GetTargetWrapMix()
    {
        LocalizedTMPFontSetting component = target as LocalizedTMPFontSetting;
        TMP_Text text = component != null ? component.GetComponent<TMP_Text>() : null;
        return text != null ? text.wordWrappingRatios : 0.4f;
    }

    private bool HasSameLocaleOrder(List<Locale> locales)
    {
        if (localeFontSizes.arraySize != locales.Count)
            return false;

        for (int i = 0; i < locales.Count; i++)
        {
            string storedCode = localeFontSizes.GetArrayElementAtIndex(i)
                .FindPropertyRelative("localeCode")
                .stringValue;
            if (!string.Equals(storedCode, locales[i].Identifier.Code, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }

    private static List<Locale> GetNonKoreanLocales()
    {
        List<Locale> result = new List<Locale>();
        HashSet<string> localeCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        IReadOnlyList<Locale> projectLocales = LocalizationEditorSettings.GetLocales();

        for (int i = 0; i < projectLocales.Count; i++)
        {
            Locale locale = projectLocales[i];
            if (locale == null)
                continue;

            string localeCode = locale.Identifier.Code;
            if (string.IsNullOrEmpty(localeCode) || IsKorean(localeCode) || !localeCodes.Add(localeCode))
                continue;

            result.Add(locale);
        }

        return result;
    }

    private static Locale FindLocale(List<Locale> locales, string localeCode)
    {
        for (int i = 0; i < locales.Count; i++)
        {
            Locale locale = locales[i];
            if (locale != null && string.Equals(locale.Identifier.Code, localeCode, StringComparison.OrdinalIgnoreCase))
                return locale;
        }

        return null;
    }

    private static string GetLocaleLabel(Locale locale, string localeCode)
    {
        if (locale == null || string.IsNullOrWhiteSpace(locale.LocaleName))
            return localeCode;

        return $"{locale.LocaleName} [{localeCode}]";
    }

    private static bool IsKorean(string localeCode)
    {
        return string.Equals(localeCode, KoreanLanguageCode, StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrEmpty(localeCode)
                && localeCode.StartsWith(KoreanLanguageCode + "-", StringComparison.OrdinalIgnoreCase));
    }
}
