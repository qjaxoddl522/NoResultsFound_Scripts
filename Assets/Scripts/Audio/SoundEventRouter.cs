using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;

public sealed class SoundEventRouter : MonoBehaviour
{
    private const string StandaloneOsSceneName = "OS";
    private const string IntroBootingSceneName = "IntroBootingScene";

    public enum FootstepPlaybackMode
    {
        OneShotPerStep,
        LoopWhileMoving
    }

    private enum InteractionSfxMatchMode
    {
        InteractableTypeName,
        GameObjectNameContains,
        DisplayName,
        Tag,
        Layer
    }

    private enum TypingPlaybackMode
    {
        OneShotPerKey,
        SequentialFromLongClip
    }

    private enum SoundEventPositionMode
    {
        TwoD,
        Anchor,
        EventTransform,
        RouterTransform
    }

    [Serializable]
    private sealed class InteractionSfxRule
    {
        [SerializeField] private string ruleName;
        [SerializeField] private InteractionSfxMatchMode matchMode;
        [SerializeField] private string matchValue;
        [SerializeField] private string stateKey;
        [SerializeField] private string expectedState;
        [SerializeField] private string sfxId;
        [SerializeField] private bool suppressDefaultInteractionSound;

        public string SfxId => sfxId;
        public bool SuppressDefaultInteractionSound => suppressDefaultInteractionSound;

        public bool Matches(RoomInteractable interactable)
        {
            if (interactable == null || string.IsNullOrWhiteSpace(matchValue))
                return false;

            if (!MatchesInteractable(interactable))
                return false;

            return MatchesState(interactable);
        }

        private bool MatchesInteractable(RoomInteractable interactable)
        {
            string value = matchValue.Trim();
            GameObject targetObject = interactable.gameObject;

            switch (matchMode)
            {
                case InteractionSfxMatchMode.InteractableTypeName:
                    return string.Equals(interactable.GetType().Name, value, StringComparison.Ordinal);
                case InteractionSfxMatchMode.GameObjectNameContains:
                    return targetObject != null
                        && targetObject.name.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
                case InteractionSfxMatchMode.DisplayName:
                    return string.Equals(interactable.DisplayName, value, StringComparison.OrdinalIgnoreCase);
                case InteractionSfxMatchMode.Tag:
                    return targetObject != null
                        && string.Equals(targetObject.tag, value, StringComparison.Ordinal);
                case InteractionSfxMatchMode.Layer:
                    return targetObject != null
                        && string.Equals(LayerMask.LayerToName(targetObject.layer), value, StringComparison.Ordinal);
                default:
                    return false;
            }
        }

        private bool MatchesState(RoomInteractable interactable)
        {
            if (string.IsNullOrWhiteSpace(stateKey))
                return true;

            if (interactable is not ISoundInteractionStateProvider stateProvider)
                return false;

            if (!stateProvider.TryGetSoundState(stateKey.Trim(), out string stateValue))
                return false;

            if (string.IsNullOrWhiteSpace(expectedState))
                return true;

            return string.Equals(
                stateValue?.Trim(),
                expectedState.Trim(),
                StringComparison.OrdinalIgnoreCase);
        }
    }

    [Serializable]
    private sealed class SoundEventRule
    {
        [SerializeField] private string eventId;
        [SerializeField] private string sfxId;
        [SerializeField] private SoundEventPositionMode positionMode = SoundEventPositionMode.TwoD;
        [SerializeField] private string anchorId;
        [SerializeField] private bool fallbackTo2D = true;

        public string EventId => eventId;
        public string SfxId => sfxId;
        public SoundEventPositionMode PositionMode => positionMode;
        public string AnchorId => anchorId;
        public bool FallbackTo2D => fallbackTo2D;

        public bool Matches(string value)
        {
            return !string.IsNullOrWhiteSpace(eventId)
                && string.Equals(eventId.Trim(), value, StringComparison.Ordinal);
        }
    }

    [Serializable]
    private sealed class ProximityLoopRule
    {
        [SerializeField] private string zoneId;
        [SerializeField] private string sfxId;

        public string ZoneId => zoneId;
        public string SfxId => sfxId;

