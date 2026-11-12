using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(fileName = "DebugHotkeySettings", menuName = "Debug/Hotkey Settings")]
public sealed class DebugHotkeySettings : ScriptableObject
{
    public const string ResourceName = "DebugHotkeySettings";

    [Header("Availability")]
    [SerializeField] private bool debugHotkeysEnabled = true;
    [SerializeField] private bool enableInEditor = true;
    [SerializeField] private bool enableInDevelopmentBuild = true;
    [SerializeField] private bool enableInReleaseBuild;

    [Header("Key Bindings")]
    [SerializeField] private KeyCode osCrtPreviewToggleKey = KeyCode.F2;
    [SerializeField] private KeyCode communitySiteKey = KeyCode.F4;
    [FormerlySerializedAs("reportEvaluateKey")]
    [SerializeField] private KeyCode reportAdvanceKey = KeyCode.F6;
    [SerializeField] private KeyCode taskAutoFillKey = KeyCode.F7;
    [SerializeField] private KeyCode chatAutoAdvanceKey = KeyCode.F8;
    [SerializeField] private KeyCode subtitlePreviewKey = KeyCode.F9;
    [SerializeField] private KeyCode achievementResetKey = KeyCode.F10;
    [SerializeField] private KeyCode reloadAndLoadKey = KeyCode.F11;

    [Header("Subtitle Preview")]
    [SerializeField, TextArea(2, 4)]
    private string subtitlePreviewText = "[DEBUG] 자막 표시 테스트입니다. / Subtitle preview.";
    [SerializeField, Min(0.25f)] private float subtitlePreviewDuration = 3f;

    [Header("OS CRT Preview")]
    [SerializeField] private MonitorCRTProfileSO osCrtPreviewProfile;
    [SerializeField] private Material osCrtPreviewMaterial;

    [Header("Community Site")]
    [SerializeField] private OSProgramDefinition communityBrowserProgram;
    [SerializeField] private string communitySiteAddress = "nineocto.com";
    [SerializeField] private string communityAutoLoginAccountId;

    [Header("Report Advance")]
    [SerializeField] private StoryFlagSO reportUnlockedFlag;

    public KeyCode OsCrtPreviewToggleKey => osCrtPreviewToggleKey;
    public KeyCode CommunitySiteKey => communitySiteKey;
    public KeyCode ReportAdvanceKey => reportAdvanceKey;
    public KeyCode TaskAutoFillKey => taskAutoFillKey;
    public KeyCode ChatAutoAdvanceKey => chatAutoAdvanceKey;
    public KeyCode SubtitlePreviewKey => subtitlePreviewKey;
    public KeyCode AchievementResetKey => achievementResetKey;
    public KeyCode ReloadAndLoadKey => reloadAndLoadKey;
    public string SubtitlePreviewText => subtitlePreviewText ?? string.Empty;
    public float SubtitlePreviewDuration => Mathf.Max(0.25f, subtitlePreviewDuration);
    public MonitorCRTProfileSO OsCrtPreviewProfile => osCrtPreviewProfile;
    public Material OsCrtPreviewMaterial => osCrtPreviewMaterial;
    public OSProgramDefinition CommunityBrowserProgram => communityBrowserProgram;
    public string CommunitySiteAddress => communitySiteAddress;
    public string CommunityAutoLoginAccountId => communityAutoLoginAccountId;
    public StoryFlagSO ReportUnlockedFlag => reportUnlockedFlag;

    public bool IsEnabledForCurrentBuild()
    {
        if (!debugHotkeysEnabled)
            return false;

        if (Application.isEditor)
            return enableInEditor;

        return Debug.isDebugBuild
            ? enableInDevelopmentBuild
            : enableInReleaseBuild;
    }
}
