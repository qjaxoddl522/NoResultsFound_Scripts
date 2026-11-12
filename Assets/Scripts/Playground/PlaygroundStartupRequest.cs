using UnityEngine;

public static class PlaygroundStartupRequest
{
    public readonly struct ComputerIntroRequest
    {
        public ComputerIntroRequest(
            bool waitsForSaveLoad,
            float blackHoldDuration,
            OSProgramDefinition introProgram,
            ChatScenarioSO introScenario,
            Color backgroundColor,
            float appearDelay)
        {
            WaitsForSaveLoad = waitsForSaveLoad;
            BlackHoldDuration = Mathf.Max(0f, blackHoldDuration);
            IntroProgram = introProgram;
            IntroScenario = introScenario;
            BackgroundColor = backgroundColor;
            AppearDelay = Mathf.Max(0f, appearDelay);
        }

        public bool WaitsForSaveLoad { get; }
        public float BlackHoldDuration { get; }
        public OSProgramDefinition IntroProgram { get; }
        public ChatScenarioSO IntroScenario { get; }
        public Color BackgroundColor { get; }
        public float AppearDelay { get; }
        public bool HasLiveChatIntro =>
            !WaitsForSaveLoad && IntroProgram != null && IntroScenario != null;
    }

    private static bool wakeIntroRequested;
    private static bool loadAutosaveRequested;
    private static bool loadSleepRequested;
    private static bool computerIntroRequested;
    private static bool computerIntroWaitsForSaveLoad;
    private static float computerIntroBlackHoldDuration;
    private static OSProgramDefinition computerIntroProgram;
    private static ChatScenarioSO computerIntroScenario;
    private static Color computerIntroBackgroundColor = Color.black;
    private static float computerIntroAppearDelay;
    private static string requestedSavePath = string.Empty;

    public static bool IsWakeIntroRequested => wakeIntroRequested;
    public static bool IsLoadAutosaveRequested => loadAutosaveRequested;
    public static bool IsLoadSleepRequested => loadSleepRequested;
    public static bool IsComputerIntroRequested => computerIntroRequested;
    public static bool ComputerIntroWaitsForSaveLoad => computerIntroWaitsForSaveLoad;
    public static float ComputerIntroBlackHoldDuration =>
        computerIntroBlackHoldDuration;
    public static OSProgramDefinition ComputerIntroProgram =>
        computerIntroProgram;
    public static ChatScenarioSO ComputerIntroScenario =>
        computerIntroScenario;
    public static Color ComputerIntroBackgroundColor =>
        computerIntroBackgroundColor;
    public static float ComputerIntroAppearDelay =>
        computerIntroAppearDelay;
    public static bool IsLiveChatIntroRequested =>
        computerIntroRequested
        && !computerIntroWaitsForSaveLoad
        && computerIntroProgram != null
        && computerIntroScenario != null;

    public static void RequestWakeIntro()
    {
        wakeIntroRequested = true;
    }

    public static void RequestComputerIntro(
        float blackHoldDuration = 0f,
        OSProgramDefinition introProgram = null,
        ChatScenarioSO introScenario = null)
    {
        RequestComputerIntro(
            blackHoldDuration,
            introProgram,
            introScenario,
            Color.black,
            0f);
    }

    public static void RequestComputerIntro(
        float blackHoldDuration,
        OSProgramDefinition introProgram,
        ChatScenarioSO introScenario,
        Color backgroundColor)
    {
        RequestComputerIntro(
            blackHoldDuration,
            introProgram,
            introScenario,
            backgroundColor,
            0f);
    }

    public static void RequestComputerIntro(
        float blackHoldDuration,
        OSProgramDefinition introProgram,
        ChatScenarioSO introScenario,
        Color backgroundColor,
        float appearDelay)
    {
        computerIntroRequested = true;
        computerIntroWaitsForSaveLoad = false;
        computerIntroBlackHoldDuration = Mathf.Max(0f, blackHoldDuration);
        computerIntroProgram = introProgram;
        computerIntroScenario = introScenario;
        computerIntroBackgroundColor = backgroundColor;
        computerIntroAppearDelay = Mathf.Max(0f, appearDelay);
        wakeIntroRequested = false;
        loadSleepRequested = false;
    }

    public static void RequestLoadAutosave()
    {
        RequestLoadSaveData(string.Empty);
    }

    public static void RequestLoadSaveData(string savePath)
    {
        loadAutosaveRequested = true;
        wakeIntroRequested = false;
        loadSleepRequested = false;
        computerIntroRequested = true;
        computerIntroWaitsForSaveLoad = true;
        computerIntroBlackHoldDuration = 0f;
        computerIntroProgram = null;
        computerIntroScenario = null;
        computerIntroBackgroundColor = Color.black;
        computerIntroAppearDelay = 0f;
        requestedSavePath = savePath ?? string.Empty;
    }

    public static bool ConsumeComputerIntroRequest(out bool waitsForSaveLoad)
    {
        bool requested = ConsumeComputerIntroRequest(out ComputerIntroRequest request);
        waitsForSaveLoad = request.WaitsForSaveLoad;
        return requested;
    }

    public static bool ConsumeComputerIntroRequest(out ComputerIntroRequest request)
    {
        bool requested = computerIntroRequested;
        request = new ComputerIntroRequest(
            computerIntroWaitsForSaveLoad,
            computerIntroBlackHoldDuration,
            computerIntroProgram,
            computerIntroScenario,
            computerIntroBackgroundColor,
            computerIntroAppearDelay);
        computerIntroRequested = false;
        computerIntroWaitsForSaveLoad = false;
        computerIntroBlackHoldDuration = 0f;
        computerIntroProgram = null;
        computerIntroScenario = null;
        computerIntroBackgroundColor = Color.black;
        computerIntroAppearDelay = 0f;
        return requested;
    }

    public static bool ConsumeWakeIntroRequest()
    {
        bool requested = wakeIntroRequested;
        wakeIntroRequested = false;
        return requested;
    }

    public static bool ConsumeLoadAutosaveRequest()
    {
        return ConsumeLoadAutosaveRequest(out _);
    }

    public static bool ConsumeLoadAutosaveRequest(out string savePath)
    {
        bool requested = loadAutosaveRequested;
        loadAutosaveRequested = false;
        savePath = requestedSavePath;
        requestedSavePath = string.Empty;
        return requested;
    }

    public static bool ConsumeLoadSleepRequest()
    {
        bool requested = loadSleepRequested;
        loadSleepRequested = false;
        return requested;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        wakeIntroRequested = false;
        loadAutosaveRequested = false;
        loadSleepRequested = false;
        computerIntroRequested = false;
        computerIntroWaitsForSaveLoad = false;
        computerIntroBlackHoldDuration = 0f;
        computerIntroProgram = null;
        computerIntroScenario = null;
        computerIntroBackgroundColor = Color.black;
        computerIntroAppearDelay = 0f;
        requestedSavePath = string.Empty;
    }
}
