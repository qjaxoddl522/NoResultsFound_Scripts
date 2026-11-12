using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class ProgramOfficialArticleCardCarousel : MonoBehaviour
{
    [SerializeField] private RectTransform viewport = null;
    [SerializeField] private RectTransform track = null;
    [SerializeField] private Button previousButton = null;
    [SerializeField] private Button nextButton = null;
    [SerializeField] private int cardsPerPage = 4;
    [SerializeField] private float slideSeconds = 0.28f;
    [SerializeField] private float autoPlaySeconds = 5f;
    [SerializeField] private bool playInitialNudge = true;
    [SerializeField] private float initialNudgeDelay = 1f;
    [SerializeField] private float initialNudgeDistance = 64f;
    [SerializeField] private float initialNudgeOutSeconds = 0.2f;
    [SerializeField] private float initialNudgeHoldSeconds = 0.12f;
    [SerializeField] private float initialNudgeBackSeconds = 0.25f;

    private int currentPage;
    private int pageCount = 1;
    private bool isSliding;
    private Coroutine slideCoroutine;
    private Coroutine autoPlayCoroutine;
    private Coroutine initialNudgeCoroutine;

    private void Awake()
    {
        CacheReferences();
        UpdatePageCount();
        ApplyPagePosition(false);
    }

    private void OnEnable()
    {
        CacheReferences();
        UpdatePageCount();
        BindButtons();
        ApplyPagePosition(false);
        UpdateButtonState();
        StartInitialNudgeOrAutoPlay();
    }

    private void OnDisable()
    {
        UnbindButtons();
        StopInitialNudge(false);
        StopAutoPlay();

        if (slideCoroutine != null)
        {
            StopCoroutine(slideCoroutine);
            slideCoroutine = null;
        }

        isSliding = false;
    }

    private void ShowPrevious()
    {
        StopInitialNudge(true);
        Move(-1, true);
    }

    private void ShowNext()
    {
        StopInitialNudge(true);
        Move(1, true);
    }

    private void Move(int direction, bool resetAutoPlay)
    {
        if (isSliding || pageCount <= 1 || track == null)
            return;

        int nextPage = WrapPage(currentPage + direction);
        if (nextPage == currentPage)
            return;

        if (resetAutoPlay)
            RestartAutoPlay();

        slideCoroutine = StartCoroutine(SlideTo(nextPage));
    }

    private IEnumerator SlideTo(int nextPage)
    {
        isSliding = true;
        UpdateButtonState();

        Vector2 start = track.anchoredPosition;
        Vector2 end = GetTrackPosition(nextPage);
        float duration = Mathf.Max(0.01f, slideSeconds);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = Mathf.SmoothStep(0f, 1f, t);
            track.anchoredPosition = Vector2.LerpUnclamped(start, end, eased);
            yield return null;
        }

        currentPage = nextPage;
        track.anchoredPosition = end;
        isSliding = false;
        slideCoroutine = null;
        UpdateButtonState();
    }

    private void StartInitialNudgeOrAutoPlay()
    {
        StopInitialNudge(false);
        StopAutoPlay();

        if (CanMove() && playInitialNudge && initialNudgeDistance > 0f && isActiveAndEnabled)
        {
            initialNudgeCoroutine = StartCoroutine(InitialNudge());
            return;
        }

        RestartAutoPlay();
    }

    private IEnumerator InitialNudge()
    {
        if (initialNudgeDelay > 0f)
            yield return new WaitForSeconds(initialNudgeDelay);

        if (!CanMove() || track == null)
        {
            initialNudgeCoroutine = null;
            RestartAutoPlay();
            yield break;
        }

        Vector2 start = GetTrackPosition(currentPage);
        Vector2 peek = start + new Vector2(-Mathf.Abs(initialNudgeDistance), 0f);
        track.anchoredPosition = start;

        yield return MoveTrack(start, peek, Mathf.Max(0.01f, initialNudgeOutSeconds));

        if (initialNudgeHoldSeconds > 0f)
            yield return new WaitForSeconds(initialNudgeHoldSeconds);

        yield return MoveTrack(peek, start, Mathf.Max(0.01f, initialNudgeBackSeconds));

        track.anchoredPosition = start;
        initialNudgeCoroutine = null;
        RestartAutoPlay();
    }

    private IEnumerator MoveTrack(Vector2 start, Vector2 end, float duration)
    {
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = Mathf.SmoothStep(0f, 1f, t);
            track.anchoredPosition = Vector2.LerpUnclamped(start, end, eased);
            yield return null;
        }

        track.anchoredPosition = end;
    }

    private void StopInitialNudge(bool restorePagePosition)
    {
        if (initialNudgeCoroutine == null)
            return;

        StopCoroutine(initialNudgeCoroutine);
        initialNudgeCoroutine = null;

        if (restorePagePosition)
            ApplyPagePosition(true);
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

    private bool CanMove()
    {
        return pageCount > 1 && track != null;
    }

    private void ApplyPagePosition(bool clampPage)
    {
        if (track == null)
            return;

        if (clampPage)
            currentPage = Mathf.Clamp(currentPage, 0, pageCount - 1);

        track.anchoredPosition = GetTrackPosition(currentPage);
    }

    private Vector2 GetTrackPosition(int page)
    {
        float pageWidth = GetPageWidth();
        return new Vector2(-pageWidth * page, 0f);
    }

    private float GetPageWidth()
    {
        if (viewport != null && viewport.rect.width > 0f)
            return viewport.rect.width;

        return 1080f;
    }

    private int WrapPage(int page)
    {
        if (pageCount <= 0)
            return 0;

        return ((page % pageCount) + pageCount) % pageCount;
    }

    private void UpdatePageCount()
    {
        int childCount = track != null ? track.childCount : 0;
        int perPage = Mathf.Max(1, cardsPerPage);
        pageCount = Mathf.Max(1, Mathf.CeilToInt(childCount / (float)perPage));
        currentPage = Mathf.Clamp(currentPage, 0, pageCount - 1);
    }

    private void UpdateButtonState()
    {
        bool canMove = pageCount > 1 && !isSliding;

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
        if (viewport == null)
            viewport = FindChildRect("ArticleCardViewport");

        if (track == null)
            track = FindChildRect("ArticleCardTrack");

        if (previousButton == null)
            previousButton = FindChildButton("ArticleCardPreviousButton");

        if (nextButton == null)
            nextButton = FindChildButton("ArticleCardNextButton");
    }

    private RectTransform FindChildRect(string objectName)
    {
        Transform found = FindChild(transform, objectName);
        return found != null ? found as RectTransform : null;
    }

    private Button FindChildButton(string objectName)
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
