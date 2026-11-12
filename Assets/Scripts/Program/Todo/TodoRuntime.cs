using System;
using System.Collections.Generic;
using UnityEngine;

public static class TodoRuntime
{
    private static readonly List<TodoTaskState> tasks = new List<TodoTaskState>();
    private static readonly Dictionary<string, TodoTaskDefinitionSO> knownDefinitions = new Dictionary<string, TodoTaskDefinitionSO>();
    private static readonly HashSet<string> pendingAddedAnimationTaskIds = new HashSet<string>();
    private static TodoTaskState freeMemo = TodoTaskState.CreateFreeMemo();
    private static bool saveTodoState;

    public static event Action Changed;
    public static event Action<TodoTaskState> TaskAdded;

    public static IReadOnlyList<TodoTaskState> Tasks => tasks;
    public static TodoTaskState FreeMemo => freeMemo;
    public static bool SaveTodoState => saveTodoState;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForNewRuntime()
    {
        tasks.Clear();
        knownDefinitions.Clear();
        pendingAddedAnimationTaskIds.Clear();
        freeMemo = TodoTaskState.CreateFreeMemo();
        saveTodoState = false;
        Changed = null;
        TaskAdded = null;
    }

    public static void ConfigureSaveTodoState(bool enabled, IReadOnlyList<TodoTaskDefinitionSO> availableDefinitions = null)
    {
        saveTodoState = enabled;
        RegisterDefinitions(availableDefinitions);
    }

    public static void RegisterDefinitions(IReadOnlyList<TodoTaskDefinitionSO> definitions)
    {
        if (definitions == null)
            return;

        for (int i = 0; i < definitions.Count; i++)
            RegisterDefinition(definitions[i]);
    }

    public static void RegisterDefinition(TodoTaskDefinitionSO definition)
    {
        if (definition == null || string.IsNullOrWhiteSpace(definition.TaskId))
            return;

        knownDefinitions[definition.TaskId] = definition;
    }

    public static TodoTaskState AddTask(TodoTaskDefinitionSO definition, bool announceTaskAdded = true)
    {
        if (definition == null)
            return null;

        string taskId = definition.TaskId;
        if (string.IsNullOrWhiteSpace(taskId))
        {
            Debug.LogWarning($"{definition.name} has no task id.");
            return null;
        }

        RegisterDefinition(definition);

        TodoTaskState existing = FindTask(taskId);
        if (existing != null)
        {
            existing.ApplyDefinition(definition);
            NotifyChanged();
            return existing;
        }

        TodoTaskState task = TodoTaskState.FromDefinition(definition);
        tasks.Insert(0, task);

        if (announceTaskAdded)
            pendingAddedAnimationTaskIds.Add(task.TaskId);

        NotifyChanged();

        if (announceTaskAdded)
            TaskAdded?.Invoke(task);

        return task;
    }

    public static bool CompleteTask(TodoTaskDefinitionSO definition)
    {
        return CompleteTaskWithoutAnimation(definition);
    }

    public static bool CompleteTaskWithoutAnimation(TodoTaskDefinitionSO definition)
    {
        if (definition == null)
            return false;

        TodoTaskState task = FindTask(definition.TaskId);
        if (task == null)
            task = AddTask(definition, false);

        return task != null && CompleteTaskWithoutAnimation(definition.TaskId);
    }

    public static bool CompleteTask(string taskId)
    {
        return CompleteTaskWithoutAnimation(taskId);
    }

    public static bool CompleteTaskWithoutAnimation(string taskId)
    {
        TodoTaskState task = FindTask(taskId);
        if (task == null || task.IsCompleted)
            return false;

        task.SetCompleted(true);
        NotifyChanged();
        return true;
    }

    public static bool ConsumeTaskAddedAnimation(string taskId)
    {
        return !string.IsNullOrWhiteSpace(taskId) && pendingAddedAnimationTaskIds.Remove(taskId);
    }

    public static bool RemoveTask(string taskId)
    {
        TodoTaskState task = FindTask(taskId);
        if (task == null || !task.IsDeletable)
            return false;

        tasks.Remove(task);
        NotifyChanged();
        return true;
    }

    public static void SetFreeMemo(string title, string description)
    {
        freeMemo.SetText(title, description);
        NotifyChanged();
    }

    public static TodoTaskState FindTask(string taskId)
    {
        if (string.IsNullOrWhiteSpace(taskId))
            return null;

        for (int i = 0; i < tasks.Count; i++)
        {
            if (tasks[i] != null && tasks[i].TaskId == taskId)
                return tasks[i];
        }

        return null;
    }

