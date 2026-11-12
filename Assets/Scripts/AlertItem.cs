using System;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class AlertItem : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text contentText;
    [SerializeField] private CanvasGroup canvasGroup;

    private RectTransform rectTransform;
    private int animationVersion;
    private Action<AlertItem> completed;
    private Action clicked;

    public RectTransform RectTransform
    {
        get
        {
            if (rectTransform == null)
                rectTransform = GetComponent<RectTransform>();

            return rectTransform;
        }
    }

    private void Awake()
    {
        CacheReferences();
    }

    private void OnDisable()
    {
        StopAnimation();
    }

    public void Configure(Sprite icon, string content)
    {
        Configure(icon, content, null);
    }

    public void Configure(Sprite icon, string content, Action onClicked)
    {
        CacheReferences();
        clicked = onClicked;

        if (iconImage != null)
        {
            iconImage.sprite = icon;
            iconImage.enabled = icon != null;
        }

        if (contentText != null)
            contentText.text = content ?? string.Empty;

        UpdateRaycastState();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData != null && eventData.button != PointerEventData.InputButton.Left)
            return;

        if (clicked == null)
            return;

        Action handler = clicked;
        clicked = null;
        UpdateRaycastState();
        handler.Invoke();
        CloseImmediately();
    }

    public void Play(float visibleSeconds, float enterDuration, Action<AlertItem> onCompleted)
    {
        CacheReferences();
        StopAnimation();

        completed = onCompleted;
        SetAlpha(1f);
        PlayAsync(
            Mathf.Max(0f, visibleSeconds),
            Mathf.Max(0f, enterDuration), animationVersion).Forget();
    }

    public void CloseImmediately()
    {
        StopAnimation();
        clicked = null;
        SetAlpha(0f);
        UpdateRaycastState();
        Complete();
    }

    private async UniTask PlayAsync(float visibleSeconds, float enterDuration, int version)
    {
        const int stepCount = 3;
        float width = Mathf.Max(1f, RectTransform.rect.width);
        float stepDelay = enterDuration / stepCount;
        SetAnchoredX(width);

        for (int step = 1; step <= stepCount; step++)
        {
            SetAnchoredX(Mathf.LerpUnclamped(width, 0f, step / (float)stepCount));

            if (step < stepCount && stepDelay > 0f)
            {
                await UniTask.WaitUntil((Item: this, Version: version, End: Time.realtimeSinceStartupAsDouble + stepDelay),
                    static state => state.Item == null || state.Version != state.Item.animationVersion
                        || Time.realtimeSinceStartupAsDouble >= state.End, PlayerLoopTiming.LastUpdate);
                if (this == null || version != animationVersion)
                    return;
            }
        }

        if (visibleSeconds > 0f)
        {
            await UniTask.WaitUntil((Item: this, Version: version, End: Time.realtimeSinceStartupAsDouble + visibleSeconds),
                static state => state.Item == null || state.Version != state.Item.animationVersion
                    || Time.realtimeSinceStartupAsDouble >= state.End, PlayerLoopTiming.LastUpdate);
            if (this == null || version != animationVersion)
                return;
        }

        SetAlpha(0f);
        Complete();
    }

    private void SetAnchoredX(float x)
    {
        Vector2 anchoredPosition = RectTransform.anchoredPosition;
        anchoredPosition.x = x;
        RectTransform.anchoredPosition = anchoredPosition;
    }

    private void SetAlpha(float alpha)
    {
        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();

        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();

        canvasGroup.alpha = alpha;
        UpdateRaycastState();
    }

    private void StopAnimation()
    {
        animationVersion++;
    }

    private void Complete()
    {
        Action<AlertItem> handler = completed;
        completed = null;
        handler?.Invoke(this);
    }

    private void CacheReferences()
    {
        if (rectTransform == null)
            rectTransform = GetComponent<RectTransform>();

        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();

        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();

        if (iconImage == null)
            iconImage = FindChildComponent<Image>("Icon");

        if (contentText == null)
            contentText = FindChildComponent<TMP_Text>("Text");

        UpdateRaycastState();
    }

    private void UpdateRaycastState()
    {
        if (canvasGroup == null)
            return;

        bool clickable = clicked != null;
        canvasGroup.interactable = clickable;
        canvasGroup.blocksRaycasts = clickable;
    }

    private T FindChildComponent<T>(string childName) where T : Component
    {
        Transform found = FindChildByName(transform, childName);
        return found != null ? found.GetComponent<T>() : null;
    }

    private static Transform FindChildByName(Transform root, string childName)
    {
        if (root == null)
            return null;

        if (string.Equals(root.name, childName, StringComparison.OrdinalIgnoreCase))
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildByName(root.GetChild(i), childName);

            if (found != null)
                return found;
        }

        return null;
    }
}
