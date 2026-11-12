using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class IntroSceneAutoCompleteTemp : MonoBehaviour
{
    [SerializeField, Min(0f)] private float delaySeconds = 3f;
    [SerializeField] private IntroSceneController introSceneController;

    private Coroutine delayRoutine;
    private bool hasTriggered;

    private void OnEnable()
    {
        if (!hasTriggered)
            delayRoutine = StartCoroutine(CompleteIntroAfterDelay());
    }

    private void OnDisable()
    {
        if (delayRoutine == null)
            return;

        StopCoroutine(delayRoutine);
        delayRoutine = null;
    }

    private IEnumerator CompleteIntroAfterDelay()
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, delaySeconds));
        delayRoutine = null;

        if (introSceneController == null)
            introSceneController = GetComponent<IntroSceneController>();

        if (introSceneController == null)
            introSceneController = FindFirstObjectByType<IntroSceneController>();

        if (introSceneController == null)
        {
            Debug.LogWarning(
                $"{nameof(IntroSceneAutoCompleteTemp)} could not find an {nameof(IntroSceneController)}.",
                this);
            yield break;
        }

        hasTriggered = true;
        introSceneController.CompleteIntro();
    }
}
