using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform), typeof(Image))]
public sealed class OSDropdownOverlay : MonoBehaviour
{
    [SerializeField] private Image blockerImage;

    private OSDropdown owner;
    private Canvas rootCanvas;
    private RectTransform controlVisualRect;
    private RectTransform popupParentRect;
    private RectTransform popupRect;
    private GameObject popupObject;
    private float popupHeight;
    private readonly Vector3[] controlWorldCorners = new Vector3[4];

    public bool IsOpenFor(OSDropdown dropdown)
    {
        return owner == dropdown && popupObject != null;
    }

    private void Awake()
    {
        ResolveReferences();
    }

    private void OnDisable()
    {
        Close();
    }

    private void Update()
    {
        if (owner == null)
            return;

        if (!owner.isActiveAndEnabled)
        {
            Close();
            return;
        }

        if (WasEscapePressed())
        {
            Close();
            return;
        }

        if (TryGetPrimaryPointerDown(out Vector2 screenPosition)
            && !IsPointerInsideDropdown(screenPosition))
        {
            Close();
        }
    }

    private void LateUpdate()
    {
        if (owner != null && popupRect != null)
            PositionPopup();
    }

    public void Open(OSDropdown dropdown)
    {
        if (dropdown == null
            || dropdown.ControlRect == null
            || dropdown.Template == null
            || dropdown.Options.Count == 0)
            return;

        Close();
        ResolveReferences();

        owner = dropdown;
        controlVisualRect = ResolveControlVisualRect(dropdown);
        BuildPopup();
        PositionPopup();
    }

    public void Close(OSDropdown dropdown)
    {
        if (dropdown != null && owner != dropdown)
            return;

        Close();
    }

    public void Close()
    {
        owner = null;

        if (popupObject != null)
        {
            popupObject.SetActive(false);
            Destroy(popupObject);
        }

        popupObject = null;
        controlVisualRect = null;
        popupParentRect = null;
        popupRect = null;
        popupHeight = 0f;
    }

    private void ResolveReferences()
    {
        if (rootCanvas == null)
            rootCanvas = GetComponentInParent<Canvas>();

        if (blockerImage == null)
            blockerImage = GetComponent<Image>();

        if (blockerImage != null)
        {
            blockerImage.color = Color.clear;
            blockerImage.raycastTarget = false;
        }
    }

    private void BuildPopup()
    {
        popupParentRect = ResolvePopupParent(owner.ControlRect);
        if (popupParentRect == null || owner.Template == null)
            return;

        popupObject = Instantiate(owner.Template.gameObject, popupParentRect, false);
        popupObject.name = "OSDropdownPopup";
        SetLayerRecursively(popupObject.transform, popupParentRect.gameObject.layer);
        popupObject.transform.SetAsLastSibling();

        popupRect = popupObject.GetComponent<RectTransform>();
        popupRect.anchorMin = popupParentRect.pivot;
        popupRect.anchorMax = popupParentRect.pivot;

        ScrollRect scrollRect = popupObject.GetComponent<ScrollRect>();
        RectTransform contentRect = scrollRect != null ? scrollRect.content : null;
        Toggle itemTemplate = contentRect != null
            ? contentRect.GetComponentInChildren<Toggle>(true)
            : null;
        RectTransform itemTemplateRect = itemTemplate != null
            ? itemTemplate.transform as RectTransform
            : null;
        if (contentRect == null || itemTemplate == null || itemTemplateRect == null)
        {
            popupObject.SetActive(false);
            Destroy(popupObject);
            popupObject = null;
            popupRect = null;
            return;
        }

        float itemHeight = Mathf.Max(1f, itemTemplateRect.rect.height);
        float contentPadding = Mathf.Max(0f, contentRect.rect.height - itemHeight);
        float topPadding = contentPadding * 0.5f;
        var items = new Toggle[owner.Options.Count];
        items[0] = itemTemplate;
        for (int i = 1; i < items.Length; i++)
            items[i] = Instantiate(itemTemplate, contentRect, false);

        for (int i = 0; i < items.Length; i++)
        {
            int optionIndex = i;
            Toggle item = items[i];
            RectTransform itemRect = item.transform as RectTransform;
            item.gameObject.name = $"Option_{i}";
            item.gameObject.SetActive(true);
            item.group = null;
            item.onValueChanged.RemoveAllListeners();
            item.SetIsOnWithoutNotify(i == owner.Value);
            item.onValueChanged.AddListener(_ => owner?.SelectOption(optionIndex));

            if (itemRect != null)
            {
                itemRect.anchorMin = new Vector2(0f, 1f);
                itemRect.anchorMax = new Vector2(1f, 1f);
                itemRect.pivot = new Vector2(0.5f, 1f);
                itemRect.anchoredPosition = new Vector2(0f, -topPadding - i * itemHeight);
                itemRect.sizeDelta = new Vector2(itemTemplateRect.sizeDelta.x, itemHeight);
            }

            TMP_Text label = item.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
                label.text = owner.Options[i] ?? string.Empty;

            OSCursorHint cursorHint = item.GetComponent<OSCursorHint>();
            if (cursorHint == null)
                cursorHint = item.gameObject.AddComponent<OSCursorHint>();
            cursorHint.SetCursorType(OSCursorType.Hand);
        }

        float contentHeight = contentPadding + items.Length * itemHeight;
        contentRect.sizeDelta = new Vector2(contentRect.sizeDelta.x, contentHeight);
        float templateHeight = Mathf.Max(1f, owner.Template.rect.height);
        popupHeight = Mathf.Min(templateHeight, contentHeight);
        scrollRect.verticalNormalizedPosition = 1f;
        popupObject.SetActive(true);
    }

