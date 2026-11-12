using UnityEngine;
using UnityEngine.EventSystems;

public static class OSPointerClickRules
{
    public const float DoubleClickIntervalSeconds = 0.45f;
    public const float DoubleClickMaxDistancePixels = 10f;

    public struct DoubleClickState
    {
        internal bool HasPreviousClick;
        internal float PreviousClickTime;
        internal Vector2 PreviousClickPosition;
    }

    public static bool IsPrimaryClick(PointerEventData eventData)
    {
        return eventData != null
            && eventData.button == PointerEventData.InputButton.Left;
    }

    public static bool RegisterDoubleClick(
        PointerEventData eventData,
        ref DoubleClickState state)
    {
        if (!IsPrimaryClick(eventData))
            return false;

        if (eventData.clickCount < 2)
        {
            RememberClick(eventData.position, ref state);
            return false;
        }

        return RegisterDoubleClick(eventData.position, ref state);
    }

    public static bool RegisterDoubleClick(
        Vector2 screenPosition,
        ref DoubleClickState state)
    {
        float now = Time.unscaledTime;
        bool isDoubleClick = state.HasPreviousClick
            && now - state.PreviousClickTime <= DoubleClickIntervalSeconds
            && (screenPosition - state.PreviousClickPosition).sqrMagnitude
                <= DoubleClickMaxDistancePixels * DoubleClickMaxDistancePixels;

        if (isDoubleClick)
        {
            ResetDoubleClick(ref state);
            return true;
        }

        RememberClick(screenPosition, ref state, now);
        return false;
    }

    public static void ResetDoubleClick(ref DoubleClickState state)
    {
        state = default;
    }

    private static void RememberClick(
        Vector2 screenPosition,
        ref DoubleClickState state,
        float clickTime = -1f)
    {
        state.HasPreviousClick = true;
        state.PreviousClickTime = clickTime >= 0f ? clickTime : Time.unscaledTime;
        state.PreviousClickPosition = screenPosition;
    }
}
