using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(10000)]
public sealed class ExplosionEndingSequenceController : EndingSequenceBehaviour
{
    [Header("Scene References")]
    [SerializeField] private MonitorOSInteractionController monitorOS;
    [SerializeField] private Transform shakeTarget;
    [SerializeField] private GameObject intactWindow;
    [SerializeField] private GameObject brokenWindow;
    [SerializeField] private GameObject glassShardsRoot;
    [SerializeField] private GameObject bombObject;
    [SerializeField] private Transform bombStartAnchor;
    [SerializeField] private Transform bombLandingAnchor;
    [SerializeField] private GameObject explosionEffect;
    [SerializeField] private CanvasGroup fadeCanvasGroup;
    [SerializeField] private Color fadeColor = Color.white;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip glassBreakClip;
    [SerializeField] private AudioClip bombImpactClip;
    [SerializeField] private AudioClip explosionClip;

    [Header("Explosion Flash")]
    [SerializeField] private bool createRuntimeFlashLight = true;
    [SerializeField] private Color flashColor = Color.white;
    [SerializeField] private float flashIntensity = 2500f;
    [SerializeField] private float flashRange = 9f;
    [SerializeField] private float flashDuration = 0.22f;

    [Header("Timing")]
    [SerializeField] private bool waitForOSExitBeforeBombDrop = true;
    [SerializeField] private float initialShakeDuration = 0.55f;
    [SerializeField] private float initialShakeStrength = 0.035f;
    [SerializeField] private float bombDropDuration = 0.75f;
    [SerializeField] private float explosionDelay = 2.2f;
    [SerializeField] private float explosionShakeDuration = 0.8f;
    [SerializeField] private float explosionShakeStrength = 0.08f;
    [SerializeField] private float titleFadeDelay = 0.45f;
    [SerializeField] private float titleFadeDuration = 1.1f;
    [SerializeField] private string titleSceneName = "TitleScene";

    private Coroutine sequenceRoutine;
    private bool waitingForOSExit;
    private bool osExitReceived;
    private float shakeDuration;
    private float shakeRemaining;
    private float shakeStrength;
    private Vector3 lastShakeOffset;
    private GameObject activeBombObject;
    private bool activeBombWasInstantiated;
    private GameObject activeExplosionEffect;
    private bool activeExplosionWasInstantiated;
    private Light activeFlashLight;
    private Coroutine flashRoutine;
    private GameObject runtimeFadeCanvasObject;

    protected override void OnPlay()
    {
        ResolveFallbackReferences();
        EnsureFadeCanvasGroup();
        sequenceRoutine = StartCoroutine(PlaySequence());
    }

    protected override void OnStop()
    {
        if (sequenceRoutine != null)
        {
            StopCoroutine(sequenceRoutine);
            sequenceRoutine = null;
        }

        ClearShake();
        UnsubscribeOSExit();
        ClearFlashLight();
        ClearRuntimeBomb();
        ClearRuntimeExplosionEffect();
        ClearRuntimeFadeCanvas();
    }

    private void LateUpdate()
    {
        UpdateShake();
    }

    private IEnumerator PlaySequence()
    {
        SetFadeAlpha(0f);
        SetExplosionVisible(false);
        PrepareBrokenWindowState();
        PlayOneShot(glassBreakClip);
        StartShake(initialShakeDuration, initialShakeStrength);

        if (ShouldWaitForOSExit())
        {
            waitingForOSExit = true;
            osExitReceived = false;
            monitorOS.OSExited += HandleOSExited;

            while (!osExitReceived)
            {
                yield return null;
            }

            UnsubscribeOSExit();
        }

        yield return DropBomb();
        yield return new WaitForSeconds(Mathf.Max(0f, explosionDelay));
        Explode();

        yield return FadeToTitle();
        sequenceRoutine = null;
    }

    private bool ShouldWaitForOSExit()
    {
        return waitForOSExitBeforeBombDrop
            && monitorOS != null
            && monitorOS.IsInOSMode;
    }