    public static void ClearStoryTasks()
    {
        tasks.Clear();
        NotifyChanged();
    }

    private static void NotifyChanged()
    {
        Changed?.Invoke();
    }

    public static TodoRuntimeSnapshot ExportSnapshot()
    {
        TodoRuntimeSnapshot snapshot = new TodoRuntimeSnapshot
        {
            freeMemoTitle = freeMemo.Title,
            freeMemoDescription = freeMemo.Description
        };

        for (int i = 0; i < tasks.Count; i++)
        {
            TodoTaskState task = tasks[i];
            if (task == null || string.IsNullOrWhiteSpace(task.TaskId))
                continue;

            snapshot.tasks.Add(new TodoTaskRuntimeSnapshot
            {
                taskId = task.TaskId,
                completed = task.IsCompleted,
                title = task.IsEditable ? task.Title : string.Empty,
                description = task.IsEditable ? task.Description : string.Empty,
                createdAtTicks = task.CreatedAt.Ticks
            });
        }

        return snapshot;
    }

    public static void ImportSnapshot(TodoRuntimeSnapshot snapshot)
    {
        tasks.Clear();
        pendingAddedAnimationTaskIds.Clear();
        freeMemo = TodoTaskState.CreateFreeMemo();

        if (snapshot == null)
        {
            NotifyChanged();
            return;
        }

        freeMemo.SetText(snapshot.freeMemoTitle, snapshot.freeMemoDescription);

        for (int i = 0; snapshot.tasks != null && i < snapshot.tasks.Count; i++)
        {
            TodoTaskRuntimeSnapshot savedTask = snapshot.tasks[i];
            if (savedTask == null || string.IsNullOrWhiteSpace(savedTask.taskId))
                continue;

            if (!knownDefinitions.TryGetValue(savedTask.taskId, out TodoTaskDefinitionSO definition) || definition == null)
                continue;

            TodoTaskState task = AddTask(definition, false);
            if (task == null)
                continue;

            if (task.IsEditable)
                task.SetText(savedTask.title, savedTask.description);

            if (savedTask.createdAtTicks > 0)
                task.SetCreatedAt(new DateTime(savedTask.createdAtTicks));

            task.SetCompleted(savedTask.completed);
        }

        NotifyChanged();
    }
}

public class TodoTaskState
{
    private TodoTaskState()
    {
    }

    public string TaskId { get; private set; }
    public string Title { get; private set; }
    public string Description { get; private set; }
    public Color NoteColor { get; private set; }
    public bool IsEditable { get; private set; }
    public bool IsDeletable { get; private set; }
    public bool IsCompleted { get; private set; }
    public bool IsFreeMemo { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public static TodoTaskState CreateFreeMemo()
    {
        return new TodoTaskState
        {
            TaskId = "__free_memo__",
            Title = "자유 메모",
            Description = string.Empty,
            NoteColor = new Color(0.72f, 0.72f, 0.72f, 1f),
            IsEditable = true,
            IsDeletable = false,
            IsCompleted = false,
            IsFreeMemo = true,
            CreatedAt = ResolveCurrentDateTime()
        };
    }

    public static TodoTaskState FromDefinition(TodoTaskDefinitionSO definition)
    {
        TodoTaskState state = new TodoTaskState
        {
            CreatedAt = ResolveCurrentDateTime()
        };
        state.ApplyDefinition(definition);
        return state;
    }

    public void ApplyDefinition(TodoTaskDefinitionSO definition)
    {
        if (definition == null)
            return;

        TaskId = definition.TaskId;
        Title = definition.Title;
        Description = definition.Description;
        NoteColor = definition.NoteColor;
        IsEditable = definition.Editable;
        IsDeletable = definition.Deletable;
        IsFreeMemo = false;
    }

    public void SetCompleted(bool completed)
    {
        IsCompleted = completed;
    }

    public void SetCreatedAt(DateTime createdAt)
    {
        CreatedAt = createdAt;
    }

    public void SetText(string title, string description)
    {
        if (!IsEditable)
            return;

        Title = title;
        Description = description;
    }

    private static DateTime ResolveCurrentDateTime()
    {
        RoomDayTimeController timeController =
            UnityEngine.Object.FindFirstObjectByType<RoomDayTimeController>(FindObjectsInactive.Include);

        return timeController != null ? timeController.CurrentDateTime : DateTime.Now;
    }
}
