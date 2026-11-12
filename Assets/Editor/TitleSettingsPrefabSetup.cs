using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[InitializeOnLoad]
internal static class TitleSettingsPrefabSetup
{
    private const string TitleScenePath = "Assets/Scenes/TitleScene.unity";
    private const string PrefabPath = "Assets/Prefabs/Title/TitleSettingsView.prefab";
    private const string SessionKey = "Darkweb.TitleSettingsPrefabSetup.Completed";

    static TitleSettingsPrefabSetup()
    {
        EditorApplication.delayCall += TryAutomaticSetup;
    }

    [MenuItem("Tools/Darkweb/Title/Reconnect Settings Prefab")]
    private static void ReconnectFromMenu()
    {
        RunSetup(true);
    }

    private static void TryAutomaticSetup()
    {
        if (SessionState.GetBool(SessionKey, false))
            return;

        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.playModeStateChanged -= HandlePlayModeStateChanged;
            EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
            return;
        }

        RunSetup(false);
    }

    private static void HandlePlayModeStateChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode)
            return;

        EditorApplication.playModeStateChanged -= HandlePlayModeStateChanged;
        EditorApplication.delayCall += TryAutomaticSetup;
    }

    private static void RunSetup(bool logWhenAlreadyReady)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Exit Play Mode before reconnecting the title settings prefab.");
            return;
        }

        Scene titleScene = SceneManager.GetSceneByPath(TitleScenePath);
        bool openedForSetup = !titleScene.IsValid() || !titleScene.isLoaded;

        try
        {
            if (openedForSetup)
                titleScene = EditorSceneManager.OpenScene(TitleScenePath, OpenSceneMode.Additive);

            TitleMenuController titleMenu = FindInScene<TitleMenuController>(titleScene);
            if (titleMenu == null)
                throw new MissingReferenceException("TitleScene has no TitleMenuController.");

            GameObject titleMenuObject = titleMenu.gameObject;
            TitleSettingsMenuController settingsController =
                titleMenuObject.GetComponent<TitleSettingsMenuController>();
            if (settingsController == null)
                settingsController = titleMenuObject.AddComponent<TitleSettingsMenuController>();

            RectTransform titleCanvas = FindDeepChild(titleMenuObject.transform, "TitleMenuCanvas") as RectTransform;
            RectTransform mainMenu = FindDeepChild(titleCanvas, "Menu") as RectTransform;
            if (titleCanvas == null || mainMenu == null)
                throw new MissingReferenceException("TitleScene is missing TitleMenuCanvas/Menu.");

            CanvasGroup mainMenuGroup = mainMenu.GetComponent<CanvasGroup>();
            if (mainMenuGroup == null)
                mainMenuGroup = mainMenu.gameObject.AddComponent<CanvasGroup>();

            TitleSaveDataMenuController saveDataController =
                titleMenuObject.GetComponent<TitleSaveDataMenuController>();
            Transform developersTransform = FindDeepChild(titleCanvas, "DevelopersPanel");
            Transform settingsButtonTransform = FindDeepChild(titleCanvas, "SettingButton");
            Button settingsButton = settingsButtonTransform != null
                ? settingsButtonTransform.GetComponent<Button>()
                : null;

            settingsController.EditorAssignSceneReferences(
                titleCanvas,
                mainMenu,
                mainMenuGroup,
                saveDataController,
                developersTransform != null ? developersTransform.gameObject : null,
                settingsButton);

            GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            RectTransform viewInstance = FindDirectChild(titleCanvas, "TitleSettingsView") as RectTransform;

            if (prefabAsset == null)
            {
                if (viewInstance == null)
                    viewInstance = settingsController.EditorCreateSettingsView();

                if (viewInstance == null)
                    throw new MissingReferenceException("Could not construct TitleSettingsView for prefab creation.");

                GameObject connectedInstance = PrefabUtility.SaveAsPrefabAssetAndConnect(
                    viewInstance.gameObject,
                    PrefabPath,
                    InteractionMode.AutomatedAction);
                if (connectedInstance == null)
                    throw new UnityException("Could not save TitleSettingsView prefab.");

                viewInstance = connectedInstance.GetComponent<RectTransform>();
                prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            }
            else if (!IsInstanceOfPrefab(viewInstance, prefabAsset))
            {
                if (viewInstance != null)
                    Object.DestroyImmediate(viewInstance.gameObject);

                GameObject instance = PrefabUtility.InstantiatePrefab(prefabAsset, titleCanvas) as GameObject;
                if (instance == null)
                    throw new UnityException("Could not instantiate TitleSettingsView prefab.");

                viewInstance = instance.GetComponent<RectTransform>();
            }

            Stretch(viewInstance);
            viewInstance.SetSiblingIndex(Mathf.Min(mainMenu.GetSiblingIndex() + 1, titleCanvas.childCount - 1));
            settingsController.EditorAssignSettingsView(viewInstance);

            SerializedObject titleMenuSerialized = new SerializedObject(titleMenu);
            SerializedProperty settingsControllerProperty =
                titleMenuSerialized.FindProperty("settingsMenuController");
            if (settingsControllerProperty != null)
                settingsControllerProperty.objectReferenceValue = settingsController;
            titleMenuSerialized.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(mainMenuGroup);
            EditorUtility.SetDirty(settingsController);
            EditorUtility.SetDirty(titleMenu);
            EditorSceneManager.MarkSceneDirty(titleScene);
            EditorSceneManager.SaveScene(titleScene);
            AssetDatabase.SaveAssets();

            SessionState.SetBool(SessionKey, true);
            if (logWhenAlreadyReady || prefabAsset != null)
                Debug.Log($"Title settings prefab is editable at {PrefabPath}", prefabAsset);
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception);
        }
        finally
        {
            if (openedForSetup && titleScene.IsValid() && titleScene.isLoaded)
                EditorSceneManager.CloseScene(titleScene, true);
        }
    }

    private static bool IsInstanceOfPrefab(RectTransform instance, GameObject prefabAsset)
    {
        if (instance == null || prefabAsset == null)
            return false;

        Object source = PrefabUtility.GetCorrespondingObjectFromSource(instance.gameObject);
        return source == prefabAsset;
    }

    private static T FindInScene<T>(Scene scene) where T : Component
    {
        if (!scene.IsValid() || !scene.isLoaded)
            return null;

        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            T component = roots[i].GetComponentInChildren<T>(true);
            if (component != null)
                return component;
        }

        return null;
    }

    private static Transform FindDirectChild(Transform root, string childName)
    {
        if (root == null)
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == childName)
                return child;
        }

        return null;
    }

    private static Transform FindDeepChild(Transform root, string childName)
    {
        if (root == null)
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == childName)
                return child;

            Transform found = FindDeepChild(child, childName);
            if (found != null)
                return found;
        }

        return null;
    }

    private static void Stretch(RectTransform rect)
    {
        if (rect == null)
            return;

        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.zero;
    }
}
