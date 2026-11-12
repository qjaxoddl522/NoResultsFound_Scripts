using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class WebsiteVisitDelayedActionTrigger : MonoBehaviour
{
    [SerializeField] private string targetSiteAddress;
    [SerializeField] private string actionId = "ending_temp";
    [SerializeField, Min(0f)] private float delaySeconds = 5f;
    [SerializeField] private bool triggerOnce = true;
    [SerializeField] private bool triggerIfAlreadyVisitedOnEnable;
    [SerializeField] private bool raiseEndingSignalBus = true;
    [SerializeField] private bool executeChatActionRouters = true;
    [SerializeField] private bool fallbackShowTempEndDirectly = true;
    [SerializeField] private GameObject tempEndObject;
    [SerializeField] private string desktopRootName = "OSDesktop";
    [SerializeField] private string tempEndObjectName = "TempEnd";

    private Coroutine pendingAction;
    private bool hasTriggered;
    private readonly List<ProgramBrowserController> subscribedBrowsers = new List<ProgramBrowserController>();

    private void OnEnable()
    {
        WebsiteSessionState.Changed += HandleWebsiteStateChanged;
        RefreshBrowserSubscriptions();

        if (triggerIfAlreadyVisitedOnEnable && IsTargetVisited())
            QueueAction();
    }

    private void OnDisable()
    {
        WebsiteSessionState.Changed -= HandleWebsiteStateChanged;
        UnsubscribeBrowsers();

        if (pendingAction != null)
        {
            StopCoroutine(pendingAction);
            pendingAction = null;
        }
    }

    private void Update()
    {
        RefreshBrowserSubscriptions();
    }

    private void HandleWebsiteStateChanged(string siteKey, string stateKey)
    {
        if (!string.Equals(stateKey, WebsiteSessionState.VisitedKey, System.StringComparison.Ordinal))
            return;

        if (!MatchesTargetSite(siteKey))
            return;

        QueueAction();
    }

    private void HandleBrowserSiteVisited(ProgramBrowserSiteData site, string address)
    {
        bool addressMatches = MatchesTargetSite(address);
        bool siteMatches = MatchesTargetSite(site != null ? site.Address : string.Empty);

        if (addressMatches || siteMatches)
            QueueAction();
    }

    private void HandleBrowserCurrentSiteChanged(ProgramBrowserSiteData site)
    {
        bool matches = MatchesTargetSite(site != null ? site.Address : string.Empty);

        if (matches)
            QueueAction();
    }

    private void QueueAction()
    {
        if (triggerOnce && hasTriggered)
            return;

        if (pendingAction != null)
            return;

        pendingAction = StartCoroutine(PlayDelayedAction());
    }

    private IEnumerator PlayDelayedAction()
    {
        if (delaySeconds > 0f)
            yield return new WaitForSeconds(delaySeconds);

        pendingAction = null;
        hasTriggered = true;
        ExecuteAction();
    }

    private void ExecuteAction()
    {
        string normalizedActionId = actionId != null ? actionId.Trim() : string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedActionId))
            return;

        if (raiseEndingSignalBus)
            EndingSignalBus.Raise(normalizedActionId);

        bool routed = executeChatActionRouters
            && ChatEndActionRouter.ExecuteActionOnAvailableRouters(normalizedActionId);

        if (!routed && fallbackShowTempEndDirectly && IsTempEndingAction(normalizedActionId))
            ShowTempEndDirectly();
    }

    private bool IsTargetVisited()
    {
        string normalizedTarget = NormalizeSite(targetSiteAddress);
        return !string.IsNullOrEmpty(normalizedTarget)
            && WebsiteSessionState.HasVisited(normalizedTarget);
    }

    private bool MatchesTargetSite(string siteKey)
    {
        string normalizedTarget = NormalizeSite(targetSiteAddress);
        string normalizedSite = NormalizeSite(siteKey);
        return !string.IsNullOrEmpty(normalizedTarget)
            && string.Equals(normalizedTarget, normalizedSite, System.StringComparison.Ordinal);
    }

    private void RefreshBrowserSubscriptions()
    {
#if UNITY_2023_1_OR_NEWER
        ProgramBrowserController[] browsers = FindObjectsByType<ProgramBrowserController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
        ProgramBrowserController[] browsers = FindObjectsOfType<ProgramBrowserController>(true);
#endif

        for (int i = 0; i < browsers.Length; i++)
            SubscribeBrowser(browsers[i]);
    }

    private void SubscribeBrowser(ProgramBrowserController browser)
    {
        if (browser == null || subscribedBrowsers.Contains(browser))
            return;

        browser.SiteVisited -= HandleBrowserSiteVisited;
        browser.SiteVisited += HandleBrowserSiteVisited;
        browser.CurrentSiteChanged -= HandleBrowserCurrentSiteChanged;
        browser.CurrentSiteChanged += HandleBrowserCurrentSiteChanged;
        subscribedBrowsers.Add(browser);

        if (MatchesTargetSite(browser.CurrentSite != null ? browser.CurrentSite.Address : string.Empty))
            QueueAction();
    }

    private void UnsubscribeBrowsers()
    {
        for (int i = 0; i < subscribedBrowsers.Count; i++)
        {
            ProgramBrowserController browser = subscribedBrowsers[i];
            if (browser == null)
                continue;

            browser.SiteVisited -= HandleBrowserSiteVisited;
            browser.CurrentSiteChanged -= HandleBrowserCurrentSiteChanged;
        }

        subscribedBrowsers.Clear();
    }

    private static string NormalizeSite(string siteAddress)
    {
        return string.IsNullOrWhiteSpace(siteAddress)
            ? string.Empty
            : WebsiteSessionState.NormalizeSiteKey(siteAddress);
    }

    private static bool IsTempEndingAction(string normalizedActionId)
    {
        return string.Equals(normalizedActionId, "ending_temp", System.StringComparison.Ordinal);
    }

    private void ShowTempEndDirectly()
    {
        GameObject target = ResolveTempEndObject();
        if (target != null)
        {
            target.SetActive(true);
            return;
        }

#if UNITY_2023_1_OR_NEWER
        ChatScenarioView chatView = FindFirstObjectByType<ChatScenarioView>(FindObjectsInactive.Include);
#else
        ChatScenarioView chatView = FindObjectOfType<ChatScenarioView>(true);
#endif

        if (chatView != null)
            chatView.ShowTempEndFromAction();
    }

    private GameObject ResolveTempEndObject()
    {
        if (tempEndObject != null)
            return tempEndObject;

        Transform desktopRoot = FindTransformByNameInScene(desktopRootName);
        Transform tempEnd = desktopRoot != null
            ? FindChildByName(desktopRoot, tempEndObjectName)
            : FindTransformByNameInScene(tempEndObjectName);

        if (tempEnd == null)
            return null;

        tempEndObject = tempEnd.gameObject;
        return tempEndObject;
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

    private static Transform FindTransformByNameInScene(string targetName)
    {
        if (string.IsNullOrWhiteSpace(targetName))
            return null;

#if UNITY_2023_1_OR_NEWER
        Transform[] transforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
        Transform[] transforms = FindObjectsOfType<Transform>(true);
#endif

        for (int i = 0; i < transforms.Length; i++)
        {
            Transform candidate = transforms[i];

            if (candidate == null || candidate.hideFlags != HideFlags.None || !candidate.gameObject.scene.IsValid())
                continue;

            if (candidate.name == targetName)
                return candidate;
        }

        return null;
    }

}
