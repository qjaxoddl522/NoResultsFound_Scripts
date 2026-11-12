using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Components;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

public class ProgramOfficialController : MonoBehaviour, IProgramBrowserHistoryPage
{
    [Serializable]
    private sealed class BrowserSaveState
    {
        public string PageId;
    }
    [Serializable]
    private class PageRoute
    {
        [SerializeField] private string pageId = "home";
        [SerializeField] private GameObject pagePrefab = null;

        public GameObject PagePrefab => pagePrefab;

        public bool Matches(string targetPageId)
        {
            return NormalizePageId(pageId) == targetPageId;
        }
    }

    [SerializeField] private string homePageId = "home";
    [SerializeField] private SiteFontProfileSO fontProfile;
    [SerializeField] private PageRoute[] pages = Array.Empty<PageRoute>();
    [SerializeField] private Transform pageMountRoot = null;
    [SerializeField] private Button[] homeButtons = null;
    [SerializeField] private float contentBottomPadding = 40f;

    public event Action<float> ContentHeightChanged;
    public event Action PageChanged;
    public event Action BrowserHistoryStateChanged;
    public event Action<RectTransform> BrowserRevealRequested;
    public string BrowserHistoryStateKey => "browser.official";

    public float CurrentDocumentHeight { get; private set; }
    public RectTransform CurrentPageRect => currentPageRect;
    public SiteFontProfileSO FontProfile => fontProfile;

    private GameObject currentPage;
    private RectTransform rootRect;
    private RectTransform pageMountRect;
    private RectTransform currentPageRect;
    private string currentPageId;
    private float currentContentHeight;
    private SiteFontProfileSO runtimeFontProfile;
    private bool runtimeFontBypass;
    private Coroutine localeLayoutRefreshRoutine;
    private LocalizeStringEvent[] currentPageLocalizedStrings =
        Array.Empty<LocalizeStringEvent>();
    private readonly Dictionary<TMP_Text, OriginalFontState> originalFontStates =
        new Dictionary<TMP_Text, OriginalFontState>();

    private void Awake()
    {
        rootRect = transform as RectTransform;

        if (pageMountRoot != null)
            pageMountRect = pageMountRoot as RectTransform;

        RegisterSavedPhotoSourcesFromRoutes();
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
        RecordOfficialPageFirstVisitIfNeeded();
        ApplyResolvedFontProfileToHierarchy(gameObject);
        BindHomeButtons();
        LoadPage(homePageId);
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        if (localeLayoutRefreshRoutine != null)
        {
            StopCoroutine(localeLayoutRefreshRoutine);
            localeLayoutRefreshRoutine = null;
        }

        UnbindHomeButtons();
        ClearPage();
        currentPageId = string.Empty;
    }

    public void NavigateHome()
    {
        NavigateToPage(homePageId);
    }

    public bool NavigateToPage(string pageId)
    {
        return LoadPage(pageId, true);
    }

    public bool GoBack()
    {
        ProgramBrowserController browser = GetComponentInParent<ProgramBrowserController>(true);
        return browser != null && browser.NavigateBack();
    }

    public bool GoForward()
    {
        ProgramBrowserController browser = GetComponentInParent<ProgramBrowserController>(true);
        return browser != null && browser.NavigateForward();
    }

    public bool LoadPage(string pageId, bool notifyBrowserHistory = false)
    {
        string normalizedPageId = NormalizePageId(pageId);
        if (string.IsNullOrEmpty(normalizedPageId) || normalizedPageId == currentPageId)
            return false;

        PageRoute route = FindRoute(normalizedPageId);
        if (route == null || route.PagePrefab == null)
        {
            Debug.LogWarning($"Unknown official page id: {pageId}", this);
            return false;
        }

        currentPageId = normalizedPageId;
        ShowPage(route.PagePrefab);
        PageChanged?.Invoke();
        BrowserRevealRequested?.Invoke(currentPageRect);

        if (notifyBrowserHistory)
            BrowserHistoryStateChanged?.Invoke();

        return true;
    }

    public object CaptureBrowserHistoryState()
    {
        return currentPageId;
    }

    public bool RestoreBrowserHistoryState(object state)
    {
        if (!(state is string pageId))
            return false;

        string normalized = NormalizePageId(pageId);
        return normalized == currentPageId || LoadPage(normalized);
    }

    public string CaptureBrowserHistoryStateJson()
    {
        return JsonUtility.ToJson(new BrowserSaveState { PageId = currentPageId ?? string.Empty });
    }

    public bool RestoreBrowserHistoryStateJson(string json)
    {
        BrowserSaveState state = JsonUtility.FromJson<BrowserSaveState>(json);
        return state != null && RestoreBrowserHistoryState(state.PageId);
    }

