using System.Collections;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Button)), RequireComponent(typeof(Image))]
public class OSProgramIcon : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private OSProgramManager programManager;
    [SerializeField] private OSProgramDefinition program;
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text labelText;
    [Header("Desktop Selection")]
    [SerializeField] private Color selectedColor = new Color(0.303f, 0.393f, 0.906f, 0.42f);
    [SerializeField] private Vector2 nameSelectionPadding = new Vector2(8f, 4f);
    [Header("Org Chart Chat Submission")]
    [SerializeField] private bool enableOrgChartChatSubmission;
    [SerializeField] private OSProgramDefinition orgChartSubmissionProgram;
    [SerializeField] private float orgChartDragGhostAlpha = 0.85f;
    [SerializeField] private float orgChartDragGhostScale = 1f;
    [Header("Activate Scale Tween")]
    [SerializeField] private bool playScaleTweenOnEnable;
    [SerializeField] private float scaleTweenDuration = 0.35f;
    [SerializeField] private float scaleTweenStartScale = 0f;
    [SerializeField] private float scaleTweenOvershoot = 1.7f;

    private Button launchButton;
    private RectTransform orgChartDragGhost;
    private Canvas orgChartDragCanvas;
    private bool suppressNextLaunch;
    private bool orgChartDragActive;
    private Vector3 baseScale = Vector3.one;
    private bool baseScaleCaptured;
    private Coroutine scaleTween;
    private Image nameSelectionBackground;
    private Color iconDefaultColor = Color.white;
    private bool iconDefaultColorCaptured;
    private bool isSelected;
    private OSPointerClickRules.DoubleClickState doubleClickState;
    private OSProgramDefinition displayNameSource;
    private static OSProgramIcon selectedIcon;

    public static event Action<OSProgramIcon> ProgramIconAvailabilityChanged;
    public static event Action<OSProgramIcon, PointerEventData> OrgChartDragStarted;
    public static event Action<OSProgramIcon, PointerEventData> OrgChartDragMoved;
    public static event Action<OSProgramIcon, PointerEventData> OrgChartDragEnded;

    public OSProgramDefinition Program => program;
    public string SaveId => ResolveSaveId();
    public string SavePath => BuildHierarchyPath(transform);

    public Sprite IconSprite
    {
        get => program != null ? program.Icon : null;
    }

    private void Awake()
    {
        CaptureBaseScale();
        CacheComponents();
        BindLaunchButton();
        RefreshView();
    }

    private void OnEnable()
    {
        if (playScaleTweenOnEnable)
            StartScaleTween();

        RefreshView();
        SubscribeProgramDisplayName();
        ProgramIconAvailabilityChanged?.Invoke(this);
    }

    private void OnDisable()
    {
        FinishOrgChartDrag(null);
        UnsubscribeProgramDisplayName();
        OSPointerClickRules.ResetDoubleClick(ref doubleClickState);

        if (selectedIcon == this)
            selectedIcon = null;

        ProgramIconAvailabilityChanged?.Invoke(this);
    }

    private void OnDestroy()
    {
        FinishOrgChartDrag(null);
        UnsubscribeProgramDisplayName();

        if (launchButton != null)
            launchButton.onClick.RemoveListener(Launch);

    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        UnityEditor.EditorApplication.delayCall -= RefreshEditorPreview;
        UnityEditor.EditorApplication.delayCall += RefreshEditorPreview;
    }

    public void RefreshEditorPreview()
    {
        if (this == null || Application.isPlaying)
            return;

        if (labelText == null)
            labelText = GetComponentInChildren<TMP_Text>(true);

        string displayName = program != null ? program.DisplayName : string.Empty;
        UpdateProgramLabel(displayName);
    }
