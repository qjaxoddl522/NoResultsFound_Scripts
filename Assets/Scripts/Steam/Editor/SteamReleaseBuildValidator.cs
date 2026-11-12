#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

public sealed class SteamReleaseBuildValidator : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        if (!IsStandalone(report.summary.platform)
            || (report.summary.options & BuildOptions.Development) != 0)
        {
            return;
        }

        uint appId = SteamAppIdConfig.LoadConfiguredAppId();
        if (appId == 0 || appId == SteamAppIdConfig.DevelopmentAppId)
        {
            throw new BuildFailedException(
                "Steam release build blocked: Assets/Resources/SteamAppId.txt must contain "
                + "the real production App ID instead of 0 or the development App ID 480.");
        }
    }

    private static bool IsStandalone(BuildTarget target)
    {
        return target == BuildTarget.StandaloneWindows
            || target == BuildTarget.StandaloneWindows64
            || target == BuildTarget.StandaloneLinux64
            || target == BuildTarget.StandaloneOSX;
    }
}
#endif