        public bool Matches(string value)
        {
            return !string.IsNullOrWhiteSpace(zoneId)
                && string.Equals(zoneId.Trim(), value, StringComparison.Ordinal);
        }
    }

    private static SoundEventRouter instance;

    [Header("Interaction")]
    [SerializeField] private string defaultInteractionSfxId;
    [SerializeField] private InteractionSfxRule[] interactionSfxRules = Array.Empty<InteractionSfxRule>();

    [Header("Sound Events")]
    [SerializeField] private SoundEventRule[] soundEventRules = Array.Empty<SoundEventRule>();

    [Header("Proximity Loops")]
    [SerializeField] private Transform proximityListener;
    [SerializeField] private ProximityLoopRule[] proximityLoopRules = Array.Empty<ProximityLoopRule>();

    [Header("Footstep")]
    [SerializeField] private FootstepPlaybackMode footstepPlaybackMode = FootstepPlaybackMode.LoopWhileMoving;
    [SerializeField] private string footstepLoopSfxId;
    [SerializeField] private string footstepOneShotSfxId;

    [Header("OS Input")]
    [SerializeField] private bool enableOSInputSounds = true;
    [SerializeField] private bool ignoreKeyboardWhenInputFieldIsNotFocused;
    [SerializeField] private string mouseClickSfxId = SoundIds.MouseClick;
    [SerializeField] private TypingPlaybackMode typingPlaybackMode = TypingPlaybackMode.OneShotPerKey;
    [SerializeField] private string typingSfxId;
    [SerializeField] private string[] typingSfxIds =
    {
        SoundIds.Keyboard1,
        SoundIds.Keyboard2,
        SoundIds.Keyboard3,
        SoundIds.Keyboard4,
        SoundIds.Keyboard5,
        SoundIds.Keyboard6,
        SoundIds.Keyboard7,
        SoundIds.Keyboard8
    };
    [SerializeField, Min(0.01f)] private float typingSliceDuration = 0.08f;
    [SerializeField] private string backspaceSfxId = SoundIds.Backspace;
    [SerializeField] private string enterSfxId = SoundIds.Enter;
    [SerializeField] private string spaceSfxId = SoundIds.Space;

    private MonitorOSInteractionController activeMonitorOS;
    private IntroBootingSceneController activeIntroBooting;
    private CharacterController footstepController;
    private readonly List<SoundProximityZone> proximityZones = new List<SoundProximityZone>();
    private readonly HashSet<SoundProximityZone> activeProximityZones = new HashSet<SoundProximityZone>();
    private readonly List<SoundFootstepZone> footstepZones = new List<SoundFootstepZone>();
    private readonly List<SoundFootstepZone> activeFootstepZones = new List<SoundFootstepZone>();
    private int lastTypingSfxIndex = -1;
    private bool programmaticTypingActive;

    public static SoundEventRouter Instance
    {
        get
        {
            if (instance == null)
                instance = FindFirstObjectByType<SoundEventRouter>();

            return instance;
        }
    }

    public static bool UsesFootstepLoop
    {
        get
        {
            SoundEventRouter router = Instance;
            return router != null && router.footstepPlaybackMode == FootstepPlaybackMode.LoopWhileMoving;
        }
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        // SoundEssentials owns this component as a child. Preserve the complete
        // sound rig instead of asking Unity to preserve a non-root child.
        DontDestroyOnLoad(transform.root.gameObject);
    }

    private void Update()
    {
        HandleOSInputSounds();
        HandleProximityLoops();
    }

    public static void RaiseRoomInteraction(RoomInteractable interactable)
    {
        Instance?.HandleRoomInteraction(interactable);
    }

    public static void Raise(string eventId)
    {
        Instance?.HandleSoundEvent(eventId, null);
    }

    public static void Raise(string eventId, Transform eventTransform)
    {
        Instance?.HandleSoundEvent(eventId, eventTransform);
    }

    public static void RaiseFootstepMoving(bool isMoving)
    {
        SoundEventRouter router = Instance;
        if (router == null)
            return;

        if (router.footstepPlaybackMode != FootstepPlaybackMode.LoopWhileMoving)
            return;

        SoundManager soundManager = SoundManager.Instance;
        if (soundManager == null)
            return;

        if (isMoving)
            soundManager.StartFootstepLoop(router.ResolveFootstepLoopSfxId());
        else
            soundManager.PauseFootstepLoop();
    }

