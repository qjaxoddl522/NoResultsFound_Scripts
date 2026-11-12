using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class ProgramBrowserPageReveal : MonoBehaviour
{
    [Header("Other UI Delay")]
    [SerializeField] private float minDelay = 0.02f;
    [SerializeField] private float maxDelay = 0.18f;

    [Header("Image Delay")]
    [SerializeField] private float imageMinDelay = 0.04f;
    [SerializeField] private float imageMaxDelay = 0.22f;

    [Header("Text Delay")]
    [SerializeField] private float textMinDelay = 0.01f;
    [SerializeField] private float textMaxDelay = 0.12f;

    [Header("Total")]
    [SerializeField] private float maxTotalDelay = 0.45f;
    [SerializeField] private bool showBusyCursor = true;

    private readonly List<RevealTarget> activeTargets = new List<RevealTarget>();
    private Coroutine revealRoutine;
    private bool busyCursorActive;

    public void Play(RectTransform pageRoot)
    {
        StopAndShowAll();

        if (pageRoot == null || !isActiveAndEnabled)
            return;

        CollectTargets(pageRoot, activeTargets);
        if (activeTargets.Count == 0)
            return;

        SetBusyCursor(true);
        revealRoutine = StartCoroutine(PlayRevealRoutine());
    }

    public void StopAndShowAll()
    {
        StopAllCoroutines();
        revealRoutine = null;
        SetBusyCursor(false);

        for (int i = 0; i < activeTargets.Count; i++)
            activeTargets[i].RestoreVisible();

        activeTargets.Clear();
    }

    private void OnDisable()
    {
        StopAndShowAll();
    }

    private IEnumerator PlayRevealRoutine()
    {
        for (int i = 0; i < activeTargets.Count; i++)
            activeTargets[i].Hide();

        float totalDelay = 0f;
        for (int i = 0; i < activeTargets.Count; i++)
        {
            RevealTarget target = activeTargets[i];
            Vector2 delayRange = GetDelayRange(target.Kind);
            float delay = Mathf.Min(Random.Range(delayRange.x, delayRange.y), Mathf.Max(0f, maxTotalDelay - totalDelay));
            totalDelay += delay;

            if (delay > 0f)
                yield return new WaitForSeconds(delay);

            if (target.IsValid)
                target.RestoreVisible();
        }

        for (int i = 0; i < activeTargets.Count; i++)
            activeTargets[i].RestoreVisible();

        activeTargets.Clear();
        revealRoutine = null;
        SetBusyCursor(false);
    }

    private void SetBusyCursor(bool busy)
    {
        if (busy && !showBusyCursor)
            return;

        if (busyCursorActive == busy)
            return;

        busyCursorActive = busy;
        OSCursorController.SetBusy(busy);
    }

    private static void CollectTargets(RectTransform pageRoot, List<RevealTarget> targets)
    {
        HashSet<Transform> selectedRoots = new HashSet<Transform>();
        ProgramBrowserRevealGroup group = pageRoot.GetComponent<ProgramBrowserRevealGroup>();
        if (group != null && group.Roots.Count > 0)
        {
            for (int i = 0; i < group.Roots.Count; i++)
                CollectTargetsFromRoot(group.Roots[i], targets, selectedRoots);
            return;
        }

        CollectTargetsFromRoot(pageRoot, targets, selectedRoots);
    }

    private static void CollectTargetsFromRoot(
        RectTransform root,
        List<RevealTarget> targets,
        HashSet<Transform> selectedRoots)
    {
        if (root == null || !root.gameObject.activeInHierarchy)
            return;

        Selectable[] selectables = root.GetComponentsInChildren<Selectable>(false);
        for (int i = 0; i < selectables.Length; i++)
        {
            Selectable selectable = selectables[i];
            if (selectable == null || selectable.transform == root)
                continue;

            if (HasSelectedAncestor(selectable.transform, selectedRoots))
                continue;

            selectedRoots.Add(selectable.transform);
            targets.Add(RevealTarget.ForSelectable(selectable.gameObject, ResolveKind(selectable.gameObject)));
        }

        Graphic[] graphics = root.GetComponentsInChildren<Graphic>(false);
        for (int i = 0; i < graphics.Length; i++)
        {
            Graphic graphic = graphics[i];
            if (graphic == null || graphic.transform == root)
                continue;

            if (HasSelectedAncestor(graphic.transform, selectedRoots))
                continue;

            targets.Add(RevealTarget.ForGraphic(graphic, ResolveKind(graphic)));
        }
    }

    private Vector2 GetDelayRange(RevealKind kind)
    {
        switch (kind)
        {
            case RevealKind.Image:
                return NormalizeRange(imageMinDelay, imageMaxDelay);
            case RevealKind.Text:
                return NormalizeRange(textMinDelay, textMaxDelay);
            default:
                return NormalizeRange(minDelay, maxDelay);
        }
    }

    private static Vector2 NormalizeRange(float min, float max)
    {
        min = Mathf.Max(0f, min);
        max = Mathf.Max(0f, max);

        if (max < min)
            max = min;

        return new Vector2(min, max);
    }

    private static RevealKind ResolveKind(GameObject target)
    {
        if (target.GetComponent<TMP_Text>() != null || target.GetComponent<Text>() != null)
            return RevealKind.Text;

        if (target.GetComponent<Image>() != null || target.GetComponent<RawImage>() != null)
            return RevealKind.Image;

        return RevealKind.Other;
    }

    private static RevealKind ResolveKind(Graphic graphic)
    {
        if (graphic is TMP_Text || graphic is Text)
            return RevealKind.Text;

        if (graphic is Image || graphic is RawImage)
            return RevealKind.Image;

        return RevealKind.Other;
    }

    private static bool HasSelectedAncestor(Transform target, HashSet<Transform> selectedRoots)
    {
        Transform current = target;
        while (current != null)
        {
            if (selectedRoots.Contains(current))
                return true;

            current = current.parent;
        }

        return false;
    }

    private readonly struct RevealTarget
    {
        private readonly CanvasGroup canvasGroup;
        private readonly Graphic graphic;
        private readonly Color originalColor;
        private readonly bool originalRaycastTarget;
        private readonly float originalAlpha;
        private readonly bool originalInteractable;
        private readonly bool originalBlocksRaycasts;

        public bool IsValid => canvasGroup != null || graphic != null;
        public RevealKind Kind { get; }

        private RevealTarget(
            CanvasGroup canvasGroup,
            Graphic graphic,
            Color originalColor,
            bool originalRaycastTarget,
            float originalAlpha,
            bool originalInteractable,
            bool originalBlocksRaycasts,
            RevealKind kind)
        {
            this.canvasGroup = canvasGroup;
            this.graphic = graphic;
            this.originalColor = originalColor;
            this.originalRaycastTarget = originalRaycastTarget;
            this.originalAlpha = originalAlpha;
            this.originalInteractable = originalInteractable;
            this.originalBlocksRaycasts = originalBlocksRaycasts;
            Kind = kind;
        }

        public static RevealTarget ForSelectable(GameObject target, RevealKind kind)
        {
            CanvasGroup canvasGroup = target.GetComponent<CanvasGroup>();
            if (canvasGroup == null)
                canvasGroup = target.AddComponent<CanvasGroup>();

            return new RevealTarget(
                canvasGroup,
                null,
                Color.white,
                false,
                canvasGroup.alpha,
                canvasGroup.interactable,
                canvasGroup.blocksRaycasts,
                kind);
        }

        public static RevealTarget ForGraphic(Graphic graphic, RevealKind kind)
        {
            return new RevealTarget(
                null,
                graphic,
                graphic.color,
                graphic.raycastTarget,
                1f,
                true,
                true,
                kind);
        }

        public void Hide()
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }

            if (graphic != null)
            {
                Color color = graphic.color;
                color.a = 0f;
                graphic.color = color;
                graphic.raycastTarget = false;
            }
        }

        public void RestoreVisible()
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = originalAlpha;
                canvasGroup.interactable = originalInteractable;
                canvasGroup.blocksRaycasts = originalBlocksRaycasts;
            }

            if (graphic != null)
            {
                graphic.color = originalColor;
                graphic.raycastTarget = originalRaycastTarget;
            }
        }
    }

    private enum RevealKind
    {
        Other,
        Image,
        Text
    }
}

// A page can attach this to the RectTransform it sends through BrowserRevealRequested
// when one logical view is split across independently mounted UI roots.
[DisallowMultipleComponent]
public sealed class ProgramBrowserRevealGroup : MonoBehaviour
{
    private readonly List<RectTransform> roots = new List<RectTransform>();

    public IReadOnlyList<RectTransform> Roots => roots;

    public void SetRoots(params RectTransform[] revealRoots)
    {
        roots.Clear();
        if (revealRoots == null)
            return;

        for (int i = 0; i < revealRoots.Length; i++)
        {
            RectTransform root = revealRoots[i];
            if (root != null && !roots.Contains(root))
                roots.Add(root);
        }
    }
}
