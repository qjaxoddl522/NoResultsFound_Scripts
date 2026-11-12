using UnityEngine.InputSystem;

/// <summary>
/// Physical typing gestures for revealing predetermined text. Never uses IME text.
/// </summary>
public static class ScriptedTypingInput
{
    public static bool SubmitPressed => Keyboard.current != null
        && (Keyboard.current.enterKey.wasPressedThisFrame
            || Keyboard.current.numpadEnterKey.wasPressedThisFrame);

    public static bool BackspacePressed => Keyboard.current != null
        && Keyboard.current.backspaceKey.wasPressedThisFrame;

    public static bool TabPressed => Keyboard.current != null
        && Keyboard.current.tabKey.wasPressedThisFrame;

    public static int CountPressedTypingKeys()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null
            || keyboard.ctrlKey.isPressed
            || keyboard.altKey.isPressed
            || keyboard.leftMetaKey.isPressed
            || keyboard.rightMetaKey.isPressed)
        {
            return 0;
        }

        int count = 0;
        foreach (var key in keyboard.allKeys)
        {
            if (IsTypingKey(key.keyCode) && key.wasPressedThisFrame)
                count++;
        }

        return count;
    }

    public static bool IsTypingKey(Key key)
    {
        return key == Key.Space
            || (key >= Key.Backquote && key <= Key.Digit0)
            || (key >= Key.NumpadDivide && key <= Key.Numpad9)
            || (key >= Key.OEM1 && key <= Key.OEM5);
    }
}
