using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(SoundEventRouter))]
public sealed class SoundEventRouterEditor : Editor
{
    private static bool showInteractableTypes = true;
    private static List<string> cachedInteractableTypeNames;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        DrawInteractableTypeList();
    }

    private static void DrawInteractableTypeList()
    {
        EditorGUILayout.Space(8f);
        showInteractableTypes = EditorGUILayout.Foldout(
            showInteractableTypes,
            "Detected Room Interactable Types",
            true);

        if (!showInteractableTypes)
            return;

        EnsureTypeCache();

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.HelpBox(
                "Use these names in Interaction Sfx Rules when Match Mode is Interactable Type Name.",
                MessageType.Info);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Refresh", GUILayout.Width(80f)))
                    RefreshTypeCache();

                GUILayout.FlexibleSpace();
                EditorGUILayout.LabelField($"{cachedInteractableTypeNames.Count} types", EditorStyles.miniLabel);
            }

            if (cachedInteractableTypeNames.Count == 0)
            {
                EditorGUILayout.LabelField("No RoomInteractable subclasses found.", EditorStyles.miniLabel);
                return;
            }

            for (int i = 0; i < cachedInteractableTypeNames.Count; i++)
                DrawTypeRow(cachedInteractableTypeNames[i]);
        }
    }

    private static void DrawTypeRow(string typeName)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.SelectableLabel(typeName, EditorStyles.textField, GUILayout.Height(EditorGUIUtility.singleLineHeight));

            if (GUILayout.Button("Copy", GUILayout.Width(52f)))
                EditorGUIUtility.systemCopyBuffer = typeName;
        }
    }

    private static void EnsureTypeCache()
    {
        if (cachedInteractableTypeNames == null)
            RefreshTypeCache();
    }

    private static void RefreshTypeCache()
    {
        Type baseType = typeof(RoomInteractable);
        cachedInteractableTypeNames = TypeCache.GetTypesDerivedFrom<RoomInteractable>()
            .Where(type => type != null && !type.IsAbstract && baseType.IsAssignableFrom(type))
            .Select(type => type.Name)
            .Distinct()
            .OrderBy(typeName => typeName, StringComparer.Ordinal)
            .ToList();
    }
}