    private void ShowPage(GameObject pagePrefab)
    {
        ClearPage();

        if (pagePrefab == null || pageMountRoot == null)
        {
            SetContentHeightAndNotify(0f);
            return;
        }

        currentPage = Instantiate(pagePrefab, pageMountRoot, false);
        ApplyResolvedFontProfileToHierarchy(currentPage);
        SavedPhotoRuntime.RegisterSourcesInHierarchy(currentPage);
        currentPage.SetActive(true);
        BindCurrentPageLocalizationEvents();
        currentPageRect = currentPage.GetComponent<RectTransform>();
        RefreshCurrentPageHeight();
        StartCoroutine(RefreshHeightNextFrame(currentPage));
    }

    public void RefreshCurrentPageHeight()
    {
        SetContentHeightAndNotify(MatchMountHeight(currentPageRect));
    }

    private void ClearPage()
    {
        UnbindCurrentPageLocalizationEvents();

        if (currentPage != null)
        {
            ForgetOriginalFontStates(currentPage);
            currentPage.SetActive(false);
            Destroy(currentPage);
            currentPage = null;
        }

        currentPageRect = null;
        ResetMountHeight();
    }

    public void SetRuntimeFontProfile(SiteFontProfileSO profile)
    {
        runtimeFontProfile = profile;
        runtimeFontBypass = false;
        ApplyResolvedFontProfileToHierarchy(gameObject);
        RefreshFontDrivenLayout();
    }

    public void ClearRuntimeFontProfile()
    {
        runtimeFontProfile = null;
        runtimeFontBypass = false;
        ApplyResolvedFontProfileToHierarchy(gameObject);
        RefreshFontDrivenLayout();
    }

    public void SetRuntimeFontBypass(bool bypass)
    {
        runtimeFontBypass = bypass;
        if (bypass)
            RestoreOriginalFonts();
        else
            ApplyResolvedFontProfileToHierarchy(gameObject);

        RefreshFontDrivenLayout();
    }

    public void ApplySiteFont(TMP_Text text, SiteFontRole role)
    {
        if (text == null)
            return;

        SiteFontProfileSO profile = ResolveFontProfile();
        if (profile == null)
            return;

        CaptureOriginalFontState(text, profile, role);
        if (runtimeFontBypass)
            return;

        ApplyProfileFont(text, profile, role);
    }

