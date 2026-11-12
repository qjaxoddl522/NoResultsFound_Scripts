using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class OSStartMenuItem : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    [SerializeField] private OSProgramDefinition program;
    [SerializeField] private OSFileNodeSO fileNode;
    [SerializeField] private OSProgramManager programManager;
    [SerializeField] private OSFileNodeOpener fileNodeOpener;
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private Graphic backGraphic;
    private float hoverAlpha = 1f;
    private float targetBackAlpha;
    private bool usesCustomAction;
    private string customLabel = string.Empty;
    private Sprite customIcon;
    private Action customAction;
    private OSProgramDefinition displayNameProgramSource;
    private OSFileNodeSO displayNameFileSource;

    public event Action<OSStartMenuItem> Clicked;

    public OSProgramDefinition Program => ResolveProgram();
    public OSFileNodeSO FileNode => fileNode;

    private void Awake()
    {
        CacheReferences();
        CaptureHoverAlpha();
        RefreshView();
        SetBackAlpha(0f);
    }

    private void OnEnable()
    {
        CacheReferences();
        RefreshView();
        SubscribeDisplayName();
        targetBackAlpha = 0f;
        SetBackAlpha(0f);
    }

    private void OnDisable()
    {
        UnsubscribeDisplayName();
    }

    private void OnDestroy()
    {
        UnsubscribeDisplayName();
    }

    private void Update()
    {
        if (backGraphic == null)
            return;

        SetBackAlpha(targetBackAlpha);
    }

    public void Configure(OSProgramDefinition nextProgram, OSProgramManager manager)
    {
        Configure(null, nextProgram, manager);
    }

    public void Configure(OSFileNodeSO nextFileNode, OSProgramDefinition nextProgram, OSProgramManager manager)
    {
        program = nextProgram;
        fileNode = nextFileNode;
        programManager = manager;
        usesCustomAction = false;
        customLabel = string.Empty;
        customIcon = null;
        customAction = null;

        CacheReferences();
        RefreshView();
        SetBackAlpha(0f);
    }

    public void ConfigureAction(string label, Sprite icon, Action action)
    {
        program = null;
        fileNode = null;
        usesCustomAction = true;
        customLabel = label ?? string.Empty;
        customIcon = icon;
        customAction = action;

        CacheReferences();
        RefreshView();
        SetBackAlpha(0f);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        targetBackAlpha = hoverAlpha;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        targetBackAlpha = 0f;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData != null && eventData.button != PointerEventData.InputButton.Left)
            return;

        OpenProgram();
    }

    public void OpenProgram()
    {
        CacheReferences();

        if (usesCustomAction)
        {
            customAction?.Invoke();
            Clicked?.Invoke(this);
            return;
        }

        if (fileNode != null)
        {
            if (fileNodeOpener == null)
            {
                Debug.LogWarning("파일 노드를 열 OSFileNodeOpener를 찾지 못해 시작 메뉴 항목을 열 수 없음", this);
                return;
            }

            fileNodeOpener.OpenNode(fileNode);
            Clicked?.Invoke(this);
            return;
        }

        if (programManager == null)
        {
            Debug.LogWarning("Program Manager를 찾지 못해 시작 메뉴 항목을 열 수 없음", this);
            return;
        }

        OSProgramDefinition resolvedProgram = ResolveProgram();
        if (resolvedProgram == null)
        {
            Debug.LogWarning("시작 메뉴 항목에 프로그램 정의가 연결되어 있지 않음", this);
            return;
        }

        programManager.OpenProgram(resolvedProgram);
        Clicked?.Invoke(this);
    }

    private void CacheReferences()
    {
        if (programManager == null)
            programManager = FindFirstObjectByType<OSProgramManager>();

        ResolveFileNodeOpener();

        if (iconImage == null)
            iconImage = FindChildComponent<Image>("Image");

        if (nameText == null)
            nameText = FindChildComponent<TMP_Text>("Text");

        if (backGraphic == null)
            backGraphic = FindNamedChildComponent<Graphic>("Back");

        if (backGraphic == iconImage || backGraphic == nameText)
            backGraphic = null;
    }

    private void CaptureHoverAlpha()
    {
        if (backGraphic != null)
            hoverAlpha = backGraphic.color.a;
    }

    private void RefreshView()
    {
        if (iconImage != null)
        {
            Sprite icon = ResolveIcon();
            iconImage.sprite = icon;
            iconImage.enabled = icon != null;

            if (icon != null)
                SetIconAlpha(1f);
        }

        SubscribeDisplayName();
    }

    private void SetBackAlpha(float alpha)
    {
        if (backGraphic == null)
            return;

        Color color = backGraphic.color;
        color.a = Mathf.Clamp01(alpha);
        backGraphic.color = color;
    }

    private void SetIconAlpha(float alpha)
    {
        if (iconImage == null)
            return;

        Color color = iconImage.color;
        color.a = Mathf.Clamp01(alpha);
        iconImage.color = color;
    }

    private Sprite ResolveIcon()
    {
        if (usesCustomAction)
            return customIcon;

        if (fileNode != null)
        {
            if (fileNode is OSFolderSO folder)
                return folder.Icon != null ? folder.Icon : OSFileIconCatalog.ResolveDefaultFolderIcon();

            if (fileNode.Icon != null)
                return fileNode.Icon;

            OSProgramDefinition fileProgram = ResolveFileNodeProgram();
            if (fileProgram != null)
                return OSProgramIcon.FindIconSprite(fileProgram);
        }

        OSProgramDefinition resolvedProgram = ResolveProgram();
        return resolvedProgram != null ? OSProgramIcon.FindIconSprite(resolvedProgram) : null;
    }

    private OSProgramDefinition ResolveProgram()
    {
        OSProgramDefinition fileProgram = ResolveFileNodeProgram();
        return fileProgram != null ? fileProgram : program;
    }

    private OSProgramDefinition ResolveFileNodeProgram()
    {
        if (fileNode is OSProgramFileSO programFile && programFile.Program != null)
            return programFile.Program;

        return null;
    }

    private void SubscribeDisplayName()
    {
        if (usesCustomAction)
        {
            UnsubscribeDisplayName();
            UpdateDisplayNameLabel(customLabel);
            return;
        }

        if (fileNode != null)
        {
            if (displayNameFileSource == fileNode && displayNameProgramSource == null)
            {
                UpdateDisplayNameLabel(fileNode.DisplayName);
                return;
            }

            UnsubscribeDisplayName();
            displayNameFileSource = fileNode;
            displayNameFileSource.RegisterDisplayNameChanged(UpdateDisplayNameLabel);
            return;
        }

        OSProgramDefinition resolvedProgram = ResolveProgram();
        if (displayNameProgramSource == resolvedProgram && displayNameFileSource == null)
        {
            UpdateDisplayNameLabel(resolvedProgram != null ? resolvedProgram.DisplayName : string.Empty);
            return;
        }

        UnsubscribeDisplayName();
        displayNameProgramSource = resolvedProgram;

        if (displayNameProgramSource != null)
            displayNameProgramSource.RegisterDisplayNameChanged(UpdateDisplayNameLabel);
        else
            UpdateDisplayNameLabel(string.Empty);
    }

    private void UnsubscribeDisplayName()
    {
        if (displayNameFileSource != null)
            displayNameFileSource.UnregisterDisplayNameChanged(UpdateDisplayNameLabel);

        if (displayNameProgramSource != null)
            displayNameProgramSource.UnregisterDisplayNameChanged(UpdateDisplayNameLabel);

        displayNameFileSource = null;
        displayNameProgramSource = null;
    }

    private void UpdateDisplayNameLabel(string displayName)
    {
        if (nameText != null)
            nameText.text = displayName ?? string.Empty;
    }

    private void ResolveFileNodeOpener()
    {
        if (fileNodeOpener == null)
            fileNodeOpener = GetComponentInParent<OSFileNodeOpener>();

        if (fileNodeOpener == null)
            fileNodeOpener = FindFirstObjectByType<OSFileNodeOpener>();
    }

    private T FindChildComponent<T>(string childName) where T : Component
    {
        T namedComponent = FindNamedChildComponent<T>(childName);
        if (namedComponent != null)
            return namedComponent;

        return GetComponentInChildren<T>(true);
    }

    private T FindNamedChildComponent<T>(string childName) where T : Component
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i].name == childName && children[i].TryGetComponent(out T component))
                return component;
        }

        return null;
    }
}
