using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Password-entry adapter used by the locked-folder popup.
///
/// Folder passwords are intentionally ASCII.  While the popup is open, this
/// component reads the physical keyboard positions instead of TMP's IME text
/// composition.  Therefore a player with a Korean 2-beolsik layout types the
/// same password as a player with an English layout (for example, a Korean
/// name entered on a 2-beolsik keyboard produces its QWERTY key sequence)
/// without TMP rendering each composing jamo as a
/// separate password bullet.
/// </summary>
[DisallowMultipleComponent]
public sealed class OSFolderPasswordKeyboardInput : MonoBehaviour
{
    private static readonly HashSet<int> ActiveCaptureOwners = new HashSet<int>();

    private static readonly Key[] LetterKeys =
    {
        Key.A, Key.B, Key.C, Key.D, Key.E, Key.F, Key.G, Key.H, Key.I,
        Key.J, Key.K, Key.L, Key.M, Key.N, Key.O, Key.P, Key.Q, Key.R,
        Key.S, Key.T, Key.U, Key.V, Key.W, Key.X, Key.Y, Key.Z
    };

    private static readonly char[] LetterCharacters = "abcdefghijklmnopqrstuvwxyz".ToCharArray();

    private static readonly Key[] DigitKeys =
    {
        Key.Digit0, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4,
        Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9
    };

    private static readonly char[] DigitCharacters = "0123456789".ToCharArray();
    private static readonly char[] ShiftedDigitCharacters = ")!@#$%^&*(".ToCharArray();

    private TMP_InputField passwordInput;
    private string currentValue = string.Empty;
    private bool isCapturing;
    private bool originalReadOnly;
    private bool readOnlyWasCaptured;

