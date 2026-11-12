using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public sealed class OSDropdown : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private TMP_Text captionText;
    [SerializeField] private RectTransform template;
    [SerializeField] private bool interactable = true;
    [SerializeField] private int value;
    [SerializeField] private List<string> options = new List<string>();

    [Header("Events")]
    [SerializeField] private UnityEvent<int> onValueChanged = new UnityEvent<int>();

    private OSDropdownOverlay overlay;
    private bool warnedMissingOverlay;

    public int Value => value;
    public IReadOnlyList<string> Options => options;
    public UnityEvent<int> OnValueChanged => onValueChanged;
    public bool Interactable
    {
        get => interactable;
        set
        {
            interactable = value;
            if (!interactable)
                overlay?.Close(this);
        }
    }

    internal RectTransform ControlRect => transform as RectTransform;
    internal TMP_Text CaptionText => captionText;
    internal RectTransform Template => template;

    private void Awake()
    {
        ResolveReferences();
        RefreshShownValue();
    }

    private void OnEnable()
    {
        ResolveReferences();
        RefreshShownValue();
    }

    private void OnDisable()
    {
        overlay?.Close(this);
    }

    private void OnDestroy()
    {
        overlay?.Close(this);
    }

    private void OnTransformParentChanged()
    {
        overlay = null;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!interactable || eventData == null || eventData.button != PointerEventData.InputButton.Left)
            return;

        Toggle();
    }

    public void Toggle()
    {
        if (!interactable || options.Count == 0)
            return;

        ResolveOverlay();
        if (overlay == null)
            return;

        if (overlay.IsOpenFor(this))
            overlay.Close(this);
        else
            overlay.Open(this);
    }

    public void SetOptions(IEnumerable<string> newOptions)
    {
        options.Clear();

        if (newOptions != null)
        {
            foreach (string option in newOptions)
                options.Add(option ?? string.Empty);
        }

        value = options.Count > 0 ? Mathf.Clamp(value, 0, options.Count - 1) : 0;
        overlay?.Close(this);
        RefreshShownValue();
    }

    public void ClearOptions()
    {
        SetOptions(null);
    }

    public void SetValueWithoutNotify(int newValue)
    {
        value = options.Count > 0 ? Mathf.Clamp(newValue, 0, options.Count - 1) : 0;
        RefreshShownValue();
    }

    public void RefreshShownValue()
    {
        ResolveReferences();

        if (captionText == null)
            return;

        captionText.text = options.Count > 0 && value >= 0 && value < options.Count
            ? options[value]
            : string.Empty;
    }

    internal void SelectOption(int optionIndex)
    {
        if (optionIndex < 0 || optionIndex >= options.Count)
            return;

        bool changed = value != optionIndex;
        value = optionIndex;
        RefreshShownValue();
        overlay?.Close(this);

        if (changed)
            onValueChanged.Invoke(value);
    }

    private void ResolveReferences()
    {
        if (captionText == null)
        {
            TMP_Text[] texts = GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                TMP_Text candidate = texts[i];
                if (candidate != null
                    && (candidate.transform.name.IndexOf("Caption", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || candidate.transform.name.IndexOf("Label", System.StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    captionText = candidate;
                    break;
                }
            }

            if (captionText == null && texts.Length > 0)
                captionText = texts[0];
        }

        if (template == null)
            template = transform.Find("Template") as RectTransform;
    }

    private void ResolveOverlay()
    {
        if (overlay != null)
            return;

        Canvas parentCanvas = GetComponentInParent<Canvas>();
        Canvas rootCanvas = parentCanvas != null ? parentCanvas.rootCanvas : null;
        if (rootCanvas != null)
            overlay = rootCanvas.GetComponentInChildren<OSDropdownOverlay>(true);

        if (overlay == null && !warnedMissingOverlay)
        {
            warnedMissingOverlay = true;
            Debug.LogWarning($"{nameof(OSDropdown)} on {name} could not find an {nameof(OSDropdownOverlay)} in its root Canvas.", this);
        }
    }
}
