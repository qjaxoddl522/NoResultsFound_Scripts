using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class ExperimentalRecordPaginationButtonView : MonoBehaviour
{
    [SerializeField] private Button button = null;
    [SerializeField] private Image background = null;
    [SerializeField] private TMP_Text labelText = null;
    [Header("Optional State Visuals")]
    [SerializeField] private GameObject normalVisualRoot = null;
    [SerializeField] private GameObject selectedVisualRoot = null;
    [SerializeField] private GameObject disabledVisualRoot = null;
    [SerializeField] private bool applyStateColors = false;
    [Header("State Colors")]
    [SerializeField] private Color normalBackground = Color.white;
    [SerializeField] private Color selectedBackground = new Color(0.02f, 0.09f, 0.28f, 1f);
    [SerializeField] private Color disabledBackground = new Color(0.94f, 0.95f, 0.97f, 1f);
    [SerializeField] private Color normalText = new Color(0.06f, 0.08f, 0.16f, 1f);
    [SerializeField] private Color selectedText = Color.white;
    [SerializeField] private Color disabledText = new Color(0.06f, 0.08f, 0.16f, 0.55f);

    public Button Button
    {
        get
        {
            CacheReferences();
            return button;
        }
    }

    public void Bind(string label, bool selected, bool interactable)
    {
        CacheReferences();

        if (labelText != null)
            labelText.text = label ?? string.Empty;

        bool enabledState = interactable && !selected;

        SetStateVisuals(selected, enabledState);
        if (applyStateColors)
            ApplyStateColors(selected, enabledState);

        if (button != null)
            button.interactable = enabledState;
    }

    private void SetStateVisuals(bool selected, bool interactable)
    {
        bool hasStateRoots = normalVisualRoot != null || selectedVisualRoot != null || disabledVisualRoot != null;
        if (!hasStateRoots)
            return;

        if (normalVisualRoot != null)
            normalVisualRoot.SetActive(!selected && interactable);

        if (selectedVisualRoot != null)
            selectedVisualRoot.SetActive(selected);

        if (disabledVisualRoot != null)
            disabledVisualRoot.SetActive(!selected && !interactable);
    }

    private void ApplyStateColors(bool selected, bool interactable)
    {
        if (background != null)
            background.color = selected ? selectedBackground : interactable ? normalBackground : disabledBackground;

        if (labelText != null)
            labelText.color = selected ? selectedText : interactable ? normalText : disabledText;
    }

    private void CacheReferences()
    {
        if (button == null)
            button = GetComponent<Button>();

        if (background == null)
            background = GetComponent<Image>();

        if (labelText == null)
            labelText = GetComponentInChildren<TMP_Text>(true);
    }
}
