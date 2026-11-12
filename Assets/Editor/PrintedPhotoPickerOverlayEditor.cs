using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(PrintedPhotoPickerOverlay))]
public sealed class PrintedPhotoPickerOverlayEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Editable UI Setup", EditorStyles.boldLabel);

        PrintedPhotoPickerOverlay overlay = (PrintedPhotoPickerOverlay)target;

        if (GUILayout.Button("Create Editable UI Children"))
        {
            Undo.RecordObject(overlay, "Create Printed Photo Picker UI");
            overlay.EditorCreateEditableUIChildren();
        }

        if (GUILayout.Button("Create Default Card Prefab"))
        {
            Undo.RecordObject(overlay, "Create Printed Photo Card Prefab");
            overlay.EditorCreateDefaultCardPrefab();
        }
    }
}
