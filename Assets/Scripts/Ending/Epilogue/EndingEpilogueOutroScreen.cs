using System;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Serialization;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class EndingEpilogueOutroScreen : MonoBehaviour
{
    [Header("Presentation")]
    [SerializeField] private CanvasGroup canvasGroup;

    [Header("Timing")]
    [SerializeField]
    [Tooltip(
        "Use a separate auto-advance delay for this screen instead of the " +
        "Ending Epilogue controller's default delay.")]
    private bool overrideAutoAdvanceDelay;
    [SerializeField, Min(0f)]
    [Tooltip("Seconds before this screen advances automatically. Set to 0 to wait indefinitely.")]
    private float autoAdvanceDelay = 5f;

    [Header("Optional Localized Text")]
    [SerializeField] private TMP_Text localizedText;
    [SerializeField] private LocalizedString text = new LocalizedString();
    [FormerlySerializedAs("koreanText"), SerializeField, HideInInspector, TextArea]
    private string legacyKoreanText;
    [FormerlySerializedAs("englishText"), SerializeField, HideInInspector, TextArea]
    private string legacyEnglishText;

    [Header("Optional Final Images")]
    [SerializeField] private Image leftImage;
    [SerializeField] private Image rightImage;

    public CanvasGroup CanvasGroup => canvasGroup;
    public TMP_Text LocalizedText => localizedText;
    public Image LeftImage => leftImage;
    public Image RightImage => rightImage;

    public float ResolveAutoAdvanceDelay(float defaultDelay)
    {
        return overrideAutoAdvanceDelay
            ? Mathf.Max(0f, autoAdvanceDelay)
            : Mathf.Max(0f, defaultDelay);
    }

    public void PrepareHidden(bool refreshText = true)
    {
        gameObject.SetActive(true);
        if (refreshText)
            RefreshLocalizedText();
        RefreshImageVisibility();
        SetAlpha(0f);
    }

    public void SetAlpha(float alpha)
    {
        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            return;

        canvasGroup.alpha = Mathf.Clamp01(alpha);
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
    }

    public void RefreshLocalizedText()
    {
        if (localizedText == null)
            return;

        localizedText.text = EndingLocalizedStringUtility.Resolve(text, legacyKoreanText);
    }

#if UNITY_EDITOR
    public string Editor_LegacyKoreanText => legacyKoreanText ?? string.Empty;
    public string Editor_LegacyEnglishText => legacyEnglishText ?? string.Empty;

    public void Editor_ConfigureLocalization(Guid tableGuid, string key)
    {
        text = EndingLocalizedStringUtility.CreateReference(tableGuid, key);
    }

    public void Editor_ConfigureLegacyText(string korean, string english)
    {
        legacyKoreanText = korean ?? string.Empty;
        legacyEnglishText = english ?? string.Empty;
    }
#endif

    private void RefreshImageVisibility()
    {
        RefreshImageVisibility(leftImage);
        RefreshImageVisibility(rightImage);
    }

    private static void RefreshImageVisibility(Image image)
    {
        if (image == null)
            return;

        image.preserveAspect = true;
        image.enabled = image.sprite != null;
    }
}
