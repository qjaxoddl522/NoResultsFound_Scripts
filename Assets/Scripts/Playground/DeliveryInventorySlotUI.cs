using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class DeliveryInventorySlotUI : MonoBehaviour
{
    [SerializeField] private GameObject slotRoot;
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text itemNameText;
    [SerializeField] private bool hideIconWhenMissing = true;

    private CanvasGroup selfCanvasGroup;

    private void Awake()
    {
        ResolveReferences();
        Refresh(DeliveryInventoryRuntime.CurrentItem);
    }

    private void OnEnable()
    {
        DeliveryInventoryRuntime.Changed += Refresh;
        Refresh(DeliveryInventoryRuntime.CurrentItem);
    }

    private void OnDisable()
    {
        DeliveryInventoryRuntime.Changed -= Refresh;
    }

    private void Refresh(DeliveryItemDefinitionSO item)
    {
        ResolveReferences();

        bool hasItem = item != null;
        if (slotRoot != null)
        {
            if (slotRoot == gameObject)
                SetSelfVisible(hasItem);
            else
                slotRoot.SetActive(hasItem);
        }

        if (iconImage != null)
        {
            iconImage.sprite = hasItem ? item.Icon : null;
            iconImage.enabled = hasItem && (!hideIconWhenMissing || item.Icon != null);
        }

        if (itemNameText != null)
            itemNameText.text = hasItem ? item.DisplayName : string.Empty;
    }

    private void SetSelfVisible(bool visible)
    {
        if (selfCanvasGroup == null)
            selfCanvasGroup = GetComponent<CanvasGroup>();

        if (selfCanvasGroup == null)
            selfCanvasGroup = gameObject.AddComponent<CanvasGroup>();

        selfCanvasGroup.alpha = visible ? 1f : 0f;
        selfCanvasGroup.interactable = visible;
        selfCanvasGroup.blocksRaycasts = visible;
    }

    private void ResolveReferences()
    {
        if (slotRoot == null)
            slotRoot = gameObject;

        if (selfCanvasGroup == null)
            selfCanvasGroup = GetComponent<CanvasGroup>();

        if (iconImage == null)
            iconImage = GetComponentInChildren<Image>(true);

        if (itemNameText == null)
            itemNameText = GetComponentInChildren<TMP_Text>(true);
    }
}
