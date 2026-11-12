#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public sealed class AchievementDebugWindow : EditorWindow
{
    [MenuItem("Tools/Darkweb/Steam Achievements")]
    private static void Open()
    {
        GetWindow<AchievementDebugWindow>("Steam Achievements");
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "These controls change local achievement progress only. "
            + "They do not clear achievements already stored on Steam.",
            MessageType.Info);

        EditorGUILayout.LabelField("Progress", EditorStyles.boldLabel);
        EditorGUILayout.TextArea(
            AchievementProgressService.GetDevelopmentSummary(),
            GUILayout.MinHeight(85f));

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Force local unlock", EditorStyles.boldLabel);
        for (int i = 0; i < AchievementApiNames.All.Count; i++)
        {
            string achievementApiName = AchievementApiNames.All[i];
            using (new EditorGUI.DisabledScope(
                AchievementProgressService.IsLocallyUnlocked(achievementApiName)))
            {
                if (GUILayout.Button(achievementApiName))
                    AchievementProgressService.UnlockForDevelopment(achievementApiName);
            }
        }

        EditorGUILayout.Space();
        GUI.backgroundColor = new Color(1f, 0.55f, 0.55f);
        if (GUILayout.Button("Reset local progress"))
        {
            if (EditorUtility.DisplayDialog(
                "Reset local achievement progress?",
                "This cannot clear achievements already stored by Steam.",
                "Reset Local",
                "Cancel"))
            {
                AchievementProgressService.ResetLocalProgressForDevelopment();
            }
        }
        GUI.backgroundColor = Color.white;
    }
}
#endif