    public void GetFontRoleCounts(
        out int regularCount,
        out int boldCount,
        out int accentCount)
    {
        regularCount = 0;
        boldCount = 0;
        accentCount = 0;

        SiteFontProfileSO profile = ResolveFontProfile();
        TMP_Text[] texts = GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text text = texts[i];
            if (text == null)
                continue;

            SiteFontRole role;
            if (originalFontStates.TryGetValue(
                text,
                out OriginalFontState state))
            {
                role = state.Role;
            }
            else
            {
                role = profile != null
                    ? profile.ResolveRole(text)
                    : SiteFontRole.Regular;
            }

            switch (role)
            {
                case SiteFontRole.Bold:
                    boldCount++;
                    break;
                case SiteFontRole.Accent:
                    accentCount++;
                    break;
                default:
                    regularCount++;
                    break;
            }
        }
    }

    private SiteFontProfileSO ResolveFontProfile()
    {
        return runtimeFontProfile != null ? runtimeFontProfile : fontProfile;
    }

    private void ApplyResolvedFontProfileToHierarchy(GameObject root)
    {
        if (root == null)
            return;

        if (runtimeFontBypass)
        {
            RestoreOriginalFonts();
            return;
        }

        SiteFontProfileSO profile = ResolveFontProfile();
        if (profile == null)
        {
            RestoreOriginalFonts();
            return;
        }

        TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text text = texts[i];
            if (text == null)
                continue;

            OriginalFontState state =
                CaptureOriginalFontState(text, profile);
            ApplyProfileFont(text, profile, state.Role);
        }
    }

    private static void ApplyProfileFont(
        TMP_Text text,
        SiteFontProfileSO profile,
        SiteFontRole role)
    {
        if (text == null || profile == null)
            return;

        TMP_FontAsset font = profile.ResolveFont(role);
        if (font == null)
            return;

        Material material = profile.ResetMaterialToFontDefault
            || !LocalizedFontManager.IsFontMaterialCompatible(
                font,
                text.fontSharedMaterial)
            ? font.material
            : text.fontSharedMaterial;
        LocalizedFontManager.SetBaseFont(text, font, material);
    }

    private OriginalFontState CaptureOriginalFontState(
        TMP_Text text,
        SiteFontProfileSO profile,
        SiteFontRole? forcedRole = null)
    {
        if (originalFontStates.TryGetValue(
            text,
            out OriginalFontState existing))
        {
            return existing;
        }

        OriginalFontState state = new OriginalFontState(
            text.font,
            text.fontSharedMaterial,
            forcedRole ?? ResolveStoredFontRole(text, profile));
        originalFontStates.Add(text, state);
        return state;
    }

    private static SiteFontRole ResolveStoredFontRole(
        TMP_Text text,
        SiteFontProfileSO profile)
    {
        SiteFontRoleTag roleTag =
            text != null ? text.GetComponent<SiteFontRoleTag>() : null;
        return roleTag != null
            ? roleTag.Role
            : profile.ResolveRole(text);
    }

    private void RestoreOriginalFonts()
    {
        foreach (KeyValuePair<TMP_Text, OriginalFontState> pair
            in originalFontStates)
        {
            TMP_Text text = pair.Key;
            if (text == null)
                continue;

            LocalizedFontManager.SetBaseFont(
                text,
                pair.Value.Font,
                pair.Value.Material);
        }
    }

    private void ForgetOriginalFontStates(GameObject root)
    {
        if (root == null)
            return;

        TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] != null)
                originalFontStates.Remove(texts[i]);
        }
    }

    private void RefreshFontDrivenLayout()
    {
        Canvas.ForceUpdateCanvases();
        if (currentPageRect != null)
            RefreshCurrentPageHeight();
    }

    private readonly struct OriginalFontState
    {
        public OriginalFontState(
            TMP_FontAsset font,
            Material material,
            SiteFontRole role)
        {
            Font = font;
            Material = material;
            Role = role;
        }

        public TMP_FontAsset Font { get; }
        public Material Material { get; }
        public SiteFontRole Role { get; }
    }

    private IEnumerator RefreshHeightNextFrame(GameObject page)
    {
        yield return null;

        if (page != currentPage)
            yield break;

        Canvas.ForceUpdateCanvases();
        RefreshCurrentPageHeight();
    }

    private void HandleSelectedLocaleChanged(Locale _)
    {
        if (!isActiveAndEnabled)
            return;

        ScheduleLocaleLayoutRefresh();
    }

    private void HandleLocalizedStringUpdated(string _)
    {
        if (!isActiveAndEnabled)
            return;

        ScheduleLocaleLayoutRefresh();
    }

    private void ScheduleLocaleLayoutRefresh()
    {
        if (localeLayoutRefreshRoutine != null)
            StopCoroutine(localeLayoutRefreshRoutine);

        localeLayoutRefreshRoutine = StartCoroutine(RefreshHeightAfterLocaleChanged());
    }

    private IEnumerator RefreshHeightAfterLocaleChanged()
    {
        GameObject page = currentPage;
        yield return null;

        // LocalizeStringEvent, localized font sizing, TMP mesh generation and
        // ContentSizeFitter can settle on different frames. Rebuild for several
        // frames after the last string update so the browser receives the final
        // document height instead of an intermediate one.
        const int layoutPassCount = 4;
        for (int i = 0; i < layoutPassCount; i++)
        {
            if (page == null || page != currentPage)
                break;

            Canvas.ForceUpdateCanvases();
            RefreshCurrentPageHeight();
            yield return null;
        }

        localeLayoutRefreshRoutine = null;
    }

    private float MatchMountHeight(RectTransform pageRect)
    {
        if (pageMountRect == null || pageRect == null)
            return 0f;

        Canvas.ForceUpdateCanvases();
        RebuildPageLayout(pageRect);

        WebArticlePage articlePage = pageRect.GetComponent<WebArticlePage>();
        if (articlePage != null)
            articlePage.RefreshLayoutHeight();

        RebuildPageLayout(pageRect);
        LayoutRebuilder.ForceRebuildLayoutImmediate(pageRect);

        Bounds pageBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(
            pageRect,
            pageRect);
        float descendantsHeight = Mathf.Max(0f, pageRect.rect.yMax - pageBounds.min.y);
        float height = Mathf.Max(
            0f,
            pageRect.rect.height,
            pageRect.sizeDelta.y,
            LayoutUtility.GetPreferredHeight(pageRect),
            descendantsHeight);

        SetRectHeight(pageMountRect, height + contentBottomPadding);
        SetRectHeight(pageRect, height);
        LayoutRebuilder.ForceRebuildLayoutImmediate(pageMountRect);
        return height + contentBottomPadding;
    }

    private static void RebuildPageLayout(RectTransform pageRect)
    {
        if (pageRect == null)
            return;

        TMP_Text[] texts = pageRect.GetComponentsInChildren<TMP_Text>(false);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text text = texts[i];
            if (text == null)
                continue;

            text.SetLayoutDirty();
            text.ForceMeshUpdate(false, true);
        }

        RectTransform[] layoutRects = pageRect.GetComponentsInChildren<RectTransform>(false);
        for (int i = layoutRects.Length - 1; i >= 0; i--)
            LayoutRebuilder.ForceRebuildLayoutImmediate(layoutRects[i]);

        Canvas.ForceUpdateCanvases();
    }

    private void BindCurrentPageLocalizationEvents()
    {
        UnbindCurrentPageLocalizationEvents();
        if (currentPage == null)
            return;

        currentPageLocalizedStrings =
            currentPage.GetComponentsInChildren<LocalizeStringEvent>(true);
        for (int i = 0; i < currentPageLocalizedStrings.Length; i++)
        {
            LocalizeStringEvent localizer = currentPageLocalizedStrings[i];
            if (localizer == null)
                continue;

            localizer.OnUpdateString.RemoveListener(HandleLocalizedStringUpdated);
            localizer.OnUpdateString.AddListener(HandleLocalizedStringUpdated);
        }
    }

    private void UnbindCurrentPageLocalizationEvents()
    {
        for (int i = 0; i < currentPageLocalizedStrings.Length; i++)
        {
            LocalizeStringEvent localizer = currentPageLocalizedStrings[i];
            if (localizer != null)
                localizer.OnUpdateString.RemoveListener(HandleLocalizedStringUpdated);
        }

        currentPageLocalizedStrings = Array.Empty<LocalizeStringEvent>();
    }

    private void ResetMountHeight()
    {
        if (pageMountRect != null)
            SetRectHeight(pageMountRect, 0f);
    }

    private static void SetRectHeight(RectTransform rectTransform, float height)
    {
        if (rectTransform == null)
            return;

        rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
    }

    private void SetContentHeightAndNotify(float height)
    {
        currentContentHeight = Mathf.Max(0f, height);
        CurrentDocumentHeight = CalculateDocumentHeight();
        ContentHeightChanged?.Invoke(CurrentDocumentHeight);
    }

    private float CalculateDocumentHeight()
    {
        if (rootRect == null || pageMountRect == null || currentContentHeight <= 0f)
            return 0f;

        Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(rootRect, pageMountRect);
        return Mathf.Max(currentContentHeight, -bounds.min.y);
    }

    private void BindHomeButtons()
    {
        if (homeButtons == null)
            return;

        for (int i = 0; i < homeButtons.Length; i++)
        {
            Button homeButton = homeButtons[i];
            if (homeButton == null)
                continue;

            homeButton.onClick.RemoveListener(NavigateHome);
            homeButton.onClick.AddListener(NavigateHome);
        }
    }

    private void UnbindHomeButtons()
    {
        if (homeButtons == null)
            return;

        for (int i = 0; i < homeButtons.Length; i++)
        {
            Button homeButton = homeButtons[i];
            if (homeButton == null)
                continue;

            homeButton.onClick.RemoveListener(NavigateHome);
        }
    }

    private PageRoute FindRoute(string pageId)
    {
        for (int i = 0; i < pages.Length; i++)
        {
            PageRoute route = pages[i];
            if (route != null && route.Matches(pageId))
                return route;
        }

        return null;
    }

    private void RegisterSavedPhotoSourcesFromRoutes()
    {
        for (int i = 0; i < pages.Length; i++)
        {
            PageRoute route = pages[i];
            if (route != null && route.PagePrefab != null)
                SavedPhotoRuntime.RegisterSourcesInHierarchy(route.PagePrefab);
        }
    }

    private void RecordOfficialPageFirstVisitIfNeeded()
    {
        if (GameSaveService.IsApplyingSave)
            return;

        float elapsedSeconds = GamePlaytimeRuntime.ElapsedSeconds;
        TruthProgressRuntime.Complete(TruthProgressRuntime.OfficialSiteEnteredProgressId);

        if (!PlayerProgressMetaSaveService.TryRecordOfficialPageFirstVisit(elapsedSeconds))
            return;

        int roundedElapsedSeconds = Mathf.Max(0, Mathf.RoundToInt(elapsedSeconds));
        GameLogEventBus.Publish(new OfficialPageFirstVisitLog(roundedElapsedSeconds));

        Debug.Log(
            $"{nameof(ProgramOfficialController)} recorded first Official page visit at " +
            $"{PlayerProgressMetaSaveService.Data.officialPageFirstVisitPlaytimeSeconds:0.##} playtime seconds.",
            this);
    }

    private static string NormalizePageId(string pageId)
    {
        return string.IsNullOrWhiteSpace(pageId) ? string.Empty : pageId.Trim().ToLowerInvariant();
    }
}
