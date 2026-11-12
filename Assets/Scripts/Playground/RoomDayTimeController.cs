using System;
using UnityEngine;

public enum TimeAdvanceMode
{
    RealTime,
    EventDriven
}

public sealed class RoomDayTimeController : MonoBehaviour
{
    private const int MinutesPerDay = 24 * 60;

    [Header("Day")]
    [SerializeField] private int currentDay = 1;
    [SerializeField] private int maxDay = 15;

    [Header("Calendar")]
    [SerializeField] private int startYear = 2026;
    [SerializeField] private int startMonth = 1;
    [SerializeField] private int startDay = 1;

    [Header("Initial Clock")]
    [SerializeField] private int startHour = 9;
    [SerializeField] private int startMinute;

    [Header("Clock")]
    [SerializeField] private int displayTickMinutes = 15;
    [SerializeField] private float dayDurationSeconds = 1200f;
    [SerializeField] private bool startClockOnAwake = true;
    [SerializeField] private TimeAdvanceMode timeAdvanceMode = TimeAdvanceMode.EventDriven;

    [Header("Monitor Power")]
    [SerializeField] private MonitorOSInteractionController[] monitors;

    private int currentMinutes;
    private float realTimeSecondsAccumulator;
    private bool isClockRunning;
    private bool warnedMissingMonitors;

    public int CurrentDay => currentDay;
    public int MaxDay => maxDay;
    public int CurrentHour => currentMinutes / 60;
    public int CurrentMinute => currentMinutes % 60;
    public long CurrentAbsoluteMinutes => ((long)Mathf.Max(0, currentDay - 1) * MinutesPerDay) + currentMinutes;
    public DateTime StartDate => new DateTime(startYear, startMonth, startDay);
    public DateTime CurrentDate => StartDate.AddDays(Mathf.Max(0, currentDay - 1));
    public DateTime CurrentDateTime => CurrentDate.AddHours(CurrentHour).AddMinutes(CurrentMinute);
    public bool IsClockRunning => isClockRunning;
    public TimeAdvanceMode AdvanceMode => timeAdvanceMode;
    public float RealSecondsPerGameHour => dayDurationSeconds / 24f;
    public float DayDurationSeconds => dayDurationSeconds;
    public float DayProgress01 => currentMinutes / (float)MinutesPerDay;
    public float DisplayDayProgress01 => DayProgress01;
    public string ClockText => $"{CurrentHour:00}:{CurrentMinute:00}";

    public event Action<RoomDayTimeController> TimeChanged;
    public event Action<RoomDayTimeController> NewDayStarted;

    private int InitialTotalMinutes => startHour * 60 + startMinute;
    private float SecondsPerDisplayTick => dayDurationSeconds * Mathf.Max(1, displayTickMinutes) / MinutesPerDay;

    private void Awake()
    {
        ClampSettings();
        currentMinutes = InitialTotalMinutes;
        realTimeSecondsAccumulator = 0f;
        isClockRunning = startClockOnAwake;

        SetMonitorsPowered(true);
        NewDayStarted?.Invoke(this);
        TimeChanged?.Invoke(this);
    }

    private void Update()
    {
        if (timeAdvanceMode != TimeAdvanceMode.RealTime || !isClockRunning)
        {
            return;
        }

        realTimeSecondsAccumulator += Time.deltaTime;
        float secondsPerTick = SecondsPerDisplayTick;
        if (realTimeSecondsAccumulator < secondsPerTick)
        {
            return;
        }

        int ticks = Mathf.FloorToInt(realTimeSecondsAccumulator / secondsPerTick);
        realTimeSecondsAccumulator -= ticks * secondsPerTick;
        AdvanceClockMinutes(ticks * Mathf.Max(1, displayTickMinutes));
    }

    [Obsolete("Use AdvanceMinutes or sleep-duration selection instead. This no longer resets to a fixed wake hour.")]
    public void BeginNextDayPaused()
    {
        PauseClock();
        AdvanceMinutes(MinutesPerDay - currentMinutes);
    }

    public void ResumeClock()
    {
        isClockRunning = true;
    }

    public void PauseClock()
    {
        isClockRunning = false;
    }

