using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class BoardPresentationPrefabSetupEditor
{
    private const string BoardPrefabPath = "Assets/Prefabs/Board/Board.prefab";
    private const string SetupMenuPath = "Darkweb/Board/Setup Board Presentation";
    private const string BoardBaseName = "BoardBase";
    private const string PersonalRootName = "PersonalLifeRoot";
    private const string CaseRootName = "CaseBoardRoot";
    private const string InteractionName = "BoardInteraction";

    static BoardPresentationPrefabSetupEditor()
    {
        EditorApplication.update += TryRunInitialSetup;
        EditorApplication.playModeStateChanged -= HandlePlayModeStateChanged;
        EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
    }

    [MenuItem(SetupMenuPath)]
    public static void SetupBoardPresentation()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Board presentation setup is unavailable while entering or running Play Mode.");
            return;
        }

        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(BoardPrefabPath);
        if (prefabRoot == null)
        {
            Debug.LogError($"Could not load board prefab at '{BoardPrefabPath}'.");
            return;
        }

        try
        {
            Transform boardRoot = prefabRoot.transform;
            List<Transform> originalChildren = CollectDirectChildren(boardRoot);

            Transform boardBase = GetOrCreateDirectChild(boardRoot, BoardBaseName);
            Transform personalRoot = GetOrCreateDirectChild(boardRoot, PersonalRootName);
            Transform caseRoot = GetOrCreateDirectChild(boardRoot, CaseRootName);
            Transform interactionRoot = GetOrCreateDirectChild(boardRoot, InteractionName);

            for (int i = 0; i < originalChildren.Count; i++)
            {
                Transform child = originalChildren[i];
                if (child == null
                    || child == boardBase
                    || child == personalRoot
                    || child == caseRoot
                    || child == interactionRoot)
                {
                    continue;
                }

                child.SetParent(IsBoardBaseVisual(child) ? boardBase : caseRoot, false);
            }

            personalRoot.gameObject.SetActive(true);
            caseRoot.gameObject.SetActive(false);
            interactionRoot.gameObject.SetActive(true);

            int interactableLayer = LayerMask.NameToLayer("Interactable");
            if (interactableLayer < 0)
                interactableLayer = 6;
            interactionRoot.gameObject.layer = interactableLayer;

            BoxCollider interactionCollider = interactionRoot.GetComponent<BoxCollider>();
            bool createdCollider = interactionCollider == null;
            if (createdCollider)
                interactionCollider = interactionRoot.gameObject.AddComponent<BoxCollider>();

            if (createdCollider || interactionCollider.size.sqrMagnitude <= 0.0001f)
                FitInteractionCollider(interactionCollider, boardBase);
            interactionCollider.enabled = false;

            BoardPresentationController controller =
                interactionRoot.GetComponent<BoardPresentationController>();
            if (controller == null)
                controller = interactionRoot.gameObject.AddComponent<BoardPresentationController>();

            SerializedObject serializedController = new SerializedObject(controller);
            SetObjectReference(serializedController, "personalLifeRoot", personalRoot.gameObject);
            SetObjectReference(serializedController, "caseBoardRoot", caseRoot.gameObject);
            SetObjectReference(serializedController, "boardInteractionCollider", interactionCollider);
            serializedController.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(controller);
            EditorUtility.SetDirty(interactionCollider);
            PrefabUtility.SaveAsPrefabAsset(prefabRoot, BoardPrefabPath);
            AssetDatabase.SaveAssets();
            Debug.Log("Board presentation hierarchy and controller setup completed.", controller);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }

    private static void TryRunInitialSetup()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.update -= TryRunInitialSetup;
            return;
        }

        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;

        EditorApplication.update -= TryRunInitialSetup;

        if (!RequiresSetup())
        {
            return;
        }

        SetupBoardPresentation();
    }

    private static void HandlePlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode)
            EditorApplication.update += TryRunInitialSetup;
    }

    private static bool RequiresSetup()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BoardPrefabPath);
        if (prefab == null)
            return false;

        Transform root = prefab.transform;
        Transform boardBase = FindDirectChild(root, BoardBaseName);
        Transform personalRoot = FindDirectChild(root, PersonalRootName);
        Transform caseRoot = FindDirectChild(root, CaseRootName);
        Transform interactionRoot = FindDirectChild(root, InteractionName);

        return boardBase == null
            || personalRoot == null
            || caseRoot == null
            || interactionRoot == null
            || interactionRoot.GetComponent<BoardPresentationController>() == null
            || interactionRoot.GetComponent<BoxCollider>() == null;
    }

    private static List<Transform> CollectDirectChildren(Transform parent)
    {
        var children = new List<Transform>(parent.childCount);
        for (int i = 0; i < parent.childCount; i++)
            children.Add(parent.GetChild(i));
        return children;
    }

    private static Transform GetOrCreateDirectChild(Transform parent, string childName)
    {
        Transform existing = FindDirectChild(parent, childName);
        if (existing != null)
            return existing;

        GameObject child = new GameObject(childName);
        child.transform.SetParent(parent, false);
        child.transform.localPosition = Vector3.zero;
        child.transform.localRotation = Quaternion.identity;
        child.transform.localScale = Vector3.one;
        return child.transform;
    }

    private static Transform FindDirectChild(Transform parent, string childName)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (string.Equals(child.name, childName, StringComparison.Ordinal))
                return child;
        }

        return null;
    }

    private static bool IsBoardBaseVisual(Transform child)
    {
        return child.name.IndexOf("corkboar", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static void FitInteractionCollider(BoxCollider targetCollider, Transform boardBase)
    {
        if (targetCollider == null)
            return;

        if (!TryCalculateLocalRendererBounds(boardBase, targetCollider.transform, out Bounds bounds))
        {
            targetCollider.center = Vector3.zero;
            targetCollider.size = new Vector3(1.4f, 0.8f, 0.05f);
            return;
        }

        Vector3 size = bounds.size;
        float interactionDepth = Mathf.Clamp(size.z * 0.25f, 0.015f, 0.04f);
        float surfaceInset = Mathf.Min(0.025f, size.z * 0.25f);
        float interactionFront = bounds.max.z - surfaceInset;
        targetCollider.center = new Vector3(
            bounds.center.x,
            bounds.center.y,
            interactionFront - interactionDepth * 0.5f);
        targetCollider.size = new Vector3(
            Mathf.Max(0.1f, size.x * 0.9f),
            Mathf.Max(0.1f, size.y * 0.82f),
            interactionDepth);
    }

    private static bool TryCalculateLocalRendererBounds(
        Transform sourceRoot,
        Transform relativeTo,
        out Bounds bounds)
    {
        bounds = default;
        if (sourceRoot == null || relativeTo == null)
            return false;

        Renderer[] renderers = sourceRoot.GetComponentsInChildren<Renderer>(true);
        bool hasBounds = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null)
                continue;

            Bounds worldBounds = renderer.bounds;
            Vector3 min = worldBounds.min;
            Vector3 max = worldBounds.max;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 worldCorner = new Vector3(
                    (corner & 1) == 0 ? min.x : max.x,
                    (corner & 2) == 0 ? min.y : max.y,
                    (corner & 4) == 0 ? min.z : max.z);
                Vector3 localCorner = relativeTo.InverseTransformPoint(worldCorner);

                if (!hasBounds)
                {
                    bounds = new Bounds(localCorner, Vector3.zero);
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(localCorner);
                }
            }
        }

        return hasBounds;
    }

    private static void SetObjectReference(
        SerializedObject serializedObject,
        string propertyName,
        UnityEngine.Object value)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property != null)
            property.objectReferenceValue = value;
    }
}
