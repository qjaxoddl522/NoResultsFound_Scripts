using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class EndingChoiceButtonJitter : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private RectTransform visualTarget;
    [SerializeField] private Vector2 positionAmplitude = new Vector2(10f, 7f);
    [SerializeField, Min(0f)] private float rotationAmplitude = 2.5f;
    [SerializeField] private Vector2 scaleRange = new Vector2(0.96f, 1.04f);
    [SerializeField, Min(1f)] private float hoverScaleMultiplier = 1.15f;
    [SerializeField, Min(0f)] private float speed = 1.8f;
    [SerializeField] private AnimationCurve horizontalCurve =
        AnimationCurve.EaseInOut(0f, -1f, 1f, 1f);
    [SerializeField] private AnimationCurve verticalCurve =
        AnimationCurve.EaseInOut(0f, 1f, 1f, -1f);
    [SerializeField] private AnimationCurve rotationCurve =
        AnimationCurve.EaseInOut(0f, -1f, 1f, 1f);
    [SerializeField] private AnimationCurve scaleCurve =
        AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [SerializeField] private int randomSeed = 809;

    private Vector2 basePosition;
    private Quaternion baseRotation;
    private Vector3 baseScale;
    private float horizontalNoiseOffset;
    private float verticalNoiseOffset;
    private float rotationNoiseOffset;
    private float scaleNoiseOffset;
    private bool isPointerOver;

    private void Awake()
    {
        if (visualTarget == null)
            visualTarget = transform as RectTransform;

        // The jitter component lives on the visual child while the Button is on its
        // parent. Make the visual participate in UI raycasts so hover events reach
        // this component and then continue up to the existing Button normally.
        Graphic hoverGraphic = visualTarget != null
            ? visualTarget.GetComponent<Graphic>()
            : null;
        if (hoverGraphic != null)
            hoverGraphic.raycastTarget = true;

        CaptureBaseTransform();
        InitializeNoiseOffsets();
    }

    private void OnEnable()
    {
        CaptureBaseTransform();
    }

    private void OnDisable()
    {
        isPointerOver = false;
        RestoreBaseTransform();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isPointerOver = true;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isPointerOver = false;
    }

    private void Update()
    {
        if (visualTarget == null)
            return;

        float time = Time.unscaledTime * Mathf.Max(0f, speed);
        float x = EvaluateSignedNoise(horizontalCurve, horizontalNoiseOffset, time);
        float y = EvaluateSignedNoise(verticalCurve, verticalNoiseOffset, time * 0.83f);
        float rotation = EvaluateSignedNoise(rotationCurve, rotationNoiseOffset, time * 1.13f);
        float scaleT = Mathf.Clamp01(
            EvaluateUnsignedNoise(scaleCurve, scaleNoiseOffset, time * 0.71f));
        float uniformScale = Mathf.Lerp(scaleRange.x, scaleRange.y, scaleT);
        if (isPointerOver)
            uniformScale *= hoverScaleMultiplier;

        visualTarget.anchoredPosition = basePosition + new Vector2(
            x * positionAmplitude.x,
            y * positionAmplitude.y);
        visualTarget.localRotation = baseRotation * Quaternion.Euler(
            0f,
            0f,
            rotation * rotationAmplitude);
        visualTarget.localScale = Vector3.Scale(
            baseScale,
            new Vector3(uniformScale, uniformScale, 1f));
    }

    public void RestoreBaseTransform()
    {
        if (visualTarget == null)
            return;

        visualTarget.anchoredPosition = basePosition;
        visualTarget.localRotation = baseRotation;
        visualTarget.localScale = baseScale;
    }

    private void CaptureBaseTransform()
    {
        if (visualTarget == null)
            return;

        basePosition = visualTarget.anchoredPosition;
        baseRotation = visualTarget.localRotation;
        baseScale = visualTarget.localScale;
    }

    private void InitializeNoiseOffsets()
    {
        var random = new System.Random(randomSeed);
        horizontalNoiseOffset = (float)random.NextDouble() * 1000f;
        verticalNoiseOffset = (float)random.NextDouble() * 1000f;
        rotationNoiseOffset = (float)random.NextDouble() * 1000f;
        scaleNoiseOffset = (float)random.NextDouble() * 1000f;
    }

    private static float EvaluateSignedNoise(
        AnimationCurve curve,
        float noiseOffset,
        float time)
    {
        float noise = Mathf.PerlinNoise(noiseOffset, time);
        if (curve == null || curve.length == 0)
            return noise * 2f - 1f;

        return curve.Evaluate(noise);
    }

    private static float EvaluateUnsignedNoise(
        AnimationCurve curve,
        float noiseOffset,
        float time)
    {
        float noise = Mathf.PerlinNoise(noiseOffset, time);
        if (curve == null || curve.length == 0)
            return noise;

        return curve.Evaluate(noise);
    }

#if UNITY_EDITOR
    public void Editor_Configure(RectTransform target, int seed)
    {
        visualTarget = target;
        randomSeed = seed;
    }
#endif
}
