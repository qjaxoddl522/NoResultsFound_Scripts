using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class FileExplorerItemView : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private Sprite fallbackFolderIcon;
    [SerializeField] private Sprite fallbackFileIcon;
    [SerializeField] private Color selectedColor = new Color(0.303f, 0.393f, 0.906f, 0.42f);
    [SerializeField] private Vector2 nameSelectionPadding = new Vector2(8f, 4f);

    private Image nameSelectionBackground;
    private Color iconDefaultColor = Color.white;
    private OSFileNodeSO node;
    private Action<FileExplorerItemView, OSFileNodeSO> selected;
    private Action<OSFileNodeSO> opened;
    private Func<OSFileNodeSO, Sprite> iconOverrideResolver;
    private OSPointerClickRules.DoubleClickState doubleClickState;

    private void Awake()
    {
        CacheReferences();
    }

    public void Configure(
        OSFileNodeSO nextNode,
        Action<FileExplorerItemView, OSFileNodeSO> onSelected,
        Action<OSFileNodeSO> onOpened,
        Func<OSFileNodeSO, Sprite> resolveIconOverride = null)
    {
        CacheReferences();

        selected = onSelected;
        opened = onOpened;
        iconOverrideResolver = resolveIconOverride;
        OSPointerClickRules.ResetDoubleClick(ref doubleClickState);
        BindDisplayName(nextNode);

        if (iconImage != null)
        {
            Sprite icon = ResolveIcon(nextNode);
            iconImage.sprite = icon;
            iconImage.preserveAspect = nextNode != null && nextNode.Kind == OSFileNodeKind.Photo;
            iconImage.enabled = icon != null;
            iconDefaultColor = iconImage.color;
        }

        SetSelected(false);
    }

    private void OnDestroy()
    {
        UnbindDisplayName();
    }

    private void OnDisable()
    {
        OSPointerClickRules.ResetDoubleClick(ref doubleClickState);
    }

    public void SetSelected(bool isSelected)
    {
        EnsureSelectionBackgrounds();
        UpdateSelectionBackgrounds();

        if (iconImage != null)
        {
            Color iconColor = isSelected ? selectedColor : iconDefaultColor;
            if (isSelected)
                iconColor.a = 1f;

            iconImage.color = iconColor;
        }

        if (nameSelectionBackground != null)
        {
            nameSelectionBackground.color = selectedColor;
            nameSelectionBackground.gameObject.SetActive(isSelected);
        }
    }

    public void RefreshDisplayName()
    {
        UpdateNameText(node != null ? node.DisplayName : string.Empty);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (node == null)
            return;

        bool isDoubleClick = OSPointerClickRules.RegisterDoubleClick(
            eventData,
            ref doubleClickState);
        selected?.Invoke(this, node);

        if (isDoubleClick)
            opened?.Invoke(node);
    }

    private Sprite ResolveIcon(OSFileNodeSO fileNode)
    {
        if (fileNode == null)
            return null;

        Sprite overrideIcon = iconOverrideResolver?.Invoke(fileNode);
        if (overrideIcon != null)
            return overrideIcon;

        if (fileNode is OSFolderSO folder)
            return folder.Icon != null ? folder.Icon : OSFileIconCatalog.ResolveDefaultFolderIcon(fallbackFolderIcon);

        if (fileNode.Icon != null)
            return fileNode.Icon;

        return OSFileIconCatalog.ResolveDefaultFileIcon(fallbackFileIcon);
    }

    private void BindDisplayName(OSFileNodeSO nextNode)
    {
        UnbindDisplayName();

        node = nextNode;
        if (node == null)
        {
            UpdateNameText(string.Empty);
            return;
        }

        node.RegisterDisplayNameChanged(UpdateNameText);
    }

    private void UnbindDisplayName()
    {
        if (node == null)
            return;

        node.UnregisterDisplayNameChanged(UpdateNameText);
    }

    private void UpdateNameText(string displayName)
    {
        if (nameText == null)
            return;

        nameText.text = displayName ?? string.Empty;
        UpdateSelectionBackgrounds();
    }

    private void CacheReferences()
    {
        if (iconImage == null)
            iconImage = FindChildComponent<Image>("Icon");

        if (nameText == null)
            nameText = FindChildComponent<TMP_Text>("NameText");
    }

    private void EnsureSelectionBackgrounds()
    {
        if (nameSelectionBackground == null && nameText != null)
            nameSelectionBackground = CreateSelectionBackground("NameSelection", nameText.rectTransform);
    }

    private Image CreateSelectionBackground(string objectName, RectTransform target)
    {
        if (target == null || target.parent == null)
            return null;

        GameObject selectionObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        selectionObject.layer = gameObject.layer;

        RectTransform selectionRect = selectionObject.GetComponent<RectTransform>();
        selectionRect.SetParent(target.parent, false);
        selectionRect.SetSiblingIndex(target.GetSiblingIndex());

        Image image = selectionObject.GetComponent<Image>();
        image.color = selectedColor;
        image.raycastTarget = false;
        image.gameObject.SetActive(false);

        ApplySelectionRect(selectionRect, GetRectCenterInParent(target, selectionRect.parent as RectTransform), target.rect.size);
        return image;
    }

    private void UpdateSelectionBackgrounds()
    {
        if (nameText != null && nameSelectionBackground != null)
        {
            Canvas.ForceUpdateCanvases();
            nameText.ForceMeshUpdate(true, true);
            CopyTextRect(nameText, nameSelectionBackground.rectTransform, nameSelectionPadding);
        }
    }

    private static void CopyTextRect(TMP_Text source, RectTransform target, Vector2 padding)
    {
        if (source == null || target == null)
            return;

        RectTransform sourceRect = source.rectTransform;
        RectTransform parent = target.parent as RectTransform;
        if (parent == null)
            return;

        if (!TryGetRenderedTextSelectionRect(source, sourceRect, parent, out Vector2 center, out Vector2 size))
        {
            center = GetRectCenterInParent(sourceRect, parent);
            size = sourceRect.rect.size;
        }

        ApplySelectionRect(target, center, size + padding);
        target.localRotation = sourceRect.localRotation;
        target.localScale = sourceRect.localScale;
    }

    private static bool TryGetRenderedTextSelectionRect(
        TMP_Text source,
        RectTransform sourceRect,
        RectTransform parent,
        out Vector2 center,
        out Vector2 size)
    {
        center = Vector2.zero;
        size = Vector2.zero;

        Bounds textBounds = source.textBounds;
        if (textBounds.size.x <= 0.01f || textBounds.size.y <= 0.01f)
            return false;

        Vector3 worldCenter = sourceRect.TransformPoint(textBounds.center);
        center = parent.InverseTransformPoint(worldCenter);
        Vector2 sourceSize = sourceRect.rect.size;
        Vector2 preferred = source.GetPreferredValues(source.text, Mathf.Max(1f, sourceSize.x), 0f);
        size = new Vector2(
            Mathf.Min(Mathf.Max(textBounds.size.x, preferred.x, 1f), Mathf.Max(1f, sourceSize.x)),
            Mathf.Max(textBounds.size.y, preferred.y, source.renderedHeight, 1f));

        return true;
    }

    private static void ApplySelectionRect(RectTransform target, Vector2 anchoredCenter, Vector2 size)
    {
        target.anchorMin = new Vector2(0.5f, 0.5f);
        target.anchorMax = new Vector2(0.5f, 0.5f);
        target.pivot = new Vector2(0.5f, 0.5f);
        target.anchoredPosition = anchoredCenter;
        target.sizeDelta = size;
    }

    private static Vector2 GetRectCenterInParent(RectTransform source, RectTransform parent)
    {
        if (source == null || parent == null)
            return Vector2.zero;

        Vector3[] corners = new Vector3[4];
        source.GetWorldCorners(corners);

        Vector2 min = parent.InverseTransformPoint(corners[0]);
        Vector2 max = min;

        for (int i = 1; i < corners.Length; i++)
        {
            Vector2 point = parent.InverseTransformPoint(corners[i]);
            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }

        return (min + max) * 0.5f;
    }

    private T FindChildComponent<T>(string childName) where T : Component
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i].name == childName && children[i].TryGetComponent(out T component))
                return component;
        }

        return GetComponentInChildren<T>(true);
    }
}
