using TMPro;
using UnityEngine;

public enum IntroContractPageType
{
    Cover,
    Body,
    Signature
}

[DisallowMultipleComponent]
public sealed class IntroContractPageView : MonoBehaviour
{
    [SerializeField] private IntroContractPageType pageType;
    [SerializeField] private RectTransform pageRect;
    [SerializeField] private TMP_Text instituteNameText;
    [SerializeField] private TMP_Text instituteAcronymText;
    [SerializeField] private TMP_Text collectionText;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text bodyText;
    [SerializeField] private TMP_Text pageNumberText;

    public IntroContractPageType PageType => pageType;
    public RectTransform PageRect => pageRect != null
        ? pageRect
        : transform as RectTransform;

    public void SetAnchoredPosition(Vector2 position)
    {
        RectTransform rect = PageRect;
        if (rect != null)
            rect.anchoredPosition = position;
    }

    public void SetInstituteName(string value) => SetText(instituteNameText, value);
    public void SetInstituteAcronym(string value) => SetText(instituteAcronymText, value);
    public void SetCollectionText(string value) => SetText(collectionText, value);
    public void SetTitle(string value) => SetText(titleText, value);
    public void SetBody(string value) => SetText(bodyText, value);
    public void SetPageNumber(string value) => SetText(pageNumberText, value);

    private static void SetText(TMP_Text target, string value)
    {
        if (target != null)
            target.text = value ?? string.Empty;
    }
}