    private void PositionPopup()
    {
        if (popupParentRect == null || popupRect == null || owner == null || controlVisualRect == null)
            return;

        Bounds controlBounds = CalculateControlBounds();
        float height = Mathf.Max(1f, popupHeight);
        float width = Mathf.Max(1f, controlBounds.size.x);
        Rect parentBounds = popupParentRect.rect;
        float availableBelow = controlBounds.min.y - parentBounds.yMin;
        float availableAbove = parentBounds.yMax - controlBounds.max.y;
        bool openDownward = availableBelow >= height || availableBelow >= availableAbove;

        float centerX = Mathf.Clamp(
            controlBounds.center.x,
            parentBounds.xMin + width * 0.5f,
            parentBounds.xMax - width * 0.5f);

        popupRect.pivot = openDownward ? new Vector2(0.5f, 1f) : new Vector2(0.5f, 0f);
        popupRect.anchoredPosition = new Vector2(
            centerX,
            openDownward ? controlBounds.min.y : controlBounds.max.y);
        popupRect.sizeDelta = new Vector2(width, height);
    }

    private static void SetLayerRecursively(Transform root, int layer)
    {
        if (root == null)
            return;

        root.gameObject.layer = layer;
        for (int i = 0; i < root.childCount; i++)
            SetLayerRecursively(root.GetChild(i), layer);
    }

    private Bounds CalculateControlBounds()
    {
        controlVisualRect.GetWorldCorners(controlWorldCorners);

        Vector3 firstCorner = popupParentRect.InverseTransformPoint(controlWorldCorners[0]);
        Bounds bounds = new Bounds(firstCorner, Vector3.zero);
        for (int i = 1; i < controlWorldCorners.Length; i++)
            bounds.Encapsulate(popupParentRect.InverseTransformPoint(controlWorldCorners[i]));

        return bounds;
    }

    private static RectTransform ResolveControlVisualRect(OSDropdown dropdown)
    {
        if (dropdown == null)
            return null;

        Image controlImage = dropdown.GetComponent<Image>();
        return controlImage != null ? controlImage.rectTransform : dropdown.ControlRect;
    }

    private static RectTransform ResolvePopupParent(RectTransform controlRect)
    {
        if (controlRect == null)
            return null;

        Transform current = controlRect.parent;
        while (current != null)
        {
            if (current.TryGetComponent(out RectMask2D _)
                || current.TryGetComponent(out Mask _))
            {
                return current as RectTransform;
            }

            current = current.parent;
        }

        return controlRect.parent as RectTransform;
    }

    private static bool WasEscapePressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            return true;
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Escape);
#else
        return false;
#endif
    }

    private bool IsPointerInsideDropdown(Vector2 screenPosition)
    {
        Camera eventCamera = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? rootCanvas.worldCamera
            : null;

        if (popupRect != null
            && RectTransformUtility.RectangleContainsScreenPoint(popupRect, screenPosition, eventCamera))
        {
            return true;
        }

        return owner != null
            && owner.ControlRect != null
            && RectTransformUtility.RectangleContainsScreenPoint(owner.ControlRect, screenPosition, eventCamera);
    }

    private static bool TryGetPrimaryPointerDown(out Vector2 screenPosition)
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null)
        {
            screenPosition = Mouse.current.position.ReadValue();
            return Mouse.current.leftButton.wasPressedThisFrame;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        screenPosition = Input.mousePosition;
        return Input.GetMouseButtonDown(0);
#else
        screenPosition = Vector2.zero;
        return false;
#endif
    }
}
