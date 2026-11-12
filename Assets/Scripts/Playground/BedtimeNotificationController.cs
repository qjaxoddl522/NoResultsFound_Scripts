using System.Collections;
using TMPro;
using UnityEngine;

public sealed class BedtimeNotificationController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private RoomDayTimeController timeController;

    [Header("UI")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private CanvasGroup panelCanvasGroup;
    [SerializeField] private TextMeshProUGUI messageLabel;
    [SerializeField] private string bedtimeMessage = "\uC774\uC81C \uC790\uC57C\uACA0\uAD70";
    [SerializeField] private bool hideOnAwake = true;

    [Header("Timing")]
    [Tooltip("0 means keep the message visible until the next day or manual hide.")]
    [SerializeField] private float displayDuration = 4f;
    [SerializeField] private bool useUnscaledTime;

    private Coroutine displayRoutine;
    private bool warnedMissingUi;

    private void Awake()
    {
        ResolveReferences();

        if (hideOnAwake)
        {
            HideImmediate();
        }
    }

    private void OnEnable()
    {
        ResolveReferences();
        Subscribe();
    }

    private void OnDisable()
    {
        Unsubscribe();

        if (displayRoutine != null)
        {
            StopCoroutine(displayRoutine);
            displayRoutine = null;
        }
    }

    public void Show()
    {
        if (displayRoutine != null)
        {
            StopCoroutine(displayRoutine);
            displayRoutine = null;
        }

        displayRoutine = StartCoroutine(DisplayRoutine());
    }

    public void Hide()
    {
        if (displayRoutine != null)
        {
            StopCoroutine(displayRoutine);
            displayRoutine = null;
        }

        HideImmediate();
    }

    private IEnumerator DisplayRoutine()
    {
        ShowImmediate();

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

            HideImmediate();
        }

        displayRoutine = null;
    }

    private void HandleNewDayStarted(RoomDayTimeController controller)
    {
        Hide();
    }

    private void ShowImmediate()
    {
        ResolveReferences();

        if (panelRoot == null && panelCanvasGroup == null && messageLabel == null)
        {
            WarnMissingUi();
            return;
        }

        if (messageLabel != null)
        {
            messageLabel.text = bedtimeMessage;
            messageLabel.enabled = true;
        }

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

    private void HideImmediate()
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
        else if (messageLabel != null)
        {
            messageLabel.enabled = false;
        }
    }

    private void ResolveReferences()
    {
        if (timeController == null)
        {
            timeController = FindFirstObjectByType<RoomDayTimeController>();
        }

        if (panelCanvasGroup == null && panelRoot != null)
        {
            panelCanvasGroup = panelRoot.GetComponent<CanvasGroup>();
        }

        if (messageLabel == null && panelRoot != null)
        {
            messageLabel = panelRoot.GetComponentInChildren<TextMeshProUGUI>(true);
        }
    }

    private void Subscribe()
    {
        if (timeController == null)
        {
            return;
        }

        timeController.NewDayStarted -= HandleNewDayStarted;
        timeController.NewDayStarted += HandleNewDayStarted;
    }

    private void Unsubscribe()
    {
        if (timeController == null)
        {
            return;
        }

        timeController.NewDayStarted -= HandleNewDayStarted;
    }

    private void WarnMissingUi()
    {
        if (warnedMissingUi)
        {
            return;
        }

        warnedMissingUi = true;
        Debug.LogWarning($"{nameof(BedtimeNotificationController)} has no notification UI assigned.", this);
    }

    private void OnValidate()
    {
        displayDuration = Mathf.Max(0f, displayDuration);
    }
}
