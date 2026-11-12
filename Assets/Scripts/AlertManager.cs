using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Cysharp.Threading.Tasks.Triggers;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class AlertManager : MonoBehaviour
{
    private sealed class AlertEntry
    {
        public RectTransform Slot;
        public AlertItem Item;
        public float Height;
        public int MoveVersion;
    }

    [SerializeField] private AlertItem alertItemPrefab;
    [SerializeField] private OSProgramManager programManager;
    [SerializeField] private Sprite defaultIcon;
    [SerializeField] private RectTransform alertRoot;
    [SerializeField] private float defaultVisibleSeconds = 3f;
    [SerializeField] private float enterDuration = 0.12f;
    [SerializeField] private float repositionDuration = 0.08f;
    [SerializeField] private Vector2 bottomRightOffset = new Vector2(36f, 36f);
    [SerializeField] private float itemSpacing = 12f;
    [SerializeField] private int maxVisibleAlerts = 4;
    [SerializeField] private bool useOverrideSorting = true;
    [SerializeField] private int sortingOrder = 10000;
    private readonly List<AlertEntry> activeAlerts = new List<AlertEntry>();
    private Canvas sortingCanvas;
    private GraphicRaycaster graphicRaycaster;
    private CancellationToken moveLifetime;

    public static AlertManager Instance { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("Multiple AlertManager instances exist. The latest instance will be used.", this);
        }

        Instance = this;
        CacheReferences();
        EnsureSortingOrder();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public AlertItem ShowAlert(string content)
    {
        return ShowAlert(defaultIcon, content, defaultVisibleSeconds);
    }

    public AlertItem ShowAlertWithDefaultIcon(string content)
    {
        return ShowAlert(defaultIcon, content, defaultVisibleSeconds);
    }

    public AlertItem ShowAlert(Sprite icon, string content)
    {
        return ShowAlert(icon, content, defaultVisibleSeconds);
    }

    public AlertItem ShowAlert(Sprite icon, string content, Action onClicked)
    {
        return ShowAlert(icon, content, defaultVisibleSeconds, onClicked);
    }

    public AlertItem ShowAlert(Sprite icon, string content, float visibleSeconds)
    {
        return ShowAlert(icon, content, visibleSeconds, (OSProgramDefinition)null);
    }

    public AlertItem ShowAlert(Sprite icon, string content, float visibleSeconds, Action onClicked)
    {
        return ShowAlertInternal(icon, content, visibleSeconds, onClicked);
    }

    public AlertItem ShowProgramAlert(OSProgramDefinition program, Sprite icon, string content)
    {
        return ShowAlert(icon, content, defaultVisibleSeconds, program);
    }

    public AlertItem ShowProgramAlert(OSProgramDefinition program, Sprite icon, string content, float visibleSeconds)
    {
        return ShowAlert(icon, content, visibleSeconds, program);
    }

    public AlertItem ShowAlert(Sprite icon, string content, float visibleSeconds, OSProgramDefinition launchProgram)
    {
        return ShowAlertInternal(
            icon,
            content,
            visibleSeconds,
            launchProgram != null ? () => OpenProgramFromAlert(launchProgram) : null);
    }

    private AlertItem ShowAlertInternal(Sprite icon, string content, float visibleSeconds, Action onClicked)
    {
        CacheReferences();
        EnsureSortingOrder();

        if (alertItemPrefab == null || alertRoot == null)
        {
            Debug.LogWarning("AlertManager needs an AlertItem prefab and an alert root.", this);
            return null;
        }

        AlertEntry entry = CreateAlertEntry(icon, content, onClicked);
        activeAlerts.Insert(0, entry);
        TrimOverflow();
        RepositionAlerts(true, entry);

        entry.Item.Play(visibleSeconds, enterDuration, HandleAlertCompleted);
        return entry.Item;
    }

    public static AlertItem ShowGlobalAlert(Sprite icon, string content)
    {
        if (Instance == null)
        {
            Debug.LogWarning("No AlertManager instance is active.");
            return null;
        }

        return Instance.ShowAlert(icon, content);
    }

    public static AlertItem ShowGlobalProgramAlert(OSProgramDefinition program, Sprite icon, string content)
    {
        if (Instance == null)
        {
            Debug.LogWarning("No AlertManager instance is active.");
            return null;
        }

        return Instance.ShowProgramAlert(program, icon, content);
    }

    public static AlertItem ShowGlobalAlert(string content)
    {
        if (Instance == null)
        {
            Debug.LogWarning("No AlertManager instance is active.");
            return null;
        }

        return Instance.ShowAlert(content);
    }

    private AlertEntry CreateAlertEntry(Sprite icon, string content, Action onClicked)
    {
        Vector2 size = GetPrefabSize();
        RectTransform slot = CreateMaskSlot(size);
        slot.SetAsLastSibling();

        AlertItem item = Instantiate(alertItemPrefab, slot, false);

        RectTransform itemRect = item.RectTransform;
        itemRect.anchorMin = Vector2.zero;
        itemRect.anchorMax = Vector2.one;
        itemRect.pivot = new Vector2(0.5f, 0.5f);
        itemRect.offsetMin = Vector2.zero;
        itemRect.offsetMax = Vector2.zero;
        itemRect.anchoredPosition = Vector2.zero;
        itemRect.localScale = Vector3.one;

        item.Configure(
            icon != null ? icon : defaultIcon,
            content,
            onClicked);

        return new AlertEntry
        {
            Slot = slot,
            Item = item,
            Height = size.y
        };
    }

    private RectTransform CreateMaskSlot(Vector2 size)
    {
        GameObject slotObject = new GameObject("AlertSlot", typeof(RectTransform), typeof(RectMask2D));
        slotObject.transform.SetParent(alertRoot, false);

        RectTransform slot = slotObject.GetComponent<RectTransform>();
        slot.anchorMin = new Vector2(1f, 0f);
        slot.anchorMax = new Vector2(1f, 0f);
        slot.pivot = new Vector2(1f, 0f);
        slot.sizeDelta = size;

        return slot;
    }

    private void TrimOverflow()
    {
        if (maxVisibleAlerts <= 0)
            return;

        while (activeAlerts.Count > maxVisibleAlerts)
            DestroyEntry(activeAlerts[activeAlerts.Count - 1]);
    }

    private void RepositionAlerts(bool animate)
    {
        RepositionAlerts(animate, null);
    }

    private void RepositionAlerts(bool animate, AlertEntry instantEntry)
    {
        float y = bottomRightOffset.y;

        for (int i = 0; i < activeAlerts.Count; i++)
        {
            AlertEntry entry = activeAlerts[i];
            Vector2 target = new Vector2(-bottomRightOffset.x, y);

            if (entry == instantEntry)
                entry.Slot.anchoredPosition = target;
            else if (animate && entry.Slot.gameObject.activeInHierarchy)
                MoveSlot(entry, target);
            else
                entry.Slot.anchoredPosition = target;

            y += entry.Height + itemSpacing;
        }
    }

    private void MoveSlot(AlertEntry entry, Vector2 target)
    {
        entry.MoveVersion++;
        if (!gameObject.activeInHierarchy)
            return;

        // 자리 이동은 관리자 컴포넌트만 꺼져도 계속하며, GameObject의 활성 수명 토큰을 공유한다.
        if (!moveLifetime.CanBeCanceled || moveLifetime.IsCancellationRequested)
            moveLifetime = gameObject.GetAsyncDisableTrigger()
                .OnDisableAsync().ToCancellationToken(destroyCancellationToken);

        MoveSlotAsync(entry, target, entry.MoveVersion, moveLifetime).Forget();
    }

    private async UniTask MoveSlotAsync(AlertEntry entry, Vector2 target, int version, CancellationToken cancellationToken)
    {
        Vector2 start = entry.Slot.anchoredPosition;
        const int stepCount = 2;
        float stepDelay = Mathf.Max(0f, repositionDuration) / stepCount;
        for (int step = 1; step <= stepCount; step++)
        {
            entry.Slot.anchoredPosition = Vector2.LerpUnclamped(
                start,
                target,
                step / (float)stepCount);

            if (step < stepCount && stepDelay > 0f)
            {
                await UniTask.WaitUntil((Entry: entry, Version: version, Token: cancellationToken,
                        End: Time.realtimeSinceStartupAsDouble + stepDelay),
                    static state => state.Token.IsCancellationRequested || state.Entry.Slot == null
                        || state.Version != state.Entry.MoveVersion || Time.realtimeSinceStartupAsDouble >= state.End,
                    PlayerLoopTiming.LastUpdate);
                if (cancellationToken.IsCancellationRequested || entry.Slot == null || version != entry.MoveVersion)
                    return;
            }
        }

        entry.Slot.anchoredPosition = target;
    }

    private void HandleAlertCompleted(AlertItem item)
    {
        AlertEntry entry = activeAlerts.Find(candidate => candidate.Item == item);

        if (entry == null)
            return;

        DestroyEntry(entry);
        RepositionAlerts(true);
    }

    private void DestroyEntry(AlertEntry entry)
    {
        activeAlerts.Remove(entry);

        entry.MoveVersion++;

        DestroyEntrySlot(entry);
    }

    private void DestroyEntrySlot(AlertEntry entry)
    {
        if (entry != null && entry.Slot != null)
        {
            entry.Slot.gameObject.SetActive(false);
            Destroy(entry.Slot.gameObject);
        }
    }

    private Vector2 GetPrefabSize()
    {
        RectTransform prefabRect = alertItemPrefab != null ? alertItemPrefab.GetComponent<RectTransform>() : null;

        if (prefabRect == null)
            return new Vector2(400f, 130f);

        Vector2 size = prefabRect.sizeDelta;
        if (size.x <= 0f)
            size.x = 400f;

        if (size.y <= 0f)
            size.y = 130f;

        return size;
    }

    private void CacheReferences()
    {
        if (alertRoot == null)
            alertRoot = GetComponent<RectTransform>();

        if (programManager == null)
            programManager = FindFirstObjectByType<OSProgramManager>();
    }

    private void OpenProgramFromAlert(OSProgramDefinition program)
    {
        if (program == null)
            return;

        CacheReferences();

        if (programManager == null)
        {
            Debug.LogWarning("AlertManager could not find OSProgramManager for alert click.", this);
            return;
        }

        programManager.OpenProgram(program);
    }

    private void EnsureSortingOrder()
    {
        if (!useOverrideSorting)
            return;

        if (sortingCanvas == null)
            sortingCanvas = GetComponent<Canvas>();

        if (sortingCanvas == null)
            sortingCanvas = gameObject.AddComponent<Canvas>();

        sortingCanvas.overrideSorting = true;
        sortingCanvas.sortingOrder = sortingOrder;
        EnsureGraphicRaycaster();
    }

    private void EnsureGraphicRaycaster()
    {
        if (graphicRaycaster == null)
            graphicRaycaster = GetComponent<GraphicRaycaster>();

        if (graphicRaycaster == null)
            graphicRaycaster = gameObject.AddComponent<GraphicRaycaster>();

        graphicRaycaster.enabled = true;
    }
}