    private void PrepareBrokenWindowState()
    {
        if (intactWindow != null)
        {
            intactWindow.SetActive(false);
        }

        if (brokenWindow != null)
        {
            brokenWindow.SetActive(true);
        }

        if (glassShardsRoot != null)
        {
            glassShardsRoot.SetActive(true);
        }

        GameObject bomb = GetOrCreateBombObject();
        if (bomb != null)
        {
            bomb.SetActive(true);

            if (ShouldWaitForOSExit() && bombStartAnchor != null)
            {
                bomb.transform.SetPositionAndRotation(bombStartAnchor.position, bombStartAnchor.rotation);
            }
            else if (bombLandingAnchor != null)
            {
                bomb.transform.SetPositionAndRotation(bombLandingAnchor.position, bombLandingAnchor.rotation);
            }
            else
            {
                bomb.transform.SetPositionAndRotation(transform.position, transform.rotation);
            }
        }
    }

    private IEnumerator DropBomb()
    {
        GameObject bomb = GetOrCreateBombObject();
        if (bomb == null || bombStartAnchor == null || bombLandingAnchor == null)
        {
            yield break;
        }

        bomb.SetActive(true);

        Vector3 startPosition = bombStartAnchor.position;
        Quaternion startRotation = bombStartAnchor.rotation;
        Vector3 targetPosition = bombLandingAnchor.position;
        Quaternion targetRotation = bombLandingAnchor.rotation;

        float duration = Mathf.Max(0f, bombDropDuration);
        if (duration <= 0f)
        {
            bomb.transform.SetPositionAndRotation(targetPosition, targetRotation);
            PlayOneShot(bombImpactClip);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = Mathf.SmoothStep(0f, 1f, t);

            bomb.transform.SetPositionAndRotation(
                Vector3.Lerp(startPosition, targetPosition, eased),
                Quaternion.Slerp(startRotation, targetRotation, eased));

            yield return null;
        }

        bomb.transform.SetPositionAndRotation(targetPosition, targetRotation);
        PlayOneShot(bombImpactClip);
    }

    private void Explode()
    {
        if (activeBombObject != null)
        {
            activeBombObject.SetActive(false);
        }

        SetExplosionVisible(true);
        StartExplosionFlash();
        PlayOneShot(explosionClip);
        StartShake(explosionShakeDuration, explosionShakeStrength);
    }

    private IEnumerator FadeToTitle()
    {
        if (fadeCanvasGroup != null)
        {
            float duration = Mathf.Max(0f, titleFadeDuration);

            if (createRuntimeFlashLight && flashDuration > 0f)
                duration = duration <= 0f ? flashDuration : Mathf.Min(duration, flashDuration);

            float elapsed = 0f;
            float startAlpha = fadeCanvasGroup.alpha;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = duration <= 0f ? 1f : Mathf.Clamp01(elapsed / duration);
                SetFadeAlpha(Mathf.Lerp(startAlpha, 1f, Mathf.SmoothStep(0f, 1f, t)));
                yield return null;
            }

            SetFadeAlpha(1f);
        }

        if (titleFadeDelay > 0f)
            yield return new WaitForSeconds(titleFadeDelay);

