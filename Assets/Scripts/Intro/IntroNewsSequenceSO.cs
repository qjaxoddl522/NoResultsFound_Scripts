using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class IntroNewsSlide
{
    [SerializeField] private Sprite image;
    [SerializeField] private bool overrideHoldDuration;
    [SerializeField, Min(0f)] private float holdDuration = 3f;

    public Sprite Image => image;
    public bool OverrideHoldDuration => overrideHoldDuration;
    public float HoldDuration => Mathf.Max(0f, holdDuration);
}

[CreateAssetMenu(
    fileName = "IntroNewsSequence",
    menuName = "Darkweb/Intro/News Sequence")]
public sealed class IntroNewsSequenceSO : ScriptableObject
{
    [Header("Slides")]
    [SerializeField, Min(0f)] private float defaultHoldDuration = 3f;
    [SerializeField] private List<IntroNewsSlide> slides = new();

    [Header("Whole CRT Push")]
    [InspectorName("Start Scale")]
    [Tooltip("전체 뉴스 연출이 시작될 때 브라운관 화면에 적용할 배율입니다.")]
    [SerializeField, Min(0.01f)] private float zoomStart = 1f;
    [InspectorName("End Scale")]
    [Tooltip("마지막 정적 노이즈 직전에 브라운관 화면이 도달할 배율입니다.")]
    [SerializeField, Min(0.01f)] private float zoomEnd = 1.07f;
    [InspectorName("Scale Curve")]
    [Tooltip("모든 사진과 전환을 포함한 전체 연출 시간에 걸쳐 적용되는 확대 곡선입니다.")]
    [SerializeField] private AnimationCurve zoomCurve =
        AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Opening")]
    [SerializeField, Min(0f)] private float initialBlackDuration = 0.35f;
    [SerializeField, Min(0f)] private float powerOnDuration = 0.45f;

    [Header("Signal Transition")]
    [InspectorName("Between Slides Duration")]
    [SerializeField, Min(0f)] private float staticTransitionDuration = 0.35f;
    [InspectorName("Final Static Duration")]
    [Tooltip("Duration of the static noise played after the final news image.")]
    [SerializeField, Min(0f)] private float finalStaticDuration = 0.35f;
    [SerializeField, Range(0.05f, 0.45f)] private float staticAttackRatio = 0.25f;
    [SerializeField, Range(0.1f, 0.8f)] private float staticHoldRatio = 0.5f;

    [Header("Closing")]
    [SerializeField, Min(0f)] private float powerOffDuration = 0.35f;
    [SerializeField, Min(0f)] private float finalBlackDuration = 1.5f;

    public IReadOnlyList<IntroNewsSlide> Slides => slides;
    public float DefaultHoldDuration => Mathf.Max(0f, defaultHoldDuration);
    public float ScreenPushStart => Mathf.Max(0.01f, zoomStart);
    public float ScreenPushEnd => Mathf.Max(0.01f, zoomEnd);
    public AnimationCurve ScreenPushCurve => zoomCurve;

    // Kept for compatibility with existing tools and serialized data.
    public float ZoomStart => Mathf.Max(0.01f, zoomStart);
    public float ZoomEnd => Mathf.Max(0.01f, zoomEnd);
    public AnimationCurve ZoomCurve => zoomCurve;
    public float InitialBlackDuration => Mathf.Max(0f, initialBlackDuration);
    public float PowerOnDuration => Mathf.Max(0f, powerOnDuration);
    public float StaticTransitionDuration => Mathf.Max(0f, staticTransitionDuration);
    public float FinalStaticDuration => Mathf.Max(0f, finalStaticDuration);
    public float StaticAttackRatio => Mathf.Clamp(staticAttackRatio, 0.05f, 0.45f);
    public float StaticHoldRatio => Mathf.Clamp(staticHoldRatio, 0.1f, 0.8f);
    public float PowerOffDuration => Mathf.Max(0f, powerOffDuration);
    public float FinalBlackDuration => Mathf.Max(0f, finalBlackDuration);

    public float ResolveHoldDuration(IntroNewsSlide slide)
    {
        return slide != null && slide.OverrideHoldDuration
            ? slide.HoldDuration
            : DefaultHoldDuration;
    }

    public float EvaluateScreenPush(float progress)
    {
        float normalized = Mathf.Clamp01(progress);
        float curved = zoomCurve != null && zoomCurve.length > 0
            ? zoomCurve.Evaluate(normalized)
            : normalized;
        return Mathf.LerpUnclamped(ScreenPushStart, ScreenPushEnd, curved);
    }

    public float EvaluateZoom(float progress)
    {
        return EvaluateScreenPush(progress);
    }

    public void ClampValues()
    {
        defaultHoldDuration = Mathf.Max(0f, defaultHoldDuration);
        zoomStart = Mathf.Max(0.01f, zoomStart);
        zoomEnd = Mathf.Max(0.01f, zoomEnd);
        initialBlackDuration = Mathf.Max(0f, initialBlackDuration);
        powerOnDuration = Mathf.Max(0f, powerOnDuration);
        staticTransitionDuration = Mathf.Max(0f, staticTransitionDuration);
        finalStaticDuration = Mathf.Max(0f, finalStaticDuration);
        staticAttackRatio = Mathf.Clamp(staticAttackRatio, 0.05f, 0.45f);
        staticHoldRatio = Mathf.Clamp(
            staticHoldRatio,
            0.1f,
            0.95f - staticAttackRatio);
        powerOffDuration = Mathf.Max(0f, powerOffDuration);
        finalBlackDuration = Mathf.Max(0f, finalBlackDuration);
    }

    private void OnValidate()
    {
        ClampValues();
    }
}
