using System.Collections;
using UnityEngine;

public sealed class FirstDayControlsHintController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private RoomDayTimeController timeController;
    [SerializeField] private RoomSleepController sleepController;

    [Header("Panel")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private CanvasGroup panelCanvasGroup;
    [SerializeField] private bool hidePanelOnAwake = true;

    [Header("Timing")]
    [SerializeField] private float displayDuration = 10f;
    [SerializeField] private bool useUnscaledTime;

    private Coroutine displayRoutine;
    private bool hasShown;
    private bool warnedMissingPanel;

    private bool IsFirstDay => timeController == null || timeController.CurrentDay <= 1;

    private void Awake()
    {
        ResolveReferences();

        if (hidePanelOnAwake)
        {
            HidePanelImmediate();
        }
    }

    private void OnEnable()
    {
        ResolveReferences();
        SubscribeToSleepController();
    }

    private void Start()
    {
        ResolveReferences();

        if (PlaygroundStartupRequest.IsWakeIntroRequested
            || PlaygroundStartupRequest.IsLoadSleepRequested
            || PlaygroundStartupRequest.IsComputerIntroRequested
            || PlaygroundComputerIntroController.IsIntroActive)
            return;

        if (sleepController != null && sleepController.IsBusy)
            return;

        TryShow();
    }

    private void OnDisable()
    {
        if (sleepController != null)
        {
            sleepController.WakeCompleted -= HandleWakeCompleted;
        }

        if (displayRoutine != null)
        {
            StopCoroutine(displayRoutine);
            displayRoutine = null;
        }
    }

    public void ShowNow()
    {
        TryShow();
    }

    public void HideNow()
    {
        if (displayRoutine != null)
        {
            StopCoroutine(displayRoutine);
            displayRoutine = null;
        }

        HidePanelImmediate();
    }

    private void HandleWakeCompleted(RoomSleepController controller)
    {
        TryShow();
    }

    private void TryShow()
    {
        ResolveReferences();

        if (hasShown || !IsFirstDay)
        {
            return;
        }

        if (panelRoot == null && panelCanvasGroup == null)
        {
            WarnMissingPanel();
            return;
        }

        hasShown = true;

        if (displayRoutine != null)
        {
            StopCoroutine(displayRoutine);
        }

        displayRoutine = StartCoroutine(DisplayRoutine());
    }

    private IEnumerator DisplayRoutine()
    {
        ShowPanelImmediate();

        float duration = Mathf.Max(0f, displayDuration);
        if (duration > 0f)
        {
            if (useUnscaledTime)
            {
                yield return new WaitForSecondsRealtime(duration);
            }
            else
            {
                yield return new WaitForSeconds(duration);
            }
        }

        HidePanelImmediate();
        displayRoutine = null;
    }

    private void ShowPanelImmediate()
    {
        if (panelRoot != null && !panelRoot.activeSelf)
        {
            panelRoot.SetActive(true);
        }

        if (panelCanvasGroup != null)
        {
            panelCanvasGroup.alpha = 1f;
            panelCanvasGroup.interactable = false;
            panelCanvasGroup.blocksRaycasts = false;
        }
    }

    private void HidePanelImmediate()
    {
        if (panelCanvasGroup != null)
        {
            panelCanvasGroup.alpha = 0f;
            panelCanvasGroup.interactable = false;
            panelCanvasGroup.blocksRaycasts = false;
        }
        else if (panelRoot != null && panelRoot != gameObject && panelRoot.activeSelf)
        {
            panelRoot.SetActive(false);
        }
    }

    private void ResolveReferences()
    {
        if (timeController == null)
        {
            timeController = FindFirstObjectByType<RoomDayTimeController>();
        }

        if (sleepController == null)
        {
            sleepController = FindFirstObjectByType<RoomSleepController>();
        }

        if (panelCanvasGroup == null && panelRoot != null)
        {
            panelCanvasGroup = panelRoot.GetComponent<CanvasGroup>();
        }
    }

    private void SubscribeToSleepController()
    {
        if (sleepController == null)
        {
            return;
        }

        sleepController.WakeCompleted -= HandleWakeCompleted;
        sleepController.WakeCompleted += HandleWakeCompleted;
    }

    private void WarnMissingPanel()
    {
        if (warnedMissingPanel)
        {
            return;
        }

        warnedMissingPanel = true;
        Debug.LogWarning($"{nameof(FirstDayControlsHintController)} has no panel assigned.", this);
    }

    private void OnValidate()
    {
        displayDuration = Mathf.Max(0f, displayDuration);
    }
}
