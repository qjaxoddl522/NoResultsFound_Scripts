using System;
using TMPro;
using UnityEngine;

public sealed class WallDigitalClockText : MonoBehaviour
{
    [SerializeField] private RoomDayTimeController timeController;
    [SerializeField] private TMP_Text clockText;
    [SerializeField] private string timeFormat = "{0:00}:{1:00}";
    [SerializeField] private string missingTimeText = "--:--";

    private RoomDayTimeController subscribedTimeController;

    private void Awake()
    {
        ResolveReferences();
    }

    private void OnEnable()
    {
        ResolveReferences();
        Subscribe();
        Refresh();
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    private void ResolveReferences()
    {
        if (clockText == null)
        {
            clockText = GetComponent<TMP_Text>();
        }

        if (clockText == null)
        {
            clockText = GetComponentInChildren<TMP_Text>(true);
        }

        if (timeController == null)
        {
            timeController = FindFirstObjectByType<RoomDayTimeController>();
        }
    }

    private void Subscribe()
    {
        if (subscribedTimeController == timeController)
        {
            return;
        }

        Unsubscribe();

        if (timeController == null)
        {
            return;
        }

        subscribedTimeController = timeController;
        subscribedTimeController.TimeChanged += HandleTimeChanged;
        subscribedTimeController.NewDayStarted += HandleTimeChanged;
    }

    private void Unsubscribe()
    {
        if (subscribedTimeController == null)
        {
            return;
        }

        subscribedTimeController.TimeChanged -= HandleTimeChanged;
        subscribedTimeController.NewDayStarted -= HandleTimeChanged;
        subscribedTimeController = null;
    }

    private void HandleTimeChanged(RoomDayTimeController controller)
    {
        Refresh();
    }

    private void Refresh()
    {
        if (clockText == null)
        {
            return;
        }

        if (timeController == null)
        {
            clockText.text = missingTimeText;
            return;
        }

        clockText.text = FormatTime(timeController.CurrentHour, timeController.CurrentMinute);
    }

    private string FormatTime(int hour, int minute)
    {
        string format = string.IsNullOrWhiteSpace(timeFormat) ? "{0:00}:{1:00}" : timeFormat;

        try
        {
            return string.Format(format, hour, minute);
        }
        catch (FormatException)
        {
            return $"{hour:00}:{minute:00}";
        }
    }
}
