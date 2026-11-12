using TMPro;
using UnityEngine;

public sealed class RoomDebugTimeView : MonoBehaviour
{
    [SerializeField] private RoomDayTimeController timeController;
    [SerializeField] private TextMeshProUGUI timeLabel;
    [SerializeField] private string format = "Day {0} / {1} {2}";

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
        if (timeController == null)
        {
            return;
        }

        timeController.TimeChanged -= HandleTimeChanged;
        timeController.NewDayStarted -= HandleTimeChanged;
    }

    private void ResolveReferences()
    {
        if (timeLabel == null)
        {
            timeLabel = GetComponent<TextMeshProUGUI>();
        }

        if (timeController == null)
        {
            timeController = FindFirstObjectByType<RoomDayTimeController>();
        }
    }

    private void Subscribe()
    {
        if (timeController == null)
        {
            Debug.LogWarning($"{nameof(RoomDebugTimeView)} has no {nameof(RoomDayTimeController)} reference.", this);
            return;
        }

        timeController.TimeChanged -= HandleTimeChanged;
        timeController.NewDayStarted -= HandleTimeChanged;
        timeController.TimeChanged += HandleTimeChanged;
        timeController.NewDayStarted += HandleTimeChanged;
    }

    private void HandleTimeChanged(RoomDayTimeController controller)
    {
        Refresh();
    }

    private void Refresh()
    {
        if (timeLabel == null || timeController == null)
        {
            return;
        }

        timeLabel.text = string.Format(
            format,
            timeController.CurrentDay,
            timeController.MaxDay,
            timeController.ClockText);
    }
}
