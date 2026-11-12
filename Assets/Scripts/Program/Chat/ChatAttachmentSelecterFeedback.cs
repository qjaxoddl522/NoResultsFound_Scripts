using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class ChatAttachmentSelecterFeedback : MonoBehaviour
{
    [SerializeField] private Button selecterButton;
    [SerializeField] private TMP_Text selecterText;
    [SerializeField] private Image selecterIconImage;
    [SerializeField] private GameObject fileOn;
    [SerializeField] private CanvasGroup fileOnCanvasGroup;
    [SerializeField] private Sprite pictureSprite;
    [SerializeField] private Sprite orgChartSprite;
    [SerializeField] private Vector2 pictureIconSize = new Vector2(80f, 80f);
    [SerializeField] private Vector2 orgChartIconSize = new Vector2(80f, 80f);
    [SerializeField] private string pictureText = "\n이곳에 이미지를 드래그하여 첨부";
    [SerializeField] private string orgChartText = "\n이곳에 조직도를 드래그하여 첨부";
    [SerializeField] private float bounceDuration = 0.22f;
    [SerializeField] private float startScale = 0.1f;
    [SerializeField] private float overshootScale = 1.16f;

    private readonly List<Transform> fileOnTweenTargets = new List<Transform>();
    private readonly List<Vector3> fileOnBaseScales = new List<Vector3>();
    private Coroutine fileOnBounceSequence;
    private bool fileOnDropAreaEnabled;

    public GameObject FileOnObject
    {
        get
        {
            CacheReferences();
            return fileOn;
        }
    }

    public bool IsFileOnDropAreaEnabled => fileOnDropAreaEnabled;

    private void Awake()
    {
        CacheReferences();
        SetFileOnDropAreaEnabled(false);
        SetFileOnVisible(false, false);
    }

    private void OnDisable()
    {
        SetFileOnDropAreaEnabled(false);
        SetFileOnVisible(false, false);
    }

    public void Configure(Button nextSelecterButton)
    {
        if (selecterButton == null)
            selecterButton = nextSelecterButton;

        CacheReferences();
    }

    public void SetSelecterMode(bool orgChartSubmission)
    {
        CacheReferences();

        if (selecterText != null)
            selecterText.text = orgChartSubmission ? orgChartText : pictureText;

        ApplySelecterIcon(orgChartSubmission);

        if (!orgChartSubmission)
        {
            SetFileOnVisible(false, false);
            SetFileOnDropAreaEnabled(false);
        }
    }

    public void ShowOrgChartDragHover()
    {
        SetFileOnVisible(true, false);
    }

    public void HideOrgChartDragHover()
    {
        SetFileOnVisible(false, false);
    }

    private void SetFileOnVisible(bool visible, bool animate)
    {
        CacheReferences();

        if (fileOnBounceSequence != null)
        {
            StopCoroutine(fileOnBounceSequence);
            fileOnBounceSequence = null;
        }

        if (!visible)
        {
            ResetTweenTargets();
            SetFileOnAlpha(0f);

            if (fileOn != null)
                fileOn.SetActive(false);

            return;
        }

        if (fileOn == null)
            return;

        fileOn.SetActive(true);
        CacheTweenTargets();
        SetFileOnAlpha(1f);

        if (!animate)
        {
            ResetTweenTargets();
            return;
        }

        fileOnBounceSequence = StartCoroutine(PlayFileOnBounce());
    }

    private IEnumerator PlayFileOnBounce()
    {
        CacheTweenTargets();

        for (int i = 0; i < fileOnTweenTargets.Count; i++)
        {
            if (fileOnTweenTargets[i] != null)
                fileOnTweenTargets[i].localScale = fileOnBaseScales[i] * Mathf.Max(0f, startScale);
        }

        float duration = Mathf.Max(0.05f, bounceDuration);
        float overshootTime = duration * 0.62f;
        float elapsed = 0f;

        while (elapsed < overshootTime)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / overshootTime);
            float scale = Mathf.Lerp(startScale, overshootScale, EaseOutBack(t));
            ApplyTweenScale(scale);
            yield return null;
        }

        elapsed = 0f;
        float settleTime = Mathf.Max(0.04f, duration - overshootTime);

        while (elapsed < settleTime)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / settleTime);
            float scale = Mathf.Lerp(overshootScale, 1f, EaseOut(t));
            ApplyTweenScale(scale);
            yield return null;
        }

        ResetTweenTargets();
        fileOnBounceSequence = null;
    }

    private void ApplyTweenScale(float scale)
    {
        for (int i = 0; i < fileOnTweenTargets.Count; i++)
        {
            if (fileOnTweenTargets[i] != null)
                fileOnTweenTargets[i].localScale = fileOnBaseScales[i] * scale;
        }
    }

    private void ResetTweenTargets()
    {
        for (int i = 0; i < fileOnTweenTargets.Count; i++)
        {
            if (fileOnTweenTargets[i] != null)
                fileOnTweenTargets[i].localScale = fileOnBaseScales[i];
        }
    }

    private void CacheReferences()
    {
        if (selecterButton == null)
        {
            Transform selecter = FindChildByName(transform, "Selecter");

            if (selecter == null)
                selecter = FindChildByName(transform, "PictureSelecter");

            if (selecter != null)
                selecterButton = selecter.GetComponent<Button>();
        }

        if (selecterText == null && selecterButton != null)
            selecterText = selecterButton.GetComponentInChildren<TMP_Text>(true);

        if (selecterIconImage == null && selecterButton != null)
        {
            Transform iconTransform = FindChildByName(selecterButton.transform, "Image");

            if (iconTransform != null)
                selecterIconImage = iconTransform.GetComponent<Image>();
        }

        if (fileOn == null)
        {
            Transform fileOnTransform = FindChildByName(transform, "FIleOn");

            if (fileOnTransform == null)
                fileOnTransform = FindChildByName(transform, "FileOn");

            if (fileOnTransform != null)
                fileOn = fileOnTransform.gameObject;
        }

        if (fileOnCanvasGroup == null && fileOn != null)
            fileOnCanvasGroup = fileOn.GetComponent<CanvasGroup>();

        if (fileOnCanvasGroup == null && fileOn != null)
            fileOnCanvasGroup = fileOn.AddComponent<CanvasGroup>();

        DisableFileOnRaycasts();
    }

    public void SetFileOnDropAreaEnabled(bool enabled)
    {
        fileOnDropAreaEnabled = enabled;

        if (fileOnCanvasGroup == null)
            CacheReferences();

        if (fileOnCanvasGroup == null)
            return;

        // FIleOn은 시각적 피드백 전용이다. 드롭은 ChatOrgChartDropTarget이
        // 드래그 위치를 직접 검사하므로 일반 포인터 입력을 가로채지 않는다.
        fileOnCanvasGroup.blocksRaycasts = false;
        fileOnCanvasGroup.interactable = false;
    }

    private void SetFileOnAlpha(float alpha)
    {
        if (fileOnCanvasGroup == null)
            CacheReferences();

        if (fileOnCanvasGroup != null)
        {
            fileOnCanvasGroup.alpha = Mathf.Clamp01(alpha);
            fileOnCanvasGroup.blocksRaycasts = false;
            fileOnCanvasGroup.interactable = false;
            return;
        }
    }

    private void ApplySelecterIcon(bool orgChartSubmission)
    {
        if (selecterIconImage == null)
            return;

        Sprite nextSprite = orgChartSubmission ? orgChartSprite : pictureSprite;

        if (nextSprite != null)
            selecterIconImage.sprite = nextSprite;

        ApplySelecterIconSize(orgChartSubmission);
    }

    private void ApplySelecterIconSize(bool orgChartSubmission)
    {
        RectTransform iconRectTransform = selecterIconImage.rectTransform;

        if (iconRectTransform == null)
            return;

        Vector2 nextSize = orgChartSubmission ? orgChartIconSize : pictureIconSize;

        if (nextSize.x <= 0f || nextSize.y <= 0f)
            return;

        iconRectTransform.sizeDelta = nextSize;
    }

    private void CacheTweenTargets()
    {
        fileOnTweenTargets.Clear();
        fileOnBaseScales.Clear();

        if (fileOn == null)
            return;

        for (int i = 0; i < fileOn.transform.childCount; i++)
        {
            Transform child = fileOn.transform.GetChild(i);

            if (child == null)
                continue;

            if (child.GetComponent<Graphic>() == null && child.GetComponent<TMP_Text>() == null)
                continue;

            fileOnTweenTargets.Add(child);
            fileOnBaseScales.Add(child.localScale);
        }
    }

    private void DisableFileOnRaycasts()
    {
        if (fileOn == null)
            return;

        Graphic[] graphics = fileOn.GetComponentsInChildren<Graphic>(true);

        for (int i = 0; i < graphics.Length; i++)
        {
            if (graphics[i] != null)
                graphics[i].raycastTarget = false;
        }
    }

    private static Transform FindChildByName(Transform root, string childName)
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

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.7f;
        const float c3 = c1 + 1f;
        float x = t - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }

    private static float EaseOut(float t)
    {
        return 1f - (1f - t) * (1f - t);
    }
}