#endif

    private void CaptureBaseScale()
    {
        if (baseScaleCaptured)
            return;

        baseScale = transform.localScale;
        baseScaleCaptured = true;
    }

    private void StartScaleTween()
    {
        CaptureBaseScale();

        if (scaleTween != null)
        {
            StopCoroutine(scaleTween);
            scaleTween = null;
        }

        if (!isActiveAndEnabled)
        {
            transform.localScale = baseScale;
            return;
        }

        scaleTween = StartCoroutine(PlayScaleTween());
    }

    private IEnumerator PlayScaleTween()
    {
        float duration = Mathf.Max(0.01f, scaleTweenDuration);
        float elapsed = 0f;

        transform.localScale = baseScale * scaleTweenStartScale;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = EaseOutBack(t, scaleTweenOvershoot);
            transform.localScale = baseScale * Mathf.LerpUnclamped(scaleTweenStartScale, 1f, eased);
            yield return null;
        }

        transform.localScale = baseScale;
        scaleTween = null;
    }

    private static float EaseOutBack(float t, float overshoot)
    {
        float c1 = Mathf.Max(0f, overshoot);
        float c3 = c1 + 1f;
        float p = t - 1f;
        return 1f + c3 * p * p * p + c1 * p * p;
    }

    public void Launch()
    {
        if (suppressNextLaunch)
        {
            suppressNextLaunch = false;
            return;
        }

        if (programManager == null)
        {
            Debug.LogWarning("아이콘이 Program Manager에 연결되어 있지 않음", this);
            return;
        }

        if (program == null)
        {
            Debug.LogWarning("SO에 프로그램 프리팹이 없음", this);
            return;
        }

        programManager.OpenProgram(program);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!OSPointerClickRules.IsPrimaryClick(eventData))
            return;

        Select();

        if (OSPointerClickRules.RegisterDoubleClick(eventData, ref doubleClickState))
            Launch();
    }

    public void Select()
    {
        if (selectedIcon != null && selectedIcon != this)
            selectedIcon.SetSelected(false);

        selectedIcon = this;
        SetSelected(true);
    }

    public static void ClearSelection()
    {
        if (selectedIcon == null)
            return;

        selectedIcon.SetSelected(false);
        selectedIcon = null;
    }

    public bool TryGetOrgChartSubmissionProgram(out OSProgramDefinition submissionProgram)
    {
        submissionProgram = null;

        bool canSubmitOrgChart = enableOrgChartChatSubmission
            || orgChartSubmissionProgram != null
            || (Program != null && Program.IsOrgChartSubmissionProgram);

        if (!canSubmitOrgChart)
            return false;

        submissionProgram = orgChartSubmissionProgram != null ? orgChartSubmissionProgram : Program;
        return submissionProgram != null;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (eventData != null && eventData.button != PointerEventData.InputButton.Left)
            return;

        if (!TryGetOrgChartSubmissionProgram(out _))
            return;

        CreateOrgChartDragGhost(eventData);
        suppressNextLaunch = true;
        orgChartDragActive = true;
        OrgChartDragStarted?.Invoke(this, eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!orgChartDragActive)
            return;

        if (orgChartDragGhost != null)
            MoveOrgChartDragGhost(eventData);

        OrgChartDragMoved?.Invoke(this, eventData);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        FinishOrgChartDrag(eventData);
    }

    private void FinishOrgChartDrag(PointerEventData eventData)
    {
        bool notifyDragEnded = orgChartDragActive;
        orgChartDragActive = false;

        if (notifyDragEnded)
            OrgChartDragEnded?.Invoke(this, eventData);

        if (orgChartDragGhost != null)
        {
            Destroy(orgChartDragGhost.gameObject);
            orgChartDragGhost = null;
        }

        orgChartDragCanvas = null;
    }

    public OSProgramIconSnapshot ExportSnapshot()
    {
        return new OSProgramIconSnapshot
        {
            iconSaveId = SaveId,
            hierarchyPath = SavePath,
            active = gameObject.activeSelf,
            manualNotification = false
        };
    }

    public void ImportSnapshot(OSProgramIconSnapshot snapshot)
    {
        if (snapshot == null)
            return;

        gameObject.SetActive(snapshot.active);
    }

    public void ShowAlert(string message)
    {
        if (AlertManager.Instance == null)
        {
            Debug.LogWarning("알림을 띄울 AlertManager가 없음", this);
            return;
        }

        AlertManager.Instance.ShowProgramAlert(Program, IconSprite, message);
    }

    public void ActivateAndShowAlert(string message)
    {
        gameObject.SetActive(true);
        ShowAlert(message);
    }

    private void CacheComponents()
    {
        if (programManager == null)
            programManager = FindFirstObjectByType<OSProgramManager>();

        if (launchButton == null)
            launchButton = GetComponent<Button>();

        if (iconImage == null)
            iconImage = GetComponent<Image>();

        if (iconImage != null && !iconDefaultColorCaptured)
        {
            iconDefaultColor = iconImage.color;
            iconDefaultColorCaptured = true;
        }

        if (labelText == null)
            labelText = GetComponentInChildren<TMP_Text>(true);

    }

    private void CreateOrgChartDragGhost(PointerEventData eventData)
    {
        CacheComponents();

        if (iconImage == null || iconImage.sprite == null)
            return;

        orgChartDragCanvas = GetComponentInParent<Canvas>();

        if (orgChartDragCanvas == null)
            return;

        GameObject ghostObject = new GameObject("OrgChartSubmissionDragGhost", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
        ghostObject.transform.SetParent(orgChartDragCanvas.transform, false);
        ghostObject.transform.SetAsLastSibling();

        orgChartDragGhost = ghostObject.GetComponent<RectTransform>();

        RectTransform sourceRect = transform as RectTransform;
        Vector2 size = sourceRect != null ? sourceRect.rect.size : new Vector2(64f, 64f);
        orgChartDragGhost.sizeDelta = size * Mathf.Max(0.01f, orgChartDragGhostScale);

        Image ghostImage = ghostObject.GetComponent<Image>();
        ghostImage.sprite = iconImage.sprite;
        ghostImage.preserveAspect = true;
        ghostImage.raycastTarget = false;

        CanvasGroup canvasGroup = ghostObject.GetComponent<CanvasGroup>();
        canvasGroup.alpha = Mathf.Clamp01(orgChartDragGhostAlpha);
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        MoveOrgChartDragGhost(eventData);
    }

    private void MoveOrgChartDragGhost(PointerEventData eventData)
    {
        if (eventData == null || orgChartDragGhost == null || orgChartDragCanvas == null)
            return;

        RectTransform canvasRect = orgChartDragCanvas.transform as RectTransform;

        if (canvasRect == null)
            return;

        Camera eventCamera = orgChartDragCanvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null
            : orgChartDragCanvas.worldCamera;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, eventData.position, eventCamera, out Vector2 localPoint))
            orgChartDragGhost.anchoredPosition = localPoint;
    }

    private void BindLaunchButton()
    {
        if (launchButton == null)
            return;

        launchButton.onClick.RemoveListener(Launch);
    }

    private static Transform FindChildByName(Transform root, string childName)
    {
        if (root == null)
            return null;

        Transform[] children = root.GetComponentsInChildren<Transform>(true);

        for (int i = 0; i < children.Length; i++)
        {
            if (children[i].name == childName)
                return children[i];
        }

        return null;
    }

    private void RefreshView()
    {
        Sprite sprite = IconSprite;
        if (iconImage != null)
        {
            iconImage.sprite = sprite;
            if (!iconDefaultColorCaptured)
            {
                iconDefaultColor = iconImage.color;
                iconDefaultColorCaptured = true;
            }

            if (sprite == null)
            {
                Color transparent = iconDefaultColor;
                transparent.a = 0f;
                iconImage.color = transparent;
            }
            else
            {
                iconImage.color = iconDefaultColor;
            }
        }

        SubscribeProgramDisplayName();

        SetSelected(isSelected);
    }

    public void RefreshProgramPresentation()
    {
        UnsubscribeProgramDisplayName();
        RefreshView();
    }

    private void SubscribeProgramDisplayName()
    {
        if (displayNameSource == program)
        {
            RefreshProgramLabel();
            return;
        }

        UnsubscribeProgramDisplayName();
        displayNameSource = program;

        if (displayNameSource != null)
            displayNameSource.RegisterDisplayNameChanged(UpdateProgramLabel);
        else
            UpdateProgramLabel(string.Empty);
    }

    private void UnsubscribeProgramDisplayName()
    {
        if (displayNameSource != null)
            displayNameSource.UnregisterDisplayNameChanged(UpdateProgramLabel);

        displayNameSource = null;
    }

    private void RefreshProgramLabel()
    {
        UpdateProgramLabel(displayNameSource != null ? displayNameSource.DisplayName : string.Empty);
    }

    private void UpdateProgramLabel(string displayName)
    {
        if (labelText == null)
            return;

        labelText.text = displayName ?? string.Empty;
        UpdateSelectionBackground();
    }

    private void SetSelected(bool selected)
    {
        isSelected = selected;
        EnsureSelectionBackground();
        UpdateSelectionBackground();

        if (iconImage != null)
        {
            Color iconColor = iconImage.sprite == null
                ? new Color(iconDefaultColor.r, iconDefaultColor.g, iconDefaultColor.b, 0f)
                : (selected ? selectedColor : iconDefaultColor);
            if (selected)
                iconColor.a = iconImage.sprite == null ? 0f : 1f;

            iconImage.color = iconColor;
        }

        if (nameSelectionBackground != null)
        {
            nameSelectionBackground.color = selectedColor;
            nameSelectionBackground.gameObject.SetActive(selected);
        }
    }

    private void EnsureSelectionBackground()
    {
        if (nameSelectionBackground != null || labelText == null)
            return;

        nameSelectionBackground = CreateSelectionBackground("NameSelection", labelText.rectTransform);
    }

    private Image CreateSelectionBackground(string objectName, RectTransform target)
    {
        if (target == null || target.parent == null)
            return null;

        GameObject selectionObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        selectionObject.layer = gameObject.layer;

        RectTransform selectionRect = selectionObject.GetComponent<RectTransform>();
        selectionRect.SetParent(target.parent, false);
        selectionRect.SetSiblingIndex(target.GetSiblingIndex());

        Image image = selectionObject.GetComponent<Image>();
        image.color = selectedColor;
        image.raycastTarget = false;
        image.gameObject.SetActive(false);

        ApplySelectionRect(selectionRect, GetRectCenterInParent(target, selectionRect.parent as RectTransform), target.rect.size);
        return image;
    }

    private void UpdateSelectionBackground()
    {
        if (labelText == null || nameSelectionBackground == null)
            return;

        Canvas.ForceUpdateCanvases();
        labelText.ForceMeshUpdate();
        CopyTextRect(labelText, nameSelectionBackground.rectTransform, nameSelectionPadding);
    }

    private static void CopyTextRect(TMP_Text source, RectTransform target, Vector2 padding)
    {
        if (source == null || target == null)
            return;

        RectTransform sourceRect = source.rectTransform;
        Vector2 sourceSize = sourceRect.rect.size;
        Vector2 preferred = source.GetPreferredValues(source.text, sourceSize.x, 0f);
        Vector2 size = new Vector2(
            Mathf.Min(Mathf.Max(1f, preferred.x), Mathf.Max(1f, sourceSize.x)),
            Mathf.Min(Mathf.Max(1f, preferred.y), Mathf.Max(1f, sourceSize.y)));

        ApplySelectionRect(target, GetRectCenterInParent(sourceRect, target.parent as RectTransform), size + padding);
        target.localRotation = sourceRect.localRotation;
        target.localScale = sourceRect.localScale;
    }

    private static void ApplySelectionRect(RectTransform target, Vector2 anchoredCenter, Vector2 size)
    {
        target.anchorMin = new Vector2(0.5f, 0.5f);
        target.anchorMax = new Vector2(0.5f, 0.5f);
        target.pivot = new Vector2(0.5f, 0.5f);
        target.anchoredPosition = anchoredCenter;
        target.sizeDelta = size;
    }

    private static Vector2 GetRectCenterInParent(RectTransform source, RectTransform parent)
    {
        if (source == null || parent == null)
            return Vector2.zero;

        Vector3[] corners = new Vector3[4];
        source.GetWorldCorners(corners);

        Vector2 min = parent.InverseTransformPoint(corners[0]);
        Vector2 max = min;

        for (int i = 1; i < corners.Length; i++)
        {
            Vector2 point = parent.InverseTransformPoint(corners[i]);
            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }

        return (min + max) * 0.5f;
    }

    private string ResolveSaveId()
    {
        if (program != null)
            return $"program:{program.SaveId}";

        return string.Empty;
    }

    private static string BuildHierarchyPath(Transform target)
    {
        if (target == null)
            return string.Empty;

        string path = target.name;
        Transform parent = target.parent;

        while (parent != null)
        {
            path = $"{parent.name}/{path}";
            parent = parent.parent;
        }

        return path;
    }

    public static Sprite FindIconSprite(OSProgramDefinition program)
    {
        return program != null ? program.Icon : null;
    }
}

