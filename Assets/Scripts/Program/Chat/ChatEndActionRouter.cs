using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public sealed class ChatEndActionRouter : MonoBehaviour
{
    private const string DefaultExplosionEndingActionId = "ending_00_explosion";
    private const string DefaultShowTempEndActionId = "ending_temp";
    private const string RequestDeliveryUsbActionId = "chat.request_delivery_usb";

    [SerializeField] private ChatScenarioSession chatSession;
    [SerializeField] private bool includeChildSessions = true;

    [Header("Built-in Actions")]
    [Tooltip("폭발 엔딩 신호와 컴퓨터 포커스 해제를 연결할 Action ID입니다.")]
    [SerializeField] private string explosionEndingActionId = DefaultExplosionEndingActionId;
    [Tooltip("폭발 엔딩의 초기 화면 흔들림 후 컴퓨터 포커스 해제를 시작하기까지의 시간(초)입니다.")]
    [Min(0f)]
    [SerializeField] private float explosionExitDelay = 0.35f;
    [Tooltip("OSDesktop의 TempEnd 화면을 표시할 Action ID입니다.")]
    [SerializeField] private string showTempEndActionId = DefaultShowTempEndActionId;
    [SerializeField] private MonitorOSInteractionController monitorOS;
    [SerializeField] private ChatScenarioView chatView;

    [Header("Custom Actions")]
    [SerializeField] private ChatEndActionRoute[] routes = Array.Empty<ChatEndActionRoute>();

    private readonly List<ChatScenarioSession> subscribedSessions = new List<ChatScenarioSession>();
    private Coroutine explosionExitRoutine;

    private void Awake()
    {
        ResolveSession();
    }

    private void OnEnable()
    {
        RefreshSubscriptions();
    }

    private void OnDisable()
    {
        if (explosionExitRoutine != null)
        {
            StopCoroutine(explosionExitRoutine);
            explosionExitRoutine = null;
        }

        UnsubscribeAll();
    }

    private void Update()
    {
        if (includeChildSessions)
            RefreshSubscriptions();
    }

    private void HandleEndNodeReached(ChatEndNode endNode)
    {
        if (endNode == null || string.IsNullOrWhiteSpace(endNode.ActionId))
            return;

        ExecuteAction(endNode.ActionId);
    }

    public bool ExecuteAction(string actionId)
    {
        if (string.IsNullOrWhiteSpace(actionId))
            return false;

        string normalizedActionId = actionId.Trim();
        bool executed = ExecuteBuiltInAction(normalizedActionId);

        if (routes == null)
            return executed;

        for (int i = 0; i < routes.Length; i++)
        {
            ChatEndActionRoute route = routes[i];

            if (route != null && route.Matches(normalizedActionId))
            {
                route.Invoke();
                executed = true;
            }
        }

        return executed;
    }

    public static bool ExecuteActionOnAvailableRouters(string actionId)
    {
        bool executed = false;

#if UNITY_2023_1_OR_NEWER
        ChatEndActionRouter[] routers = FindObjectsByType<ChatEndActionRouter>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
        ChatEndActionRouter[] routers = FindObjectsOfType<ChatEndActionRouter>(true);
#endif

        for (int i = 0; i < routers.Length; i++)
        {
            ChatEndActionRouter router = routers[i];
            if (router != null && router.ExecuteAction(actionId))
                executed = true;
        }

        return executed;
    }

    private bool ExecuteBuiltInAction(string actionId)
    {
        bool executed = false;

        if (TruthProgressRuntime.HasRule(actionId))
        {
            TruthProgressRuntime.Complete(actionId);
            executed = true;
        }

        if (MatchesActionId(RequestDeliveryUsbActionId, actionId))
        {
            RecordRequestDeliveryUsbIfNeeded();
            executed = true;
        }

        if (MatchesActionId(explosionEndingActionId, actionId))
        {
            if (explosionExitRoutine != null)
                StopCoroutine(explosionExitRoutine);

            explosionExitRoutine = StartCoroutine(ExitOSAfterExplosionShake());
            executed = true;
        }

        if (MatchesActionId(showTempEndActionId, actionId))
        {
            ChatScenarioView resolvedChatView = ResolveChatView();
            if (resolvedChatView != null)
            {
                resolvedChatView.ShowTempEndFromAction();
                executed = true;
            }
            else
            {
                Debug.LogWarning($"ChatEndActionRouter could not find ChatScenarioView for action '{actionId}'.", this);
            }
        }

        return executed;
    }

    private void RecordRequestDeliveryUsbIfNeeded()
    {
        if (GameSaveService.IsApplyingSave)
            return;

        float elapsedSeconds = GamePlaytimeRuntime.ElapsedSeconds;
        if (!PlayerProgressMetaSaveService.TryRecordChatRequestDeliveryUsb(elapsedSeconds))
            return;

        int roundedElapsedSeconds = Mathf.Max(0, Mathf.RoundToInt(elapsedSeconds));
        GameLogEventBus.Publish(new ChatRequestDeliveryUsbLog(roundedElapsedSeconds));

        Debug.Log(
            $"{nameof(ChatEndActionRouter)} recorded chat.request_delivery_usb at " +
            $"{PlayerProgressMetaSaveService.ChatRequestDeliveryUsbPlaytimeSeconds:0.##} playtime seconds.",
            this);
    }

    private IEnumerator ExitOSAfterExplosionShake()
    {
        if (explosionExitDelay > 0f)
            yield return new WaitForSeconds(explosionExitDelay);

        ResolveMonitorOS()?.ExitOSAndLock();
        explosionExitRoutine = null;
    }

    private MonitorOSInteractionController ResolveMonitorOS()
    {
        if (monitorOS == null)
        {
            monitorOS = FindFirstObjectByType<MonitorOSInteractionController>(FindObjectsInactive.Include);
        }

        return monitorOS;
    }

    private ChatScenarioView ResolveChatView()
    {
        if (chatView == null)
            chatView = GetComponent<ChatScenarioView>();

        if (chatView == null)
            chatView = GetComponentInChildren<ChatScenarioView>(true);

        if (chatView == null)
            chatView = FindFirstObjectByType<ChatScenarioView>(FindObjectsInactive.Include);

        return chatView;
    }

    private static bool MatchesActionId(string registeredActionId, string actionId)
    {
        return !string.IsNullOrWhiteSpace(registeredActionId)
            && string.Equals(registeredActionId.Trim(), actionId, StringComparison.Ordinal);
    }

    private void ResolveSession()
    {
        if (chatSession == null)
            chatSession = GetComponent<ChatScenarioSession>();

        if (chatSession == null)
            chatSession = GetComponentInParent<ChatScenarioSession>();
    }

    private void RefreshSubscriptions()
    {
        ResolveSession();
        Subscribe(chatSession);

        if (!includeChildSessions)
            return;

        ChatScenarioSession[] childSessions = GetComponentsInChildren<ChatScenarioSession>(true);

        for (int i = 0; i < childSessions.Length; i++)
            Subscribe(childSessions[i]);
    }

    private void Subscribe(ChatScenarioSession session)
    {
        if (session == null || subscribedSessions.Contains(session))
            return;

        session.EndNodeReached -= HandleEndNodeReached;
        session.EndNodeReached += HandleEndNodeReached;
        subscribedSessions.Add(session);
    }

    private void UnsubscribeAll()
    {
        for (int i = 0; i < subscribedSessions.Count; i++)
        {
            ChatScenarioSession session = subscribedSessions[i];

            if (session != null)
                session.EndNodeReached -= HandleEndNodeReached;
        }

        subscribedSessions.Clear();
    }
}

[Serializable]
public sealed class ChatEndActionRoute
{
    [SerializeField] private string actionId;
    [SerializeField] private UnityEvent action = new UnityEvent();

    public bool Matches(string targetActionId)
    {
        return !string.IsNullOrWhiteSpace(actionId)
            && string.Equals(actionId.Trim(), targetActionId?.Trim(), StringComparison.Ordinal);
    }

    public void Invoke()
    {
        action.Invoke();
    }
}