    public static void RaiseFootstepStep()
    {
        SoundEventRouter router = Instance;
        if (router == null)
            return;

        SoundManager.Instance?.PlaySfx(router.ResolveFootstepOneShotSfxId());
    }

    public static void BeginProgrammaticTyping()
    {
        SoundEventRouter router = Instance;
        if (router == null || !router.enableOSInputSounds)
            return;

        router.programmaticTypingActive = true;
    }

    public static void PlayProgrammaticTypingKey()
    {
        SoundEventRouter router = Instance;
        if (router == null
            || !router.enableOSInputSounds
            || !router.programmaticTypingActive)
        {
            return;
        }

        router.PlayTypingSound();
    }

    public static void PlayTypingKeyOnce()
    {
        SoundEventRouter router = Instance;
        if (router == null || !router.enableOSInputSounds)
            return;

        router.PlayTypingSound();
    }

    public static void EndProgrammaticTyping()
    {
        SoundEventRouter router = Instance;
        if (router != null)
            router.programmaticTypingActive = false;

        SoundManager.Instance?.PauseTypingSlice();
    }

    public static void EnterFootstepZone(SoundFootstepZone zone)
    {
        if (zone == null)
            return;

        SoundEventRouter router = Instance;
        if (router == null || router.activeFootstepZones.Contains(zone))
            return;

        router.activeFootstepZones.Add(zone);
    }

    public static void ExitFootstepZone(SoundFootstepZone zone)
    {
        if (zone == null)
            return;

        SoundEventRouter router = Instance;
        if (router == null)
            return;

        router.activeFootstepZones.Remove(zone);
    }

    public static void RegisterFootstepZone(SoundFootstepZone zone)
    {
        if (zone == null)
            return;

        SoundEventRouter router = Instance;
        if (router == null || router.footstepZones.Contains(zone))
            return;

        router.footstepZones.Add(zone);
    }

    public static void UnregisterFootstepZone(SoundFootstepZone zone)
    {
        if (zone == null)
            return;

        SoundEventRouter router = Instance;
        if (router == null)
            return;

        router.footstepZones.Remove(zone);
        router.activeFootstepZones.Remove(zone);
    }

    public static void RegisterProximityZone(SoundProximityZone zone)
    {
        if (zone == null)
            return;

        SoundEventRouter router = Instance;
        if (router == null || router.proximityZones.Contains(zone))
            return;

        router.proximityZones.Add(zone);
    }

    public static void UnregisterProximityZone(SoundProximityZone zone)
    {
        if (zone == null)
            return;

        SoundEventRouter router = Instance;
        if (router == null)
            return;

        router.StopProximityLoop(zone);
        router.proximityZones.Remove(zone);
    }

    private void HandleRoomInteraction(RoomInteractable interactable)
    {
        SoundManager soundManager = SoundManager.Instance;
        if (soundManager == null)
            return;

        InteractionSfxRule rule = FindInteractionSfxRule(interactable);
        if (rule != null)
        {
            if (!string.IsNullOrWhiteSpace(rule.SfxId))
            {
                PlayInteractionSfx(soundManager, rule.SfxId, interactable);
                return;
            }

            if (rule.SuppressDefaultInteractionSound)
                return;
        }

        PlayInteractionSfx(soundManager, defaultInteractionSfxId, interactable);
    }

    private static void PlayInteractionSfx(SoundManager soundManager, string sfxId, RoomInteractable interactable)
    {
        if (soundManager == null || string.IsNullOrWhiteSpace(sfxId))
            return;

        if (interactable == null)
        {
            soundManager.PlaySfx(sfxId);
            return;
        }

        soundManager.PlaySfxAt(sfxId, interactable.transform.position);
    }

    private InteractionSfxRule FindInteractionSfxRule(RoomInteractable interactable)
    {
        if (interactable == null || interactionSfxRules == null)
            return null;

        for (int i = 0; i < interactionSfxRules.Length; i++)
        {
            InteractionSfxRule rule = interactionSfxRules[i];
            if (rule != null && rule.Matches(interactable))
                return rule;
        }

        return null;
    }

