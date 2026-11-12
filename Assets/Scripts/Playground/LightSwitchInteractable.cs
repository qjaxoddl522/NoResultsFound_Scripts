using UnityEngine;

public sealed class LightSwitchInteractable : RoomInteractable, ISoundInteractionStateProvider
{
    private const string IsOnStateKey = "is_on";
    private const string HasLightsStateKey = "has_lights";

    [Header("Lights")]
    [SerializeField] private Light[] targetLights;
    [SerializeField] private bool useCurrentLightStateOnAwake = true;
    [SerializeField] private bool startsOn = true;

    [Header("Prompt")]
    [SerializeField] private string turnOnPrompt = "\uBD88 \uCF1C\uAE30";
    [SerializeField] private string turnOffPrompt = "\uBD88 \uB044\uAE30";
    [SerializeField] private string missingLightsPrompt = "\uC870\uBA85 \uC5C6\uC74C";

    private bool isOn;

    public override string PromptText
    {
        get
        {
            if (!HasAnyLight)
                return missingLightsPrompt;

            return isOn ? turnOffPrompt : turnOnPrompt;
        }
    }

    public bool IsOn => isOn;
    public bool HasAnyTargetLight => HasAnyLight;

    private bool HasAnyLight
    {
        get
        {
            if (targetLights == null)
                return false;

            for (int i = 0; i < targetLights.Length; i++)
            {
                if (targetLights[i] != null)
                    return true;
            }

            return false;
        }
    }

    private void Awake()
    {
        ResolveReferencesIfEmpty();
        InitializeState();
    }

    public override bool CanInteract(RoomInteractionController interactor)
    {
        return base.CanInteract(interactor)
            && HasAnyLight;
    }

    public override bool ShouldShowHoverFeedback(RoomInteractionController interactor)
    {
        return base.ShouldShowHoverFeedback(interactor) && HasAnyLight;
    }

    public override void Interact(RoomInteractionController interactor)
    {
        if (!HasAnyLight)
            return;

        SetLightsEnabled(!isOn);
    }

    public void SetLightsEnabled(bool value)
    {
        isOn = value;

        if (targetLights == null)
            return;

        for (int i = 0; i < targetLights.Length; i++)
        {
            if (targetLights[i] != null)
                targetLights[i].enabled = isOn;
        }
    }

    public bool TryGetSoundState(string stateKey, out string stateValue)
    {
        if (string.Equals(stateKey, IsOnStateKey, System.StringComparison.OrdinalIgnoreCase))
        {
            stateValue = isOn ? "true" : "false";
            return true;
        }

        if (string.Equals(stateKey, HasLightsStateKey, System.StringComparison.OrdinalIgnoreCase))
        {
            stateValue = HasAnyLight ? "true" : "false";
            return true;
        }

        stateValue = string.Empty;
        return false;
    }

    private void ResolveReferencesIfEmpty()
    {
        if (targetLights != null && targetLights.Length > 0)
            return;

        targetLights = GetComponentsInChildren<Light>(true);
    }

    private void InitializeState()
    {
        if (!HasAnyLight)
        {
            isOn = startsOn;
            return;
        }

        if (useCurrentLightStateOnAwake)
        {
            isOn = IsAnyTargetLightEnabled();
            return;
        }

        SetLightsEnabled(startsOn);
    }

    private bool IsAnyTargetLightEnabled()
    {
        for (int i = 0; i < targetLights.Length; i++)
        {
            if (targetLights[i] != null && targetLights[i].enabled)
                return true;
        }

        return false;
    }
}