    public string CurrentValue => currentValue;
    public static bool IsImeSuppressed => ActiveCaptureOwners.Count > 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ActiveCaptureOwners.Clear();
    }

    public void Configure(TMP_InputField inputField)
    {
        if (passwordInput == inputField)
            return;

        EndCapture();
        passwordInput = inputField;
        currentValue = passwordInput != null ? passwordInput.text ?? string.Empty : string.Empty;
    }

    public void BeginCapture()
    {
        if (passwordInput == null)
            return;

        if (!readOnlyWasCaptured)
        {
            originalReadOnly = passwordInput.readOnly;
            readOnlyWasCaptured = true;
        }

        // TMP remains selected for keyboard/UI navigation, but it must not
        // receive composing IME characters in addition to our physical keys.
        passwordInput.readOnly = true;
        if (!isCapturing)
        {
            isCapturing = true;
            ActiveCaptureOwners.Add(GetInstanceID());
        }

        currentValue = passwordInput.text ?? string.Empty;
        DisableImeComposition();
        SynchronizeInput();
    }

    public void EndCapture()
    {
        bool wasCapturing = isCapturing;
        isCapturing = false;
        ActiveCaptureOwners.Remove(GetInstanceID());

        if (passwordInput != null && readOnlyWasCaptured)
            passwordInput.readOnly = originalReadOnly;

        readOnlyWasCaptured = false;

        // Other OS text fields (notes, chat, etc.) must still be able to use
        // IME after the password popup has closed.
        if (wasCapturing && !IsImeSuppressed)
            TMPInputFieldImeSupport.RestoreSystemIme();
    }

    public void Clear()
    {
        currentValue = string.Empty;
        SynchronizeInput();
    }

    public void Focus()
    {
        if (passwordInput == null)
            return;

        passwordInput.ActivateInputField();
        SetCaretToEnd();
        DisableImeComposition();
    }

    /// <summary>
    /// Processes one frame of keyboard input.  Returns true when Enter was
    /// pressed, so the owner can run the normal confirmation logic.
    /// </summary>
    public bool ProcessInput()
    {
        if (!isCapturing || passwordInput == null)
            return false;

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return false;

        DisableImeComposition();

        bool controlHeld = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed ||
                           keyboard.leftCommandKey.isPressed || keyboard.rightCommandKey.isPressed;

        if (controlHeld && keyboard.aKey.wasPressedThisFrame)
        {
            // The popup only supports a single password value.  Treat Select
            // All as selecting the full value, ready to be replaced.
            Clear();
            return false;
        }

        if (controlHeld && keyboard.vKey.wasPressedThisFrame)
        {
            Append(NormalizeClipboardText(GUIUtility.systemCopyBuffer));
            return false;
        }

        if (keyboard.backspaceKey.wasPressedThisFrame)
        {
            RemoveLastCharacter();
            return false;
        }

        if (keyboard.deleteKey.wasPressedThisFrame)
        {
            Clear();
            return false;
        }

        if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
            return true;

        char typedCharacter = GetPhysicalKeyCharacter(keyboard);
        if (typedCharacter != '\0')
            Append(typedCharacter.ToString());

        return false;
    }

    private void OnDisable()
    {
        EndCapture();
    }

    private void Append(string value)
    {
        if (string.IsNullOrEmpty(value))
            return;

        currentValue += value;
        SynchronizeInput();
    }

    private void RemoveLastCharacter()
    {
        if (string.IsNullOrEmpty(currentValue))
            return;

        currentValue = currentValue.Substring(0, currentValue.Length - 1);
        SynchronizeInput();
    }

    private void SynchronizeInput()
    {
        if (passwordInput == null)
            return;

        passwordInput.SetTextWithoutNotify(currentValue);
        passwordInput.ForceLabelUpdate();
        SetCaretToEnd();
    }

    private void SetCaretToEnd()
    {
        if (passwordInput == null)
            return;

        int length = currentValue != null ? currentValue.Length : 0;
        passwordInput.caretPosition = length;
        passwordInput.selectionAnchorPosition = length;
        passwordInput.selectionFocusPosition = length;
    }

    private static void DisableImeComposition()
    {
        if (Keyboard.current != null)
            Keyboard.current.SetIMEEnabled(false);
    }

    private static char GetPhysicalKeyCharacter(Keyboard keyboard)
    {
        bool shiftHeld = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
        bool capsLockEnabled = keyboard.capsLockKey.isPressed;

        for (int i = 0; i < LetterKeys.Length; i++)
        {
            if (!keyboard[LetterKeys[i]].wasPressedThisFrame)
                continue;

            char letter = LetterCharacters[i];
            return shiftHeld ^ capsLockEnabled ? char.ToUpperInvariant(letter) : letter;
        }

        for (int i = 0; i < DigitKeys.Length; i++)
        {
            if (keyboard[DigitKeys[i]].wasPressedThisFrame)
                return shiftHeld ? ShiftedDigitCharacters[i] : DigitCharacters[i];
        }

        if (keyboard.numpad0Key.wasPressedThisFrame) return '0';
        if (keyboard.numpad1Key.wasPressedThisFrame) return '1';
        if (keyboard.numpad2Key.wasPressedThisFrame) return '2';
        if (keyboard.numpad3Key.wasPressedThisFrame) return '3';
        if (keyboard.numpad4Key.wasPressedThisFrame) return '4';
        if (keyboard.numpad5Key.wasPressedThisFrame) return '5';
        if (keyboard.numpad6Key.wasPressedThisFrame) return '6';
        if (keyboard.numpad7Key.wasPressedThisFrame) return '7';
        if (keyboard.numpad8Key.wasPressedThisFrame) return '8';
        if (keyboard.numpad9Key.wasPressedThisFrame) return '9';

        if (keyboard.spaceKey.wasPressedThisFrame) return ' ';
        if (keyboard.minusKey.wasPressedThisFrame) return shiftHeld ? '_' : '-';
        if (keyboard.equalsKey.wasPressedThisFrame) return shiftHeld ? '+' : '=';
        if (keyboard.leftBracketKey.wasPressedThisFrame) return shiftHeld ? '{' : '[';
        if (keyboard.rightBracketKey.wasPressedThisFrame) return shiftHeld ? '}' : ']';
        if (keyboard.backslashKey.wasPressedThisFrame) return shiftHeld ? '|' : '\\';
        if (keyboard.semicolonKey.wasPressedThisFrame) return shiftHeld ? ':' : ';';
        if (keyboard.quoteKey.wasPressedThisFrame) return shiftHeld ? '\"' : '\'';
        if (keyboard.backquoteKey.wasPressedThisFrame) return shiftHeld ? '~' : '`';
        if (keyboard.commaKey.wasPressedThisFrame) return shiftHeld ? '<' : ',';
        if (keyboard.periodKey.wasPressedThisFrame) return shiftHeld ? '>' : '.';
        if (keyboard.slashKey.wasPressedThisFrame) return shiftHeld ? '?' : '/';

        return '\0';
    }

    private static string NormalizeClipboardText(string value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        StringBuilder normalized = new StringBuilder(value.Length);
        for (int i = 0; i < value.Length; i++)
        {
            char character = value[i];
            if (TryAppendHangulKeySequence(character, normalized))
                continue;

            if (character >= ' ' && character <= '~')
                normalized.Append(character);
        }

        return normalized.ToString();
    }

    private static bool TryAppendHangulKeySequence(char character, StringBuilder output)
    {
        const int HangulSyllableStart = 0xAC00;
        const int HangulSyllableEnd = 0xD7A3;

        if (character >= HangulSyllableStart && character <= HangulSyllableEnd)
        {
            int syllableIndex = character - HangulSyllableStart;
            int initial = syllableIndex / (21 * 28);
            int vowel = syllableIndex % (21 * 28) / 28;
            int final = syllableIndex % 28;

            output.Append(InitialKeys[initial]);
            output.Append(VowelKeys[vowel]);
            output.Append(FinalKeys[final]);
            return true;
        }

        if (character >= '\u1100' && character <= '\u1112')
        {
            output.Append(InitialKeys[character - '\u1100']);
            return true;
        }

        if (character >= '\u1161' && character <= '\u1175')
        {
            output.Append(VowelKeys[character - '\u1161']);
            return true;
        }

        if (character >= '\u11A8' && character <= '\u11C2')
        {
            output.Append(FinalKeys[character - '\u11A7']);
            return true;
        }

        return TryAppendCompatibilityJamo(character, output);
    }

    private static bool TryAppendCompatibilityJamo(char character, StringBuilder output)
    {
        string keySequence = character switch
        {
            '\u3131' => "r",  '\u3132' => "R",  '\u3133' => "rt", '\u3134' => "s",  '\u3135' => "sw", '\u3136' => "sg",
            '\u3137' => "e",  '\u3138' => "E",  '\u3139' => "f",  '\u313A' => "fr", '\u313B' => "fa", '\u313C' => "fq",
            '\u313D' => "ft", '\u313E' => "fx", '\u313F' => "fv", '\u3140' => "fg", '\u3141' => "a",  '\u3142' => "q",
            '\u3143' => "Q",  '\u3144' => "qt", '\u3145' => "t",  '\u3146' => "T",  '\u3147' => "d",  '\u3148' => "w",
            '\u3149' => "W",  '\u314A' => "c",  '\u314B' => "z",  '\u314C' => "x",  '\u314D' => "v",  '\u314E' => "g",
            '\u314F' => "k",  '\u3150' => "o",  '\u3151' => "i",  '\u3152' => "O",  '\u3153' => "j",  '\u3154' => "p",
            '\u3155' => "u",  '\u3156' => "P",  '\u3157' => "h",  '\u3158' => "hk", '\u3159' => "ho", '\u315A' => "hl",
            '\u315B' => "y",  '\u315C' => "n",  '\u315D' => "nj", '\u315E' => "np", '\u315F' => "nl", '\u3160' => "b",
            '\u3161' => "m",  '\u3162' => "ml", '\u3163' => "l",
            _ => null
        };

        if (keySequence == null)
            return false;

        output.Append(keySequence);
        return true;
    }

    private static readonly string[] InitialKeys =
    {
        "r", "R", "s", "e", "E", "f", "a", "q", "Q", "t", "T", "d", "w", "W", "c", "z", "x", "v", "g"
    };

    private static readonly string[] VowelKeys =
    {
        "k", "o", "i", "O", "j", "p", "u", "P", "h", "hk", "ho", "hl", "y", "n", "nj", "np", "nl", "b", "m", "ml", "l"
    };

    private static readonly string[] FinalKeys =
    {
        "", "r", "R", "rt", "s", "sw", "sg", "e", "f", "fr", "fa", "fq", "ft", "fx", "fv", "fg", "a", "q", "qt", "t", "T", "d", "w", "c", "z", "x", "v", "g"
    };
}
