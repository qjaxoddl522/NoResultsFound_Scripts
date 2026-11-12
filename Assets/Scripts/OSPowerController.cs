using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class OSPowerController : MonoBehaviour
{
    [SerializeField] private Button logoffButton;
    [SerializeField] private Image powerOffOverlay;
    [SerializeField, Min(0f)] private float powerOffFadeDuration = 0.6f;
    [SerializeField] private bool saveOnShutdown;

    private bool poweredOff;
    private Coroutine powerFadeRoutine;

    public static OSPowerController Instance { get; private set; }
    public bool IsPoweredOff => poweredOff;

    public static event System.Action<OSPowerController> AnyPowerOffStarted;
    public static event System.Action<OSPowerController> AnyPowerOffFinished;
    public static event System.Action<OSPowerController> AnyPowerOnStarted;
    public static event System.Action<OSPowerController> AnyPowerOnFinished;

    public event System.Action PowerOffStarted;
    public event System.Action PowerOffFinished;
    public event System.Action PowerOnStarted;
    public event System.Action PowerOnFinished;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else if (Instance != this)
            Debug.LogWarning("Multiple OSPowerController instances exist. GameSaveService will use the first one.", this);

        BindButton();
        ApplyPoweredOffVisual();
    }

    private void OnEnable()
    {
        BindButton();
        ApplyPoweredOffVisual();
    }

    private void OnDisable()
    {
        if (logoffButton != null)
            logoffButton.onClick.RemoveListener(ShutdownAndSave);

        StopPowerFade();

        if (Instance == this)
            Instance = null;
    }

    public void ShutdownAndSave()
    {
        Shutdown(false);
    }

    public void PowerOn()
    {
        if (!poweredOff)
            return;

        StopPowerFade();
        NotifyPowerOnStarted();
        poweredOff = false;
        SetOverlayAlpha(0f, false);
        NotifyPowerOnFinished();
    }

    public System.Collections.IEnumerator PowerOnRoutine()
    {
        if (!poweredOff)
            yield break;

        StopPowerFade();
        NotifyPowerOnStarted();

        if (powerOffOverlay == null || !isActiveAndEnabled || powerOffFadeDuration <= 0f)
        {
            poweredOff = false;
            SetOverlayAlpha(0f, false);
            NotifyPowerOnFinished();
            yield break;
        }

        powerOffOverlay.gameObject.SetActive(true);
        powerOffOverlay.raycastTarget = true;
        powerOffOverlay.transform.SetAsLastSibling();

        float startAlpha = powerOffOverlay.color.a;
        if (startAlpha <= 0f)
            startAlpha = 1f;

        float elapsed = 0f;
        while (elapsed < powerOffFadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / powerOffFadeDuration);
            SetOverlayAlpha(Mathf.Lerp(startAlpha, 0f, t), true);
            yield return null;
        }

        poweredOff = false;
        SetOverlayAlpha(0f, false);
        NotifyPowerOnFinished();
    }

    public void ImportPowerState(bool isPoweredOff)
    {
        poweredOff = isPoweredOff;

        StopPowerFade();
        SetOverlayAlpha(poweredOff ? 1f : 0f, poweredOff);
    }

    private void Shutdown(bool save)
    {
        poweredOff = true;
        NotifyPowerOffStarted();
        PlayPowerOffFade(save && saveOnShutdown);
    }

    private void PlayPowerOffFade(bool saveAfterFade)
    {
        StopPowerFade();

        if (powerOffOverlay == null || !isActiveAndEnabled || powerOffFadeDuration <= 0f)
        {
            SetOverlayAlpha(1f, true);
            FinishShutdown(saveAfterFade);
            return;
        }

        powerFadeRoutine = StartCoroutine(PowerOffFadeRoutine(saveAfterFade));
    }

    private System.Collections.IEnumerator PowerOffFadeRoutine(bool saveAfterFade)
    {
        powerOffOverlay.gameObject.SetActive(true);
        powerOffOverlay.raycastTarget = true;
        powerOffOverlay.transform.SetAsLastSibling();

        float startAlpha = powerOffOverlay.color.a;
        float elapsed = 0f;
        while (elapsed < powerOffFadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / powerOffFadeDuration);
            SetOverlayAlpha(Mathf.Lerp(startAlpha, 1f, t), true);
            yield return null;
        }

        SetOverlayAlpha(1f, true);
        powerFadeRoutine = null;
        FinishShutdown(saveAfterFade);
    }

    private void FinishShutdown(bool save)
    {
        if (save)
            GameSaveService.SaveAutosave();

        NotifyPowerOffFinished();
    }

    private void NotifyPowerOffStarted()
    {
        PowerOffStarted?.Invoke();
        AnyPowerOffStarted?.Invoke(this);
    }

    private void NotifyPowerOffFinished()
    {
        PowerOffFinished?.Invoke();
        AnyPowerOffFinished?.Invoke(this);
    }

    private void NotifyPowerOnStarted()
    {
        PowerOnStarted?.Invoke();
        AnyPowerOnStarted?.Invoke(this);
    }

    private void NotifyPowerOnFinished()
    {
        PowerOnFinished?.Invoke();
        AnyPowerOnFinished?.Invoke(this);
    }

    private void ApplyPoweredOffVisual()
    {
        if (powerOffOverlay == null)
        {
            if (poweredOff)
                Debug.LogWarning("OSPowerController has no powerOffOverlay reference. Power-off state has no visual cover.", this);
            return;
        }

        SetOverlayAlpha(poweredOff ? 1f : 0f, poweredOff);
    }

    private void SetOverlayAlpha(float alpha, bool active)
    {
        if (powerOffOverlay == null)
            return;

        Color color = powerOffOverlay.color;
        color.a = Mathf.Clamp01(alpha);
        powerOffOverlay.color = color;
        powerOffOverlay.raycastTarget = active;
        powerOffOverlay.gameObject.SetActive(active || color.a > 0f);

        if (active)
            powerOffOverlay.transform.SetAsLastSibling();
    }

    private void StopPowerFade()
    {
        if (powerFadeRoutine == null)
            return;

        StopCoroutine(powerFadeRoutine);
        powerFadeRoutine = null;
    }

    private void BindButton()
    {
        if (logoffButton == null)
            return;

        logoffButton.onClick.RemoveListener(ShutdownAndSave);
        logoffButton.onClick.AddListener(ShutdownAndSave);
    }
}
