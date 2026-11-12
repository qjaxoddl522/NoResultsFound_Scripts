using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class WikiCalloutBlockView : MonoBehaviour
{
    [SerializeField] private TMP_Text contentText = null;
    [SerializeField] private Image accentLine = null;
    [SerializeField] private UIDashedRectangle dashedBorder = null;

    public TMP_Text ContentText => contentText;
    public Image AccentLine => accentLine;
    public UIDashedRectangle DashedBorder => dashedBorder;

    public void Bind(string content)
    {
        if (contentText == null)
            return;

        contentText.text = content ?? string.Empty;
        contentText.ForceMeshUpdate();

        RectTransform rectTransform = transform as RectTransform;
        if (rectTransform != null)
            LayoutRebuilder.MarkLayoutForRebuild(rectTransform);
    }
}
