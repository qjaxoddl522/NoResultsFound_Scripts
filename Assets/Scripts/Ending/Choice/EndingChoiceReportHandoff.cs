using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Preserves the live FinalMotive report presentation across the OS ->
/// EndingChoice scene load. Registration happens when FinalChat completes;
/// the live report is promoted before the choice scene is loaded.
/// </summary>
public static class EndingChoiceReportHandoff
{
    private static ProgramReportSubmissionSequence pendingSequence;
    private static GameObject persistentRoot;
    private static MonitorVisualTransitionController persistentCrtPresenter;

    public static bool HasPending => pendingSequence != null;

    public static bool Register(ProgramReportSubmissionSequence sequence)
    {
        if (sequence == null)
            return false;

        if (pendingSequence != null && pendingSequence != sequence)
            Release();

        pendingSequence = sequence;
        return true;
    }

    public static bool PromotePendingForSceneLoad()
    {
        if (pendingSequence == null)
            return false;

        ReleasePersistentRootOnly();
        persistentRoot = new GameObject(
            "EndingChoiceReportHandoff",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster),
            typeof(FixedAspectRatioExclusion));
        Object.DontDestroyOnLoad(persistentRoot);

        Canvas canvas = persistentRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = short.MaxValue - 1;

        CanvasScaler scaler = persistentRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform host = persistentRoot.GetComponent<RectTransform>();
        if (pendingSequence.PromoteForEndingChoice(host))
        {
            StandaloneOSCrtPresentation osCrt =
                Object.FindFirstObjectByType<StandaloneOSCrtPresentation>(
                    FindObjectsInactive.Include);
            if (osCrt != null)
            {
                osCrt.TryPromoteTransitionCanvas(
                    canvas,
                    canvas.sortingOrder,
                    out persistentCrtPresenter);
            }

            return true;
        }

        Object.Destroy(persistentRoot);
        persistentRoot = null;
        return false;
    }

    public static bool TryAdopt(RectTransform sceneHost, Transform choiceRoot)
    {
        if (pendingSequence == null || sceneHost == null)
            return false;

        bool adopted = pendingSequence.AdoptInEndingChoice(sceneHost, choiceRoot);
        if (!adopted)
            return false;

        ReleasePersistentRootOnly();
        return true;
    }

    public static void Release()
    {
        if (pendingSequence != null)
            pendingSequence.ReleaseEndingChoiceHandoff();
        pendingSequence = null;
        ReleasePersistentRootOnly();
    }

    private static void ReleasePersistentRootOnly()
    {
        if (persistentRoot != null)
            Object.Destroy(persistentRoot);
        persistentRoot = null;

        if (persistentCrtPresenter != null)
        {
            // EndingChoiceScene creates its replacement CRT output before it
            // adopts the report. Keep the retiring output behind that new one
            // for the remainder of this frame, then destroy it normally.
            persistentCrtPresenter.PrepareFullscreenPresentationForReplacement();
            Object.Destroy(persistentCrtPresenter.gameObject);
        }
        persistentCrtPresenter = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        pendingSequence = null;
        persistentRoot = null;
        persistentCrtPresenter = null;
    }
}