    private void HandleSoundEvent(string eventId, Transform eventTransform)
    {
        if (string.IsNullOrWhiteSpace(eventId))
            return;

        SoundEventRule rule = FindSoundEventRule(eventId.Trim());
        if (rule == null || string.IsNullOrWhiteSpace(rule.SfxId))
            return;

        SoundManager soundManager = SoundManager.Instance;
        if (soundManager == null)
            return;

        if (TryPlayPositionedSoundEvent(soundManager, rule, eventTransform))
            return;

        if (rule.FallbackTo2D)
            soundManager.PlaySfx(rule.SfxId);
    }

    private bool TryPlayPositionedSoundEvent(SoundManager soundManager, SoundEventRule rule, Transform eventTransform)
    {
        switch (rule.PositionMode)
        {
            case SoundEventPositionMode.TwoD:
                soundManager.PlaySfx(rule.SfxId);
                return true;
            case SoundEventPositionMode.Anchor:
                if (SoundAnchor.TryGet(rule.AnchorId, out SoundAnchor anchor))
                {
                    soundManager.PlaySfxAt(rule.SfxId, anchor.transform.position);
                    return true;
                }

                return false;
            case SoundEventPositionMode.EventTransform:
                if (eventTransform != null)
                {
                    soundManager.PlaySfxAt(rule.SfxId, eventTransform.position);
                    return true;
                }

                return false;
            case SoundEventPositionMode.RouterTransform:
                soundManager.PlaySfxAt(rule.SfxId, transform.position);
                return true;
            default:
                return false;
        }
    }

    private SoundEventRule FindSoundEventRule(string eventId)
    {
        if (soundEventRules == null)
            return null;

        for (int i = 0; i < soundEventRules.Length; i++)
        {
            SoundEventRule rule = soundEventRules[i];
            if (rule != null && rule.Matches(eventId))
                return rule;
        }

        return null;
    }

    private void HandleProximityLoops()
    {
        if (IsAnyMonitorInOSMode())
        {
            StopAllProximityLoops();
            return;
        }

        if (proximityZones.Count == 0)
            return;

        SoundManager soundManager = SoundManager.Instance;
        if (soundManager == null)
            return;

        Transform listener = ResolveProximityListener();
        if (listener == null)
            return;

        for (int i = proximityZones.Count - 1; i >= 0; i--)
        {
            SoundProximityZone zone = proximityZones[i];
            if (zone == null)
            {
                proximityZones.RemoveAt(i);
                continue;
            }

            if (!zone.isActiveAndEnabled || string.IsNullOrWhiteSpace(zone.ZoneId) || !zone.CanPlay)
            {
                StopProximityLoop(zone);
                continue;
            }

            ProximityLoopRule rule = FindProximityLoopRule(zone.ZoneId);
            if (rule == null || string.IsNullOrWhiteSpace(rule.SfxId))
            {
                StopProximityLoop(zone);
                continue;
            }

            float sqrDistance = (listener.position - zone.Position).sqrMagnitude;
            bool inside = sqrDistance <= zone.Radius * zone.Radius;

            if (inside)
            {
                soundManager.StartPositionedLoop(zone.LoopKey, rule.SfxId, zone.Position);
                activeProximityZones.Add(zone);
            }
            else
            {
                StopProximityLoop(zone);
            }
        }
    }

    private void StopAllProximityLoops()
    {
        if (activeProximityZones.Count == 0)
            return;

        SoundManager soundManager = SoundManager.Instance;
        foreach (SoundProximityZone zone in activeProximityZones)
        {
            if (zone != null)
                soundManager?.StopPositionedLoop(zone.LoopKey);
        }

        activeProximityZones.Clear();
    }

    private void StopProximityLoop(SoundProximityZone zone)
    {
        if (zone == null)
            return;

        if (!activeProximityZones.Remove(zone))
            return;

        SoundManager.Instance?.StopPositionedLoop(zone.LoopKey);
    }

