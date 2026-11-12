using System;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

[RequireComponent(typeof(TMP_Text))]
public class OSClockText : MonoBehaviour
{
    private static readonly Guid DefaultTableGuid = new Guid("efdbdb1b9f42235478989c816e20de51");
    private const string AmKey = "clock.am";
    private const string PmKey = "clock.pm";

    private enum ClockSource
    {
        AutoRoomThenSystem,
        RoomDayTimeController,
        SystemClock
    }

    [SerializeField] private TMP_Text timeText;
    [SerializeField] private ClockSource clockSource = ClockSource.AutoRoomThenSystem;
    [SerializeField] private RoomDayTimeController roomTimeController;
    [SerializeField] private float refreshInterval = 1f;
    [SerializeField] private bool useTwelveHourClock = true;
    [SerializeField] private LocalizedString amText;
    [SerializeField] private LocalizedString pmText;
    [SerializeField] private string fallbackAmText = "\uC624\uC804";
    [SerializeField] private string fallbackPmText = "\uC624\uD6C4";

    [Header("Fallback When Room Time Is Missing")]
    [SerializeField] private int fallbackYear = 2026;
    [SerializeField] private int fallbackMonth = 1;
    [SerializeField] private int fallbackDay = 1;
    [SerializeField] private int fallbackHour = 9;
    [SerializeField] private int fallbackMinute;

    private float nextRefreshTime;
    private RoomDayTimeController subscribedRoomTimeController;
    private LocalizedString defaultAmText;
    private LocalizedString defaultPmText;

    private void Awake()
    {
        CacheReferences();
        EnsureDefaultLocalizedStrings();
        SubscribeRoomTime();
        Refresh();
    }

    private void OnEnable()
    {
        CacheReferences();
        EnsureDefaultLocalizedStrings();
        SubscribeRoomTime();
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
        RegisterLocalizedStringHandlers();
        Refresh();
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        UnregisterLocalizedStringHandlers();
        UnsubscribeRoomTime();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextRefreshTime)
            return;

        CacheReferences();
        SubscribeRoomTime();
        Refresh();
    }

    private void CacheReferences()
    {
        if (timeText == null)
            timeText = GetComponent<TMP_Text>();

        if (roomTimeController == null && clockSource != ClockSource.SystemClock)
            roomTimeController = FindFirstObjectByType<RoomDayTimeController>();
    }

    private void Refresh()
    {
        if (timeText == null)
            return;

        DateTime now = ResolveCurrentTime();
        int hour = now.Hour;
        string meridiem = string.Empty;

        if (useTwelveHourClock)
        {
            meridiem = now.Hour < 12
                ? GetLocalizedString(GetAmText(), fallbackAmText)
                : GetLocalizedString(GetPmText(), fallbackPmText);
            hour = now.Hour % 12;
            if (hour == 0)
                hour = 12;
        }

        timeText.text = useTwelveHourClock
            ? $"{meridiem} {hour}:{now.Minute:00}"
            : $"{hour:00}:{now.Minute:00}";
        nextRefreshTime = Time.unscaledTime + Mathf.Max(0.1f, refreshInterval);
    }

    private DateTime ResolveCurrentTime()
    {
        if (clockSource != ClockSource.SystemClock)
        {
            if (roomTimeController == null)
                roomTimeController = FindFirstObjectByType<RoomDayTimeController>();

            if (roomTimeController != null)
                return roomTimeController.CurrentDateTime;
        }

        if (clockSource == ClockSource.RoomDayTimeController)
            return new DateTime(fallbackYear, fallbackMonth, fallbackDay, fallbackHour, fallbackMinute, 0);

        return DateTime.Now;
    }

    private void SubscribeRoomTime()
    {
        if (clockSource == ClockSource.SystemClock)
        {
            UnsubscribeRoomTime();
            return;
        }

        if (roomTimeController == null)
            roomTimeController = FindFirstObjectByType<RoomDayTimeController>();

        if (subscribedRoomTimeController == roomTimeController)
            return;

        UnsubscribeRoomTime();

        if (roomTimeController == null)
            return;

        subscribedRoomTimeController = roomTimeController;
        subscribedRoomTimeController.TimeChanged += HandleRoomTimeChanged;
        subscribedRoomTimeController.NewDayStarted += HandleRoomTimeChanged;
    }

    private void UnsubscribeRoomTime()
    {
        if (subscribedRoomTimeController == null)
            return;

        subscribedRoomTimeController.TimeChanged -= HandleRoomTimeChanged;
        subscribedRoomTimeController.NewDayStarted -= HandleRoomTimeChanged;
        subscribedRoomTimeController = null;
    }

    private void HandleRoomTimeChanged(RoomDayTimeController controller)
    {
        Refresh();
    }

    private void HandleSelectedLocaleChanged(UnityEngine.Localization.Locale locale)
    {
        RefreshLocalizedString(GetAmText());
        RefreshLocalizedString(GetPmText());
        Refresh();
    }

    private void RegisterLocalizedStringHandlers()
    {
        RegisterLocalizedStringHandler(GetAmText());
        RegisterLocalizedStringHandler(GetPmText());
    }

    private void UnregisterLocalizedStringHandlers()
    {
        UnregisterLocalizedStringHandler(GetAmText());
        UnregisterLocalizedStringHandler(GetPmText());
    }

    private void RegisterLocalizedStringHandler(LocalizedString localizedString)
    {
        if (localizedString == null || localizedString.IsEmpty)
            return;

        localizedString.StringChanged -= HandleLocalizedStringChanged;
        localizedString.StringChanged += HandleLocalizedStringChanged;
    }

    private void UnregisterLocalizedStringHandler(LocalizedString localizedString)
    {
        if (localizedString == null || localizedString.IsEmpty)
            return;

        localizedString.StringChanged -= HandleLocalizedStringChanged;
    }

    private void HandleLocalizedStringChanged(string value)
    {
        Refresh();
    }

    private void EnsureDefaultLocalizedStrings()
    {
        defaultAmText ??= new LocalizedString(DefaultTableGuid, AmKey);
        defaultPmText ??= new LocalizedString(DefaultTableGuid, PmKey);
    }

    private LocalizedString GetAmText()
    {
        EnsureDefaultLocalizedStrings();
        return amText != null && !amText.IsEmpty ? amText : defaultAmText;
    }

    private LocalizedString GetPmText()
    {
        EnsureDefaultLocalizedStrings();
        return pmText != null && !pmText.IsEmpty ? pmText : defaultPmText;
    }

    private static void RefreshLocalizedString(LocalizedString localizedString)
    {
        if (localizedString == null || localizedString.IsEmpty)
            return;

        localizedString.RefreshString();
    }

    private static string GetLocalizedString(LocalizedString localizedString, string fallback)
    {
        if (localizedString == null || localizedString.IsEmpty)
            return fallback;

        string value;
        try
        {
            value = localizedString.GetLocalizedString();
        }
        catch (Exception)
        {
            return fallback;
        }

        return string.IsNullOrWhiteSpace(value) ? fallback : value;
    }

    private void OnValidate()
    {
        refreshInterval = Mathf.Max(0.1f, refreshInterval);
        fallbackYear = Mathf.Clamp(fallbackYear, 1, 9999);
        fallbackMonth = Mathf.Clamp(fallbackMonth, 1, 12);
        fallbackDay = Mathf.Clamp(fallbackDay, 1, DateTime.DaysInMonth(fallbackYear, fallbackMonth));
        fallbackHour = Mathf.Clamp(fallbackHour, 0, 23);
        fallbackMinute = Mathf.Clamp(fallbackMinute, 0, 59);
    }
}
