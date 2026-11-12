using System.Collections.Generic;
using UnityEngine;

public class TodoStartupTaskSeeder : MonoBehaviour
{
    private static readonly HashSet<string> seededIds = new HashSet<string>();

    [SerializeField] private string seedId = "computer-startup";
    [SerializeField] private List<TodoTaskDefinitionSO> startupTasks = new List<TodoTaskDefinitionSO>();
    [SerializeField] private bool seedOnEnable = true;
    [SerializeField] private bool seedOnlyOncePerPlaySession = true;
    [SerializeField] private bool announceTaskAdded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        seededIds.Clear();
    }

    private void OnEnable()
    {
        if (seedOnEnable)
            SeedTasks();
    }

    public void SeedTasks()
    {
        if (startupTasks == null || startupTasks.Count == 0)
            return;

        string key = string.IsNullOrWhiteSpace(seedId) ? name : seedId.Trim();
        if (seedOnlyOncePerPlaySession && !seededIds.Add(key))
            return;

        for (int i = 0; i < startupTasks.Count; i++)
        {
            TodoTaskDefinitionSO task = startupTasks[i];
            if (task == null)
                continue;

            TodoRuntime.AddTask(task, announceTaskAdded);
        }
    }
}
