using TMPro;
using UnityEngine;
using UnityEngine.Localization;

[DisallowMultipleComponent]
public sealed class MusicLocalizedText : MonoBehaviour
{
    [SerializeField] private TMP_Text target;
    [SerializeField] private LocalizedString value = new LocalizedString();
    [SerializeField] private string fallback;

    private void OnEnable()
    {
        if (target == null)
            target = GetComponent<TMP_Text>();

        if (value != null && !value.IsEmpty)
        {
            value.StringChanged -= HandleChanged;
            value.StringChanged += HandleChanged;
            value.RefreshString();
        }
        else
        {
            HandleChanged(fallback);
        }
    }

    private void OnDisable()
    {
        if (value != null)
            value.StringChanged -= HandleChanged;
    }

    private void HandleChanged(string text)
    {
        if (target != null)
            target.text = string.IsNullOrWhiteSpace(text) ? fallback : text;
    }
}
