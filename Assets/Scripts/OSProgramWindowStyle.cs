using System;
using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
[DisallowMultipleComponent]
public class OSProgramWindowStyle : MonoBehaviour
{
    [Serializable]
    private class ColorTarget
    {
        [SerializeField] private string label;
        [SerializeField] private Graphic graphic;
        [SerializeField] private Color focusedColor = Color.white;
        [SerializeField] private Color unfocusedColor = new Color(0.7f, 0.7f, 0.7f, 1f);

        public ColorTarget(string label, Graphic graphic, Color focusedColor, Color unfocusedColor)
        {
            this.label = label;
            this.graphic = graphic;
            this.focusedColor = focusedColor;
            this.unfocusedColor = unfocusedColor;
        }

        public void Apply(bool focused)
        {
            if (graphic == null)
                return;

            graphic.color = focused ? focusedColor : unfocusedColor;
        }
    }

    [SerializeField] private OSProgramWindow window;
    [SerializeField] private OSProgramManager programManager;
    [SerializeField] private bool previewFocusedInEditMode = true;
    [SerializeField] private ColorTarget[] colorTargets = Array.Empty<ColorTarget>();

    private OSProgramManager subscribedProgramManager;

    private void Reset()
    {
        CacheReferences();
        colorTargets = new[]
        {
            new ColorTarget("Draggable", FindGraphic("Draggable"), new Color(0f, 0.141f, 0.953f, 1f), new Color(0.42f, 0.42f, 0.46f, 1f)),
            new ColorTarget("Outline", FindGraphic("Outline"), new Color(0.84f, 0.84f, 0.84f, 0.58f), new Color(0.45f, 0.45f, 0.48f, 0.5f)),
            new ColorTarget("Shadow", FindGraphic("Shadow"), new Color(0f, 0f, 0f, 0.31f), new Color(0f, 0f, 0f, 0.18f)),
            new ColorTarget("Mini", FindGraphic("Mini"), Color.white, new Color(0.78f, 0.78f, 0.78f, 1f)),
            new ColorTarget("X", FindGraphic("X"), Color.white, new Color(0.78f, 0.78f, 0.78f, 1f)),
        };
        ApplyCurrentStyle();
    }

    private void OnEnable()
    {
        CacheReferences();
        SubscribeProgramManager();
        ApplyCurrentStyle();
    }

    private void OnDisable()
    {
        UnsubscribeProgramManager();
    }

    private void OnTransformParentChanged()
    {
        CacheReferences();
        SubscribeProgramManager();
        ApplyCurrentStyle();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        CacheReferences();
        SubscribeProgramManager();
        ApplyCurrentStyle();
    }
#endif

    public void ApplyCurrentStyle()
    {
        bool focused = IsFocusedForStyle();

        for (int i = 0; i < colorTargets.Length; i++)
        {
            if (colorTargets[i] != null)
                colorTargets[i].Apply(focused);
        }
    }

    private void HandleProgramFocused(OSProgramWindow focusedWindow)
    {
        ApplyCurrentStyle();
    }

    private bool IsFocusedForStyle()
    {
        if (!Application.isPlaying)
            return previewFocusedInEditMode;

        if (programManager == null || window == null)
            return true;

        return programManager.FocusedWindow == window;
    }

    private void SubscribeProgramManager()
    {
        if (programManager == subscribedProgramManager)
            return;

        UnsubscribeProgramManager();

        if (programManager == null)
            return;

        subscribedProgramManager = programManager;
        subscribedProgramManager.ProgramFocused += HandleProgramFocused;
    }

    private void UnsubscribeProgramManager()
    {
        if (subscribedProgramManager == null)
            return;

        subscribedProgramManager.ProgramFocused -= HandleProgramFocused;
        subscribedProgramManager = null;
    }

    private void CacheReferences()
    {
        if (window == null)
            window = GetComponent<OSProgramWindow>();

        if (programManager == null)
            programManager = GetComponentInParent<OSProgramManager>();
    }

    private Graphic FindGraphic(string childName)
    {
        Transform child = FindChildRecursive(transform, childName);
        return child != null ? child.GetComponent<Graphic>() : null;
    }

    private static Transform FindChildRecursive(Transform root, string childName)
    {
        if (root == null)
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == childName)
                return child;

            Transform found = FindChildRecursive(child, childName);
            if (found != null)
                return found;
        }

        return null;
    }
}
