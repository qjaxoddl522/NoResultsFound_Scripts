using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class TodoStickyNotePin : MonoBehaviour
{
    [SerializeField] private Button pinButton;
    [SerializeField] private Graphic pinGraphic;
    [SerializeField] private Color normalTint = Color.white;
    [SerializeField] private Color pinnedTint = new Color(1f, 0.86f, 0.35f, 1f);
    [SerializeField] private bool pinned;

    private Transform targetRoot;

    public bool IsPinned => pinned;

    private void Awake()
    {
        ResolveReferences();
        RefreshVisual();
    }

    private void OnEnable()
    {
        ResolveReferences();

        if (pinButton != null)
            pinButton.onClick.AddListener(TogglePinned);

        RefreshVisual();
    }

    private void OnDisable()
    {
        if (pinButton != null)
            pinButton.onClick.RemoveListener(TogglePinned);
    }

    private void LateUpdate()
    {
        if (!pinned || targetRoot == null || targetRoot.parent == null)
            return;

        if (targetRoot.GetSiblingIndex() != targetRoot.parent.childCount - 1)
            targetRoot.SetAsLastSibling();
    }

    public void TogglePinned()
    {
        SetPinned(!pinned);
    }

    public void SetPinned(bool value)
    {
        if (pinned == value)
            return;

        pinned = value;
        RefreshVisual();

        if (pinned && targetRoot != null)
            targetRoot.SetAsLastSibling();
    }

    private void ResolveReferences()
    {
        if (pinButton == null)
        {
            Transform found = transform.Find("Handle/PinButton");
            if (found != null)
                pinButton = found.GetComponent<Button>();
        }

        if (pinGraphic == null && pinButton != null)
            pinGraphic = pinButton.targetGraphic;

        if (targetRoot == null)
        {
            OSProgramWindow window = GetComponent<OSProgramWindow>();
            if (window == null)
                window = GetComponentInParent<OSProgramWindow>();

            targetRoot = window != null ? window.transform : transform;
        }
    }

    private void RefreshVisual()
    {
        if (pinButton != null)
        {
            ColorBlock colors = pinButton.colors;
            Color tint = pinned ? pinnedTint : normalTint;
            colors.normalColor = tint;
            colors.highlightedColor = tint;
            colors.selectedColor = tint;
            pinButton.colors = colors;
        }

        if (pinGraphic != null)
            pinGraphic.color = pinned ? pinnedTint : normalTint;
    }
}
