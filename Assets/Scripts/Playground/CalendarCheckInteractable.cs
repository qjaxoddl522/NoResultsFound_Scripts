using UnityEngine;

public sealed class CalendarCheckInteractable : RoomInteractable
{
    [SerializeField] private RoomDayTimeController timeController;
    [SerializeField] private GameObject[] dayMarks = new GameObject[15];
    [SerializeField] private string checkPrompt = "\uB0A0\uC9DC \uCCB4\uD06C";
    [SerializeField] private string checkedPrompt = "\uC624\uB298 \uB0A0\uC9DC \uCCB4\uD06C \uC644\uB8CC";

    private bool[] checkedDays;

    public override string PromptText
    {
        get
        {
            ResolveReferences();

            return IsTodayChecked ? checkedPrompt : checkPrompt;
        }
    }

    public bool IsTodayChecked
    {
        get
        {
            ResolveReferences();
            int dayIndex = CurrentDayIndex;
            return dayIndex >= 0 && dayIndex < CheckedDays.Length && CheckedDays[dayIndex];
        }
    }

    private int CurrentDayIndex
    {
        get
        {
            if (timeController == null)
                return 0;

            return Mathf.Clamp(timeController.CurrentDay - 1, 0, CheckedDays.Length - 1);
        }
    }

    private bool[] CheckedDays
    {
        get
        {
            int requiredLength = Mathf.Max(1, dayMarks != null ? dayMarks.Length : 15);
            if (checkedDays == null || checkedDays.Length != requiredLength)
                checkedDays = new bool[requiredLength];

            return checkedDays;
        }
    }

    private void Awake()
    {
        ResolveReferences();
        HideAllMarks();
    }

    public override bool CanInteract(RoomInteractionController interactor)
    {
        ResolveReferences();
        return base.CanInteract(interactor) && !IsTodayChecked;
    }

    public override bool ShouldShowHoverFeedback(RoomInteractionController interactor)
    {
        return base.ShouldShowHoverFeedback(interactor) && !IsTodayChecked;
    }

    public override void Interact(RoomInteractionController interactor)
    {
        ResolveReferences();

        int dayIndex = CurrentDayIndex;
        if (dayIndex < 0 || dayIndex >= CheckedDays.Length || CheckedDays[dayIndex])
            return;

        CheckedDays[dayIndex] = true;
        SetMarkVisible(dayIndex, true);
    }

    private void HideAllMarks()
    {
        if (dayMarks == null)
            return;

        for (int i = 0; i < dayMarks.Length; i++)
            SetMarkVisible(i, false);
    }

    private void SetMarkVisible(int index, bool visible)
    {
        if (dayMarks == null || index < 0 || index >= dayMarks.Length || dayMarks[index] == null)
            return;

        dayMarks[index].SetActive(visible);
    }

    private void ResolveReferences()
    {
        if (timeController == null)
            timeController = FindFirstObjectByType<RoomDayTimeController>();
    }

    private void OnValidate()
    {
        if (dayMarks == null || dayMarks.Length != 15)
            System.Array.Resize(ref dayMarks, 15);
    }
}
