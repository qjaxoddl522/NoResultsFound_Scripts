using System;
using UnityEngine;

[Serializable]
public sealed class InvestigationProgramEventMapping
{
    [SerializeField] private OSProgramDefinition program;
    [SerializeField] private string eventId;
    [SerializeField] private string subjectKey;

    public bool TryRaise(OSProgramWindow window)
    {
        if (window == null || window.ProgramDefinition == null || window.ProgramDefinition != program)
            return false;

        if (string.IsNullOrWhiteSpace(eventId))
            return false;

        InvestigationEventBus.Raise(
            eventId,
            window,
            string.IsNullOrWhiteSpace(subjectKey) ? window.ProgramDefinition.name : subjectKey);
        return true;
    }
}

[DisallowMultipleComponent]
public sealed class InvestigationProgramEventEmitter : MonoBehaviour
{
    [SerializeField] private OSProgramManager programManager;
    [SerializeField] private bool autoMapKnownProgramNames = true;
    [SerializeField] private InvestigationProgramEventMapping[] mappings = Array.Empty<InvestigationProgramEventMapping>();

    private void Awake()
    {
        ResolveProgramManager();
    }

    private void OnEnable()
    {
        ResolveProgramManager();

        if (programManager != null)
            programManager.ProgramOpened += HandleProgramOpened;
    }

    private void OnDisable()
    {
        if (programManager != null)
            programManager.ProgramOpened -= HandleProgramOpened;
    }

    private void Reset()
    {
        programManager = GetComponent<OSProgramManager>();
    }

    private void HandleProgramOpened(OSProgramWindow window)
    {
        if (window == null || window.ProgramDefinition == null)
            return;

        if (TryRaiseMappedEvent(window))
            return;

        if (!autoMapKnownProgramNames)
            return;

        string programName = InvestigationEventBus.NormalizeKey(window.ProgramDefinition.name);
        switch (programName)
        {
            case "browser":
                InvestigationEventBus.Raise("program.browser.opened", window, "browser");
                break;

            case "chat":
                InvestigationEventBus.Raise("program.chat.opened", window, "chat");
                break;
        }
    }

    private bool TryRaiseMappedEvent(OSProgramWindow window)
    {
        if (mappings == null)
            return false;

        for (int i = 0; i < mappings.Length; i++)
        {
            InvestigationProgramEventMapping mapping = mappings[i];
            if (mapping != null && mapping.TryRaise(window))
                return true;
        }

        return false;
    }

    private void ResolveProgramManager()
    {
        if (programManager != null)
            return;

        programManager = GetComponent<OSProgramManager>();
        if (programManager == null)
            programManager = FindFirstObjectByType<OSProgramManager>(FindObjectsInactive.Include);
    }
}
