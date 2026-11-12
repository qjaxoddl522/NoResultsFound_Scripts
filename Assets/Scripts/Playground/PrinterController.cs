using System;
using System.Collections;
using UnityEngine;

public sealed class PrinterController : MonoBehaviour
{
    private static PrinterController instance;

    [Header("Paper Motion")]
    [SerializeField] private GameObject paperPrefab;
    [SerializeField] private Transform paperStart;
    [SerializeField] private Transform paperEnd;
    [SerializeField] private Transform photoStackTarget;
    [SerializeField, Min(0.01f)] private float printDuration = 1.1f;
    [SerializeField] private AnimationCurve printCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Fallback Paper")]
    [SerializeField] private Vector3 fallbackPaperScale = new Vector3(0.18f, 0.01f, 0.24f);
    [SerializeField] private Color fallbackPaperColor = Color.white;

    [Header("Sound Events")]
    [SerializeField] private string printStartedSoundEventId = "printer_print_started";

    private void Awake()
    {
        instance = this;
    }

    private void OnEnable()
    {
        instance = this;
    }

    private void OnDisable()
    {
        if (instance == this)
            instance = null;
    }

    public static PrinterController Resolve()
    {
        if (instance != null && instance.isActiveAndEnabled)
            return instance;

        instance = FindFirstObjectByType<PrinterController>(FindObjectsInactive.Exclude);
        return instance != null && instance.isActiveAndEnabled ? instance : null;
    }

    public bool PrintPhoto(string sourceId, string fileName, Action<string, string> completed)
    {
        if (!isActiveAndEnabled)
            return false;

        StartCoroutine(PrintRoutine(sourceId ?? string.Empty, fileName ?? string.Empty, completed));
        return true;
    }

    public void ConfigureRuntimePaperPath(Transform start, Transform end, Transform stackTarget)
    {
        paperStart = start;
        paperEnd = end;
        photoStackTarget = stackTarget;
    }

    private IEnumerator PrintRoutine(string sourceId, string fileName, Action<string, string> completed)
    {
        SoundEventRouter.Raise(printStartedSoundEventId, transform);

        GameObject paper = CreatePaper();
        Transform start = paperStart != null ? paperStart : transform;
        Transform end = ResolveEndTransform();

        if (paper != null)
        {
            paper.transform.position = start.position;
            paper.transform.rotation = start.rotation;
            paper.transform.localScale = paperPrefab != null ? paper.transform.localScale : fallbackPaperScale;
        }

        float duration = Mathf.Max(0.01f, printDuration);
        float elapsed = 0f;
        Vector3 fromPosition = start.position;
        Quaternion fromRotation = start.rotation;
        Vector3 toPosition = end.position;
        Quaternion toRotation = end.rotation;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = printCurve != null ? printCurve.Evaluate(t) : Mathf.SmoothStep(0f, 1f, t);

            if (paper != null)
            {
                paper.transform.position = Vector3.Lerp(fromPosition, toPosition, eased);
                paper.transform.rotation = Quaternion.Slerp(fromRotation, toRotation, eased);
            }

            yield return null;
        }

        if (paper != null)
            Destroy(paper);

        completed?.Invoke(sourceId, fileName);
    }

    private Transform ResolveEndTransform()
    {
        if (photoStackTarget != null)
            return photoStackTarget;

        if (paperEnd != null)
            return paperEnd;

        return transform;
    }

    private GameObject CreatePaper()
    {
        if (paperPrefab != null)
            return Instantiate(paperPrefab);

        GameObject paper = GameObject.CreatePrimitive(PrimitiveType.Cube);
        paper.name = "PrintedPhotoPaper";

        Collider collider = paper.GetComponent<Collider>();
        if (collider != null)
            Destroy(collider);

        Renderer renderer = paper.GetComponent<Renderer>();
        if (renderer != null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");

            if (shader != null)
            {
                renderer.material = new Material(shader);
                renderer.material.color = fallbackPaperColor;
            }
        }

        return paper;
    }
}
