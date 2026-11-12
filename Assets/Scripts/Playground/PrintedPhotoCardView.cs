using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class PrintedPhotoCardView : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Image photoImage;
    [SerializeField] private TMP_Text attachedBadge;
    [SerializeField] private Button button;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private Image background;

    public RectTransform RectTransform => transform as RectTransform;
    public Image PhotoImage => photoImage;
    public TMP_Text AttachedBadge => attachedBadge;
    public Button Button => button;
    public CanvasGroup CanvasGroup => canvasGroup;
    public Image Background => background;

    public void Configure(Sprite sprite, bool attached, TMP_FontAsset font)
    {
        ResolveMissingReferences();

        if (photoImage != null)
        {
            photoImage.sprite = sprite;
            photoImage.preserveAspect = true;
            photoImage.color = Color.white;
        }

        SetAttachedBadgeVisible(attached);
        ApplyFont(font);
    }

    public void SetAttachedBadgeVisible(bool visible)
    {
        if (attachedBadge != null)
            attachedBadge.gameObject.SetActive(visible);
    }

    public void ApplyFont(TMP_FontAsset font)
    {
        if (font == null)
            return;

        TMP_Text[] labels = GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < labels.Length; i++)
        {
            if (labels[i] != null)
                labels[i].font = font;
        }
    }

    public void ResolveMissingReferences()
    {
        if (button == null)
            button = GetComponent<Button>();

        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();

        if (background == null)
            background = GetComponent<Image>();

        if (photoImage == null)
        {
            Image[] images = GetComponentsInChildren<Image>(true);
            for (int i = 0; i < images.Length; i++)
            {
                if (images[i] != background)
                {
                    photoImage = images[i];
                    break;
                }
            }
        }

        if (attachedBadge == null)
        {
            TMP_Text[] labels = GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < labels.Length; i++)
            {
                if (labels[i] != null && labels[i].name.Contains("Badge"))
                {
                    attachedBadge = labels[i];
                    break;
                }
            }
        }
    }

    public void SetReferences(
        Image photo,
        TMP_Text badge,
        Button cardButton,
        CanvasGroup group,
        Image cardBackground)
    {
        photoImage = photo;
        attachedBadge = badge;
        button = cardButton;
        canvasGroup = group;
        background = cardBackground;
    }

    private void Reset()
    {
        ResolveMissingReferences();
    }

    private void OnValidate()
    {
        ResolveMissingReferences();
    }
}
