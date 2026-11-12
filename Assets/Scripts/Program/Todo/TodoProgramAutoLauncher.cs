using System.Collections;
using System;
using System.Collections.Generic;
using UnityEngine;

public static class TodoProgramAutoLauncher
{
    private const string TodoProgramName = "Todo";
    private static int suppressAutoLaunchDepth;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Subscribe()
    {
        TodoRuntime.TaskAdded -= HandleTaskAdded;
        TodoRuntime.TaskAdded += HandleTaskAdded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        suppressAutoLaunchDepth = 0;
    }

    private static void HandleTaskAdded(TodoTaskState task)
    {
        if (task == null || task.IsFreeMemo)
            return;

        if (suppressAutoLaunchDepth > 0)
            return;

        OpenTodoProgramSilently(true);
    }

    public static IDisposable SuppressAutoLaunch()
    {
        suppressAutoLaunchDepth++;
        return new AutoLaunchSuppression();
    }

    public static OSProgramWindow OpenTodoProgram(bool logWarning)
    {
        return OpenTodoProgram(logWarning, false);
    }

    public static OSProgramWindow OpenTodoProgramSilently(bool logWarning)
    {
        return OpenTodoProgram(logWarning, true);
    }

    private static OSProgramWindow OpenTodoProgram(bool logWarning, bool silent)
    {
        OSProgramManager manager = UnityEngine.Object.FindFirstObjectByType<OSProgramManager>();
        if (manager == null)
            return null;

        OSProgramDefinition todoProgram = ResolveTodoProgram(manager);
        if (todoProgram == null)
        {
            if (logWarning)
                Debug.LogWarning("Todo task was added, but the Todo program definition could not be found.");

            return null;
        }

        return silent ? manager.OpenProgramSilently(todoProgram) : manager.OpenProgram(todoProgram);
    }

    public static OSProgramDefinition ResolveTodoProgram(OSProgramManager manager)
    {
        if (manager != null)
        {
            IReadOnlyList<OSProgramWindow> openedPrograms = manager.OpenedPrograms;
            for (int i = 0; i < openedPrograms.Count; i++)
            {
                OSProgramWindow window = openedPrograms[i];
                if (window != null && IsTodoProgram(window.ProgramDefinition))
                    return window.ProgramDefinition;
            }
        }

        OSProgramIcon[] icons = UnityEngine.Object.FindObjectsByType<OSProgramIcon>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < icons.Length; i++)
        {
            OSProgramDefinition program = icons[i] != null ? icons[i].Program : null;
            if (IsTodoProgram(program))
                return program;
        }

        return null;
    }

    private static bool IsTodoProgram(OSProgramDefinition program)
    {
        if (program == null)
            return false;

        if (program.name == TodoProgramName)
            return true;

        GameObject prefab = program.ProgramPrefab;
        return prefab != null && prefab.GetComponent<ProgramTodoController>() != null;
    }

    private sealed class AutoLaunchSuppression : IDisposable
    {
        private bool disposed;

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            suppressAutoLaunchDepth = Mathf.Max(0, suppressAutoLaunchDepth - 1);
        }
    }
}

public sealed class TodoActionSequenceRunner : MonoBehaviour
{
    private const float DefaultDelayBeforeOpeningTodo = 0f;
    private const float DefaultActionStartDelayAfterOpen = 0f;

    private static TodoActionSequenceRunner instance;

    private readonly Queue<TodoActionRequest> requests = new Queue<TodoActionRequest>();
    private Coroutine sequence;

    public static void Run(TodoTaskDefinitionSO taskToComplete, string taskIdToComplete, TodoTaskDefinitionSO taskToAdd)
    {
        if (taskToComplete == null && string.IsNullOrWhiteSpace(taskIdToComplete) && taskToAdd == null)
            return;

        TodoActionSequenceRunner runner = GetOrCreate();
        runner.requests.Enqueue(new TodoActionRequest(taskToComplete, taskIdToComplete, taskToAdd));

        if (runner.sequence == null)
            runner.sequence = runner.StartCoroutine(runner.PlaySequence());
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        instance = null;
    }

    private static TodoActionSequenceRunner GetOrCreate()
    {
        if (instance != null)
            return instance;

        TodoActionSequenceRunner found = FindFirstObjectByType<TodoActionSequenceRunner>();
        if (found != null)
        {
            instance = found;
            return instance;
        }

        GameObject runnerObject = new GameObject(nameof(TodoActionSequenceRunner));
        instance = runnerObject.AddComponent<TodoActionSequenceRunner>();
        DontDestroyOnLoad(runnerObject);
        return instance;
    }

