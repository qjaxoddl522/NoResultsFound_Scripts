using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class TitleSaveDataMenuController : MonoBehaviour
{
    [Header("Scene")]
    [SerializeField] private string gameSceneName = "OS";
    [SerializeField] private TitleMenuController titleMenuController;

    [Header("Buttons")]
    [SerializeField] private Button loadDataMenuButton;

    [Header("Selection UI")]
    [SerializeField] private GameObject loadDataSelectionRoot;
    [SerializeField] private TitleSaveSlotsView saveSlotsView;
    [SerializeField] private SaveDataItem autosaveItem;

    private readonly List<SaveDataItem> wiredSaveItems = new List<SaveDataItem>();
    private GameObject loadDismissAreaObject;
    private TitleLoadDismissArea loadDismissArea;
    private TitleButtonTextHoverFade loadButtonHoverVisual;

    private void Awake()
    {
        ResolveSceneReferences();
        WireButton();
        CloseLoadDataSelection();
        RefreshSaveDataState();
    }

    private void OnDisable()
    {
        if (loadDataMenuButton != null)
        {
            loadDataMenuButton.onClick.RemoveListener(OpenLoadDataSelection);
            loadDataMenuButton.onClick.RemoveListener(ToggleLoadDataSelection);
            loadDataMenuButton.onClick.RemoveListener(LoadAutosaveAndStartGame);
        }

        SetLoadButtonOpenVisual(false);
        UnwireSaveItems();
    }

    private void OnEnable()
    {
        ResolveSceneReferences();
        WireButton();
        RefreshSaveDataState();
    }

    public void RefreshSaveDataState()
    {
        ResolveSceneReferences();
        IReadOnlyList<GameSaveEntry> autosaves = GameSaveService.GetAutosaves();
        bool hasSaveData = autosaves.Count > 0;

        if (loadDataMenuButton != null)
        {
            loadDataMenuButton.gameObject.SetActive(hasSaveData);
            loadDataMenuButton.interactable = hasSaveData;
        }
        else
        {
            Debug.LogWarning($"{nameof(TitleSaveDataMenuController)} has no loadDataMenuButton reference.", this);
        }

        CloseLoadDataSelection();
        UnwireSaveItems();
    }

    private void WireButton()
    {
        if (loadDataMenuButton == null)
            return;

        loadDataMenuButton.onClick.RemoveListener(OpenLoadDataSelection);
        loadDataMenuButton.onClick.RemoveListener(ToggleLoadDataSelection);
        loadDataMenuButton.onClick.RemoveListener(LoadAutosaveAndStartGame);
        loadDataMenuButton.onClick.AddListener(LoadAutosaveAndStartGame);
    }

    public void ToggleLoadDataSelection()
    {
        LoadAutosaveAndStartGame();
    }

    public void OpenLoadDataSelection()
    {
        LoadAutosaveAndStartGame();
    }

    public void CloseLoadDataSelection()
    {
        ResolveSceneReferences();

        if (loadDataSelectionRoot != null)
            loadDataSelectionRoot.SetActive(false);

        if (loadDismissAreaObject != null)
            loadDismissAreaObject.SetActive(false);

        SetLoadButtonOpenVisual(false);
    }

    public void LoadAutosaveAndStartGame()
    {
        if (!GameSaveService.HasAutosave())
        {
            RefreshSaveDataState();
            Debug.LogWarning($"No autosave found at {GameSaveService.AutosavePath}");
            return;
        }

        if (string.IsNullOrWhiteSpace(gameSceneName))
        {
            Debug.LogWarning($"{nameof(TitleSaveDataMenuController)} has no game scene name.", this);
            return;
        }

        TitleMenuController titleMenu = ResolveTitleMenuController();
        if (titleMenu != null)
        {
            titleMenu.StartGameFromAutosave();
            return;
        }

        PlaygroundStartupRequest.RequestLoadAutosave();
        SceneManager.LoadScene(gameSceneName);
    }

    public void LoadSaveDataItemAndStartGame(SaveDataItem item)
    {
        if (item == null || item.SaveData == null)
        {
            RefreshSaveDataState();
            return;
        }

        TitleMenuController titleMenu = ResolveTitleMenuController();
        if (titleMenu != null)
        {
            Transform transitionScope = loadDataSelectionRoot != null
                ? loadDataSelectionRoot.transform
                : item.transform.parent;
            titleMenu.StartGameFromAutosave(item, transitionScope);
            return;
        }

        PlaygroundStartupRequest.RequestLoadSaveData(item.SavePath);
        SceneManager.LoadScene(gameSceneName);
    }

    public void DeleteAutosave()
    {
        GameSaveService.DeleteAutosave();
        RefreshSaveDataState();
    }

    public void DeleteSaveDataItem(SaveDataItem item)
    {
        if (item == null || string.IsNullOrWhiteSpace(item.SavePath))
            return;

        GameSaveService.DeleteAutosave();
        RefreshSaveDataState();
    }

    private void RefreshSaveItems(IReadOnlyList<GameSaveEntry> autosaves)
    {
        ResolveSceneReferences();
        UnwireSaveItems();

        if (saveSlotsView != null)
        {
            IReadOnlyList<SaveDataItem> items = saveSlotsView.Rebuild(autosaves);
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != null && items[i].SaveData != null)
                    WireSaveItem(items[i]);
            }

            return;
        }

        if (!IsSceneComponent(autosaveItem))
            return;

        bool hasSave = autosaves != null && autosaves.Count > 0;
        autosaveItem.gameObject.SetActive(hasSave);
        if (hasSave)
        {
            autosaveItem.Bind(autosaves[0].Path, autosaves[0].SaveData);
            WireSaveItem(autosaveItem);
        }
        else
        {
            autosaveItem.Clear();
        }
    }

    private void ResolveSceneReferences()
    {
        if (!IsSceneObject(loadDataSelectionRoot))
        {
            Transform loadTransform = FindDeepChild(transform, "Load");
            if (loadTransform == null)
                loadTransform = FindDeepChild(transform, "TitleLoadView");

            if (loadTransform != null && loadTransform.gameObject.scene.IsValid())
                loadDataSelectionRoot = loadTransform.gameObject;
        }

        if (!IsSceneComponent(autosaveItem) && IsSceneObject(loadDataSelectionRoot))
        {
            SaveDataItem sceneItem =
                loadDataSelectionRoot.GetComponentInChildren<SaveDataItem>(true);
            if (sceneItem != null)
                autosaveItem = sceneItem;
        }

        if (saveSlotsView == null && IsSceneObject(loadDataSelectionRoot))
            saveSlotsView = loadDataSelectionRoot.GetComponent<TitleSaveSlotsView>();
    }

    private void EnsureLoadDismissArea()
    {
        if (!IsSceneObject(loadDataSelectionRoot))
            return;

        Transform parent = loadDataSelectionRoot.transform.parent;
        if (parent == null)
            return;

        if (loadDismissAreaObject == null)
        {
            Transform existing = parent.Find("LoadDismissArea");
            if (existing != null)
                loadDismissAreaObject = existing.gameObject;
        }

        if (loadDismissAreaObject == null)
        {
            loadDismissAreaObject = new GameObject(
                "LoadDismissArea",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(TitleLoadDismissArea));
            loadDismissAreaObject.layer = parent.gameObject.layer;
            loadDismissAreaObject.transform.SetParent(parent, false);
        }

        RectTransform rectTransform =
            loadDismissAreaObject.transform as RectTransform;
        if (rectTransform != null)
        {
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
        }

        Image image = loadDismissAreaObject.GetComponent<Image>();
        if (image == null)
            image = loadDismissAreaObject.AddComponent<Image>();
        image.color = Color.clear;
        image.raycastTarget = true;

        loadDismissArea = loadDismissAreaObject.GetComponent<TitleLoadDismissArea>();
        if (loadDismissArea == null)
            loadDismissArea = loadDismissAreaObject.AddComponent<TitleLoadDismissArea>();

        loadDismissArea.Configure(
            loadDataMenuButton != null
                ? loadDataMenuButton.transform as RectTransform
                : null,
            CloseLoadDataSelection);
        MoveDismissAreaBehindLoadView();
        loadDismissAreaObject.SetActive(loadDataSelectionRoot.activeSelf);
    }

    private void MoveDismissAreaBehindLoadView()
    {
        if (loadDismissAreaObject == null || loadDataSelectionRoot == null)
            return;

        Transform dismissTransform = loadDismissAreaObject.transform;
        Transform loadTransform = loadDataSelectionRoot.transform;
        if (dismissTransform.parent != loadTransform.parent)
            return;

        int dismissIndex = dismissTransform.GetSiblingIndex();
        int loadIndex = loadTransform.GetSiblingIndex();
        if (dismissIndex == loadIndex - 1)
            return;

        dismissTransform.SetSiblingIndex(
            dismissIndex < loadIndex ? loadIndex - 1 : loadIndex);
    }

    private void SetLoadButtonOpenVisual(bool isOpen)
    {
        if (loadButtonHoverVisual == null && loadDataMenuButton != null)
        {
            loadButtonHoverVisual =
                loadDataMenuButton.GetComponent<TitleButtonTextHoverFade>();
        }

        if (loadButtonHoverVisual == null)
            return;

        if (isOpen)
            loadButtonHoverVisual.LockHoveredImmediate();
        else
            loadButtonHoverVisual.UnlockHoveredImmediate();
    }

    private static bool IsSceneObject(GameObject target)
    {
        return target != null && target.scene.IsValid();
    }

    private static bool IsSceneComponent(Component target)
    {
        return target != null && target.gameObject.scene.IsValid();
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

    private void WireSaveItem(SaveDataItem item)
    {
        if (item == null || wiredSaveItems.Contains(item))
            return;

        item.Selected -= HandleSaveDataItemSelected;
        item.Selected += HandleSaveDataItemSelected;
        item.DeleteRequested -= HandleSaveDataItemDeleteRequested;
        item.DeleteRequested += HandleSaveDataItemDeleteRequested;
        wiredSaveItems.Add(item);
    }

    private void UnwireSaveItems()
    {
        for (int i = 0; i < wiredSaveItems.Count; i++)
        {
            SaveDataItem item = wiredSaveItems[i];
            if (item == null)
                continue;

            item.Selected -= HandleSaveDataItemSelected;
            item.DeleteRequested -= HandleSaveDataItemDeleteRequested;
        }

        wiredSaveItems.Clear();
    }

    private void HandleSaveDataItemSelected(SaveDataItem item)
    {
        LoadSaveDataItemAndStartGame(item);
    }

    private void HandleSaveDataItemDeleteRequested(SaveDataItem item)
    {
        DeleteSaveDataItem(item);
    }

    private TitleMenuController ResolveTitleMenuController()
    {
        if (titleMenuController != null)
            return titleMenuController;

        titleMenuController = GetComponent<TitleMenuController>();
        if (titleMenuController != null)
            return titleMenuController;

        titleMenuController = GetComponentInParent<TitleMenuController>();
        if (titleMenuController != null)
            return titleMenuController;

        titleMenuController = FindFirstObjectByType<TitleMenuController>();
        return titleMenuController;
    }
}
