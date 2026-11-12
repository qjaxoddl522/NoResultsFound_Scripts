using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ProgramOfficialHeroCarousel : MonoBehaviour
{
    [System.Serializable]
    private class Slide
    {
        public Sprite sprite = null;
        public string overline = string.Empty;
        public string title = string.Empty;
    }

    [SerializeField] private Image heroImage = null;
    [SerializeField] private TMP_Text overlineText = null;
    [SerializeField] private TMP_Text titleText = null;
    [SerializeField] private Button previousButton = null;
    [SerializeField] private Button nextButton = null;
    [SerializeField] private Slide[] slides = null;
    [SerializeField] private float autoPlaySeconds = 5f;
    [SerializeField] private float transitionSeconds = 0.35f;

    private int currentIndex;
    private bool isTransitioning;
    private Coroutine autoPlayCoroutine;
    private Coroutine transitionCoroutine;
    private RectTransform viewportRect;
    private Image currentTransitionImage;
    private Image nextTransitionImage;

    private void Awake()
    {
        CacheReferences();
    }

    private void OnRectTransformDimensionsChange()
    {
        if (heroImage != null && !isTransitioning)
            ApplyCoverSize(heroImage);
    }

    private void OnEnable()
    {
        CacheReferences();
        BindButtons();
        ShowSlide(0);
        UpdateButtonState();
        RestartAutoPlay();
    }

    private void OnDisable()
    {
        UnbindButtons();
        StopAutoPlay();

        if (transitionCoroutine != null)
        {
            StopCoroutine(transitionCoroutine);
            transitionCoroutine = null;
        }

        CleanupTransitionImages();
        if (heroImage != null)
            heroImage.enabled = true;

        isTransitioning = false;
    }

    private void ShowPrevious()
    {
        Move(-1, true);
    }

    private void ShowNext()
    {
        Move(1, true);
    }

    private void Move(int direction, bool resetAutoPlay)
    {
        if (isTransitioning || !CanMove())
            return;

        int nextIndex = WrapIndex(currentIndex + direction);
        if (nextIndex == currentIndex)
            return;

        if (resetAutoPlay)
            RestartAutoPlay();

        transitionCoroutine = StartCoroutine(TransitionTo(nextIndex, direction));
    }

    private IEnumerator TransitionTo(int nextIndex, int direction)
    {
        isTransitioning = true;

        Slide currentSlide = slides[currentIndex];
        Slide nextSlide = slides[nextIndex];

        RectTransform rootRect = GetViewportRect();
        float width = rootRect.rect.width;
        if (width <= 0f)
            width = rootRect.sizeDelta.x;

        currentTransitionImage =
            CreateTransitionImage("CurrentSlideImage", currentSlide.sprite);
        nextTransitionImage =
            CreateTransitionImage("NextSlideImage", nextSlide.sprite);

        RectTransform currentRect = currentTransitionImage.rectTransform;
        RectTransform nextRect = nextTransitionImage.rectTransform;
        currentRect.anchoredPosition = Vector2.zero;
        nextRect.anchoredPosition = new Vector2(direction * width, 0f);

        heroImage.enabled = false;
        ApplyText(nextSlide);

        float duration = Mathf.Max(0.01f, transitionSeconds);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = Mathf.SmoothStep(0f, 1f, t);
            currentRect.anchoredPosition = new Vector2(Mathf.Lerp(0f, -direction * width, eased), 0f);
            nextRect.anchoredPosition = new Vector2(Mathf.Lerp(direction * width, 0f, eased), 0f);
            yield return null;
        }

        currentIndex = nextIndex;
        ApplySlide(slides[currentIndex]);
        CleanupTransitionImages();

        heroImage.enabled = true;
        isTransitioning = false;
        transitionCoroutine = null;
    }

    private Image CreateTransitionImage(string imageName, Sprite sprite)
    {
        GameObject imageObject = new GameObject(imageName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        imageObject.layer = heroImage.gameObject.layer;
        imageObject.transform.SetParent(transform, false);
        imageObject.transform.SetAsFirstSibling();

        RectTransform rectTransform = imageObject.GetComponent<RectTransform>();
        rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        rectTransform.localPosition = Vector3.zero;
        rectTransform.localScale = Vector3.one;

        Image image = imageObject.GetComponent<Image>();
        image.sprite = sprite;
        image.color = heroImage.color;
        image.material = heroImage.material;
        image.type = heroImage.type;
        image.preserveAspect = heroImage.preserveAspect;
        image.raycastTarget = false;
        image.maskable = heroImage.maskable;
        ApplyCoverSize(image);
        CopyDitherEffect(heroImage, image);
        return image;
    }

    private static void CopyDitherEffect(Image source, Image target)
    {
        if (source == null || target == null)
            return;

        VolFxUIDitherEffect sourceEffect =
            source.GetComponent<VolFxUIDitherEffect>();
        if (sourceEffect == null || !sourceEffect.isActiveAndEnabled)
            return;

        VolFxUIDitherEffect targetEffect =
            target.gameObject.AddComponent<VolFxUIDitherEffect>();
        targetEffect.enabled = false;
        targetEffect.CopySettingsFrom(sourceEffect);
        targetEffect.enabled = true;
    }

    private void CleanupTransitionImages()
    {
        DestroyTransitionImage(currentTransitionImage);
        DestroyTransitionImage(nextTransitionImage);
        currentTransitionImage = null;
        nextTransitionImage = null;
    }

    private static void DestroyTransitionImage(Image image)
    {
        if (image != null)
            Destroy(image.gameObject);
    }

    private IEnumerator AutoPlay()
    {
        while (CanMove())
        {
            yield return new WaitForSeconds(Mathf.Max(0.1f, autoPlaySeconds));
            Move(1, false);
        }
    }

    private void RestartAutoPlay()
    {
        StopAutoPlay();

        if (CanMove() && autoPlaySeconds > 0f && isActiveAndEnabled)
            autoPlayCoroutine = StartCoroutine(AutoPlay());
    }

    private void StopAutoPlay()
    {
        if (autoPlayCoroutine == null)
            return;

        StopCoroutine(autoPlayCoroutine);
        autoPlayCoroutine = null;
    }

    private void ShowSlide(int index)
    {
        if (slides == null || slides.Length == 0)
            return;

        currentIndex = Mathf.Clamp(index, 0, slides.Length - 1);
        ApplySlide(slides[currentIndex]);
    }

    private void ApplySlide(Slide slide)
    {
        if (slide == null)
            return;

        if (heroImage != null)
        {
            heroImage.sprite = slide.sprite;
            ApplyCoverSize(heroImage);
        }

        ApplyText(slide);
    }

    private void ApplyCoverSize(Image image)
    {
        if (image == null || image.sprite == null)
            return;

        RectTransform viewport = GetViewportRect();
        RectTransform imageRect = image.rectTransform;
        Rect viewportSize = viewport.rect;
        Rect spriteRect = image.sprite.rect;

        float viewportWidth = viewportSize.width;
        float viewportHeight = viewportSize.height;
        if (viewportWidth <= 0f || viewportHeight <= 0f || spriteRect.width <= 0f || spriteRect.height <= 0f)
            return;

        float viewportAspect = viewportWidth / viewportHeight;
        float spriteAspect = spriteRect.width / spriteRect.height;
        float targetWidth = viewportWidth;
        float targetHeight = viewportHeight;

        if (spriteAspect > viewportAspect)
            targetWidth = viewportHeight * spriteAspect;
        else
            targetHeight = viewportWidth / spriteAspect;

        imageRect.anchorMin = new Vector2(0.5f, 0.5f);
        imageRect.anchorMax = new Vector2(0.5f, 0.5f);
        imageRect.pivot = new Vector2(0.5f, 0.5f);
        imageRect.anchoredPosition = Vector2.zero;
        imageRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, targetWidth);
        imageRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, targetHeight);
        image.preserveAspect = false;
    }

    private RectTransform GetViewportRect()
    {
        if (viewportRect == null)
            viewportRect = transform as RectTransform;

        return viewportRect;
    }

    private void ApplyText(Slide slide)
    {
        if (slide == null)
            return;

        if (overlineText != null && !string.IsNullOrEmpty(slide.overline))
            overlineText.text = slide.overline ?? string.Empty;

        if (titleText != null && !string.IsNullOrEmpty(slide.title))
            titleText.text = slide.title ?? string.Empty;
    }

    private bool CanMove()
    {
        return slides != null && slides.Length > 1 && heroImage != null;
    }

    private int WrapIndex(int index)
    {
        int count = slides.Length;
        return ((index % count) + count) % count;
    }

    private void UpdateButtonState()
    {
        bool canMove = CanMove();

        if (previousButton != null)
            previousButton.interactable = canMove;

        if (nextButton != null)
            nextButton.interactable = canMove;
    }

    private void BindButtons()
    {
        if (previousButton != null)
        {
            previousButton.onClick.RemoveListener(ShowPrevious);
            previousButton.onClick.AddListener(ShowPrevious);
        }

        if (nextButton != null)
        {
            nextButton.onClick.RemoveListener(ShowNext);
            nextButton.onClick.AddListener(ShowNext);
        }
    }

    private void UnbindButtons()
    {
        if (previousButton != null)
            previousButton.onClick.RemoveListener(ShowPrevious);

        if (nextButton != null)
            nextButton.onClick.RemoveListener(ShowNext);
    }

    private void CacheReferences()
    {
        if (heroImage == null)
        {
            Transform imageTransform = FindChild(transform, "HeroSlideImage");
            heroImage = imageTransform != null ? imageTransform.GetComponent<Image>() : GetComponent<Image>();
        }

        if (overlineText == null)
            overlineText = FindText("HeroOverline");

        if (titleText == null)
            titleText = FindText("HeroTitle");

        if (previousButton == null)
            previousButton = FindButton("HeroPreviousButton");

        if (nextButton == null)
            nextButton = FindButton("HeroNextButton");
    }

    private TMP_Text FindText(string objectName)
    {
        Transform found = FindChild(transform, objectName);
        return found != null ? found.GetComponent<TMP_Text>() : null;
    }

    private Button FindButton(string objectName)
    {
        Transform found = FindChild(transform, objectName);
        return found != null ? found.GetComponent<Button>() : null;
    }

    private static Transform FindChild(Transform root, string objectName)
    {
        if (root == null)
            return null;

        if (root.name == objectName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform result = FindChild(root.GetChild(i), objectName);
            if (result != null)
                return result;
        }

        return null;
    }
}
