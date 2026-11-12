using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public sealed class IntroButtonHoverScale : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler
{
    [SerializeField, Min(1f)] private float hoverScale = 1.1f;

    private Button button;
    private TMP_Text[] labels;
    private Vector3 baseScale;
    private bool initialized;
    private bool pointerInside;

    private void Awake()
    {
        Initialize();
    }

    private void OnEnable()
    {
        Initialize();
        pointerInside = false;
        RestoreScale();
    }

    private void Update()
    {
        if (pointerInside && !IsHoverAllowed())
            RestoreScale();
    }

    private void OnDisable()
    {
        pointerInside = false;
        RestoreScale();
    }

    public void OnPointerEnter(PointerEventData _)
    {
        Initialize();
        pointerInside = true;
        if (IsHoverAllowed())
            transform.localScale = baseScale * Mathf.Max(1f, hoverScale);
    }

    public void OnPointerExit(PointerEventData _)
    {
        pointerInside = false;
        RestoreScale();
    }

    private void Initialize()
    {
        if (initialized)
            return;

        button = GetComponent<Button>();
        labels = GetComponentsInChildren<TMP_Text>(true);
        EnsureCenteredPivot();
        baseScale = transform.localScale;
        initialized = true;
    }

    private void EnsureCenteredPivot()
    {
        RectTransform rect = transform as RectTransform;
        if (rect == null || rect.pivot == new Vector2(0.5f, 0.5f))
            return;

        Vector3 worldCenter = rect.TransformPoint(rect.rect.center);
        rect.pivot = new Vector2(0.5f, 0.5f);
        Vector3 shiftedWorldCenter = rect.TransformPoint(rect.rect.center);
        rect.position += worldCenter - shiftedWorldCenter;
    }

    private void RestoreScale()
    {
        if (!initialized)
            return;

        transform.localScale = baseScale;
    }

    private bool IsHoverAllowed()
    {
        if (button == null)
            return false;

        for (int i = 0; i < labels.Length; i++)
        {
            TMP_Text label = labels[i];
            if (label != null
                && label.gameObject.activeInHierarchy
                && label.color.a < 0.999f)
                return false;
        }

        return true;
    }
}
