using System;
using UnityEngine;

public sealed class FoodConsumptionController : MonoBehaviour
{
    [SerializeField] private RoomDayTimeController timeController;
    [SerializeField] private float foodCooldownHours = 6f;

    private bool hasConsumedFood;
    private long lastFoodConsumedAbsoluteMinutes;

    public float FoodCooldownHours => foodCooldownHours;
    public bool HasConsumedFood => hasConsumedFood;
    public long LastFoodConsumedAbsoluteMinutes => lastFoodConsumedAbsoluteMinutes;
    public int RemainingCooldownMinutes
    {
        get
        {
            if (!hasConsumedFood || timeController == null)
            {
                return 0;
            }

            long elapsedMinutes = Math.Max(0, timeController.CurrentAbsoluteMinutes - lastFoodConsumedAbsoluteMinutes);
            int elapsedInt = elapsedMinutes > int.MaxValue ? int.MaxValue : (int)elapsedMinutes;
            int cooldownMinutes = Mathf.CeilToInt(Mathf.Max(0f, foodCooldownHours) * 60f);
            return Mathf.Max(0, cooldownMinutes - elapsedInt);
        }
    }

    public bool CanEat
    {
        get
        {
            ResolveReferences();
            return RemainingCooldownMinutes <= 0;
        }
    }

    public event Action<FoodConsumptionController> FoodConsumed;

    private void Awake()
    {
        ResolveReferences();
    }

    public bool TryConsumeFood()
    {
        ResolveReferences();

        if (!CanEat)
        {
            return false;
        }

        hasConsumedFood = true;
        lastFoodConsumedAbsoluteMinutes = timeController != null ? timeController.CurrentAbsoluteMinutes : 0L;
        FoodConsumed?.Invoke(this);
        return true;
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
    }

    private void OnValidate()
    {
        foodCooldownHours = Mathf.Max(0f, foodCooldownHours);
    }
}