#if UNITY_EDITOR
[UnityEditor.InitializeOnLoad]
internal static class OSProgramIconEditorPreviewUpdater
{
    private static bool refreshQueued;

    static OSProgramIconEditorPreviewUpdater()
    {
        UnityEditor.EditorApplication.hierarchyChanged += QueueRefresh;
        UnityEditor.EditorApplication.projectChanged += QueueRefresh;
        UnityEditor.Undo.undoRedoPerformed += QueueRefresh;
        UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
        QueueRefresh();
    }

    private static void HandleSelectedLocaleChanged(UnityEngine.Localization.Locale _)
    {
        QueueRefresh();
    }

    private static void QueueRefresh()
    {
        if (refreshQueued || Application.isPlaying || UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        refreshQueued = true;
        UnityEditor.EditorApplication.delayCall += RefreshLoadedIcons;
    }

    private static void RefreshLoadedIcons()
    {
        refreshQueued = false;

        if (Application.isPlaying || UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        OSProgramIcon[] icons = Resources.FindObjectsOfTypeAll<OSProgramIcon>();
        for (int i = 0; i < icons.Length; i++)
        {
            OSProgramIcon icon = icons[i];
            if (icon == null || !icon.gameObject.scene.IsValid())
                continue;

            icon.RefreshEditorPreview();
        }

        UnityEditor.SceneView.RepaintAll();
    }
}
#endif
