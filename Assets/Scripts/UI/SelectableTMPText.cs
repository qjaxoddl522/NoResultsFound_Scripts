using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(TMP_Text))]
public sealed class SelectableTMPText : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private static readonly StringBuilder CopyBuilder = new StringBuilder();
    private static readonly List<RaycastResult> RaycastResults = new List<RaycastResult>(16);
    private static readonly List<SelectableTMPText> Instances = new List<SelectableTMPText>();
    private static readonly HashSet<SelectableTMPText> RegisteredInstances = new HashSet<SelectableTMPText>();
    private static SelectableTMPText activeSelection;
    private static TMP_Text pendingEnsureText;
    private static RectTransform pendingEnsureContentRoot;
    private static PointerEventData pointerEventData;
    private static EventSystem pointerEventSystem;

    [SerializeField] private TMP_Text targetText;
    [SerializeField] private Color32 highlightColor = new Color32(36, 92, 160, 155);
    [Tooltip("When enabled, the highlight padding grows or shrinks with the selected text size.")]
    [SerializeField] private bool scaleHighlightPaddingWithFontSize = true;
    [SerializeField] private Vector2 highlightPadding = new Vector2(1.5f, 1f);
    [SerializeField, Min(1f)] private float highlightPaddingReferenceFontSize = 14f;
    [SerializeField] private Vector2 selectionHitPadding = new Vector2(1f, 5f);
    [SerializeField] private SelectableTMPHighlightGraphic highlightGraphic;

    private readonly List<Rect> highlightRects = new List<Rect>();
    private Rect[] cachedLocalCharacterBounds = Array.Empty<Rect>();
    private int[] cachedCharacterBoundsVersions = Array.Empty<int>();
    private string sourceText = string.Empty;
    private string renderedText = string.Empty;
    private string cachedSelectionText = string.Empty;
    private string cachedSelectionPlainText = string.Empty;
    private RectTransform cachedSelectableContentRoot;
    private TMP_TextInfo cachedSelectionTextInfo;
    private Rect cachedSelectionLocalBounds;
    private Rect cachedSelectionScreenBounds;
    private Matrix4x4 cachedTextLocalToWorldMatrix;
    private Matrix4x4 cachedCameraWorldToCameraMatrix;
    private Matrix4x4 cachedCameraProjectionMatrix;
    private Rect cachedCameraPixelRect;
    private Vector2 cachedTextRectSize;
    private Camera cachedEventCamera;
    private int cachedSelectionCharacterCount;
    private int characterBoundsCacheVersion;
    private int selectionCacheUsers;
    private bool hasCachedSelectionLocalBounds;
    private bool hasCachedSelectionScreenBounds;
    private bool hasCachedSelectionPlainText;
    private int anchorCharacterIndex = -1;
    private int focusCharacterIndex = -1;
    private bool allowSelectionInsideSelectableControl;
    private bool dragging;
    private bool hasSelection;

    public bool IsSelectionInUse => dragging || hasSelection || selectionCacheUsers > 0;

    private void Awake()
    {
        CacheReferences();
    }

    private void OnEnable()
    {
        CacheReferences();
        if (targetText == pendingEnsureText && pendingEnsureContentRoot != null)
            cachedSelectableContentRoot = pendingEnsureContentRoot;

        if (!TryResolveSelectableContentRoot(allowSelectionInsideSelectableControl, out _))
        {
            if (targetText != null)
                targetText.raycastTarget = false;

            return;
        }

        RegisterInstance(this);
    }

    private void OnDisable()
    {
        HideHighlight();
        UnregisterInstance(this);
        selectionCacheUsers = 0;
        InvalidateDragSelectionCache();

        if (activeSelection == this)
            activeSelection = null;
    }

    private void OnTransformParentChanged()
    {
        cachedSelectableContentRoot = null;
        InvalidateDragSelectionCache();
    }

    private void Update()
    {
        if (activeSelection != this || !hasSelection)
            return;

        if (Input.GetMouseButtonDown(0) && ShouldClearSelectionForPointerDown())
        {
            ClearSelection();
            return;
        }

        if (IsControlPressed() && Input.GetKeyDown(KeyCode.C))
            CopySelectionToClipboard();

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            GameplayModalEscapeGate.Consume();
            ClearSelection();
        }
    }

    public static SelectableTMPText Ensure(TMP_Text text, bool allowSelectableControl = false)
    {
        if (text == null)
            return null;

        if (IsTextSelectionDisabled(text.transform)
            || (!allowSelectableControl && IsInsideSelectableControl(text.transform)))
        {
            text.raycastTarget = false;
            return null;
        }

        SelectableTMPText selectable = text.GetComponent<SelectableTMPText>();
        RectTransform contentRoot;
        bool effectiveAllowSelectableControl = allowSelectableControl
            || (selectable != null && selectable.allowSelectionInsideSelectableControl);
        bool hasContentRoot = selectable != null
            ? selectable.TryResolveSelectableContentRoot(effectiveAllowSelectableControl, out contentRoot)
            : TryGetSelectableScrollContentRoot(text.transform, effectiveAllowSelectableControl, out contentRoot);
        if (!hasContentRoot)
            return null;

        if (selectable == null)
        {
            pendingEnsureText = text;
            pendingEnsureContentRoot = contentRoot;
            try
            {
                selectable = text.gameObject.AddComponent<SelectableTMPText>();
            }
            finally
            {
                pendingEnsureText = null;
                pendingEnsureContentRoot = null;
            }
        }

        selectable.allowSelectionInsideSelectableControl |= allowSelectableControl;
        selectable.Configure(text, contentRoot);

        if (selectable.isActiveAndEnabled)
            RegisterInstance(selectable);

        return selectable;
    }

    public static IReadOnlyList<SelectableTMPText> GetInstances()
    {
        return Instances;
    }

    private static void RegisterInstance(SelectableTMPText selectable)
    {
        if (selectable != null && RegisteredInstances.Add(selectable))
            Instances.Add(selectable);
    }

    private static void UnregisterInstance(SelectableTMPText selectable)
    {
        if (selectable != null && RegisteredInstances.Remove(selectable))
            Instances.Remove(selectable);
    }

    public static void ClearAllSelections()
    {
        for (int i = Instances.Count - 1; i >= 0; i--)
        {
            if (Instances[i] != null)
                Instances[i].ClearSelection();
        }

        activeSelection = null;
    }

    public static bool IsInProgramContent(Transform target)
    {
        if (IsTextSelectionDisabled(target) || IsInsideSelectableControl(target))
            return false;

        return TryGetSelectableScrollContentRoot(target, out _);
    }

    public static bool IsInSelectableTextProgram(Transform target)
    {
        return target != null
            && (target.GetComponentInParent<ChatScenarioView>() != null
                || target.GetComponentInParent<ProgramBrowserController>() != null);
    }

    public static bool TryGetSelectableScrollContentRoot(Transform target, out RectTransform contentRoot)
    {
        return TryGetSelectableScrollContentRoot(target, false, out contentRoot);
    }

    private static bool TryGetSelectableScrollContentRoot(
        Transform target,
        bool allowSelectableControl,
        out RectTransform contentRoot)
    {
        contentRoot = null;

        if (target == null)
            return false;

        if (IsTextSelectionDisabled(target)
            || (!allowSelectableControl && IsInsideSelectableControl(target)))
            return false;

        OSProgramWindow window = target.GetComponentInParent<OSProgramWindow>();
        if (window == null)
            return false;

        if (!IsInSelectableTextProgram(target))
            return false;

        ScrollRect[] scrollRects = window.GetComponentsInChildren<ScrollRect>(true);
        for (int i = 0; i < scrollRects.Length; i++)
        {
            ScrollRect scrollRect = scrollRects[i];
            if (scrollRect == null || scrollRect.content == null)
                continue;

            if (!IsInWindowContent(scrollRect.transform, window))
                continue;

            if (!target.IsChildOf(scrollRect.content))
                continue;

            contentRoot = scrollRect.content;
            return true;
        }

        return false;
    }

    private bool TryResolveSelectableContentRoot(
        bool allowSelectableControl,
        out RectTransform contentRoot)
    {
        contentRoot = null;
        if (targetText == null
            || IsTextSelectionDisabled(targetText.transform)
            || (!allowSelectableControl && IsInsideSelectableControl(targetText.transform)))
        {
            return false;
        }

        if (cachedSelectableContentRoot != null
            && targetText.transform.IsChildOf(cachedSelectableContentRoot))
        {
            contentRoot = cachedSelectableContentRoot;
            return true;
        }

        if (!TryGetSelectableScrollContentRoot(
                targetText.transform,
                allowSelectableControl,
                out contentRoot))
        {
            cachedSelectableContentRoot = null;
            return false;
        }

        cachedSelectableContentRoot = contentRoot;
        return true;
    }

    public static bool IsTextSelectionDisabled(Transform target)
    {
        return target != null
            && target.GetComponentInParent<OSDisableTextSelection>() != null;
    }

    public void Configure(TMP_Text text, RectTransform contentRoot = null)
    {
        if (targetText != text)
            cachedSelectableContentRoot = null;

        targetText = text != null ? text : targetText;
        if (contentRoot != null)
            cachedSelectableContentRoot = contentRoot;

        CacheReferences();
    }

    public bool BeginDragSelectionCache()
    {
        CacheReferences();

        if (targetText == null || !IsDocumentSelectable())
            return false;

        selectionCacheUsers++;
        if (selectionCacheUsers > 1 && IsDragSelectionCacheValid())
            return true;

        RebuildDragSelectionCache();
        if (IsDragSelectionCacheValid())
            return true;

        selectionCacheUsers = Mathf.Max(0, selectionCacheUsers - 1);
        return false;
    }

    public void EndDragSelectionCache()
    {
        if (selectionCacheUsers > 0)
            selectionCacheUsers--;

        if (selectionCacheUsers > 0)
            return;

        InvalidateDragSelectionCache();
    }

    public bool IsPointerOverCharacter(Vector2 screenPosition, Camera eventCamera)
    {
        CacheReferences();

        if (targetText == null || !IsInProgramContent(targetText.transform))
            return false;

        TMP_TextInfo textInfo;
        if (!TryGetCachedSelectionTextInfo(out textInfo))
        {
            targetText.ForceMeshUpdate();
            textInfo = targetText.textInfo;
        }

        if (textInfo == null || textInfo.characterCount <= 0)
            return false;

        int characterIndex = TMP_TextUtilities.FindIntersectingCharacter(
            targetText,
            screenPosition,
            eventCamera,
            false);

        if (characterIndex >= 0 && characterIndex < textInfo.characterCount)
            return true;

        return RectTransformUtility.ScreenPointToLocalPointInRectangle(
                targetText.rectTransform,
                screenPosition,
                eventCamera,
                out Vector2 localPoint)
            && IsPointerOverLineTextRange(textInfo, localPoint);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!OSPointerClickRules.IsPrimaryClick(eventData))
            return;

        CacheReferences();

        if (targetText == null
            || !IsInProgramContent(targetText.transform)
            || IsInsideSelectableControl()
            || IsDocumentSelectable())
        {
            anchorCharacterIndex = -1;
            return;
        }

        if (activeSelection != null && activeSelection != this)
            activeSelection.ClearSelection();
        else if (activeSelection == this && hasSelection)
            ClearSelection();

        activeSelection = this;
        RefreshSourceTextFromTarget();
        anchorCharacterIndex = FindCharacterIndex(eventData);
        focusCharacterIndex = anchorCharacterIndex;
        dragging = false;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (!OSPointerClickRules.IsPrimaryClick(eventData) || anchorCharacterIndex < 0 || IsInsideSelectableControl())
            return;

        dragging = true;
        BeginDragSelectionCache();
        focusCharacterIndex = FindCharacterIndex(eventData);
        ApplySelection();
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!dragging || anchorCharacterIndex < 0 || IsInsideSelectableControl())
            return;

        focusCharacterIndex = FindCharacterIndex(eventData);
        ApplySelection();
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        dragging = false;
        EndDragSelectionCache();
    }

    public void ClearSelection()
    {
        if (!hasSelection)
            return;

        if (targetText != null)
            targetText.text = sourceText;

        HideHighlight();
        renderedText = sourceText;
        hasSelection = false;
        anchorCharacterIndex = -1;
        focusCharacterIndex = -1;

        if (activeSelection == this)
            activeSelection = null;
    }

    public bool IsDocumentSelectable()
    {
        CacheReferences();

        return targetText != null
            && isActiveAndEnabled
            && targetText.gameObject.activeInHierarchy
            && TryResolveSelectableContentRoot(allowSelectionInsideSelectableControl, out _);
    }

    public bool TryGetScreenBounds(out Rect screenBounds)
    {
        screenBounds = default;

        CacheReferences();

        if (targetText == null || !targetText.gameObject.activeInHierarchy)
            return false;

        if (TryGetCachedSelectionScreenBounds(out screenBounds))
            return true;

        RefreshSourceTextFromTarget();
        targetText.text = sourceText;
        targetText.ForceMeshUpdate();

        TMP_TextInfo textInfo = targetText.textInfo;
        if (textInfo != null && textInfo.characterCount > 0)
            return TryBuildScreenBounds(textInfo, 0, textInfo.characterCount - 1, out screenBounds);

        RectTransform rectTransform = targetText.rectTransform;
        if (rectTransform == null)
            return false;

        Vector3[] corners = new Vector3[4];
        rectTransform.GetWorldCorners(corners);

        Camera eventCamera = GetEventCamera();
        Vector2 min = RectTransformUtility.WorldToScreenPoint(eventCamera, corners[0]);
        Vector2 max = min;

        for (int i = 1; i < corners.Length; i++)
        {
            Vector2 point = RectTransformUtility.WorldToScreenPoint(eventCamera, corners[i]);
            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }

        screenBounds = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        return screenBounds.width > 0.01f && screenBounds.height > 0.01f;
    }

    public bool OverlapsScreenRect(Rect screenRect)
    {
        return TryGetSelectionTextInfo(out TMP_TextInfo textInfo)
            && (TryGetCachedSelectionScreenBounds(out Rect textBounds)
                || TryBuildScreenBounds(textInfo, 0, textInfo.characterCount - 1, out textBounds))
            && screenRect.Overlaps(textBounds, true);
    }

    public bool OverlapsLocalRect(RectTransform selectionSpace, Rect localRect)
    {
        return TryGetBoundsInRectTransformSpace(selectionSpace, out Rect textBounds)
            && localRect.Overlaps(textBounds, true);
    }

    public bool TryGetBoundsInRectTransformSpace(RectTransform selectionSpace, out Rect bounds)
    {
        bounds = default;

        return selectionSpace != null
            && TryGetSelectionTextInfo(out TMP_TextInfo textInfo)
            && TryBuildLocalBounds(textInfo, 0, textInfo.characterCount - 1, out Rect textLocalBounds)
            && TryLocalRectToRectTransformSpace(textLocalBounds, selectionSpace, out bounds);
    }

    public bool TryGetCharacterAtScreenPosition(Vector2 screenPosition, out int characterIndex)
    {
        characterIndex = -1;

        if (!TryGetSelectionTextInfo(out TMP_TextInfo textInfo)
            || (!TryGetCachedSelectionScreenBounds(out Rect textBounds)
                && !TryBuildScreenBounds(textInfo, 0, textInfo.characterCount - 1, out textBounds))
            || !textBounds.Contains(screenPosition))
        {
            return false;
        }

        int index = FindCharacterIndexByDocumentPosition(
            screenPosition,
            GetEventCamera(),
            textInfo,
            textInfo.characterCount);
        if (index < 0)
            return false;

        characterIndex = Mathf.Clamp(index, 0, textInfo.characterCount - 1);
        return true;
    }

    public bool TrySelectWholeText(out string selectedText)
    {
        if (!TryGetSelectionTextInfo(out TMP_TextInfo textInfo))
        {
            selectedText = string.Empty;
            return false;
        }

        return TrySelectRange(textInfo, 0, textInfo.characterCount - 1, out selectedText);
    }

    public bool TrySelectFromCharacter(int characterIndex, bool towardEnd, out string selectedText)
    {
        if (!TryGetSelectionTextInfo(out TMP_TextInfo textInfo))
        {
            selectedText = string.Empty;
            return false;
        }

        int boundary = towardEnd ? textInfo.characterCount - 1 : 0;
        return TrySelectRange(textInfo, characterIndex, boundary, out selectedText);
    }

    public bool TrySelectBetweenCharacters(int firstCharacter, int secondCharacter, out string selectedText)
    {
        if (!TryGetSelectionTextInfo(out TMP_TextInfo textInfo))
        {
            selectedText = string.Empty;
            return false;
        }

        return TrySelectRange(textInfo, firstCharacter, secondCharacter, out selectedText);
    }

    public bool TrySelectWordAtCharacter(int characterIndex, out string selectedText)
    {
        selectedText = string.Empty;
        if (!TryGetSelectionTextInfo(out TMP_TextInfo textInfo))
            return false;

        int index = Mathf.Clamp(characterIndex, 0, textInfo.characterCount - 1);
        if (char.IsWhiteSpace(textInfo.characterInfo[index].character))
            return false;

        int startCharacter = index;
        while (startCharacter > 0
            && !char.IsWhiteSpace(textInfo.characterInfo[startCharacter - 1].character))
        {
            startCharacter--;
        }

        int endCharacter = index;
        while (endCharacter + 1 < textInfo.characterCount
            && !char.IsWhiteSpace(textInfo.characterInfo[endCharacter + 1].character))
        {
            endCharacter++;
        }

        return TrySelectRange(textInfo, startCharacter, endCharacter, out selectedText);
    }

    private bool TryGetSelectionTextInfo(out TMP_TextInfo textInfo)
    {
        textInfo = null;

        if (!IsDocumentSelectable())
            return false;

        if (TryGetCachedSelectionTextInfo(out textInfo))
            return true;

        RefreshSourceTextFromTarget();
        targetText.text = sourceText;
        targetText.ForceMeshUpdate();
        textInfo = targetText.textInfo;
        return textInfo != null && textInfo.characterCount > 0;
    }

    private bool TrySelectRange(
        TMP_TextInfo textInfo,
        int firstCharacter,
        int secondCharacter,
        out string selectedText)
    {
        selectedText = string.Empty;
        if (textInfo == null || textInfo.characterCount <= 0)
            return false;

        int startCharacter = Mathf.Clamp(
            Mathf.Min(firstCharacter, secondCharacter),
            0,
            textInfo.characterCount - 1);
        int endCharacter = Mathf.Clamp(
            Mathf.Max(firstCharacter, secondCharacter),
            startCharacter,
            textInfo.characterCount - 1);

        if (!hasSelection
            || anchorCharacterIndex != startCharacter
            || focusCharacterIndex != endCharacter)
        {
            ApplySelectionRange(textInfo, startCharacter, endCharacter);
        }

        bool selectsWholeText = startCharacter == 0 && endCharacter == textInfo.characterCount - 1;
        selectedText = selectsWholeText
            && selectionCacheUsers > 0
            && textInfo == cachedSelectionTextInfo
            ? GetCachedSelectionPlainText(textInfo)
            : GetSelectionText(textInfo, startCharacter, endCharacter);
        return !string.IsNullOrEmpty(selectedText);
    }

    private void ApplySelection()
    {
        if (targetText == null || anchorCharacterIndex < 0 || focusCharacterIndex < 0)
            return;

        int characterCount = GetSourceCharacterCount();
        if (characterCount <= 0)
            return;

        int startCharacter = Mathf.Clamp(Mathf.Min(anchorCharacterIndex, focusCharacterIndex), 0, characterCount - 1);
        int endCharacter = Mathf.Clamp(Mathf.Max(anchorCharacterIndex, focusCharacterIndex), 0, characterCount - 1);

        TMP_TextInfo textInfo;
        if (!TryGetCachedSelectionTextInfo(out textInfo))
        {
            targetText.text = sourceText;
            targetText.ForceMeshUpdate();
            textInfo = targetText.textInfo;
        }

        if (textInfo == null || textInfo.characterCount <= 0)
            return;

        int sourceStartIndex = textInfo.characterInfo[startCharacter].index;
        int sourceEndIndex = endCharacter + 1 < textInfo.characterCount
            ? textInfo.characterInfo[endCharacter + 1].index
            : sourceText.Length;

        sourceStartIndex = Mathf.Clamp(sourceStartIndex, 0, sourceText.Length);
        sourceEndIndex = Mathf.Clamp(sourceEndIndex, sourceStartIndex, sourceText.Length);

        ApplySelectionRange(textInfo, startCharacter, endCharacter, sourceEndIndex > sourceStartIndex);
    }

    private int GetSourceCharacterCount()
    {
        if (targetText == null)
            return 0;

        if (TryGetCachedSelectionTextInfo(out _))
            return cachedSelectionCharacterCount;

        targetText.text = sourceText;
        targetText.ForceMeshUpdate();
        return targetText.textInfo != null ? targetText.textInfo.characterCount : 0;
    }

    private int FindCharacterIndex(PointerEventData eventData)
    {
        if (targetText == null || eventData == null)
            return -1;

        TMP_TextInfo textInfo;
        if (!TryGetCachedSelectionTextInfo(out textInfo))
        {
            targetText.text = sourceText;
            targetText.ForceMeshUpdate();
            textInfo = targetText.textInfo;
        }

        Camera eventCamera = eventData.pressEventCamera != null
            ? eventData.pressEventCamera
            : eventData.enterEventCamera;

        int count = textInfo != null ? textInfo.characterCount : 0;

        if (count <= 0)
            return -1;

        int index = FindCharacterIndexByDocumentPosition(
            eventData.position,
            eventCamera,
            textInfo,
            count);
        return Mathf.Clamp(index, 0, count - 1);
    }

    private int FindCharacterIndexByDocumentPosition(
        Vector2 screenPosition,
        Camera eventCamera,
        TMP_TextInfo textInfo,
        int characterCount)
    {
        if (targetText == null
            || textInfo == null
            || characterCount <= 0
            || textInfo.lineCount <= 0)
        {
            return -1;
        }

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                targetText.rectTransform,
                screenPosition,
                eventCamera,
                out Vector2 localPoint))
        {
            return TMP_TextUtilities.FindNearestCharacter(
                targetText,
                screenPosition,
                eventCamera,
                true);
        }

        int availableCharacterCount = Mathf.Min(characterCount, textInfo.characterCount);
        int bestLine = -1;
        float bestVerticalDistance = float.MaxValue;

        for (int i = 0; i < textInfo.lineCount; i++)
        {
            TMP_LineInfo lineInfo = textInfo.lineInfo[i];
            if (lineInfo.characterCount <= 0)
                continue;

            float verticalDistance = 0f;
            if (localPoint.y > lineInfo.ascender)
                verticalDistance = localPoint.y - lineInfo.ascender;
            else if (localPoint.y < lineInfo.descender)
                verticalDistance = lineInfo.descender - localPoint.y;

            if (verticalDistance >= bestVerticalDistance)
                continue;

            bestVerticalDistance = verticalDistance;
            bestLine = i;
        }

        if (bestLine < 0)
            return -1;

        TMP_LineInfo selectedLine = textInfo.lineInfo[bestLine];
        int firstCharacter = Mathf.Clamp(
            selectedLine.firstCharacterIndex,
            0,
            availableCharacterCount - 1);
        int lastCharacter = Mathf.Clamp(
            selectedLine.lastCharacterIndex,
            firstCharacter,
            availableCharacterCount - 1);
        int bestCharacter = -1;
        float bestHorizontalDistance = float.MaxValue;

        for (int i = firstCharacter; i <= lastCharacter; i++)
        {
            TMP_CharacterInfo characterInfo = textInfo.characterInfo[i];
            if (characterInfo.character == '\n' || characterInfo.character == '\r')
                continue;

            float minX = characterInfo.isVisible
                ? characterInfo.bottomLeft.x
                : Mathf.Min(characterInfo.origin, characterInfo.xAdvance);
            float maxX = characterInfo.isVisible
                ? characterInfo.topRight.x
                : Mathf.Max(characterInfo.origin, characterInfo.xAdvance);

            float horizontalDistance = 0f;
            if (localPoint.x < minX)
                horizontalDistance = minX - localPoint.x;
            else if (localPoint.x > maxX)
                horizontalDistance = localPoint.x - maxX;

            if (horizontalDistance >= bestHorizontalDistance)
                continue;

            bestHorizontalDistance = horizontalDistance;
            bestCharacter = i;
        }

        return bestCharacter >= 0 ? bestCharacter : firstCharacter;
    }

    private void CopySelectionToClipboard()
    {
        if (targetText == null || anchorCharacterIndex < 0 || focusCharacterIndex < 0)
            return;

        targetText.text = sourceText;
        targetText.ForceMeshUpdate();

        TMP_TextInfo textInfo = targetText.textInfo;
        if (textInfo == null || textInfo.characterCount <= 0)
        {
            targetText.text = renderedText;
            return;
        }

        int startCharacter = Mathf.Clamp(Mathf.Min(anchorCharacterIndex, focusCharacterIndex), 0, textInfo.characterCount - 1);
        int endCharacter = Mathf.Clamp(Mathf.Max(anchorCharacterIndex, focusCharacterIndex), 0, textInfo.characterCount - 1);

        GUIUtility.systemCopyBuffer = GetSelectionText(textInfo, startCharacter, endCharacter);
        targetText.text = renderedText;
    }

    private void ApplySelectionRange(TMP_TextInfo textInfo, int startCharacter, int endCharacter, bool validSelection = true)
    {
        targetText.richText = true;
        targetText.text = sourceText;
        renderedText = sourceText;
        hasSelection = validSelection && endCharacter >= startCharacter;
        anchorCharacterIndex = startCharacter;
        focusCharacterIndex = endCharacter;

        if (hasSelection)
            ShowHighlight(textInfo, startCharacter, endCharacter);
        else
            HideHighlight();
    }

    private static string GetSelectionText(TMP_TextInfo textInfo, int startCharacter, int endCharacter)
    {
        CopyBuilder.Clear();

        for (int i = startCharacter; i <= endCharacter && i < textInfo.characterCount; i++)
            CopyBuilder.Append(textInfo.characterInfo[i].character);

        return CopyBuilder.ToString();
    }

    private bool TryBuildScreenBounds(TMP_TextInfo textInfo, int startCharacter, int endCharacter, out Rect screenBounds)
    {
        screenBounds = default;

        if (textInfo == null || textInfo.characterCount <= 0)
            return false;

        bool useCachedBounds = TryGetCachedSelectionTextInfo(out TMP_TextInfo cachedTextInfo)
            && textInfo == cachedTextInfo;
        if (useCachedBounds
            && startCharacter <= 0
            && endCharacter >= cachedSelectionCharacterCount - 1
            && TryGetCachedSelectionScreenBounds(out screenBounds))
        {
            return true;
        }

        bool hasScreenBounds = false;
        for (int i = startCharacter; i <= endCharacter && i < textInfo.characterCount; i++)
        {
            if (!TryGetLocalCharacterBounds(textInfo, i, useCachedBounds, out Rect localBounds)
                || !TryLocalRectToScreenRect(
                    Expand(localBounds, selectionHitPadding),
                    out Rect characterScreenRect))
            {
                continue;
            }

            screenBounds = hasScreenBounds ? Union(screenBounds, characterScreenRect) : characterScreenRect;
            hasScreenBounds = true;
        }

        return hasScreenBounds;
    }

    private bool TryBuildLocalBounds(
        TMP_TextInfo textInfo,
        int startCharacter,
        int endCharacter,
        out Rect localBounds)
    {
        localBounds = default;

        if (textInfo == null || textInfo.characterCount <= 0)
            return false;

        bool useCachedBounds = TryGetCachedSelectionTextInfo(out TMP_TextInfo cachedTextInfo)
            && textInfo == cachedTextInfo;
        if (useCachedBounds
            && startCharacter <= 0
            && endCharacter >= cachedSelectionCharacterCount - 1
            && hasCachedSelectionLocalBounds)
        {
            localBounds = Expand(cachedSelectionLocalBounds, selectionHitPadding);
            return true;
        }

        bool hasBounds = false;

        for (int i = startCharacter; i <= endCharacter && i < textInfo.characterCount; i++)
        {
            if (!TryGetLocalCharacterBounds(textInfo, i, useCachedBounds, out Rect characterBounds))
                continue;

            localBounds = hasBounds ? Union(localBounds, characterBounds) : characterBounds;
            hasBounds = true;
        }

        if (hasBounds)
            localBounds = Expand(localBounds, selectionHitPadding);

        return hasBounds;
    }

    private bool TryGetLocalCharacterBounds(
        TMP_TextInfo textInfo,
        int characterIndex,
        bool cacheBounds,
        out Rect bounds)
    {
        bounds = default;

        if (textInfo == null
            || characterIndex < 0
            || characterIndex >= textInfo.characterCount)
        {
            return false;
        }

        if (cacheBounds
            && characterIndex < cachedSelectionCharacterCount
            && characterIndex < cachedCharacterBoundsVersions.Length
            && cachedCharacterBoundsVersions[characterIndex] == characterBoundsCacheVersion)
        {
            bounds = cachedLocalCharacterBounds[characterIndex];
            return true;
        }

        TMP_CharacterInfo characterInfo = textInfo.characterInfo[characterIndex];
        if (characterInfo.character == '\n' || characterInfo.character == '\r')
            return false;

        int lineNumber = Mathf.Clamp(characterInfo.lineNumber, 0, textInfo.lineCount - 1);
        if (!TryGetCharacterBounds(textInfo, characterInfo, lineNumber, out bounds))
            return false;

        if (cacheBounds && characterIndex < cachedSelectionCharacterCount)
        {
            EnsureSelectionCacheCapacity(cachedSelectionCharacterCount);
            cachedLocalCharacterBounds[characterIndex] = bounds;
            cachedCharacterBoundsVersions[characterIndex] = characterBoundsCacheVersion;
        }

        return true;
    }

    private bool TryBuildLineBounds(TMP_TextInfo textInfo, out Rect bounds)
    {
        bounds = default;
        if (textInfo == null || textInfo.characterCount <= 0)
            return false;

        bool hasBounds = false;
        for (int i = 0; i < textInfo.lineCount; i++)
        {
            TMP_LineInfo lineInfo = textInfo.lineInfo[i];
            if (lineInfo.characterCount <= 0)
                continue;

            float minX = lineInfo.lineExtents.min.x;
            float maxX = lineInfo.lineExtents.max.x;
            float minY = lineInfo.descender;
            float maxY = lineInfo.ascender;
            if (float.IsNaN(minX)
                || float.IsNaN(maxX)
                || float.IsNaN(minY)
                || float.IsNaN(maxY)
                || float.IsInfinity(minX)
                || float.IsInfinity(maxX)
                || float.IsInfinity(minY)
                || float.IsInfinity(maxY)
                || maxX - minX <= 0.01f
                || maxY - minY <= 0.01f)
            {
                continue;
            }

            Rect lineBounds = Rect.MinMaxRect(minX, minY, maxX, maxY);
            bounds = hasBounds ? Union(bounds, lineBounds) : lineBounds;
            hasBounds = true;
        }

        if (hasBounds)
            return true;

        for (int i = 0; i < textInfo.characterCount; i++)
        {
            if (!TryGetLocalCharacterBounds(textInfo, i, true, out Rect characterBounds))
                continue;

            bounds = hasBounds ? Union(bounds, characterBounds) : characterBounds;
            hasBounds = true;
        }

        return hasBounds;
    }

    private void RefreshSourceTextFromTarget()
    {
        if (targetText == null)
            return;

        if (!hasSelection || targetText.text != renderedText)
            sourceText = targetText.text ?? string.Empty;

        renderedText = sourceText;
        hasSelection = false;
        targetText.richText = true;
        targetText.raycastTarget = !IsTextSelectionDisabled(targetText.transform)
            && (!IsInsideSelectableControl(targetText.transform)
                || allowSelectionInsideSelectableControl);
        HideHighlight();
    }

    private void CacheReferences()
    {
        if (targetText == null)
            targetText = GetComponent<TMP_Text>();

        if (targetText != null)
            targetText.raycastTarget = !IsTextSelectionDisabled(targetText.transform)
                && (!IsInsideSelectableControl(targetText.transform)
                    || allowSelectionInsideSelectableControl);
    }

    private bool TryGetCachedSelectionTextInfo(out TMP_TextInfo textInfo)
    {
        textInfo = null;

        if (selectionCacheUsers <= 0)
            return false;

        if (!IsDragSelectionCacheValid())
            RebuildDragSelectionCache();

        textInfo = cachedSelectionTextInfo;
        return textInfo != null && cachedSelectionCharacterCount > 0;
    }

    private bool IsDragSelectionCacheValid()
    {
        if (selectionCacheUsers <= 0
            || targetText == null
            || cachedSelectionTextInfo == null
            || cachedSelectionCharacterCount <= 0
            || targetText.text != cachedSelectionText
            || targetText.havePropertiesChanged)
        {
            return false;
        }

        RectTransform textRect = targetText.rectTransform;
        return textRect != null && textRect.rect.size == cachedTextRectSize;
    }

    private void RebuildDragSelectionCache()
    {
        InvalidateDragSelectionCache();

        if (selectionCacheUsers <= 0 || targetText == null)
            return;

        if (!hasSelection || targetText.text != renderedText)
            sourceText = targetText.text ?? string.Empty;

        if (targetText.text != sourceText)
            targetText.text = sourceText;

        TMP_TextInfo textInfo = targetText.textInfo;
        if (textInfo == null || textInfo.characterCount <= 0 || targetText.havePropertiesChanged)
        {
            targetText.ForceMeshUpdate();
            textInfo = targetText.textInfo;
        }

        if (textInfo == null || textInfo.characterCount <= 0)
            return;

        cachedSelectionText = sourceText;
        cachedSelectionTextInfo = textInfo;
        cachedSelectionCharacterCount = textInfo.characterCount;
        cachedSelectionPlainText = string.Empty;
        hasCachedSelectionPlainText = false;
        cachedTextRectSize = targetText.rectTransform != null
            ? targetText.rectTransform.rect.size
            : Vector2.zero;

        AdvanceCharacterBoundsCacheVersion();
        cachedSelectionLocalBounds = default;
        hasCachedSelectionLocalBounds = TryBuildLineBounds(textInfo, out cachedSelectionLocalBounds);

        RefreshCachedScreenBounds();
    }

    private void InvalidateDragSelectionCache()
    {
        cachedSelectionTextInfo = null;
        cachedSelectionCharacterCount = 0;
        cachedSelectionPlainText = string.Empty;
        hasCachedSelectionPlainText = false;
        hasCachedSelectionLocalBounds = false;
        hasCachedSelectionScreenBounds = false;
    }

    private void EnsureSelectionCacheCapacity(int characterCount)
    {
        if (cachedLocalCharacterBounds.Length >= characterCount)
            return;

        cachedLocalCharacterBounds = new Rect[characterCount];
        cachedCharacterBoundsVersions = new int[characterCount];
    }

    private void AdvanceCharacterBoundsCacheVersion()
    {
        if (characterBoundsCacheVersion == int.MaxValue)
        {
            Array.Clear(cachedCharacterBoundsVersions, 0, cachedCharacterBoundsVersions.Length);
            characterBoundsCacheVersion = 1;
            return;
        }

        characterBoundsCacheVersion++;
    }

    private string GetCachedSelectionPlainText(TMP_TextInfo textInfo)
    {
        if (!hasCachedSelectionPlainText)
        {
            cachedSelectionPlainText = GetSelectionText(
                textInfo,
                0,
                Mathf.Max(0, cachedSelectionCharacterCount - 1));
            hasCachedSelectionPlainText = true;
        }

        return cachedSelectionPlainText;
    }

    private bool TryGetCachedSelectionScreenBounds(out Rect bounds)
    {
        bounds = default;

        if (!TryGetCachedSelectionTextInfo(out _))
            return false;

        EnsureCachedScreenBoundsCurrent();
        if (!hasCachedSelectionScreenBounds)
            return false;

        bounds = cachedSelectionScreenBounds;
        return true;
    }

    private void EnsureCachedScreenBoundsCurrent()
    {
        if (targetText == null || cachedSelectionTextInfo == null)
            return;

        RectTransform textRect = targetText.rectTransform;
        Camera eventCamera = GetEventCamera();
        bool transformChanged = textRect == null
            || textRect.localToWorldMatrix != cachedTextLocalToWorldMatrix
            || eventCamera != cachedEventCamera;

        if (!transformChanged && eventCamera != null)
        {
            transformChanged = eventCamera.worldToCameraMatrix != cachedCameraWorldToCameraMatrix
                || eventCamera.projectionMatrix != cachedCameraProjectionMatrix
                || eventCamera.pixelRect != cachedCameraPixelRect;
        }

        if (transformChanged)
            RefreshCachedScreenBounds();
    }

    private void RefreshCachedScreenBounds()
    {
        hasCachedSelectionScreenBounds = false;
        cachedSelectionScreenBounds = default;

        if (targetText == null || cachedSelectionTextInfo == null)
            return;

        RectTransform textRect = targetText.rectTransform;
        if (textRect == null)
            return;

        Camera eventCamera = GetEventCamera();
        cachedTextLocalToWorldMatrix = textRect.localToWorldMatrix;
        cachedEventCamera = eventCamera;
        cachedCameraWorldToCameraMatrix = eventCamera != null
            ? eventCamera.worldToCameraMatrix
            : Matrix4x4.identity;
        cachedCameraProjectionMatrix = eventCamera != null
            ? eventCamera.projectionMatrix
            : Matrix4x4.identity;
        cachedCameraPixelRect = eventCamera != null ? eventCamera.pixelRect : default;

        if (!hasCachedSelectionLocalBounds)
            return;

        hasCachedSelectionScreenBounds = TryLocalRectToScreenRect(
            Expand(cachedSelectionLocalBounds, selectionHitPadding),
            eventCamera,
            out cachedSelectionScreenBounds);
    }

    private void ShowHighlight(TMP_TextInfo textInfo, int startCharacter, int endCharacter)
    {
        BuildHighlightRects(textInfo, startCharacter, endCharacter);

        if (highlightRects.Count <= 0)
        {
            HideHighlight();
            return;
        }

        EnsureHighlightGraphic();

        if (highlightGraphic == null)
            return;

        SyncHighlightTransform();
        highlightGraphic.gameObject.SetActive(true);
        highlightGraphic.raycastTarget = false;
        highlightGraphic.SetRects(highlightRects, highlightColor);
    }

    private void HideHighlight()
    {
        highlightRects.Clear();

        if (highlightGraphic != null)
            highlightGraphic.Clear();
    }

    private void BuildHighlightRects(TMP_TextInfo textInfo, int startCharacter, int endCharacter)
    {
        highlightRects.Clear();

        if (textInfo == null || textInfo.characterCount <= 0)
            return;

        int currentLine = -1;
        float minX = 0f;
        float maxX = 0f;
        float minY = 0f;
        float maxY = 0f;
        float maxLineFontSize = 0f;
        bool hasLineRect = false;
        bool useCachedBounds = TryGetCachedSelectionTextInfo(out TMP_TextInfo cachedTextInfo)
            && textInfo == cachedTextInfo;

        for (int i = startCharacter; i <= endCharacter && i < textInfo.characterCount; i++)
        {
            TMP_CharacterInfo characterInfo = textInfo.characterInfo[i];
            char character = characterInfo.character;

            if (character == '\n' || character == '\r')
            {
                AddCurrentLineRect();
                currentLine = -1;
                maxLineFontSize = 0f;
                hasLineRect = false;
                continue;
            }

            int lineNumber = Mathf.Clamp(characterInfo.lineNumber, 0, textInfo.lineCount - 1);
            if (lineNumber != currentLine)
            {
                AddCurrentLineRect();
                currentLine = lineNumber;
                maxLineFontSize = 0f;
                hasLineRect = false;
            }

            if (!TryGetLocalCharacterBounds(textInfo, i, useCachedBounds, out Rect bounds))
                continue;

            maxLineFontSize = Mathf.Max(maxLineFontSize, GetCharacterFontSize(textInfo, characterInfo, lineNumber));

            if (!hasLineRect)
            {
                minX = bounds.xMin;
                maxX = bounds.xMax;
                minY = bounds.yMin;
                maxY = bounds.yMax;
                hasLineRect = true;
                continue;
            }

            minX = Mathf.Min(minX, bounds.xMin);
            maxX = Mathf.Max(maxX, bounds.xMax);
            minY = Mathf.Min(minY, bounds.yMin);
            maxY = Mathf.Max(maxY, bounds.yMax);
        }

        AddCurrentLineRect();

        void AddCurrentLineRect()
        {
            if (!hasLineRect)
                return;

            Vector2 scaledPadding = GetScaledHighlightPadding(maxLineFontSize);
            highlightRects.Add(Rect.MinMaxRect(
                minX - scaledPadding.x,
                minY - scaledPadding.y,
                maxX + scaledPadding.x,
                maxY + scaledPadding.y));
        }
    }

    private bool TryGetCharacterBounds(
        TMP_TextInfo textInfo,
        TMP_CharacterInfo characterInfo,
        int lineNumber,
        out Rect bounds)
    {
        bounds = default;

        if (lineNumber < 0 || lineNumber >= textInfo.lineCount)
            return false;

        float minX;
        float maxX;

        if (characterInfo.isVisible)
        {
            minX = characterInfo.bottomLeft.x;
            maxX = characterInfo.topRight.x;
        }
        else
        {
            minX = Mathf.Min(characterInfo.origin, characterInfo.xAdvance);
            maxX = Mathf.Max(characterInfo.origin, characterInfo.xAdvance);
        }

        if (maxX - minX <= 0.01f)
            return false;

        TMP_LineInfo lineInfo = textInfo.lineInfo[lineNumber];
        float minY = lineInfo.descender;
        float maxY = lineInfo.ascender;

        bounds = Rect.MinMaxRect(minX, minY, maxX, maxY);
        return bounds.height > 0.01f;
    }

    private float GetCharacterFontSize(
        TMP_TextInfo textInfo,
        TMP_CharacterInfo characterInfo,
        int lineNumber)
    {
        if (characterInfo.pointSize > 0f)
            return characterInfo.pointSize;

        if (textInfo != null && lineNumber >= 0 && lineNumber < textInfo.lineCount)
        {
            TMP_LineInfo lineInfo = textInfo.lineInfo[lineNumber];
            float lineHeight = lineInfo.ascender - lineInfo.descender;
            if (lineHeight > 0f)
                return lineHeight;
        }

        return targetText != null ? Mathf.Max(1f, targetText.fontSize) : 14f;
    }

    private Vector2 GetScaledHighlightPadding(float fontSize)
    {
        if (!scaleHighlightPaddingWithFontSize)
            return highlightPadding;

        float referenceSize = Mathf.Max(1f, highlightPaddingReferenceFontSize);
        float scale = Mathf.Max(0.01f, fontSize) / referenceSize;
        return highlightPadding * scale;
    }

    private bool IsPointerOverLineTextRange(TMP_TextInfo textInfo, Vector2 localPoint)
    {
        if (textInfo == null || textInfo.lineCount <= 0)
            return false;

        for (int i = 0; i < textInfo.lineCount; i++)
        {
            if (TryGetLineTextRangeBounds(textInfo, i, out Rect bounds) && bounds.Contains(localPoint))
                return true;
        }

        return false;
    }

    private bool TryGetLineTextRangeBounds(TMP_TextInfo textInfo, int lineNumber, out Rect bounds)
    {
        bounds = default;

        if (lineNumber < 0 || lineNumber >= textInfo.lineCount || textInfo.characterCount <= 0)
            return false;

        TMP_LineInfo lineInfo = textInfo.lineInfo[lineNumber];
        int firstCharacter = Mathf.Clamp(lineInfo.firstCharacterIndex, 0, textInfo.characterCount - 1);
        int lastCharacter = Mathf.Clamp(lineInfo.lastCharacterIndex, firstCharacter, textInfo.characterCount - 1);
        bool hasContent = false;
        float minX = 0f;
        float maxX = 0f;

        for (int i = firstCharacter; i <= lastCharacter; i++)
        {
            TMP_CharacterInfo characterInfo = textInfo.characterInfo[i];
            if (char.IsWhiteSpace(characterInfo.character))
                continue;

            float characterMinX = characterInfo.isVisible
                ? characterInfo.bottomLeft.x
                : Mathf.Min(characterInfo.origin, characterInfo.xAdvance);
            float characterMaxX = characterInfo.isVisible
                ? characterInfo.topRight.x
                : Mathf.Max(characterInfo.origin, characterInfo.xAdvance);

            if (characterMaxX - characterMinX <= 0.01f)
                continue;

            if (!hasContent)
            {
                minX = characterMinX;
                maxX = characterMaxX;
                hasContent = true;
                continue;
            }

            minX = Mathf.Min(minX, characterMinX);
            maxX = Mathf.Max(maxX, characterMaxX);
        }

        if (!hasContent)
            return false;

        bounds = Expand(
            Rect.MinMaxRect(minX, lineInfo.descender, maxX, lineInfo.ascender),
            selectionHitPadding);
        return bounds.width > 0.01f && bounds.height > 0.01f;
    }

    private bool TryLocalRectToScreenRect(Rect localRect, out Rect screenRect)
    {
        return TryLocalRectToScreenRect(localRect, GetEventCamera(), out screenRect);
    }

    private bool TryLocalRectToScreenRect(Rect localRect, Camera eventCamera, out Rect screenRect)
    {
        screenRect = default;

        if (targetText == null)
            return false;

        RectTransform textRect = targetText.rectTransform;
        if (textRect == null)
            return false;

        Vector2 bottomLeft = RectTransformUtility.WorldToScreenPoint(
            eventCamera,
            textRect.TransformPoint(new Vector3(localRect.xMin, localRect.yMin, 0f)));
        Vector2 topLeft = RectTransformUtility.WorldToScreenPoint(
            eventCamera,
            textRect.TransformPoint(new Vector3(localRect.xMin, localRect.yMax, 0f)));
        Vector2 topRight = RectTransformUtility.WorldToScreenPoint(
            eventCamera,
            textRect.TransformPoint(new Vector3(localRect.xMax, localRect.yMax, 0f)));
        Vector2 bottomRight = RectTransformUtility.WorldToScreenPoint(
            eventCamera,
            textRect.TransformPoint(new Vector3(localRect.xMax, localRect.yMin, 0f)));

        float minX = Mathf.Min(bottomLeft.x, topLeft.x, topRight.x, bottomRight.x);
        float maxX = Mathf.Max(bottomLeft.x, topLeft.x, topRight.x, bottomRight.x);
        float minY = Mathf.Min(bottomLeft.y, topLeft.y, topRight.y, bottomRight.y);
        float maxY = Mathf.Max(bottomLeft.y, topLeft.y, topRight.y, bottomRight.y);

        screenRect = Rect.MinMaxRect(minX, minY, maxX, maxY);
        return screenRect.width > 0.01f && screenRect.height > 0.01f;
    }

    private bool TryLocalRectToRectTransformSpace(
        Rect localRect,
        RectTransform targetSpace,
        out Rect targetSpaceRect)
    {
        targetSpaceRect = default;

        if (targetText == null || targetSpace == null)
            return false;

        RectTransform textRect = targetText.rectTransform;
        if (textRect == null)
            return false;

        Vector3 bottomLeft = targetSpace.InverseTransformPoint(
            textRect.TransformPoint(new Vector3(localRect.xMin, localRect.yMin, 0f)));
        Vector3 topLeft = targetSpace.InverseTransformPoint(
            textRect.TransformPoint(new Vector3(localRect.xMin, localRect.yMax, 0f)));
        Vector3 topRight = targetSpace.InverseTransformPoint(
            textRect.TransformPoint(new Vector3(localRect.xMax, localRect.yMax, 0f)));
        Vector3 bottomRight = targetSpace.InverseTransformPoint(
            textRect.TransformPoint(new Vector3(localRect.xMax, localRect.yMin, 0f)));

        float minX = Mathf.Min(bottomLeft.x, topLeft.x, topRight.x, bottomRight.x);
        float maxX = Mathf.Max(bottomLeft.x, topLeft.x, topRight.x, bottomRight.x);
        float minY = Mathf.Min(bottomLeft.y, topLeft.y, topRight.y, bottomRight.y);
        float maxY = Mathf.Max(bottomLeft.y, topLeft.y, topRight.y, bottomRight.y);

        targetSpaceRect = Rect.MinMaxRect(minX, minY, maxX, maxY);
        return targetSpaceRect.width > 0.01f && targetSpaceRect.height > 0.01f;
    }

    private Camera GetEventCamera()
    {
        Canvas canvas = targetText != null ? targetText.canvas : GetComponentInParent<Canvas>();
        if (canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            return null;

        return canvas.worldCamera != null ? canvas.worldCamera : Camera.main;
    }

    private bool IsInsideSelectableControl()
    {
        return targetText != null && IsInsideSelectableControl(targetText.transform);
    }

    private static bool IsInsideSelectableControl(Transform target)
    {
        if (target == null)
            return false;

        Selectable selectable = target.GetComponentInParent<Selectable>();
        return selectable != null && selectable.transform != target;
    }

    private static bool IsInWindowContent(Transform target, OSProgramWindow window)
    {
        if (target == null || window == null)
            return false;

        Transform current = target;
        while (current != null && current != window.transform)
        {
            if (current.name == "Content")
                return true;

            current = current.parent;
        }

        return false;
    }

    private static Rect Union(Rect a, Rect b)
    {
        return Rect.MinMaxRect(
            Mathf.Min(a.xMin, b.xMin),
            Mathf.Min(a.yMin, b.yMin),
            Mathf.Max(a.xMax, b.xMax),
            Mathf.Max(a.yMax, b.yMax));
    }

    private static Rect Expand(Rect rect, Vector2 padding)
    {
        float horizontal = Mathf.Max(0f, padding.x);
        float vertical = Mathf.Max(0f, padding.y);
        return Rect.MinMaxRect(
            rect.xMin - horizontal,
            rect.yMin - vertical,
            rect.xMax + horizontal,
            rect.yMax + vertical);
    }

    private void EnsureHighlightGraphic()
    {
        if (highlightGraphic != null || targetText == null)
            return;

        RectTransform textRect = targetText.rectTransform;
        if (textRect == null || textRect.parent == null)
            return;

        GameObject highlightObject = new GameObject(
            $"{targetText.gameObject.name}_SelectionHighlight",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(SelectableTMPHighlightGraphic),
            typeof(LayoutElement));

        RectTransform highlightRect = highlightObject.GetComponent<RectTransform>();
        highlightRect.SetParent(textRect.parent, false);

        LayoutElement layoutElement = highlightObject.GetComponent<LayoutElement>();
        layoutElement.ignoreLayout = true;

        highlightGraphic = highlightObject.GetComponent<SelectableTMPHighlightGraphic>();
        highlightGraphic.raycastTarget = false;
        SyncHighlightTransform();
        highlightObject.SetActive(false);
    }

    private void SyncHighlightTransform()
    {
        if (highlightGraphic == null || targetText == null)
            return;

        RectTransform textRect = targetText.rectTransform;
        RectTransform highlightRect = highlightGraphic.rectTransform;

        highlightRect.anchorMin = textRect.anchorMin;
        highlightRect.anchorMax = textRect.anchorMax;
        highlightRect.pivot = textRect.pivot;
        highlightRect.anchoredPosition = textRect.anchoredPosition;
        highlightRect.sizeDelta = textRect.sizeDelta;
        highlightRect.localScale = textRect.localScale;
        highlightRect.localRotation = textRect.localRotation;

        int targetIndex = textRect.GetSiblingIndex();
        int highlightIndex = highlightRect.GetSiblingIndex();
        int desiredIndex = highlightIndex < targetIndex ? targetIndex - 1 : targetIndex;
        highlightRect.SetSiblingIndex(Mathf.Max(0, desiredIndex));
    }

    private static bool IsControlPressed()
    {
        return Input.GetKey(KeyCode.LeftControl)
            || Input.GetKey(KeyCode.RightControl)
            || Input.GetKey(KeyCode.LeftCommand)
            || Input.GetKey(KeyCode.RightCommand);
    }

    private bool ShouldClearSelectionForPointerDown()
    {
        if (EventSystem.current == null)
            return true;

        if (pointerEventData == null || pointerEventSystem != EventSystem.current)
        {
            pointerEventData = new PointerEventData(EventSystem.current);
            pointerEventSystem = EventSystem.current;
        }

        pointerEventData.Reset();
        pointerEventData.position = Input.mousePosition;
        RaycastResults.Clear();
        EventSystem.current.RaycastAll(pointerEventData, RaycastResults);

        if (RaycastResults.Count == 0)
            return true;

        GameObject target = RaycastResults[0].gameObject;
        SelectableTMPText selectable = target != null
            ? target.GetComponentInParent<SelectableTMPText>()
            : null;

        return selectable != this;
    }
}
