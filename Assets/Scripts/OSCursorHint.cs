using UnityEngine;

public sealed class OSCursorHint : MonoBehaviour
{
    [SerializeField] private OSCursorType cursorType = OSCursorType.Arrow;

    public OSCursorType CursorType => cursorType;

    public void SetCursorType(OSCursorType value)
    {
        cursorType = value;
    }
}
