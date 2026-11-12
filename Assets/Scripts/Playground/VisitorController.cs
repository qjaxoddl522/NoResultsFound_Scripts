using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public enum VisitorVisitState
{
    Idle,
    WaitingForDoor,
    DoorOpened,
    Speaking,
    Closing
}

[DisallowMultipleComponent]
public sealed class VisitorController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private DeliveryFrontDoorInteractable frontDoor;
    [SerializeField] private RoomInfoLabelStyleSO dialogueLabelStyle;
    [SerializeField] private Transform actorSpawnRoot;

    [Header("Timing")]
    [SerializeField, Min(0f)] private float delayAfterDoorOpened = 0.1f;
    [SerializeField, Min(0f)] private float delayBeforeDoorClose = 0.1f;
    [SerializeField, Min(0f)] private float typewriterCharactersPerSecond = 28f;
    [SerializeField, Min(0f)] private float commaPauseSeconds = 0.1f;
    [FormerlySerializedAs("periodPauseSeconds")]
    [SerializeField, Min(0f)] private float sentenceEndPauseSeconds = 0.2f;
    [SerializeField, Min(0f)] private float ellipsisPauseSeconds = 0.3f;

    [Header("Sound Events")]
    [SerializeField] private string knockSoundEventId = "visitor_knock";

    private readonly Dictionary<string, VisitorActor> actorsByCodename = new Dictionary<string, VisitorActor>();

    private Coroutine visitRoutine;
    private VisitorOverlayLabel overlayLabel;
    private RoomInfoLabelStyleSO overlayLabelStyle;
    private VisitorActor activeActor;
    private VisitorDialogueSequenceSO activeSequence;
    private RoomInfoLabelStyleSO activeDialogueLabelStyle;
    private string activeKnockSoundEventId;

    public VisitorVisitState State { get; private set; } = VisitorVisitState.Idle;
    public bool IsVisiting => State != VisitorVisitState.Idle;
    public bool IsWaitingForDoor => State == VisitorVisitState.WaitingForDoor;

    private void Awake()
    {
        ResolveReferences();
        RebuildActorRegistry();
        HideAllActors();
    }

    private void OnValidate()
    {
        commaPauseSeconds = RoundToTenths(commaPauseSeconds);
        sentenceEndPauseSeconds = RoundToTenths(sentenceEndPauseSeconds);
        ellipsisPauseSeconds = RoundToTenths(ellipsisPauseSeconds);
    }

    private void LateUpdate()
    {
        overlayLabel?.Update();
    }

    private void OnDisable()
    {
        if (visitRoutine != null)
        {
            StopCoroutine(visitRoutine);
            visitRoutine = null;
        }

        overlayLabel?.Hide();
        if (frontDoor != null)
            frontDoor.SetVisitorAvailable(false);

        activeActor?.SetVisible(false);
        activeActor = null;
        activeSequence = null;
        activeDialogueLabelStyle = null;
        activeKnockSoundEventId = null;
        State = VisitorVisitState.Idle;
    }

    private void OnDestroy()
    {
        overlayLabel?.Destroy();
        overlayLabel = null;
    }

    public bool TryStartVisit(VisitorVisitDefinitionSO visit)
    {
        if (visit == null)
        {
            Debug.LogWarning($"{nameof(VisitorController)} was called without a visitor visit definition.", this);
            return false;
        }

        if (visit.Visitor == null)
        {
            Debug.LogWarning($"{nameof(VisitorController)} was called with visitor visit '{visit.DisplayName}' but no visitor definition.", visit);
            return false;
        }

        return TryStartVisitInternal(
            visit.Visitor.VisitorId,
            visit.DialogueSequence,
            visit.Visitor,
            visit.DisplayName);
    }

    public bool TryStartVisit(string visitorCodename, VisitorDialogueSequenceSO sequence)
    {
        return TryStartVisitInternal(visitorCodename, sequence, null, visitorCodename);
    }

    private bool TryStartVisitInternal(
        string visitorCodename,
        VisitorDialogueSequenceSO sequence,
        VisitorDefinitionSO visitorDefinition,
        string contextName)
    {
        if (State != VisitorVisitState.Idle)
        {
            Debug.LogWarning($"{nameof(VisitorController)} already has an active visit.", this);
            return false;
        }

        string normalizedCodename = StoryEventBus.NormalizeKey(visitorCodename);
        if (string.IsNullOrEmpty(normalizedCodename))
        {
            Debug.LogWarning($"{nameof(VisitorController)} was called without a visitor codename.", this);
            return false;
        }

        if (sequence == null || !sequence.HasPlayableLine)
        {
            Debug.LogWarning($"{nameof(VisitorController)} was called without playable dialogue for '{normalizedCodename}'.", this);
            return false;
        }

        ResolveReferences();

        VisitorActor actor = ResolveOrSpawnActor(normalizedCodename, visitorDefinition);
        if (actor == null)
        {
            Debug.LogWarning($"{nameof(VisitorController)} could not find visitor actor '{normalizedCodename}' for '{contextName}'.", this);
            return false;
        }

        if (frontDoor == null)
        {
            Debug.LogWarning($"{nameof(VisitorController)} could not find a front door.", this);
            return false;
        }

        if (frontDoor.IsTransitioning)
        {
            Debug.LogWarning($"{nameof(VisitorController)} cannot start visit while the front door is moving.", this);
            return false;
        }

        activeActor = actor;
        activeSequence = sequence;
        activeDialogueLabelStyle = visitorDefinition != null ? visitorDefinition.DialogueLabelStyle : null;
        activeKnockSoundEventId = visitorDefinition != null ? visitorDefinition.KnockSoundEventId : string.Empty;
        State = VisitorVisitState.WaitingForDoor;
        actor.SetVisible(true);

        if (frontDoor.IsOpen)
        {
            visitRoutine = StartCoroutine(VisitRoutine(actor, sequence, () => true));
            return true;
        }

        frontDoor.SetVisitorAvailable(true);
        PlayKnockSound();
        return true;
    }

    public bool TryOpenDoor(DeliveryFrontDoorInteractable door)
    {
        if (State != VisitorVisitState.WaitingForDoor || door == null)
            return false;

        if (door != frontDoor)
            return false;

        if (activeActor == null || activeSequence == null)
            return false;

        bool completed = false;
        if (!door.OpenDoor(() => completed = true))
            return false;

        frontDoor.SetVisitorAvailable(false);
        visitRoutine = StartCoroutine(VisitRoutine(activeActor, activeSequence, () => completed));
        return true;
    }

    private IEnumerator VisitRoutine(VisitorActor actor, VisitorDialogueSequenceSO sequence, Func<bool> doorOpened)
    {
        while (doorOpened != null && !doorOpened())
            yield return null;

        State = VisitorVisitState.DoorOpened;

        if (delayAfterDoorOpened > 0f)
            yield return new WaitForSeconds(delayAfterDoorOpened);

        State = VisitorVisitState.Speaking;
        EnsureOverlayLabel();
        yield return PlayDialogue(actor, sequence);

        overlayLabel?.Hide();

        if (delayBeforeDoorClose > 0f)
            yield return new WaitForSeconds(delayBeforeDoorClose);

        State = VisitorVisitState.Closing;
        if (frontDoor != null && frontDoor.IsOpen)
            yield return WaitForDoorClose();

        actor.SetVisible(false);
        activeActor = null;
        activeSequence = null;
        activeDialogueLabelStyle = null;
        activeKnockSoundEventId = null;
        State = VisitorVisitState.Idle;
        visitRoutine = null;
    }

    private IEnumerator PlayDialogue(VisitorActor actor, VisitorDialogueSequenceSO sequence)
    {
        IReadOnlyList<VisitorDialogueLine> lines = sequence.Lines;
        for (int i = 0; i < lines.Count; i++)
        {
            VisitorDialogueLine line = lines[i];
            if (line == null)
                continue;

            string text = line.ResolveText();
            if (string.IsNullOrWhiteSpace(text))
                continue;

            yield return ShowLineWithTypewriter(actor.DialogueAnchor, text);
            yield return new WaitForSeconds(line.VisibleSeconds);
        }
    }

    private IEnumerator ShowLineWithTypewriter(Transform anchor, string text)
    {
        if (typewriterCharactersPerSecond <= 0f)
        {
            overlayLabel.Show(anchor, text);
            yield break;
        }

        int characterCount = overlayLabel.Show(anchor, text, 0);
        if (characterCount <= 0)
            yield break;

        int visibleCharacters = 0;
        float characterDelay = 1f / typewriterCharactersPerSecond;
        while (visibleCharacters < characterCount)
        {
            visibleCharacters = Mathf.Min(
                characterCount,
                visibleCharacters + 1);
            overlayLabel.SetMaxVisibleCharacters(visibleCharacters);

            float pauseSeconds = characterDelay + GetPunctuationPauseSeconds(text, visibleCharacters - 1);
            if (pauseSeconds > 0f)
                yield return new WaitForSeconds(pauseSeconds);
            else
                yield return null;
        }

        overlayLabel.SetMaxVisibleCharacters(characterCount);
    }

    private float GetPunctuationPauseSeconds(string text, int index)
    {
        if (string.IsNullOrEmpty(text) || index < 0 || index >= text.Length)
            return 0f;

        char character = text[index];
        switch (character)
        {
            case ',':
            case '\u3001':
                return commaPauseSeconds;

            case '.':
                return IsEllipsis(text, index) ? ellipsisPauseSeconds : sentenceEndPauseSeconds;

            case '\u3002':
                return sentenceEndPauseSeconds;

            case '?':
            case '\uFF1F':
                return sentenceEndPauseSeconds;

            case '!':
            case '\uFF01':
                return sentenceEndPauseSeconds;

            default:
                return 0f;
        }
    }

    private static bool IsEllipsis(string text, int index)
    {
        return index >= 2
            && index < text.Length
            && text[index] == '.'
            && text[index - 1] == '.'
            && text[index - 2] == '.';
    }

    private static float RoundToTenths(float value)
    {
        return Mathf.Max(0f, Mathf.Round(value * 10f) / 10f);
    }

    private IEnumerator WaitForDoorClose()
    {
        bool completed = false;
        if (!frontDoor.CloseDoor(() => completed = true))
            yield break;

        while (!completed)
            yield return null;
    }

    private void ResolveReferences()
    {
        if (frontDoor == null)
            frontDoor = FindFirstObjectByType<DeliveryFrontDoorInteractable>(FindObjectsInactive.Include);
    }

    private void RebuildActorRegistry()
    {
        actorsByCodename.Clear();
        VisitorActor[] actors = FindObjectsByType<VisitorActor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < actors.Length; i++)
        {
            VisitorActor actor = actors[i];
            if (actor == null)
                continue;

            string normalizedCodename = actor.NormalizedCodename;
            if (string.IsNullOrEmpty(normalizedCodename))
                continue;

            if (actorsByCodename.ContainsKey(normalizedCodename))
            {
                Debug.LogWarning($"Duplicate visitor actor codename '{normalizedCodename}' found. Keeping the first actor.", actor);
                continue;
            }

            actorsByCodename.Add(normalizedCodename, actor);
        }
    }

    private VisitorActor ResolveOrSpawnActor(string normalizedCodename, VisitorDefinitionSO visitorDefinition)
    {
        RebuildActorRegistry();

        if (actorsByCodename.TryGetValue(normalizedCodename, out VisitorActor actor) && actor != null)
            return actor;

        if (visitorDefinition == null || visitorDefinition.ActorPrefab == null)
            return null;

        actor = SpawnActor(visitorDefinition);
        if (actor == null)
            return null;

        string actorCodename = actor.NormalizedCodename;
        if (string.IsNullOrEmpty(actorCodename))
            return actor;

        if (!actorsByCodename.ContainsKey(actorCodename))
            actorsByCodename.Add(actorCodename, actor);

        return actor;
    }

    private VisitorActor SpawnActor(VisitorDefinitionSO visitorDefinition)
    {
        if (visitorDefinition == null || visitorDefinition.ActorPrefab == null)
            return null;

        Transform parent = actorSpawnRoot != null ? actorSpawnRoot : transform;
        GameObject instance = Instantiate(visitorDefinition.ActorPrefab, parent, false);
        instance.name = visitorDefinition.DisplayName;

        VisitorActor actor = instance.GetComponentInChildren<VisitorActor>(true);
        if (actor == null)
        {
            Debug.LogWarning(
                $"Visitor actor prefab for '{visitorDefinition.DisplayName}' has no {nameof(VisitorActor)} component.",
                visitorDefinition.ActorPrefab);
            Destroy(instance);
            return null;
        }

        actor.ConfigureRuntimeDefinition(visitorDefinition);
        actor.SetVisible(false);
        return actor;
    }

    private void HideAllActors()
    {
        foreach (VisitorActor actor in actorsByCodename.Values)
        {
            if (actor != null)
                actor.SetVisible(false);
        }
    }

    private void EnsureOverlayLabel()
    {
        RoomInfoLabelStyleSO style = activeDialogueLabelStyle != null ? activeDialogueLabelStyle : dialogueLabelStyle;
        if (overlayLabel != null && overlayLabelStyle == style)
            return;

        overlayLabel?.Destroy();
        overlayLabel = new VisitorOverlayLabel(style);
        overlayLabelStyle = style;
    }

    private void PlayKnockSound()
    {
        string eventId = !string.IsNullOrWhiteSpace(activeKnockSoundEventId)
            ? activeKnockSoundEventId
            : knockSoundEventId;

        SoundEventRouter.Raise(eventId, frontDoor != null ? frontDoor.transform : transform);
    }
}
