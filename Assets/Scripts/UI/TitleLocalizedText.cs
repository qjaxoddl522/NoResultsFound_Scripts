using System;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;

[DisallowMultipleComponent]
[RequireComponent(typeof(TMP_Text))]
public sealed class TitleLocalizedText : MonoBehaviour
{
    [SerializeField] private LocalizedString stringReference = new LocalizedString();
    [SerializeField, TextArea] private string fallbackText;

    private TMP_Text targetText;
    private bool isRegistered;

    private void Awake()
    {
        ResolveTarget();
        ApplyFallback();
    }

    private void OnEnable()
    {
        ResolveTarget();
        ApplyFallback();
        Register();
    }

    private void OnDisable()
    {
        Unregister();
    }

    public void Configure(Guid tableGuid, string key, string fallback)
    {
        Unregister();
        stringReference = new LocalizedString(tableGuid, key);
        fallbackText = fallback;
        ResolveTarget();
        ApplyFallback();

        if (isActiveAndEnabled)
            Register();
    }

    private void Register()
    {
        if (isRegistered || stringReference == null || stringReference.IsEmpty)
            return;

        stringReference.StringChanged += HandleStringChanged;
        isRegistered = true;
        stringReference.RefreshString();
    }

    private void Unregister()
    {
        if (!isRegistered || stringReference == null)
            return;

        stringReference.StringChanged -= HandleStringChanged;
        isRegistered = false;
    }

    private void ResolveTarget()
    {
        if (targetText == null)
            targetText = GetComponent<TMP_Text>();
    }

    private void ApplyFallback()
    {
        if (targetText != null && !string.IsNullOrWhiteSpace(fallbackText))
            targetText.text = fallbackText;
    }

    private void HandleStringChanged(string value)
    {
        if (targetText != null && !string.IsNullOrWhiteSpace(value))
            targetText.text = value;
    }
}