    private IEnumerator PlaySequence()
    {
        while (requests.Count > 0)
        {
            TodoActionRequest request = requests.Dequeue();
            if (!HasPendingRuntimeChange(request))
                continue;

            OSProgramManager manager = FindFirstObjectByType<OSProgramManager>();
            OSProgramDefinition todoProgram = TodoProgramAutoLauncher.ResolveTodoProgram(manager);
            ProgramTodoController todoController = ResolveTodoController(null, todoProgram);
            float delayBeforeOpen = todoController != null
                ? todoController.DelayBeforeOpeningTodo
                : DefaultDelayBeforeOpeningTodo;

            if (delayBeforeOpen > 0f)
                yield return new WaitForSecondsRealtime(delayBeforeOpen);

            OSProgramWindow todoWindow = TodoProgramAutoLauncher.OpenTodoProgramSilently(false);
            todoController = ResolveTodoController(todoWindow, todoProgram);

            float startDelay = todoController != null
                ? todoController.ActionStartDelayAfterOpen
                : DefaultActionStartDelayAfterOpen;

            if (startDelay > 0f)
                yield return new WaitForSecondsRealtime(startDelay);

            if (todoController != null)
            {
                yield return todoController.PlayStoryTodoActionSequence(
                    request.TaskToComplete,
                    request.TaskIdToComplete,
                    request.TaskToAdd,
                    _ => { });
            }
            else
            {
                ExecuteCompleteWithoutAnimation(request);
                ExecuteAddWithoutPresentation(request);
            }
        }

        sequence = null;
    }

    private static bool HasPendingRuntimeChange(TodoActionRequest request)
    {
        return HasPendingCompletion(request.TaskToComplete, true)
            || HasPendingCompletion(request.TaskIdToComplete, false)
            || ShouldAddTask(request.TaskToAdd);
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

    private static bool ShouldAddTask(TodoTaskDefinitionSO taskToAdd)
    {
        if (taskToAdd == null)
            return false;

        string taskId = taskToAdd.TaskId;
        if (string.IsNullOrWhiteSpace(taskId))
            return true;

        return TodoRuntime.FindTask(taskId) == null;
    }

    private static bool ExecuteCompleteWithoutAnimation(TodoActionRequest request)
    {
        bool completed = false;

        if (request.TaskToComplete != null)
            completed |= TodoRuntime.CompleteTaskWithoutAnimation(request.TaskToComplete);

        if (!string.IsNullOrWhiteSpace(request.TaskIdToComplete))
            completed |= TodoRuntime.CompleteTaskWithoutAnimation(request.TaskIdToComplete);

        return completed;
    }

    private static bool ExecuteAddWithoutPresentation(TodoActionRequest request)
    {
        if (request.TaskToAdd == null || !ShouldAddTask(request.TaskToAdd))
            return false;

        using (TodoProgramAutoLauncher.SuppressAutoLaunch())
            return TodoRuntime.AddTask(request.TaskToAdd) != null;
    }

    private static ProgramTodoController ResolveTodoController(OSProgramWindow window, OSProgramDefinition todoProgram)
    {
        if (window != null)
        {
            ProgramTodoController controller = window.GetComponentInChildren<ProgramTodoController>(true);
            if (controller != null)
                return controller;
        }

        ProgramTodoController sceneController = FindFirstObjectByType<ProgramTodoController>();
        if (sceneController != null)
            return sceneController;

        GameObject prefab = todoProgram != null ? todoProgram.ProgramPrefab : null;
        return prefab != null ? prefab.GetComponentInChildren<ProgramTodoController>(true) : null;
    }

    private readonly struct TodoActionRequest
    {
        public TodoActionRequest(
            TodoTaskDefinitionSO taskToComplete,
            string taskIdToComplete,
            TodoTaskDefinitionSO taskToAdd)
        {
            TaskToComplete = taskToComplete;
            TaskIdToComplete = taskIdToComplete;
            TaskToAdd = taskToAdd;
        }

        public TodoTaskDefinitionSO TaskToComplete { get; }
        public string TaskIdToComplete { get; }
        public TodoTaskDefinitionSO TaskToAdd { get; }
        public bool HasCompleteAction => TaskToComplete != null || !string.IsNullOrWhiteSpace(TaskIdToComplete);
    }
}
