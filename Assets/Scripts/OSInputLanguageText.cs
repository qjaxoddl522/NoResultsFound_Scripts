using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using TMPro;
using UnityEngine;

[RequireComponent(typeof(TMP_Text))]
public sealed class OSInputLanguageText : MonoBehaviour
{
    [SerializeField] private TMP_Text targetText;
    [SerializeField, Min(0.05f)] private float pollInterval = 0.2f;
    [SerializeField] private string unknownLabel = "--";
    [SerializeField] private bool logNativeErrors;

    private float pollTimer;
    private string currentLabel;

    private void Reset()
    {
        targetText = GetComponent<TMP_Text>();
    }

    private void Awake()
    {
        if (targetText == null)
        {
            targetText = GetComponent<TMP_Text>();
        }
    }

    private void OnEnable()
    {
        pollTimer = 0f;
        RefreshLabel(true);
    }

    private void Update()
    {
        pollTimer += Time.unscaledDeltaTime;
        if (pollTimer < pollInterval)
        {
            return;
        }

        pollTimer = 0f;
        RefreshLabel(false);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus)
        {
            RefreshLabel(true);
        }
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (!pauseStatus)
        {
            RefreshLabel(true);
        }
    }

    private void RefreshLabel(bool force)
    {
        string label = OSInputLanguageUtility.GetCurrentLabel(unknownLabel, logNativeErrors);
        if (!force && string.Equals(currentLabel, label, StringComparison.Ordinal))
        {
            return;
        }

        currentLabel = label;
        if (targetText != null)
        {
            targetText.text = label;
        }
    }
}

public static class OSInputLanguageUtility
{
    public static string GetCurrentLabel(string unknownLabel = "--", bool logNativeErrors = false)
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        return WindowsInputLanguage.GetCurrentLabel(unknownLabel, logNativeErrors);
#else
        string languageCode = GetCurrentLanguageCode(logNativeErrors);
        return ToLabel(languageCode, unknownLabel);
#endif
    }

    public static string ToLabel(string languageCode, string unknownLabel = "--")
    {
        string normalizedCode = NormalizeLanguageCode(languageCode);
        switch (normalizedCode)
        {
            case "ko":
                return "가";
            case "en":
                return "EN";
            case "ja":
                return "あ";
            case "zh":
                return "中";
            default:
                return string.IsNullOrWhiteSpace(unknownLabel) ? "--" : unknownLabel;
        }
    }

    public static string GetCurrentLanguageCode(bool logNativeErrors = false)
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        return WindowsInputLanguage.GetCurrentLanguageCode(logNativeErrors);
#elif UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
        return MacInputLanguage.GetCurrentLanguageCode(logNativeErrors);
#else
        return string.Empty;