    public void AdvanceMinutes(int minutes)
    {
        if (minutes <= 0)
        {
            return;
        }

        realTimeSecondsAccumulator = 0f;
        AdvanceClockMinutes(minutes);
    }

    public void AdvanceToHourMinute(int hour, int minute)
    {
        hour = Mathf.Clamp(hour, 0, 23);
        minute = Mathf.Clamp(minute, 0, 59);
        SetCurrentMinutes(hour * 60 + minute);
    }

    public RoomDayTimeSnapshot ExportSnapshot()
    {
        return new RoomDayTimeSnapshot
        {
            currentDay = currentDay,
            currentMinutes = currentMinutes,
            isClockRunning = isClockRunning
        };
    }

    public void ImportSnapshot(RoomDayTimeSnapshot snapshot)
    {
        if (snapshot == null)
            return;

        int previousDay = currentDay;
        currentDay = Mathf.Clamp(snapshot.currentDay, 1, maxDay);
        currentMinutes = Mathf.Clamp(snapshot.currentMinutes, 0, MinutesPerDay - 1);
        realTimeSecondsAccumulator = 0f;
        isClockRunning = snapshot.isClockRunning;

        if (currentDay != previousDay)
            NewDayStarted?.Invoke(this);

        TimeChanged?.Invoke(this);
    }

    public void SetMonitorReferences(MonitorOSInteractionController[] monitorReferences)
    {
        monitors = monitorReferences;
    }

    private void AdvanceClockMinutes(int minutes)
    {
        if (minutes <= 0)
        {
            return;
        }

        int remainingMinutes = minutes;
        while (remainingMinutes > 0)
        {
            int minutesUntilMidnight = MinutesPerDay - currentMinutes;
            if (remainingMinutes < minutesUntilMidnight)
            {
                currentMinutes += remainingMinutes;
                remainingMinutes = 0;
                break;
            }

            remainingMinutes -= minutesUntilMidnight;
            currentMinutes = 0;
            currentDay++;
            NewDayStarted?.Invoke(this);
        }

        TimeChanged?.Invoke(this);
    }

    private void SetCurrentMinutes(int totalMinutes)
    {
        int clampedMinutes = Mathf.Clamp(totalMinutes, 0, MinutesPerDay - 1);
        if (currentMinutes == clampedMinutes)
        {
            return;
        }

        currentMinutes = clampedMinutes;
        realTimeSecondsAccumulator = 0f;
        TimeChanged?.Invoke(this);
    }

    private void SetMonitorsPowered(bool powered)
    {
        ResolveMonitorsIfNeeded();

        if (monitors == null || monitors.Length == 0)
        {
            WarnMissingMonitors();
            return;
        }

        for (int i = 0; i < monitors.Length; i++)
        {
            if (monitors[i] != null)
            {
                monitors[i].SetPowered(powered);
            }
        }
    }

    private void ResolveMonitorsIfNeeded()
    {
        if (monitors != null && monitors.Length > 0)
        {
            return;
        }

        monitors = FindObjectsByType<MonitorOSInteractionController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
    }

    private void WarnMissingMonitors()
    {
        if (warnedMissingMonitors)
        {
            return;
        }

        warnedMissingMonitors = true;
        Debug.LogWarning($"{nameof(RoomDayTimeController)} has no monitor references. Monitor power will not be initialized.", this);
    }

    private void ClampSettings()
    {
        maxDay = Mathf.Max(1, maxDay);
        currentDay = Mathf.Max(1, currentDay);
        startYear = Mathf.Clamp(startYear, 1, 9999);
        startMonth = Mathf.Clamp(startMonth, 1, 12);
        startDay = Mathf.Clamp(startDay, 1, DateTime.DaysInMonth(startYear, startMonth));
        startHour = Mathf.Clamp(startHour, 0, 23);
        startMinute = Mathf.Clamp(startMinute, 0, 59);
        displayTickMinutes = Mathf.Max(1, displayTickMinutes);
        dayDurationSeconds = Mathf.Max(0.01f, dayDurationSeconds);
    }

    private void OnValidate()
    {
        ClampSettings();
    }
}
