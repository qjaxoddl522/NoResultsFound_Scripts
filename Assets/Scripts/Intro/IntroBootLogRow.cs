using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class IntroBootLogRow : MonoBehaviour
{
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private LayoutElement layoutElement;
    [SerializeField, Min(0f)] private float normalHeight = 32f;
    [SerializeField, Min(0f)] private float blankHeight = 18f;

    public string Message => messageText != null ? messageText.text : string.Empty;
    public string Status => statusText != null ? statusText.text : string.Empty;

    public void SetContent(string message, string status)
    {
        string safeMessage = message ?? string.Empty;
        const string safeStatus = "";

        if (messageText != null)
        {
            messageText.text = safeMessage;
            RectTransform messageRect = messageText.rectTransform;
            messageRect.anchorMax = Vector2.one;
            messageRect.offsetMin = Vector2.zero;
            messageRect.offsetMax = Vector2.zero;
        }

        if (statusText != null)
        {
            statusText.text = safeStatus;
            statusText.gameObject.SetActive(false);
        }

        if (layoutElement != null)
        {
            bool blank = string.IsNullOrEmpty(safeMessage);
            layoutElement.preferredHeight = blank ? blankHeight : normalHeight;
        }
    }
}
