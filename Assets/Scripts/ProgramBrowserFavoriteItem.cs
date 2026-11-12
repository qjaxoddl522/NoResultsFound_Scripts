using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class ProgramBrowserFavoriteItem : MonoBehaviour
{
    [SerializeField] private Image iconImage = null;
    [SerializeField] private TMP_Text labelText = null;
    [SerializeField] private Button button = null;

    private string address;
    private Action<string> onSelected;

    private void Awake()
    {
        CacheReferences();
    }

    private void OnDestroy()
    {
        if (button != null)
            button.onClick.RemoveListener(HandleClick);
    }

    public void Configure(string address, string label, Sprite icon, Action<string> onSelected,
        VolFxUIDitherEffect iconEffectTemplate = null)
    {
        CacheReferences();

        this.address = address;
        this.onSelected = onSelected;

        if (iconImage != null)
        {
            iconImage.sprite = icon;
            var effect = iconImage.GetComponent<VolFxUIDitherEffect>();
            if (icon != null && iconEffectTemplate != null)
            {
                if (effect == null) effect = iconImage.gameObject.AddComponent<VolFxUIDitherEffect>();
                effect.CopySettingsFrom(iconEffectTemplate);
                effect.enabled = true;
            }
            else if (effect != null) effect.enabled = false;
        }

        if (labelText != null)
            labelText.text = string.IsNullOrWhiteSpace(label) ? address : label;

        if (button != null)
        {
            button.onClick.RemoveListener(HandleClick);
            button.onClick.AddListener(HandleClick);
        }
    }

    private void HandleClick()
    {
        if (!string.IsNullOrEmpty(address))
            onSelected?.Invoke(address);
    }

    private void CacheReferences()
    {
        if (button == null)
            button = GetComponent<Button>();

        if (labelText == null)
            labelText = GetComponentInChildren<TMP_Text>(true);

        if (iconImage == null)
            iconImage = FindChildImage("Image");
    }

    private Image FindChildImage(string childName)
    {
        Image[] images = GetComponentsInChildren<Image>(true);
        foreach (Image image in images)
        {
            if (image.transform != transform && string.Equals(image.name, childName, StringComparison.Ordinal))
                return image;
        }

        return null;
    }
}