        if (!string.IsNullOrWhiteSpace(titleSceneName))
        {
            if (Controller != null)
                Controller.PlayEndingPanelThenLoadTitle(titleSceneName, titleFadeDuration, titleFadeDuration, fadeColor);
            else
                EndingPanelController.PlayThenLoadTitle(titleSceneName, titleFadeDuration, titleFadeDuration, fadeColor);
        }
    }

    private void StartShake(float duration, float strength)
    {
        if (shakeTarget == null)
        {
            return;
        }

        RemoveLastShakeOffset();
        shakeDuration = Mathf.Max(0.001f, duration);
        shakeRemaining = shakeDuration;
        shakeStrength = Mathf.Max(0f, strength);
    }

    private void UpdateShake()
    {
        if (shakeTarget == null)
        {
            lastShakeOffset = Vector3.zero;
            return;
        }

        RemoveLastShakeOffset();

        if (shakeRemaining <= 0f || shakeStrength <= 0f)
        {
            return;
        }

        shakeRemaining = Mathf.Max(0f, shakeRemaining - Time.deltaTime);
        float fade = Mathf.Clamp01(shakeRemaining / shakeDuration);
        Vector2 offset = Random.insideUnitCircle * shakeStrength * fade;
        lastShakeOffset = shakeTarget.right * offset.x + shakeTarget.up * offset.y;
        shakeTarget.position += lastShakeOffset;
    }

    private void RemoveLastShakeOffset()
    {
        if (shakeTarget == null || lastShakeOffset == Vector3.zero)
        {
            lastShakeOffset = Vector3.zero;
            return;
        }

        shakeTarget.position -= lastShakeOffset;
        lastShakeOffset = Vector3.zero;
    }

    private void ClearShake()
    {
        RemoveLastShakeOffset();
        shakeDuration = 0f;
        shakeRemaining = 0f;
        shakeStrength = 0f;
    }

    private void SetExplosionVisible(bool visible)
    {
        if (!visible)
        {
            if (activeExplosionEffect != null)
            {
                activeExplosionEffect.SetActive(false);
            }

            return;
        }

        GameObject effect = GetOrCreateExplosionEffect();
        if (effect == null)
        {
            return;
        }

        effect.transform.SetPositionAndRotation(GetExplosionPosition(), GetExplosionRotation());
        effect.SetActive(true);
        PlayParticles(effect);
    }

    private GameObject GetOrCreateExplosionEffect()
    {
        if (activeExplosionEffect != null)
        {
            return activeExplosionEffect;
        }

        if (explosionEffect == null)
        {
            return null;
        }

        if (IsSceneObject(explosionEffect))
        {
            activeExplosionEffect = explosionEffect;
            activeExplosionWasInstantiated = false;
            return activeExplosionEffect;
        }

        activeExplosionEffect = Instantiate(explosionEffect);
        activeExplosionEffect.name = explosionEffect.name;
        activeExplosionWasInstantiated = true;
        return activeExplosionEffect;
    }

    private Vector3 GetExplosionPosition()
    {
        if (activeBombObject != null)
        {
            return activeBombObject.transform.position;
        }

        if (bombLandingAnchor != null)
        {
            return bombLandingAnchor.position;
        }

        return transform.position;
    }

    private Quaternion GetExplosionRotation()
    {
        if (activeBombObject != null)
        {
            return activeBombObject.transform.rotation;
        }

        if (bombLandingAnchor != null)
        {
            return bombLandingAnchor.rotation;
        }

        return transform.rotation;
    }

    private static void PlayParticles(GameObject root)
    {
        ParticleSystem[] particles = root.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < particles.Length; i++)
        {
            particles[i].Clear(true);
            particles[i].Play(true);
        }
    }

    private void StartExplosionFlash()
    {
        if (!createRuntimeFlashLight)
        {
            return;
        }

        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
            flashRoutine = null;
        }

        ClearFlashLight();

        GameObject flashObject = new GameObject("Explosion Flash Light");
        flashObject.transform.SetPositionAndRotation(GetExplosionPosition(), GetExplosionRotation());
        activeFlashLight = flashObject.AddComponent<Light>();
        activeFlashLight.type = LightType.Point;
        activeFlashLight.color = flashColor;
        activeFlashLight.intensity = Mathf.Max(0f, flashIntensity);
        activeFlashLight.range = Mathf.Max(0f, flashRange);
        activeFlashLight.shadows = LightShadows.None;

        flashRoutine = StartCoroutine(FadeFlashLight(activeFlashLight.intensity, activeFlashLight.range));
    }

    private IEnumerator FadeFlashLight(float startIntensity, float startRange)
    {
        float duration = Mathf.Max(0.001f, flashDuration);
        float elapsed = 0f;

        while (elapsed < duration && activeFlashLight != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float fade = 1f - Mathf.SmoothStep(0f, 1f, t);
            activeFlashLight.intensity = startIntensity * fade;
            activeFlashLight.range = startRange * Mathf.Lerp(1f, 0.45f, t);
            yield return null;
        }

        ClearFlashLight();
        flashRoutine = null;
    }

    private GameObject GetOrCreateBombObject()
    {
        if (activeBombObject != null)
        {
            return activeBombObject;
        }

        if (bombObject == null)
        {
            Debug.LogWarning("Explosion ending has no bomb object assigned.", this);
            return null;
        }

        if (IsSceneObject(bombObject))
        {
            activeBombObject = bombObject;
            activeBombWasInstantiated = false;
            return activeBombObject;
        }

        activeBombObject = Instantiate(bombObject);
        activeBombObject.name = bombObject.name;
        activeBombWasInstantiated = true;
        return activeBombObject;
    }

    private static bool IsSceneObject(GameObject target)
    {
        return target.scene.IsValid() && target.scene.isLoaded;
    }

    private void ClearRuntimeBomb()
    {
        if (activeBombObject != null && activeBombWasInstantiated)
        {
            Destroy(activeBombObject);
        }

        activeBombObject = null;
        activeBombWasInstantiated = false;
    }

    private void ClearRuntimeExplosionEffect()
    {
        if (activeExplosionEffect != null && activeExplosionWasInstantiated)
        {
            Destroy(activeExplosionEffect);
        }

        activeExplosionEffect = null;
        activeExplosionWasInstantiated = false;
    }

    private void ClearFlashLight()
    {
        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
            flashRoutine = null;
        }

        if (activeFlashLight != null)
        {
            Destroy(activeFlashLight.gameObject);
            activeFlashLight = null;
        }
    }

    private void SetFadeAlpha(float alpha)
    {
        EnsureFadeCanvasGroup();

        if (fadeCanvasGroup == null)
        {
            return;
        }

        fadeCanvasGroup.alpha = Mathf.Clamp01(alpha);
        fadeCanvasGroup.interactable = false;
        fadeCanvasGroup.blocksRaycasts = fadeCanvasGroup.alpha > 0.001f;
    }

    private void EnsureFadeCanvasGroup()
    {
        if (fadeCanvasGroup != null)
            return;

        runtimeFadeCanvasObject = new GameObject(
            "Explosion White Fade",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasGroup),
            typeof(Image));

        runtimeFadeCanvasObject.transform.SetParent(transform, false);

        Canvas canvas = runtimeFadeCanvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = short.MaxValue;
        FixedAspectRatioRuntime.ConfigureOverlayCanvas(canvas);

        RectTransform rectTransform = runtimeFadeCanvasObject.GetComponent<RectTransform>();
        rectTransform.anchorMin = Vector2.zero;
        rectTransform.anchorMax = Vector2.one;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;

        Image image = runtimeFadeCanvasObject.GetComponent<Image>();
        image.color = fadeColor;
        image.raycastTarget = false;

        fadeCanvasGroup = runtimeFadeCanvasObject.GetComponent<CanvasGroup>();
        fadeCanvasGroup.alpha = 0f;
        fadeCanvasGroup.interactable = false;
        fadeCanvasGroup.blocksRaycasts = false;
    }

    private void ClearRuntimeFadeCanvas()
    {
        if (runtimeFadeCanvasObject == null)
            return;

        Destroy(runtimeFadeCanvasObject);
        runtimeFadeCanvasObject = null;
        fadeCanvasGroup = null;
    }

    private void PlayOneShot(AudioClip clip)
    {
        if (audioSource == null || clip == null)
        {
            return;
        }

        audioSource.PlayOneShot(clip);
    }

    private void HandleOSExited()
    {
        osExitReceived = true;
    }

    private void UnsubscribeOSExit()
    {
        if (monitorOS != null && waitingForOSExit)
        {
            monitorOS.OSExited -= HandleOSExited;
        }

        waitingForOSExit = false;
    }

    private void ResolveFallbackReferences()
    {
        if (monitorOS == null)
        {
            monitorOS = FindFirstObjectByType<MonitorOSInteractionController>();
        }

        if (monitorOS == null)
        {
            MonitorOSInteractionController[] monitors = FindObjectsByType<MonitorOSInteractionController>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

            if (monitors.Length > 0)
            {
                monitorOS = monitors[0];
            }
        }

        if (shakeTarget == null && Camera.main != null)
        {
            shakeTarget = Camera.main.transform;
        }

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }
    }
}
