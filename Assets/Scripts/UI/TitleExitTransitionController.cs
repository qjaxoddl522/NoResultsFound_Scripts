using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class TitleExitTransitionController : MonoBehaviour
{
    [Header("Timing")]
    [SerializeField, Min(0f)] private float otherButtonsFadeDuration = 0.24f;
    [SerializeField, Min(0f)] private float selectedMoveDuration = 0.38f;
    [SerializeField] private float selectedMoveDistance = 20f;
    [SerializeField] private AnimationCurve transitionCurve = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 0f),
        new Keyframe(1f, 1f, 0f, 0f));

    private readonly List<CanvasGroupState> canvasGroupStates = new List<CanvasGroupState>();
    private readonly List<SelectableState> selectableStates = new List<SelectableState>();
    private readonly List<BehaviourState> layoutStates = new List<BehaviourState>();
    private readonly List<TitleButtonTextHoverFade> touchedHoverVisuals = new List<TitleButtonTextHoverFade>();

    private Coroutine transitionRoutine;
    private RectTransform selectedTarget;
    private Vector2 selectedStartPosition;
    private bool hasCapturedState;

    public bool IsPlaying { get; private set; }

    public bool TryPlay(RectTransform target, Transform scopeRoot)
    {
        if (!Application.isPlaying || IsPlaying || target == null || scopeRoot == null)
            return false;

        if (target != scopeRoot && !target.IsChildOf(scopeRoot))
        {
            Debug.LogWarning(
                $"{nameof(TitleExitTransitionController)} cannot animate '{target.name}' because it is outside '{scopeRoot.name}'.",
                this);
            return false;
        }

        ResetImmediate();
        Canvas.ForceUpdateCanvases();
        if (scopeRoot is RectTransform scopeRect)
            LayoutRebuilder.ForceRebuildLayoutImmediate(scopeRect);

        selectedTarget = target;
        selectedStartPosition = target.anchoredPosition;
        hasCapturedState = true;

        CaptureAndDisableSelectables(scopeRoot);
        CaptureAndFreezeLayouts(target, scopeRoot);
        PrepareHoverVisuals(target, scopeRoot);

        CanvasGroup selectedGroup = CaptureCanvasGroup(target.gameObject);
        selectedGroup.alpha = 1f;
        selectedGroup.interactable = false;
        selectedGroup.blocksRaycasts = false;

        List<RectTransform> fadeTargets = CollectFadeTargets(target, scopeRoot);
        for (int i = 0; i < fadeTargets.Count; i++)
        {
            CanvasGroup group = CaptureCanvasGroup(fadeTargets[i].gameObject);
            group.interactable = false;
            group.blocksRaycasts = false;
        }

        IsPlaying = true;
        transitionRoutine = StartCoroutine(PlayRoutine(fadeTargets));
        return true;
    }

    public void ResetImmediate()
    {
        if (transitionRoutine != null)
        {
            StopCoroutine(transitionRoutine);
            transitionRoutine = null;
        }

        if (hasCapturedState && selectedTarget != null)
            selectedTarget.anchoredPosition = selectedStartPosition;

        for (int i = canvasGroupStates.Count - 1; i >= 0; i--)
            canvasGroupStates[i].Restore();

        for (int i = selectableStates.Count - 1; i >= 0; i--)
            selectableStates[i].Restore();

        for (int i = layoutStates.Count - 1; i >= 0; i--)
            layoutStates[i].Restore();

        for (int i = 0; i < touchedHoverVisuals.Count; i++)
        {
            if (touchedHoverVisuals[i] != null)
                touchedHoverVisuals[i].ResetVisualImmediate();
        }

        canvasGroupStates.Clear();
        selectableStates.Clear();
        layoutStates.Clear();
        touchedHoverVisuals.Clear();
        selectedTarget = null;
        hasCapturedState = false;
        IsPlaying = false;
    }

    private void OnDisable()
    {
        ResetImmediate();
    }

    private IEnumerator PlayRoutine(List<RectTransform> fadeTargets)
    {
        float fadeDuration = Mathf.Max(0f, otherButtonsFadeDuration);
        float moveDuration = Mathf.Max(0f, selectedMoveDuration);
        float totalDuration = Mathf.Max(fadeDuration, moveDuration);

        float[] startAlphas = new float[fadeTargets.Count];
        CanvasGroup[] fadeGroups = new CanvasGroup[fadeTargets.Count];
        for (int i = 0; i < fadeTargets.Count; i++)
        {
            fadeGroups[i] = fadeTargets[i] != null ? fadeTargets[i].GetComponent<CanvasGroup>() : null;
            startAlphas[i] = fadeGroups[i] != null ? fadeGroups[i].alpha : 0f;
        }

        if (totalDuration <= 0f)
        {
            ApplyVisuals(1f, 1f, fadeGroups, startAlphas);
            transitionRoutine = null;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < totalDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float fadeT = fadeDuration <= 0f ? 1f : EvaluateCurve(elapsed / fadeDuration);
            float moveT = moveDuration <= 0f ? 1f : EvaluateCurve(elapsed / moveDuration);
            ApplyVisuals(fadeT, moveT, fadeGroups, startAlphas);
            yield return null;
        }

        ApplyVisuals(1f, 1f, fadeGroups, startAlphas);
        transitionRoutine = null;
    }

    private void ApplyVisuals(
        float fadeT,
        float moveT,
        CanvasGroup[] fadeGroups,
        float[] startAlphas)
    {
        for (int i = 0; i < fadeGroups.Length; i++)
        {
            if (fadeGroups[i] != null)
                fadeGroups[i].alpha = Mathf.Lerp(startAlphas[i], 0f, Mathf.Clamp01(fadeT));
        }

        if (selectedTarget != null)
        {
            selectedTarget.anchoredPosition = selectedStartPosition +
                                              Vector2.right * (selectedMoveDistance * Mathf.Clamp01(moveT));

            CanvasGroup selectedGroup = selectedTarget.GetComponent<CanvasGroup>();
            if (selectedGroup != null)
                selectedGroup.alpha = 1f;
        }
    }

    private void CaptureAndDisableSelectables(Transform scopeRoot)
    {
        Selectable[] selectables = scopeRoot.GetComponentsInChildren<Selectable>(false);
        for (int i = 0; i < selectables.Length; i++)
        {
            Selectable selectable = selectables[i];
            selectableStates.Add(new SelectableState(selectable));
            selectable.interactable = false;
        }
    }

    private void CaptureAndFreezeLayouts(RectTransform target, Transform scopeRoot)
    {
        Transform current = target.parent;
        while (current != null)
        {
            CaptureAndDisableBehaviour(current.GetComponent<LayoutGroup>());
            CaptureAndDisableBehaviour(current.GetComponent<ContentSizeFitter>());

            if (current == scopeRoot)
                break;

            current = current.parent;
        }
    }

    private void CaptureAndDisableBehaviour(Behaviour behaviour)
    {
        if (behaviour == null)
            return;

        layoutStates.Add(new BehaviourState(behaviour));
        behaviour.enabled = false;
    }

    private void PrepareHoverVisuals(RectTransform target, Transform scopeRoot)
    {
        Canvas canvas = scopeRoot.GetComponentInParent<Canvas>();
        Transform searchRoot = canvas != null ? canvas.transform : scopeRoot.root;
        TitleButtonTextHoverFade[] hoverVisuals =
            searchRoot.GetComponentsInChildren<TitleButtonTextHoverFade>(true);

        for (int i = 0; i < hoverVisuals.Length; i++)
        {
            TitleButtonTextHoverFade hoverVisual = hoverVisuals[i];
            hoverVisual.ResetVisualImmediate();
            touchedHoverVisuals.Add(hoverVisual);
        }

        TitleButtonTextHoverFade selectedHover = target.GetComponent<TitleButtonTextHoverFade>();
        if (selectedHover == null)
            selectedHover = target.GetComponentInChildren<TitleButtonTextHoverFade>(true);

        if (selectedHover != null)
            selectedHover.LockHighlightedForExit();
    }

    private List<RectTransform> CollectFadeTargets(RectTransform target, Transform scopeRoot)
    {
        List<RectTransform> results = new List<RectTransform>();
        SaveDataItem selectedSaveItem = target.GetComponentInParent<SaveDataItem>();

        SaveDataItem[] saveItems = scopeRoot.GetComponentsInChildren<SaveDataItem>(false);
        for (int i = 0; i < saveItems.Length; i++)
        {
            if (saveItems[i] == selectedSaveItem)
                continue;

            AddDistinctRoot(results, saveItems[i].transform as RectTransform);
        }

        Button[] buttons = scopeRoot.GetComponentsInChildren<Button>(false);
        for (int i = 0; i < buttons.Length; i++)
        {
            Transform buttonTransform = buttons[i].transform;
            if (buttonTransform == target || buttonTransform.IsChildOf(target))
                continue;

            SaveDataItem owner = buttons[i].GetComponentInParent<SaveDataItem>();
            if (owner != null && (owner.transform == scopeRoot || owner.transform.IsChildOf(scopeRoot)))
            {
                if (owner != selectedSaveItem)
                    AddDistinctRoot(results, owner.transform as RectTransform);

                continue;
            }

            AddDistinctRoot(results, buttonTransform as RectTransform);
        }

        return results;
    }

    private static void AddDistinctRoot(List<RectTransform> roots, RectTransform candidate)
    {
        if (candidate == null)
            return;

        for (int i = roots.Count - 1; i >= 0; i--)
        {
            RectTransform existing = roots[i];
            if (candidate == existing || candidate.IsChildOf(existing))
                return;

            if (existing.IsChildOf(candidate))
                roots.RemoveAt(i);
        }

        roots.Add(candidate);
    }

    private CanvasGroup CaptureCanvasGroup(GameObject targetObject)
    {
        CanvasGroup group = targetObject.GetComponent<CanvasGroup>();
        if (group == null)
            group = targetObject.AddComponent<CanvasGroup>();

        for (int i = 0; i < canvasGroupStates.Count; i++)
        {
            if (canvasGroupStates[i].Group == group)
                return group;
        }

        canvasGroupStates.Add(new CanvasGroupState(group));
        return group;
    }

    private float EvaluateCurve(float value)
    {
        value = Mathf.Clamp01(value);
        if (transitionCurve == null || transitionCurve.length == 0)
            return Mathf.SmoothStep(0f, 1f, value);

        return transitionCurve.Evaluate(value);
    }

    private readonly struct CanvasGroupState
    {
        public readonly CanvasGroup Group;
        private readonly float alpha;
        private readonly bool interactable;
        private readonly bool blocksRaycasts;

        public CanvasGroupState(CanvasGroup group)
        {
            Group = group;
            alpha = group.alpha;
            interactable = group.interactable;
            blocksRaycasts = group.blocksRaycasts;
        }

        public void Restore()
        {
            if (Group == null)
                return;

            Group.alpha = alpha;
            Group.interactable = interactable;
            Group.blocksRaycasts = blocksRaycasts;
        }
    }

    private readonly struct SelectableState
    {
        private readonly Selectable selectable;
        private readonly bool interactable;

        public SelectableState(Selectable selectable)
        {
            this.selectable = selectable;
            interactable = selectable.interactable;
        }

        public void Restore()
        {
            if (selectable != null)
                selectable.interactable = interactable;
        }
    }

    private readonly struct BehaviourState
    {
        private readonly Behaviour behaviour;
        private readonly bool enabled;

        public BehaviourState(Behaviour behaviour)
        {
            this.behaviour = behaviour;
            enabled = behaviour.enabled;
        }

        public void Restore()
        {
            if (behaviour != null)
                behaviour.enabled = enabled;
        }
    }
}