    private ProximityLoopRule FindProximityLoopRule(string zoneId)
    {
        if (proximityLoopRules == null)
            return null;

        for (int i = 0; i < proximityLoopRules.Length; i++)
        {
            ProximityLoopRule rule = proximityLoopRules[i];
            if (rule != null && rule.Matches(zoneId))
                return rule;
        }

        return null;
    }

    private string ResolveFootstepLoopSfxId()
    {
        SoundFootstepZone zone = ResolveActiveFootstepZone();
        return zone != null && !string.IsNullOrWhiteSpace(zone.FootstepLoopSfxId)
            ? zone.FootstepLoopSfxId
            : footstepLoopSfxId;
    }

    private string ResolveFootstepOneShotSfxId()
    {
        SoundFootstepZone zone = ResolveActiveFootstepZone();
        return zone != null && !string.IsNullOrWhiteSpace(zone.FootstepOneShotSfxId)
            ? zone.FootstepOneShotSfxId
            : footstepOneShotSfxId;
    }

    private SoundFootstepZone ResolveActiveFootstepZone()
    {
        SoundFootstepZone registeredZone = ResolveActiveRegisteredFootstepZone();
        if (registeredZone != null)
            return registeredZone;

        SoundFootstepZone bestZone = null;
        int bestPriority = int.MinValue;

        for (int i = activeFootstepZones.Count - 1; i >= 0; i--)
        {
            SoundFootstepZone zone = activeFootstepZones[i];
            if (zone == null || !zone.isActiveAndEnabled)
            {
                activeFootstepZones.RemoveAt(i);
                continue;
            }

            if (bestZone != null && zone.Priority < bestPriority)
                continue;

            bestZone = zone;
            bestPriority = zone.Priority;
        }

        return bestZone;
    }

    private SoundFootstepZone ResolveActiveRegisteredFootstepZone()
    {
        CharacterController controller = ResolveFootstepController();
        if (controller == null)
            return null;

        SoundFootstepZone bestZone = null;
        int bestPriority = int.MinValue;

        for (int i = footstepZones.Count - 1; i >= 0; i--)
        {
            SoundFootstepZone zone = footstepZones[i];
            if (zone == null)
            {
                footstepZones.RemoveAt(i);
                continue;
            }

            if (!zone.isActiveAndEnabled || !zone.ContainsPlayer(controller))
                continue;

            if (bestZone != null && zone.Priority < bestPriority)
                continue;

            bestZone = zone;
            bestPriority = zone.Priority;
        }

        return bestZone;
    }

    private CharacterController ResolveFootstepController()
    {
        if (footstepController != null && footstepController.enabled && footstepController.gameObject.activeInHierarchy)
            return footstepController;

        footstepController = FindFirstObjectByType<CharacterController>();
        return footstepController;
    }

    private Transform ResolveProximityListener()
    {
        if (proximityListener != null)
            return proximityListener;

        Camera mainCamera = Camera.main;
        return mainCamera != null ? mainCamera.transform : null;
    }

    private void HandleOSInputSounds()
    {
        if (!enableOSInputSounds || !IsOSInputContextActive())
        {
            if (!programmaticTypingActive)
                SoundManager.Instance?.PauseTypingSlice();
            return;
        }

        HandleMouseInputSound();
        HandleKeyboardInputSound();
    }

    private bool IsOSInputContextActive()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        bool isStandaloneOs = activeScene.IsValid()
            && string.Equals(
                activeScene.name,
                StandaloneOsSceneName,
                StringComparison.Ordinal);
        bool isBootingLogin = activeScene.IsValid()
            && string.Equals(
                activeScene.name,
                IntroBootingSceneName,
                StringComparison.Ordinal)
            && IsIntroBootingCredentialInputActive();

