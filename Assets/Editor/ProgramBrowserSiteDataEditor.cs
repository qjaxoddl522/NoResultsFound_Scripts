using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(ProgramBrowserSiteData))]
public class ProgramBrowserSiteDataEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        ProgramBrowserSiteData site = target as ProgramBrowserSiteData;
        if (site == null)
            return;

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Clipboard", EditorStyles.boldLabel);

        string address = site.Address;
        using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(address)))
        {
            if (GUILayout.Button("Copy Address"))
                CopyToClipboard(address, "Address copied.");
        }
    }

    private static void CopyToClipboard(string value, string message)
    {
        EditorGUIUtility.systemCopyBuffer = value;
        Debug.Log(message + " " + value);
    }
}
