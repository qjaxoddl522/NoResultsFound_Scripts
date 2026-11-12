#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public sealed class StoryDebugWindow : EditorWindow
{
    private StoryEventSO eventToRaise;
    private string subjectKey;
    private Vector2 scroll;

    [MenuItem("Window/Story/Debugger")]
    private static void Open()
    {
        GetWindow<StoryDebugWindow>("Story Debugger");
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Raise Story Event", EditorStyles.boldLabel);
        eventToRaise = (StoryEventSO)EditorGUILayout.ObjectField("Event", eventToRaise, typeof(StoryEventSO), false);
        subjectKey = EditorGUILayout.TextField("Subject Key", subjectKey);

        using (new EditorGUI.DisabledScope(eventToRaise == null || !Application.isPlaying))
        {
            if (GUILayout.Button("Raise Event"))
                StoryEventBus.Raise(eventToRaise, subjectKey, null);
        }

        if (!Application.isPlaying)
            EditorGUILayout.HelpBox("Enter Play Mode to raise events and inspect runtime state.", MessageType.Info);

        EditorGUILayout.Space(8f);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        DrawFlags();
        EditorGUILayout.Space(8f);
        DrawLogs();
        EditorGUILayout.EndScrollView();

        if (Application.isPlaying)
            Repaint();
    }

    private static void DrawFlags()
    {
        EditorGUILayout.LabelField("Story Flags", EditorStyles.boldLabel);
        StoryFlagStore store = StoryFlagStore.Instance;
        if (store == null)
        {
            EditorGUILayout.HelpBox("No StoryFlagStore is active.", MessageType.Warning);
            return;
        }

        IReadOnlyDictionary<string, bool> flags = store.Snapshot();
        if (flags.Count == 0)
        {
            EditorGUILayout.LabelField("(No flags set)");
            return;
        }

        foreach (KeyValuePair<string, bool> pair in flags)
            EditorGUILayout.LabelField(pair.Key, pair.Value.ToString());
    }

    private static void DrawLogs()
    {
        EditorGUILayout.LabelField("Reaction Logs", EditorStyles.boldLabel);
        StoryReactionManager manager = StoryReactionManager.Instance;
        if (manager == null)
        {
            EditorGUILayout.HelpBox("No StoryReactionManager is active.", MessageType.Warning);
            return;
        }

        IReadOnlyList<StoryReactionLogEntry> logs = manager.RecentLogs;
        if (logs.Count == 0)
        {
            EditorGUILayout.LabelField("(No reaction logs)");
            return;
        }

        for (int i = 0; i < logs.Count; i++)
            EditorGUILayout.LabelField(logs[i].ToString(), EditorStyles.wordWrappedLabel);
    }
}
#endif
