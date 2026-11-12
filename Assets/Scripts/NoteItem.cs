using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class NoteItem : MonoBehaviour
{
    [SerializeField] private NoteDataSO data;
    [SerializeField] private string title;
    [SerializeField] private string writer;
    [SerializeField, TextArea(2, 8)] private string content;
    [SerializeField] private bool isRead;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text writerText;
    [SerializeField] private Button clickButton;
    [SerializeField] private Graphic backgroundGraphic;
    [SerializeField] private bool tintWhenRead = true;
    [SerializeField] private Color unreadColor = new Color(0.896f, 0.896f, 0.896f, 1f);
    [SerializeField] private Color readColor = new Color(0.62f, 0.62f, 0.62f, 1f);
    [SerializeField] private GameObject notificationIndicator;
    [SerializeField] private bool createNotificationIndicatorIfMissing = true;
    [SerializeField] private Color notificationColor = new Color(1f, 0.1f, 0.1f, 1f);
    [SerializeField] private Vector2 notificationSize = new Vector2(12f, 12f);
    [SerializeField] private Vector2 notificationOffset = new Vector2(-8f, -8f);
    [SerializeField] private float notificationBlinkDuration = 0.8f;

    private Action<NoteItem> selected;
    private NoteContentViewer contentViewer;
    private CanvasGroup notificationCanvasGroup;
    private Coroutine notificationBlink;
    private bool isNotificationShowing;

    public NoteDataSO Data => data;
    public string Title => data != null ? data.Title : title;
    public string Writer => data != null ? data.Writer : writer;
    public string Content => data != null ? data.Content : content;
    public bool HasAttachment => data != null && data.HasAttachment;
    public string AttachmentId => data != null ? data.AttachmentId : string.Empty;
    public bool IsRead => isRead;

    private void Awake()
    {
        CacheReferences();
        PullInitialTextValues();
        RefreshView();
    }

    private void OnEnable()
    {
        CacheReferences();
        BindButton();
        RefreshView();
        RefreshNotificationIndicator();
    }

    private void OnDisable()
    {
        if (clickButton != null)
            clickButton.onClick.RemoveListener(Select);

        StopNotificationBlink();
    }

    public void Configure(NoteDataSO data, Action<NoteItem> selected = null)
    {
        Configure(data, selected, null);
    }

    public void Configure(NoteDataSO data, Action<NoteItem> selected, NoteContentViewer contentViewer)
    {
        this.data = data;
        this.selected = selected;
        this.contentViewer = contentViewer;

        CacheReferences();
        RefreshView();
        BindButton();
    }

    public void SetTitle(string value)
    {
        title = value ?? string.Empty;
        RefreshView();
    }

    public void SetWriter(string value)
    {
        writer = value ?? string.Empty;
        RefreshView();
    }

    public void SetContent(string value)
    {
        content = value ?? string.Empty;
    }

    public void SetRead(bool value)
    {
        isRead = value;
        RefreshView();
    }

    public void MarkRead()
    {
        SetRead(true);
    }

    public void MarkUnread()
    {
        SetRead(false);
    }

    public void Select()
    {
        MarkRead();
        selected?.Invoke(this);

        NoteContentViewer viewer = contentViewer != null ? contentViewer : GetComponentInParent<NoteContentViewer>(true);
        if (viewer != null)
            viewer.Show(this);
    }

    private void CacheReferences()
    {
        if (titleText == null)
            titleText = FindText("Title", "Text_Title");

        if (writerText == null)
            writerText = FindText("Writer", "Text_Writer", "Author", "Text_Author");

        if (clickButton == null)
            clickButton = GetComponent<Button>();

        if (clickButton == null)
            clickButton = gameObject.AddComponent<Button>();

        if (backgroundGraphic == null)
            backgroundGraphic = GetComponent<Graphic>();

        if (clickButton.targetGraphic == null)
            clickButton.targetGraphic = backgroundGraphic;

        if (notificationIndicator == null)
            notificationIndicator = FindChild(transform, "NotificationIndicator")?.gameObject;

        if (notificationIndicator == null && createNotificationIndicatorIfMissing)
            notificationIndicator = CreateNotificationIndicator();

        if (notificationIndicator != null && notificationCanvasGroup == null)
            notificationCanvasGroup = EnsureNotificationCanvasGroup();
    }

    private void BindButton()
    {
        if (clickButton == null)
            return;

        clickButton.onClick.RemoveListener(Select);
        clickButton.onClick.AddListener(Select);
    }

    private void PullInitialTextValues()
    {
        if (string.IsNullOrEmpty(title) && titleText != null)
            title = titleText.text;

        if (string.IsNullOrEmpty(writer) && writerText != null)
            writer = writerText.text;
    }

    private void RefreshView()
    {
        if (titleText != null)
            titleText.text = Title;

        if (writerText != null)
            writerText.text = Writer;

        if (tintWhenRead && backgroundGraphic != null)
            backgroundGraphic.color = isRead ? readColor : unreadColor;

        RefreshNotificationIndicator();
    }

    private void RefreshNotificationIndicator()
    {
        if (notificationIndicator == null)
            return;

        SetNotificationVisible(!isRead);
    }

    private GameObject CreateNotificationIndicator()
    {
        GameObject indicator = new GameObject("NotificationIndicator", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        indicator.transform.SetParent(transform, false);

        RectTransform indicatorRect = indicator.GetComponent<RectTransform>();
        indicatorRect.anchorMin = new Vector2(1f, 1f);
        indicatorRect.anchorMax = new Vector2(1f, 1f);
        indicatorRect.pivot = new Vector2(1f, 1f);
        indicatorRect.anchoredPosition = notificationOffset;
        indicatorRect.sizeDelta = notificationSize;

        Image image = indicator.GetComponent<Image>();
        image.color = notificationColor;
        image.raycastTarget = false;

        indicator.SetActive(false);
        return indicator;
    }

    private void SetNotificationVisible(bool visible)
    {
        if (isNotificationShowing == visible)
        {
            if (visible && notificationBlink == null && isActiveAndEnabled)
                StartNotificationBlink();

            return;
        }

        isNotificationShowing = visible;

        if (visible)
        {
            notificationIndicator.SetActive(true);

            if (isActiveAndEnabled)
                StartNotificationBlink();

            return;
        }

        StopNotificationBlink();
        notificationIndicator.SetActive(false);
    }

    private void StartNotificationBlink()
    {
        if (!isActiveAndEnabled)
            return;

        StopNotificationBlink();
        notificationBlink = StartCoroutine(PlayNotificationBlink());
    }

    private IEnumerator PlayNotificationBlink()
    {
        if (notificationCanvasGroup == null)
            notificationCanvasGroup = EnsureNotificationCanvasGroup();

        float duration = Mathf.Max(0.1f, notificationBlinkDuration);
        float halfDuration = duration * 0.5f;

        while (true)
        {
            notificationCanvasGroup.alpha = 1f;
            yield return new WaitForSecondsRealtime(halfDuration);
            notificationCanvasGroup.alpha = 0f;
            yield return new WaitForSecondsRealtime(halfDuration);
        }
    }

    private void StopNotificationBlink()
    {
        if (notificationBlink != null)
        {
            StopCoroutine(notificationBlink);
            notificationBlink = null;
        }

        if (notificationCanvasGroup != null)
            notificationCanvasGroup.alpha = 1f;
    }

    private CanvasGroup EnsureNotificationCanvasGroup()
    {
        if (notificationIndicator == null)
            return null;

        CanvasGroup canvasGroup = notificationIndicator.GetComponent<CanvasGroup>();

        if (canvasGroup == null)
            canvasGroup = notificationIndicator.AddComponent<CanvasGroup>();

        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
        canvasGroup.alpha = 1f;
        return canvasGroup;
    }

    private TMP_Text FindText(params string[] names)
    {
        Transform found = FindChild(transform, names);
        return found != null ? found.GetComponent<TMP_Text>() : null;
    }

    private static Transform FindChild(Transform root, params string[] names)
    {
        if (root == null)
            return null;

        for (int i = 0; i < names.Length; i++)
        {
            if (string.Equals(root.name, names[i], StringComparison.OrdinalIgnoreCase))
                return root;
        }

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChild(root.GetChild(i), names);

            if (found != null)
                return found;
        }

        return null;
    }
}