#endif
    }

    private static string NormalizeLanguageCode(string languageCode)
    {
        if (string.IsNullOrWhiteSpace(languageCode))
        {
            return string.Empty;
        }

        string normalizedCode = languageCode.Trim().Replace('_', '-').ToLowerInvariant();
        int separatorIndex = normalizedCode.IndexOf('-');
        if (separatorIndex > 0)
        {
            normalizedCode = normalizedCode.Substring(0, separatorIndex);
        }

        return normalizedCode;
    }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    private static class WindowsInputLanguage
    {
        private const int ImeCModeNative = 0x0001;
        private const int ImeCModeHangul = ImeCModeNative;
        private const int ImeCModeKatakana = 0x0002;
        private const int ImeCModeFullShape = 0x0008;

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("user32.dll")]
        private static extern IntPtr GetKeyboardLayout(uint idThread);

        [DllImport("user32.dll")]
        private static extern bool GetGUIThreadInfo(uint idThread, ref GuiThreadInfo guiThreadInfo);

        [DllImport("imm32.dll")]
        private static extern IntPtr ImmGetContext(IntPtr hWnd);

        [DllImport("imm32.dll")]
        private static extern bool ImmReleaseContext(IntPtr hWnd, IntPtr hIMC);

        [DllImport("imm32.dll")]
        private static extern bool ImmGetConversionStatus(IntPtr hIMC, out int conversionMode, out int sentenceMode);

        public static string GetCurrentLabel(string unknownLabel, bool logNativeErrors)
        {
            WindowsInputLanguageState state = GetCurrentState(logNativeErrors);
            if (state.LanguageCode == "ko")
            {
                return state.HasConversionMode && state.IsNativeMode ? "한" : "A";
            }

            if (state.LanguageCode == "ja")
            {
                if (!state.HasConversionMode || !state.IsNativeMode)
                {
                    return "A";
                }

                return state.IsKatakanaMode ? "ア" : "あ";
            }

            if (state.LanguageCode == "zh")
            {
                return state.HasConversionMode && !state.IsNativeMode ? "A" : "中";
            }

            return ToLabel(state.LanguageCode, unknownLabel);
        }

        public static string GetCurrentLanguageCode(bool logNativeErrors)
        {
            return GetCurrentState(logNativeErrors).LanguageCode;
        }

        private static WindowsInputLanguageState GetCurrentState(bool logNativeErrors)
        {
            try
            {
                uint threadId = 0;
                IntPtr foregroundWindow = GetForegroundWindow();
                if (foregroundWindow != IntPtr.Zero)
                {
                    threadId = GetWindowThreadProcessId(foregroundWindow, out _);
                }

                IntPtr keyboardLayout = GetKeyboardLayout(threadId);
                int languageId = unchecked((int)((long)keyboardLayout & 0xffff));
                if (languageId == 0)
                {
                    return WindowsInputLanguageState.Empty;
                }

                string languageCode = CultureInfo.GetCultureInfo(languageId).TwoLetterISOLanguageName;
                IntPtr inputWindow = GetInputWindow(threadId, foregroundWindow);
                return ReadConversionState(inputWindow, languageCode);
            }
            catch (Exception exception)
            {
                if (logNativeErrors)
                {
                    Debug.LogWarning($"Failed to read Windows input language: {exception.Message}");
                }

                return WindowsInputLanguageState.Empty;
            }
        }

        private static WindowsInputLanguageState ReadConversionState(IntPtr window, string languageCode)
        {
            WindowsInputLanguageState state = new WindowsInputLanguageState(languageCode);
            if (window == IntPtr.Zero)
            {
                return state;
            }

            IntPtr inputContext = ImmGetContext(window);
            if (inputContext == IntPtr.Zero)
            {
                return state;
            }

            try
            {
                if (!ImmGetConversionStatus(inputContext, out int conversionMode, out _))
                {
                    return state;
                }

                state.HasConversionMode = true;
                state.IsNativeMode = (conversionMode & ImeCModeNative) != 0 || (conversionMode & ImeCModeHangul) != 0;
                state.IsKatakanaMode = (conversionMode & ImeCModeKatakana) != 0;
                state.IsFullShapeMode = (conversionMode & ImeCModeFullShape) != 0;
                return state;
            }
            finally
            {
                ImmReleaseContext(window, inputContext);
            }
        }

        private static IntPtr GetInputWindow(uint threadId, IntPtr fallbackWindow)
        {
            GuiThreadInfo guiThreadInfo = new GuiThreadInfo
            {
                cbSize = Marshal.SizeOf(typeof(GuiThreadInfo))
            };

            if (!GetGUIThreadInfo(threadId, ref guiThreadInfo))
            {
                return fallbackWindow;
            }

            if (guiThreadInfo.hwndFocus != IntPtr.Zero)
            {
                return guiThreadInfo.hwndFocus;
            }

            if (guiThreadInfo.hwndCaret != IntPtr.Zero)
            {
                return guiThreadInfo.hwndCaret;
            }

            if (guiThreadInfo.hwndActive != IntPtr.Zero)
            {
                return guiThreadInfo.hwndActive;
            }

            return fallbackWindow;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GuiThreadInfo
    {
        public int cbSize;
        public int flags;
        public IntPtr hwndActive;
        public IntPtr hwndFocus;
        public IntPtr hwndCapture;
        public IntPtr hwndMenuOwner;
        public IntPtr hwndMoveSize;
        public IntPtr hwndCaret;
        public RectNative rcCaret;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RectNative
    {
        public int left;
        public int top;
        public int right;
        public int bottom;
    }

    private struct WindowsInputLanguageState
    {
        public static readonly WindowsInputLanguageState Empty = new WindowsInputLanguageState(string.Empty);

        public readonly string LanguageCode;
        public bool HasConversionMode;
        public bool IsNativeMode;
        public bool IsKatakanaMode;
        public bool IsFullShapeMode;

        public WindowsInputLanguageState(string languageCode)
        {
            LanguageCode = languageCode;
            HasConversionMode = false;
            IsNativeMode = false;
            IsKatakanaMode = false;
            IsFullShapeMode = false;
        }
    }
#endif

#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
    private static class MacInputLanguage
    {
        private const uint Utf8Encoding = 0x08000100;
        private const string InputSourceLanguagesKey = "TISPropertyInputSourceLanguages";
        private const string InputSourceIdKey = "TISPropertyInputSourceID";

        [DllImport("/System/Library/Frameworks/Carbon.framework/Carbon")]
        private static extern IntPtr TISCopyCurrentKeyboardInputSource();

        [DllImport("/System/Library/Frameworks/Carbon.framework/Carbon")]
        private static extern IntPtr TISGetInputSourceProperty(IntPtr inputSource, IntPtr propertyKey);

        [DllImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation")]
        private static extern IntPtr CFStringCreateWithCString(IntPtr allocator, string cString, uint encoding);

        [DllImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation")]
        private static extern bool CFStringGetCString(IntPtr theString, StringBuilder buffer, long bufferSize, uint encoding);

        [DllImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation")]
        private static extern long CFArrayGetCount(IntPtr theArray);

        [DllImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation")]
        private static extern IntPtr CFArrayGetValueAtIndex(IntPtr theArray, long index);

        [DllImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation")]
        private static extern void CFRelease(IntPtr cf);

        public static string GetCurrentLanguageCode(bool logNativeErrors)
        {
            IntPtr inputSource = IntPtr.Zero;
            try
            {
                inputSource = TISCopyCurrentKeyboardInputSource();
                if (inputSource == IntPtr.Zero)
                {
                    return string.Empty;
                }

                string languageCode = GetFirstLanguageCode(inputSource);
                if (!string.IsNullOrEmpty(languageCode))
                {
                    return languageCode;
                }

                string sourceId = GetStringProperty(inputSource, InputSourceIdKey);
                return GuessLanguageCodeFromInputSourceId(sourceId);
            }
            catch (Exception exception)
            {
                if (logNativeErrors)
                {
                    Debug.LogWarning($"Failed to read macOS input language: {exception.Message}");
                }

                return string.Empty;
            }
            finally
            {
                if (inputSource != IntPtr.Zero)
                {
                    CFRelease(inputSource);
                }
            }
        }

        private static string GetFirstLanguageCode(IntPtr inputSource)
        {
            IntPtr propertyKey = CFStringCreateWithCString(IntPtr.Zero, InputSourceLanguagesKey, Utf8Encoding);
            if (propertyKey == IntPtr.Zero)
            {
                return string.Empty;
            }

            try
            {
                IntPtr languages = TISGetInputSourceProperty(inputSource, propertyKey);
                if (languages == IntPtr.Zero || CFArrayGetCount(languages) <= 0)
                {
                    return string.Empty;
                }

                IntPtr firstLanguage = CFArrayGetValueAtIndex(languages, 0);
                return ConvertCFString(firstLanguage);
            }
            finally
            {
                CFRelease(propertyKey);
            }
        }

        private static string GetStringProperty(IntPtr inputSource, string key)
        {
            IntPtr propertyKey = CFStringCreateWithCString(IntPtr.Zero, key, Utf8Encoding);
            if (propertyKey == IntPtr.Zero)
            {
                return string.Empty;
            }

            try
            {
                IntPtr value = TISGetInputSourceProperty(inputSource, propertyKey);
                return ConvertCFString(value);
            }
            finally
            {
                CFRelease(propertyKey);
            }
        }

        private static string ConvertCFString(IntPtr cfString)
        {
            if (cfString == IntPtr.Zero)
            {
                return string.Empty;
            }

            StringBuilder buffer = new StringBuilder(256);
            return CFStringGetCString(cfString, buffer, buffer.Capacity, Utf8Encoding)
                ? buffer.ToString()
                : string.Empty;
        }

        private static string GuessLanguageCodeFromInputSourceId(string sourceId)
        {
            if (string.IsNullOrEmpty(sourceId))
            {
                return string.Empty;
            }

            string normalizedId = sourceId.ToLowerInvariant();
            if (normalizedId.Contains("korean") || normalizedId.Contains("hangul"))
            {
                return "ko";
            }

            if (normalizedId.Contains("japanese") || normalizedId.Contains("kotoeri"))
            {
                return "ja";
            }

            if (normalizedId.Contains("chinese") || normalizedId.Contains("pinyin") || normalizedId.Contains("zh"))
            {
                return "zh";
            }

            if (normalizedId.Contains("abc") || normalizedId.Contains("roman") || normalizedId.Contains("us"))
            {
                return "en";
            }

            return string.Empty;
        }
    }
#endif
}
