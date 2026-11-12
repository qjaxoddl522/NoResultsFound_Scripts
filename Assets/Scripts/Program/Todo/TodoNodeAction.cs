using System;
using UnityEngine;

[Serializable]
public class TodoNodeAction
{
    private const float DefaultDelayAfterLine = 1f;

    [SerializeField] private TodoActionExecutionPolicy executionPolicy = TodoActionExecutionPolicy.OncePerNode;
    [SerializeField] private TodoTaskDefinitionSO taskToComplete;
    [SerializeField] private string taskIdToComplete;
    [SerializeField] private TodoTaskDefinitionSO taskToAdd;
    [SerializeField, Min(0f)] private float delayAfterLine = 1f;

    public TodoActionExecutionPolicy ExecutionPolicy => executionPolicy;
    public TodoTaskDefinitionSO TaskToComplete => taskToComplete;
    public string TaskIdToComplete => taskIdToComplete;
    public TodoTaskDefinitionSO TaskToAdd => taskToAdd;
    public float DelayAfterLine => delayAfterLine > 0f ? delayAfterLine : DefaultDelayAfterLine;
    public bool HasAction => taskToComplete != null
        || !string.IsNullOrWhiteSpace(taskIdToComplete)
        || taskToAdd != null;

    public void Execute()
    {
        if (!HasAction)
            return;

        TodoActionSequenceRunner.Run(taskToComplete, taskIdToComplete, taskToAdd);
    }

    public bool HasPendingRuntimeChange()
    {
        return HasPendingCompletion(taskToComplete, true)
            || HasPendingCompletion(taskIdToComplete, false)
            || HasPendingAdd(taskToAdd);
    }

    private static bool HasPendingCompletion(TodoTaskDefinitionSO definition, bool canCreateIfMissing)
    {
        if (definition == null || string.IsNullOrWhiteSpace(definition.TaskId))
            return false;

        TodoTaskState task = TodoRuntime.FindTask(definition.TaskId);
        return task == null ? canCreateIfMissing : !task.IsCompleted;
    }

    private static bool HasPendingCompletion(string taskId, bool canCreateIfMissing)
    {
        if (string.IsNullOrWhiteSpace(taskId))
            return false;

        TodoTaskState task = TodoRuntime.FindTask(taskId);
        return task == null ? canCreateIfMissing : !task.IsCompleted;
    }

    private static bool HasPendingAdd(TodoTaskDefinitionSO definition)
    {
        if (definition == null)
            return false;

        string taskId = definition.TaskId;
        if (string.IsNullOrWhiteSpace(taskId))
            return true;

        return TodoRuntime.FindTask(taskId) == null;
    }
}

public enum TodoActionExecutionPolicy
{
    OncePerNode = 0,
    OncePerTask = 1,
    Always = 2
}
