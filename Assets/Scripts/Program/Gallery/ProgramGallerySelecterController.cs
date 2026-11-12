using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ProgramGallerySelecterController : MonoBehaviour
{
    [SerializeField] private Transform previewRoot;
    [SerializeField] private Button sendButton;
    [SerializeField] private GalleryImageLibrarySO imageLibrary;
    [SerializeField] private bool disableGalleryController = true;
    [SerializeField] private bool singleSelection = true;
    [SerializeField] private float selectedScale = 0.92f;
    [SerializeField] private float selectionTweenDuration = 0.12f;
    [SerializeField] private Sprite selectedCheckSprite;

    private readonly List<Sprite> selectedSprites = new List<Sprite>();
    private readonly List<GameObject> spawnedThumbnails = new List<GameObject>();
    private readonly Dictionary<Transform, Coroutine> scaleTweens = new Dictionary<Transform, Coroutine>();

    public IReadOnlyList<Sprite> SelectedSprites => selectedSprites;
    public event Action<IReadOnlyList<Sprite>> SelectionConfirmed;

    private void Awake()
    {
        GalleryImageStore.EnsureInitialized(imageLibrary);
        CacheReferences();
        HookSendButton();
    }

    private void Start()
    {
        if (disableGalleryController)
            DisableGalleryController();

        Refresh();
    }

    private void OnEnable()
    {
        GalleryImageStore.EnsureInitialized(imageLibrary);
        GalleryImageStore.Changed += HandleGalleryImagesChanged;
        Refresh();
    }

    private void OnDisable()
    {
        GalleryImageStore.Changed -= HandleGalleryImagesChanged;
    }

    public void Refresh()
    {
        BuildThumbnails();
        UpdateSendButtonState();
    }

    public void ClearSelection()
    {
        selectedSprites.Clear();
        Refresh();
    }

    public void ConfirmSelection()
    {
        SelectionConfirmed?.Invoke(new List<Sprite>(selectedSprites));
    }

    private void HandleGalleryImagesChanged()
    {
        selectedSprites.RemoveAll(sprite => sprite == null || !GalleryImageStore.Contains(sprite));
        Refresh();
    }

    private void BuildThumbnails()
    {
        CacheReferences();
        ClearThumbnails();

        if (previewRoot == null)
            return;

        IReadOnlyList<Sprite> images = GalleryImageStore.Images;

        for (int i = 0; i < images.Count; i++)
        {
            Sprite original = images[i];

            if (original != null)
                CreateSelectableThumbnail(original);
        }
    }

    private void CreateSelectableThumbnail(Sprite original)
    {
        GameObject thumbObject = new GameObject(
            "GallerySelectThumbnail",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button));
        thumbObject.layer = previewRoot.gameObject.layer;
        thumbObject.transform.SetParent(previewRoot, false);

        Image thumbImage = thumbObject.GetComponent<Image>();
        thumbImage.sprite = SpriteUtility.GetCenterCroppedSquare(original);
        thumbImage.preserveAspect = false;
        thumbImage.raycastTarget = true;

        GameObject checkObject = CreateCheckImage(thumbObject.transform);

        Button button = thumbObject.GetComponent<Button>();
        button.targetGraphic = thumbImage;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => ToggleSelection(original, thumbObject.transform, checkObject));

        spawnedThumbnails.Add(thumbObject);
        ApplySelectionVisual(original, thumbObject.transform, checkObject, false);
    }

    private GameObject CreateCheckImage(Transform parent)
    {
        GameObject checkObject = new GameObject(
            "SelectedCheck",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        checkObject.layer = parent.gameObject.layer;
        checkObject.transform.SetParent(parent, false);

        RectTransform checkRect = checkObject.GetComponent<RectTransform>();
        checkRect.anchorMin = Vector2.one;
        checkRect.anchorMax = Vector2.one;
        checkRect.pivot = Vector2.one;
        checkRect.anchoredPosition = new Vector2(-8f, -8f);
        checkRect.sizeDelta = new Vector2(42f, 42f);

        Image checkImage = checkObject.GetComponent<Image>();
        checkImage.sprite = selectedCheckSprite;
        checkImage.color = Color.white;
        checkImage.raycastTarget = false;

        return checkObject;
    }

    private void ToggleSelection(Sprite sprite, Transform thumbnail, GameObject checkObject)
    {
        if (sprite == null)
            return;

        if (selectedSprites.Contains(sprite))
        {
            selectedSprites.Remove(sprite);
        }
        else
        {
            if (singleSelection)
                selectedSprites.Clear();

            selectedSprites.Add(sprite);
        }

        ApplySelectionVisual(sprite, thumbnail, checkObject, true);
        UpdateSendButtonState();
    }

    private void ApplySelectionVisual(Sprite sprite, Transform thumbnail, GameObject checkObject, bool animate)
    {
        bool selected = sprite != null && selectedSprites.Contains(sprite);
        Vector3 targetScale = selected ? Vector3.one * selectedScale : Vector3.one;

        if (thumbnail != null)
        {
            if (animate)
                TweenThumbnailScale(thumbnail, targetScale);
            else
                SetThumbnailScaleImmediate(thumbnail, targetScale);
        }

        if (checkObject != null)
            checkObject.SetActive(selected);
    }

    private void TweenThumbnailScale(Transform thumbnail, Vector3 targetScale)
    {
        if (thumbnail == null)
            return;

        if (scaleTweens.TryGetValue(thumbnail, out Coroutine runningTween) && runningTween != null)
            StopCoroutine(runningTween);

        scaleTweens[thumbnail] = StartCoroutine(TweenThumbnailScaleRoutine(thumbnail, targetScale));
    }

    private IEnumerator TweenThumbnailScaleRoutine(Transform thumbnail, Vector3 targetScale)
    {
        Vector3 startScale = thumbnail.localScale;
        float duration = Mathf.Max(0f, selectionTweenDuration);

        if (duration <= 0f)
        {
            thumbnail.localScale = targetScale;
            scaleTweens.Remove(thumbnail);
            yield break;
        }

        float elapsed = 0f;

        while (elapsed < duration)
        {
            if (thumbnail == null)
                yield break;

            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = t * t * (3f - 2f * t);
            thumbnail.localScale = Vector3.LerpUnclamped(startScale, targetScale, eased);
            yield return null;
        }

        if (thumbnail != null)
            thumbnail.localScale = targetScale;

        scaleTweens.Remove(thumbnail);
    }

    private void SetThumbnailScaleImmediate(Transform thumbnail, Vector3 targetScale)
    {
        if (scaleTweens.TryGetValue(thumbnail, out Coroutine runningTween) && runningTween != null)
            StopCoroutine(runningTween);

        scaleTweens.Remove(thumbnail);
        thumbnail.localScale = targetScale;
    }

    private void UpdateSendButtonState()
    {
        if (sendButton != null)
            sendButton.interactable = selectedSprites.Count > 0;
    }

    private void HookSendButton()
    {
        if (sendButton == null)
            return;

        sendButton.onClick.RemoveListener(ConfirmSelection);
        sendButton.onClick.AddListener(ConfirmSelection);
        UpdateSendButtonState();
    }

    private void CacheReferences()
    {
        if (previewRoot == null)
            previewRoot = FindChildByName(transform, "Preview");

        if (sendButton == null)
        {
            Transform sendTransform = FindChildByName(transform, "SendButton");

            if (sendTransform != null)
            {
                sendButton = sendTransform.GetComponent<Button>();

                if (sendButton == null)
                {
                    sendButton = sendTransform.gameObject.AddComponent<Button>();
                    sendButton.transition = Selectable.Transition.None;
                }

                if (sendButton.targetGraphic == null)
                    sendButton.targetGraphic = sendTransform.GetComponent<Graphic>();
            }
        }
    }

    private void DisableGalleryController()
    {
        ProgramGalleryController galleryController = GetComponent<ProgramGalleryController>();

        if (galleryController != null)
            galleryController.enabled = false;
    }

    private void ClearThumbnails()
    {
        foreach (Coroutine tween in scaleTweens.Values)
        {
            if (tween != null)
                StopCoroutine(tween);
        }

        scaleTweens.Clear();

        for (int i = 0; i < spawnedThumbnails.Count; i++)
        {
            if (spawnedThumbnails[i] != null)
                Destroy(spawnedThumbnails[i]);
        }

        spawnedThumbnails.Clear();
    }

    private static Transform FindChildByName(Transform root, string childName)
    {
        if (root == null)
            return null;

        if (root.name == childName)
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
