using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
public class ChatAttachmentFileBox : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private TMP_Text filenameText;
    [SerializeField] private TMP_Text saveButtonText;
    [SerializeField] private Button saveButton;
    [SerializeField] private GameObject downloadLoading;
    [SerializeField] private GameObject downloadIcon;
    [SerializeField] private Image downloadFillImage;
    [SerializeField] private float preferredWidth = 300f;
    [SerializeField] private float preferredHeight = 110f;
    [SerializeField] private float downloadDuration = 1f;
    [SerializeField] private float completeDelay = 0.5f;
    [SerializeField] private string saveLabel = "저장";
    [SerializeField] private string openLabel = "열기";

    private Func<bool> downloadCompleted;
    private Action openClicked;
    private bool clickEnabled = true;
    private bool isDownloaded;
    private Coroutine downloadSequence;
    private RectTransform rectTransform;
    private LayoutElement layoutElement;

    public float PreferredWidth => preferredWidth;
    public float PreferredHeight => preferredHeight;

    private void Awake()
    {
        CacheComponents();
    }

    private void OnDisable()
    {
        if (saveButton != null)
            saveButton.onClick.RemoveListener(HandleSaveClicked);

        if (downloadSequence != null)
        {
            StopCoroutine(downloadSequence);
            downloadSequence = null;
        }
    }

    public void Setup(string fileName, bool downloaded, Func<bool> onDownloadCompleted, Action onOpenClicked)
    {
        CacheComponents();

        downloadCompleted = onDownloadCompleted;
        openClicked = onOpenClicked;

        if (filenameText != null)
            filenameText.text = fileName;

        SetDownloaded(downloaded);

        if (saveButton != null)
        {
            saveButton.onClick.RemoveListener(HandleSaveClicked);
            saveButton.onClick.AddListener(HandleSaveClicked);
        }

        ApplyPreferredSize();
    }

    public void SetDownloaded(bool downloaded)
    {
        CacheComponents();

        isDownloaded = downloaded;
        clickEnabled = true;

        if (saveButton != null)
            saveButton.interactable = clickEnabled;

        if (saveButtonText != null)
            saveButtonText.text = downloaded ? openLabel : saveLabel;

        SetDownloadVisual(false, true);
    }

    public void ApplyPreferredSize()
    {
        CacheComponents();

        if (rectTransform != null)
        {
            rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, preferredWidth);
            rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, preferredHeight);
        }

        if (layoutElement == null)
            layoutElement = gameObject.AddComponent<LayoutElement>();

        layoutElement.minWidth = preferredWidth;
        layoutElement.preferredWidth = preferredWidth;
        layoutElement.minHeight = preferredHeight;
        layoutElement.preferredHeight = preferredHeight;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        HandleSaveClicked();
    }

    private void HandleSaveClicked()
    {
        if (!clickEnabled)
            return;

        if (isDownloaded)
        {
            openClicked?.Invoke();
            return;
        }

        if (downloadSequence == null)
            downloadSequence = StartCoroutine(PlayDownloadSequence());
    }

    private IEnumerator PlayDownloadSequence()
    {
        clickEnabled = false;

        if (saveButton != null)
            saveButton.interactable = false;

        SetDownloadVisual(true, false);

        float duration = Mathf.Max(0.01f, downloadDuration);
        const float updatesPerSecond = 5f;
        int stepCount = Mathf.Max(1, Mathf.RoundToInt(duration * updatesPerSecond));
        float stepDelay = duration / stepCount;

        for (int step = 1; step <= stepCount; step++)
        {
            yield return new WaitForSecondsRealtime(stepDelay);
            SetDownloadFill(step / (float)stepCount);
        }

        SetDownloadFill(1f);

        if (completeDelay > 0f)
            yield return new WaitForSecondsRealtime(completeDelay);

        bool completed = downloadCompleted == null || downloadCompleted.Invoke();

        if (completed)
            SetDownloaded(true);
        else
            SetDownloaded(false);

        downloadSequence = null;
    }

    private void SetDownloadVisual(bool loading, bool showIcon)
    {
        if (downloadLoading != null)
            downloadLoading.SetActive(loading);

        if (downloadIcon != null)
            downloadIcon.SetActive(showIcon);

        SetDownloadFill(loading ? 0f : 1f);
    }

    private void SetDownloadFill(float value)
    {
        if (downloadFillImage != null)
            downloadFillImage.fillAmount = value;
    }

    private void CacheComponents()
    {
        if (rectTransform == null)
            rectTransform = GetComponent<RectTransform>();

        if (layoutElement == null)
            layoutElement = GetComponent<LayoutElement>();

        if (filenameText == null)
            filenameText = FindText("FilenameText");

        if (saveButton == null)
        {
            Transform buttonTransform = FindChild(transform, "DownloadButton");
            if (buttonTransform != null)
                saveButton = buttonTransform.GetComponent<Button>();
        }

        if (saveButtonText == null && saveButton != null)
            saveButtonText = saveButton.GetComponent<TMP_Text>();

        if (downloadIcon == null)
        {
            Transform iconTransform = FindChild(transform, "DownloadIcon");
            if (iconTransform != null)
                downloadIcon = iconTransform.gameObject;
        }

        if (downloadLoading == null)
        {
            Transform loadingTransform = FindChild(transform, "DownloadLoading");

            if (loadingTransform == null)
                loadingTransform = FindChild(transform, "DownloadLoding");

            if (loadingTransform != null)
                downloadLoading = loadingTransform.gameObject;
        }

        if (downloadFillImage == null && downloadLoading != null)
            downloadFillImage = downloadLoading.GetComponent<Image>();
    }

    private TMP_Text FindText(string childName)
    {
        Transform child = FindChild(transform, childName);
        return child != null ? child.GetComponent<TMP_Text>() : null;
    }

    private static Transform FindChild(Transform root, string childName)
    {
        if (root == null)
            return null;

        Transform[] children = root.GetComponentsInChildren<Transform>(true);

        for (int i = 0; i < children.Length; i++)
        {
            if (children[i].name == childName)
                return children[i];
        }

        return null;
    }
}
