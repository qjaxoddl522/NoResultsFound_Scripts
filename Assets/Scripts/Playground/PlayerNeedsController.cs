using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class PlayerNeedsController : MonoBehaviour
{
    private const string SubjectKey = "player";
    private const string FoodWarningEventId = "need.food.warning";
    private const string FoodFailedEventId = "need.food.failed";
    private const string SleepWarningEventId = "need.sleep.warning";
    private const string SleepFailedEventId = "need.sleep.failed";

    [Header("References")]
    [SerializeField] private RoomDayTimeController timeController;
    [SerializeField] private FoodConsumptionController foodController;
    [SerializeField] private RoomSleepController sleepController;

    [Header("Food")]
    [SerializeField] private float foodWarningHours = 18f;
    [SerializeField] private float starvationFailureHours = 24f;

    [Header("Sleep")]
    [SerializeField] private float sleepWarningHours = 18f;
    [SerializeField] private float overworkFailureHours = 24f;

    [Header("Output")]
    [SerializeField] private bool emitInvestigationEvents = true;
    [SerializeField] private bool emitEndingSignals = true;
    [SerializeField] private string starvationEndingSignalId = "ending_starvation";
    [SerializeField] private string overworkEndingSignalId = "ending_overwork_bed";

    private long lastFoodSafeAbsoluteMinutes;
    private long lastSleepSafeAbsoluteMinutes;
    private bool foodWarningRaised;
    private bool foodFailedRaised;
    private bool sleepWarningRaised;
    private bool sleepFailedRaised;
    private bool terminalFailureRaised;
    private bool warnedMissingTimeController;

    public float FoodWarningHours => foodWarningHours;
    public float StarvationFailureHours => starvationFailureHours;
    public float SleepWarningHours => sleepWarningHours;
    public float OverworkFailureHours => overworkFailureHours;
    public float FoodElapsedHours => timeController != null ? ElapsedHoursSince(lastFoodSafeAbsoluteMinutes) : 0f;
    public float SleepElapsedHours => timeController != null ? ElapsedHoursSince(lastSleepSafeAbsoluteMinutes) : 0f;
    public bool FoodWarningRaised => foodWarningRaised;
    public bool FoodFailedRaised => foodFailedRaised;
    public bool SleepWarningRaised => sleepWarningRaised;
    public bool SleepFailedRaised => sleepFailedRaised;
    public bool TerminalFailureRaised => terminalFailureRaised;

    private void Awake()
    {
        ResolveReferences();
        ResetNeedTimersToCurrentTime();
    }

    private void OnEnable()
    {
        ResolveReferences();
        Subscribe();
        ResetNeedTimersToCurrentTime();
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    public void ForceEvaluateNeeds()
    {
        EvaluateNeeds();
    }

    public void ResetFoodNeedToCurrentTime()
    {
        ResolveReferences();
        if (timeController == null)
        {
            WarnMissingTimeController();
            return;
        }

        lastFoodSafeAbsoluteMinutes = CurrentAbsoluteMinutes;
        foodWarningRaised = false;
        foodFailedRaised = false;
        terminalFailureRaised = false;
    }

    public void ResetSleepNeedToCurrentTime()
    {
        ResolveReferences();
        if (timeController == null)
        {
            WarnMissingTimeController();
            return;
        }

        lastSleepSafeAbsoluteMinutes = CurrentAbsoluteMinutes;
        sleepWarningRaised = false;
        sleepFailedRaised = false;
        terminalFailureRaised = false;
    }

    public void ResetAllNeedsToCurrentTime()
    {
        ResolveReferences();
        ResetNeedTimersToCurrentTime();
    }

    private void Subscribe()
    {
        if (timeController != null)
        {
            timeController.TimeChanged -= HandleTimeChanged;
            timeController.TimeChanged += HandleTimeChanged;
        }

        if (foodController != null)
        {
            foodController.FoodConsumed -= HandleFoodConsumed;
            foodController.FoodConsumed += HandleFoodConsumed;
        }

        if (sleepController != null)
        {
            sleepController.WakeCompleted -= HandleWakeCompleted;
            sleepController.WakeCompleted += HandleWakeCompleted;
        }
    }

    private void Unsubscribe()
    {
        if (timeController != null)
        {
            timeController.TimeChanged -= HandleTimeChanged;
        }

        if (foodController != null)
        {
            foodController.FoodConsumed -= HandleFoodConsumed;
        }

        if (sleepController != null)
        {
            sleepController.WakeCompleted -= HandleWakeCompleted;
        }
    }

    private void HandleTimeChanged(RoomDayTimeController controller)
    {
        EvaluateNeeds();
    }

    private void HandleFoodConsumed(FoodConsumptionController controller)
    {
        if (timeController == null)
        {
            ResolveReferences();
        }

        lastFoodSafeAbsoluteMinutes = CurrentAbsoluteMinutes;
        foodWarningRaised = false;
        foodFailedRaised = false;
    }

    private void HandleWakeCompleted(RoomSleepController controller)
    {
        if (timeController == null)
        {
            ResolveReferences();
        }

        lastSleepSafeAbsoluteMinutes = CurrentAbsoluteMinutes;
        sleepWarningRaised = false;
        sleepFailedRaised = false;
    }

    private void EvaluateNeeds()
    {
        if (timeController == null)
        {
            ResolveReferences();
        }

        if (timeController == null)
        {
            WarnMissingTimeController();
            return;
        }

        EvaluateFoodNeed();

        if (sleepController != null && sleepController.IsBusy)
        {
            return;
        }

        EvaluateSleepNeed();
    }

    private void EvaluateFoodNeed()
    {
        float elapsedHours = ElapsedHoursSince(lastFoodSafeAbsoluteMinutes);

        if (!foodWarningRaised && elapsedHours >= foodWarningHours)
        {
            foodWarningRaised = true;
            RaiseInvestigationEvent(FoodWarningEventId, elapsedHours, foodWarningHours);
        }

        if (!foodFailedRaised && elapsedHours >= starvationFailureHours)
        {
            foodFailedRaised = true;
            RaiseFailure(FoodFailedEventId, starvationEndingSignalId, elapsedHours, starvationFailureHours);
        }
    }

    private void EvaluateSleepNeed()
    {
        float elapsedHours = ElapsedHoursSince(lastSleepSafeAbsoluteMinutes);

        if (!sleepWarningRaised && elapsedHours >= sleepWarningHours)
        {
            sleepWarningRaised = true;
            RaiseInvestigationEvent(SleepWarningEventId, elapsedHours, sleepWarningHours);
        }

        if (!sleepFailedRaised && elapsedHours >= overworkFailureHours)
        {
            sleepFailedRaised = true;
            RaiseFailure(SleepFailedEventId, overworkEndingSignalId, elapsedHours, overworkFailureHours);
        }
    }

    private void RaiseFailure(string eventId, string endingSignalId, float elapsedHours, float thresholdHours)
    {
        if (terminalFailureRaised)
        {
            return;
        }

        terminalFailureRaised = true;
        RaiseInvestigationEvent(eventId, elapsedHours, thresholdHours);

        if (emitEndingSignals)
        {
            EndingSignalBus.Raise(endingSignalId);
        }
    }

    private void RaiseInvestigationEvent(string eventId, float elapsedHours, float thresholdHours)
    {
        if (!emitInvestigationEvents)
        {
            return;
        }

        Dictionary<string, string> metadata = new Dictionary<string, string>
        {
            { "elapsedHours", FormatHours(elapsedHours) },
            { "thresholdHours", FormatHours(thresholdHours) }
        };

        InvestigationEventBus.Raise(eventId, this, SubjectKey, metadata);
    }

    private float ElapsedHoursSince(long absoluteMinutes)
    {
        long elapsedMinutes = Math.Max(0, CurrentAbsoluteMinutes - absoluteMinutes);
        return elapsedMinutes / 60f;
    }

    private long CurrentAbsoluteMinutes => timeController != null ? timeController.CurrentAbsoluteMinutes : 0L;

    private void ResetNeedTimersToCurrentTime()
    {
        if (timeController == null)
        {
            return;
        }

        long now = timeController.CurrentAbsoluteMinutes;
        lastFoodSafeAbsoluteMinutes = now;
        lastSleepSafeAbsoluteMinutes = now;
        foodWarningRaised = false;
        foodFailedRaised = false;
        sleepWarningRaised = false;
        sleepFailedRaised = false;
        terminalFailureRaised = false;
    }

    private void ResolveReferences()
    {
        if (timeController == null)
        {
            timeController = GetComponent<RoomDayTimeController>();
        }

        if (timeController == null)
        {
            timeController = FindFirstObjectByType<RoomDayTimeController>();
        }

        if (foodController == null)
        {
            foodController = GetComponent<FoodConsumptionController>();
        }

        if (foodController == null)
        {
            foodController = FindFirstObjectByType<FoodConsumptionController>();
        }

        if (sleepController == null)
        {
            sleepController = GetComponent<RoomSleepController>();
        }

        if (sleepController == null)
        {
            sleepController = FindFirstObjectByType<RoomSleepController>();
        }
    }

    private void WarnMissingTimeController()
    {
        if (warnedMissingTimeController)
        {
            return;
        }

        warnedMissingTimeController = true;
        Debug.LogWarning($"{nameof(PlayerNeedsController)} could not find a {nameof(RoomDayTimeController)}.", this);
    }

    private static string FormatHours(float hours)
    {
        return hours.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private void OnValidate()
    {
        foodWarningHours = Mathf.Max(0f, foodWarningHours);
        starvationFailureHours = Mathf.Max(0.01f, starvationFailureHours);
        foodWarningHours = Mathf.Min(foodWarningHours, starvationFailureHours);

        sleepWarningHours = Mathf.Max(0f, sleepWarningHours);
        overworkFailureHours = Mathf.Max(0.01f, overworkFailureHours);
        sleepWarningHours = Mathf.Min(sleepWarningHours, overworkFailureHours);
    }
}
