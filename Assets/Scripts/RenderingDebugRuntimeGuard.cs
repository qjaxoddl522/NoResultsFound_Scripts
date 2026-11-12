using UnityEngine;
using UnityEngine.Rendering;

internal static class RenderingDebugRuntimeGuard
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void DisableRuntimeRenderingDebugger()
    {
        DebugManager.instance.enableRuntimeUI = false;
    }
}
