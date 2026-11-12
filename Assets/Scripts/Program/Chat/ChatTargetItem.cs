using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class ChatTargetItem : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text timeText;
    [SerializeField] private TMP_Text latestContentText;
    [SerializeField] private TMP_Text unreadCountText;
    [SerializeField] private GameObject unreadCountRoot;

    [Header("Background Colors")]
    [SerializeField] private Image hoverImage;
    [SerializeField] private Color normalColor = new Color(1f, 1f, 1f, 0f);
    [SerializeField] private Color hoverColor = Color.white;

    [SerializeField] private bool showTime;
    private Action clicked;
    private ChatProfileSO contact;

    public string FriendId => nameText != null ? nameText.text : string.Empty;
    public string Time => timeText != null ? timeText.text : string.Empty;
    public string LatestContent => latestContentText != null ? latestContentText.text : string.Empty;
    public string UnreadCountText => unreadCountText != null ? unreadCountText.text : string.Empty;
    public ChatProfileSO Contact => contact;

    private void Awake()
    {
        CacheReferences();
        RefreshTimeVisibility();
        SetHoverState(false);
    }

    private void OnEnable()
    {
        CacheReferences();
        SetHoverState(false);
    }

    private void OnDisable()
    {
        SetHoverState(false);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        CacheReferences();
        RefreshTimeVisibility();
        SetHoverState(false);
    }
#endif

    public void SetData(string friendId, string latestContent, string time = "")
    {
        SetName(friendId);
        SetLatestContent(latestContent);
        SetTime(time);
    }

    public void Configure(ChatProfileSO nextContact, string latestContent, Action onClicked)
    {
        contact = nextContact;
        clicked = onClicked;
        SetData(nextContact != null ? nextContact.DisplayName : string.Empty, latestContent);
        SetUnreadCount(nextContact != null ? ChatRuntime.GetUnreadCount(nextContact) : 0);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData != null && eventData.button == PointerEventData.InputButton.Left)
        {
            SetHoverState(false);
            clicked?.Invoke();
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        SetHoverState(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        SetHoverState(false);
    }

    public void SetName(string friendId)
    {
        CacheReferences();

        if (nameText != null)
            nameText.text = friendId ?? string.Empty;
    }

    public void SetLatestContent(string latestContent)
    {
        CacheReferences();

        if (latestContentText != null)
            latestContentText.text = latestContent ?? string.Empty;
    }

    public void SetTime(string time)
    {
        CacheReferences();

        if (timeText != null)
            timeText.text = time ?? string.Empty;

        RefreshTimeVisibility();
    }

    public void SetTimeVisible(bool visible)
    {
        showTime = visible;
        RefreshTimeVisibility();
    }

    public void SetUnreadCount(int count)
    {
        CacheReferences();

        int visibleCount = Mathf.Max(0, count);
        if (unreadCountText != null)
            unreadCountText.text = visibleCount > 99 ? "99+" : visibleCount.ToString();

        if (unreadCountRoot != null)
            unreadCountRoot.SetActive(visibleCount > 0);
        else if (unreadCountText != null)
            unreadCountText.gameObject.SetActive(visibleCount > 0);
    }

    private void CacheReferences()
    {
        TMP_Text[] texts = GetComponentsInChildren<TMP_Text>(true);

        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text text = texts[i];

            if (text == null)
                continue;

            switch (text.name)
            {
                case "Name":
                    if (nameText == null)
                        nameText = text;
                    break;

                case "Time":
                    if (timeText == null)
                        timeText = text;
                    break;

                case "Context":
                    if (latestContentText == null)
                        latestContentText = text;
                    break;

                case "Unread":
                case "UnreadCount":
                case "Badge":
                    if (unreadCountText == null)
                        unreadCountText = text;
                    break;
            }
        }

        if (unreadCountText != null && unreadCountRoot == null)
        {
            Transform parent = unreadCountText.transform.parent;
            unreadCountRoot = parent != null && IsUnreadBadgeName(parent.name)
                ? parent.gameObject
                : unreadCountText.gameObject;
        }

        if (hoverImage == null)
            hoverImage = FindHoverImage();
    }

    private void RefreshTimeVisibility()
    {
        if (timeText != null)
            timeText.gameObject.SetActive(showTime);
    }

    private static bool IsUnreadBadgeName(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        return value.IndexOf("Unread", StringComparison.OrdinalIgnoreCase) >= 0
            || value.IndexOf("Badge", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private Image FindHoverImage()
    {
        Image selfImage = GetComponent<Image>();
        if (selfImage != null)
            return selfImage;

        Image[] images = GetComponentsInChildren<Image>(true);

        for (int i = 0; i < images.Length; i++)
        {
            Image image = images[i];
            if (image != null && image.name == "HoverImage")
                return image;
        }

        for (int i = 0; i < images.Length; i++)
        {
            Image image = images[i];
            if (image != null && image.name == "Image")
                return image;
        }

        return null;
    }

    private void SetHoverState(bool hovered)
    {
        if (hoverImage == null)
            return;

        hoverImage.color = hovered ? hoverColor : normalColor;
    }
}