        return isStandaloneOs
            || isBootingLogin
            || IsAnyMonitorInOSMode();
    }

    private bool IsIntroBootingCredentialInputActive()
    {
        if (activeIntroBooting == null
            || !activeIntroBooting.isActiveAndEnabled)
        {
            activeIntroBooting =
                FindFirstObjectByType<IntroBootingSceneController>();
        }

        return activeIntroBooting != null
            && activeIntroBooting.AcceptsCredentialInput;
    }

    private void HandleMouseInputSound()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null)
            return;

        if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
            SoundManager.Instance?.PlaySfx(mouseClickSfxId);
    }

    private void HandleKeyboardInputSound()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        if (ignoreKeyboardWhenInputFieldIsNotFocused && !IsInputFieldFocused())
            return;

        if (keyboard.backspaceKey.wasPressedThisFrame)
        {
            PlaySpecialKeySound(backspaceSfxId);
            return;
        }

        if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
        {
            PlaySpecialKeySound(enterSfxId);
            return;
        }

        if (keyboard.spaceKey.wasPressedThisFrame)
        {
            PlaySpecialKeySound(spaceSfxId);
            return;
        }

        if (AnyGeneralKeyPressed(keyboard))
            PlayTypingSound();
    }

    private void PlayTypingSound()
    {
        SoundManager soundManager = SoundManager.Instance;
        if (soundManager == null)
            return;

        if (typingPlaybackMode == TypingPlaybackMode.SequentialFromLongClip)
        {
            soundManager.PlayTypingSlice(typingSfxId, typingSliceDuration);
            return;
        }

        soundManager.PlaySfx(ResolveTypingOneShotSfxId());
    }

    private string ResolveTypingOneShotSfxId()
    {
        if (typingSfxIds == null || typingSfxIds.Length == 0)
            return typingSfxId;

        int validCount = 0;
        for (int i = 0; i < typingSfxIds.Length; i++)
        {
            if (!string.IsNullOrWhiteSpace(typingSfxIds[i]))
                validCount++;
        }

        if (validCount == 0)
            return typingSfxId;

        int selectedValidIndex = UnityEngine.Random.Range(0, validCount);

        if (validCount > 1 && selectedValidIndex == lastTypingSfxIndex)
            selectedValidIndex = (selectedValidIndex + 1) % validCount;

        int currentValidIndex = 0;
        for (int i = 0; i < typingSfxIds.Length; i++)
        {
            string candidate = typingSfxIds[i];
            if (string.IsNullOrWhiteSpace(candidate))
                continue;

            if (currentValidIndex == selectedValidIndex)
            {
                lastTypingSfxIndex = selectedValidIndex;
                return candidate.Trim();
            }

            currentValidIndex++;
        }

        return typingSfxId;
    }

    private void PlaySpecialKeySound(string specialSfxId)
    {
        if (!string.IsNullOrWhiteSpace(specialSfxId))
        {
            SoundManager.Instance?.PauseTypingSlice();
            SoundManager.Instance?.PlaySfx(specialSfxId);
            return;
        }

        PlayTypingSound();
    }

    private bool IsAnyMonitorInOSMode()
    {
        if (activeMonitorOS != null && activeMonitorOS.IsInOSMode)
            return true;

        MonitorOSInteractionController[] monitors = FindObjectsByType<MonitorOSInteractionController>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < monitors.Length; i++)
        {
            MonitorOSInteractionController monitor = monitors[i];
            if (monitor == null || !monitor.IsInOSMode)
                continue;

            activeMonitorOS = monitor;
            return true;
        }

        activeMonitorOS = null;
        return false;
    }

    private static bool AnyGeneralKeyPressed(Keyboard keyboard)
    {
        for (int i = 0; i < keyboard.allKeys.Count; i++)
        {
            KeyControl key = keyboard.allKeys[i];
            if (key == null || !key.wasPressedThisFrame)
                continue;

            if (key == keyboard.backspaceKey
                || key == keyboard.enterKey
                || key == keyboard.numpadEnterKey
                || key == keyboard.spaceKey)
                continue;

            return true;
        }

        return false;
    }

    private static bool IsInputFieldFocused()
    {
        GameObject selectedObject = EventSystem.current != null
            ? EventSystem.current.currentSelectedGameObject
            : null;

        if (selectedObject == null)
            return false;

        TMP_InputField tmpInput = selectedObject.GetComponentInParent<TMP_InputField>();
        if (tmpInput != null && tmpInput.isFocused)
            return true;

        UnityEngine.UI.InputField legacyInput = selectedObject.GetComponentInParent<UnityEngine.UI.InputField>();
        return legacyInput != null && legacyInput.isFocused;
    }
}
