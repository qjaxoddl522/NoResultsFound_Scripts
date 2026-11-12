using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class TextSelectionDocument
{
    private const float SpatialBucketHeight = 256f;

    public readonly struct CursorHit
    {
        public readonly SelectableTMPText Text;
        public readonly int TextIndex;
        public readonly int CharacterIndex;

        public bool IsValid => Text != null;

        public CursorHit(SelectableTMPText text, int textIndex, int characterIndex)
        {
            Text = text;
            TextIndex = textIndex;
            CharacterIndex = characterIndex;
        }
    }

    private readonly List<SelectableTMPText> orderedTexts = new List<SelectableTMPText>();
    private readonly List<string> selectedTexts = new List<string>();
    private readonly List<SelectableTMPText> cachedTexts = new List<SelectableTMPText>();
    private readonly Dictionary<int, List<int>> localSpatialBuckets = new Dictionary<int, List<int>>();
    private readonly List<int> queryCandidates = new List<int>();
    private readonly List<int> activeSelectionIndices = new List<int>();
    private readonly HashSet<int> activeSelectionIndexSet = new HashSet<int>();
    private Rect[] orderedLocalBounds = Array.Empty<Rect>();
    private bool[] hasOrderedLocalBounds = Array.Empty<bool>();
    private int[] queryMarks = Array.Empty<int>();
    private int queryVersion;
    private RectTransform cachedSelectionSpace;
    private bool hasLocalSpatialIndex;

    public IReadOnlyList<string> SelectedTexts => selectedTexts;

    public CursorHit RebindCursor(CursorHit hit)
    {
        int index = orderedTexts.IndexOf(hit.Text);
        return index >= 0 ? new CursorHit(hit.Text, index, hit.CharacterIndex) : default;
    }

    public void Rebuild(Transform limitRootTransform)
    {
        EndDragSelectionCache();
        orderedTexts.Clear();
        selectedTexts.Clear();
        activeSelectionIndices.Clear();
        activeSelectionIndexSet.Clear();
        ClearLocalSpatialIndex();

        IReadOnlyList<SelectableTMPText> instances = SelectableTMPText.GetInstances();
        for (int i = 0; i < instances.Count; i++)
        {
            SelectableTMPText text = instances[i];
            if (text == null)
                continue;

            if (limitRootTransform != null && !text.transform.IsChildOf(limitRootTransform))
                continue;

            if (!text.IsDocumentSelectable())
                continue;

            orderedTexts.Add(text);
        }

    }

    public void BeginDragSelectionCache(RectTransform selectionSpace = null)
    {
        EndDragSelectionCache();

        for (int i = orderedTexts.Count - 1; i >= 0; i--)
        {
            SelectableTMPText text = orderedTexts[i];
            if (text != null && text.BeginDragSelectionCache())
            {
                cachedTexts.Add(text);
                continue;
            }

            orderedTexts.RemoveAt(i);
        }

        orderedTexts.Sort(CompareByDocumentPosition);
        BuildLocalSpatialIndex(selectionSpace);
    }

    public bool TryFindCursorHit(
        Vector2 screenPosition,
        RectTransform selectionSpace,
        Vector2 localPosition,
        out CursorHit hit)
    {
        if (!CanUseLocalSpatialIndex(selectionSpace))
            return TryFindCursorHit(screenPosition, out hit);

        hit = default;
        float smallestArea = float.MaxValue;
        QueryLocalCandidates(localPosition);

        for (int i = 0; i < queryCandidates.Count; i++)
        {
            int textIndex = queryCandidates[i];
            SelectableTMPText text = orderedTexts[textIndex];
            if (text == null
                || !text.TryGetCharacterAtScreenPosition(screenPosition, out int characterIndex))
            {
                continue;
            }

            Rect bounds = orderedLocalBounds[textIndex];
            float area = bounds.width * bounds.height;
            if (area >= smallestArea)
                continue;

            smallestArea = area;
            hit = new CursorHit(text, textIndex, characterIndex);
        }

        return hit.IsValid;
    }

    public bool TryFindCursorHit(Vector2 screenPosition, out CursorHit hit)
    {
        hit = default;
        float smallestArea = float.MaxValue;

        for (int i = 0; i < orderedTexts.Count; i++)
        {
            SelectableTMPText text = orderedTexts[i];
            if (text == null
                || !text.TryGetCharacterAtScreenPosition(screenPosition, out int characterIndex)
                || !text.TryGetScreenBounds(out Rect bounds))
            {
                continue;
            }

            float area = bounds.width * bounds.height;
            if (area >= smallestArea)
                continue;

            smallestArea = area;
            hit = new CursorHit(text, i, characterIndex);
        }

        return hit.IsValid;
    }

    public void EndDragSelectionCache()
    {
        for (int i = cachedTexts.Count - 1; i >= 0; i--)
        {
            if (cachedTexts[i] != null)
                cachedTexts[i].EndDragSelectionCache();
        }

        cachedTexts.Clear();
        ClearLocalSpatialIndex();
    }

    public void ClearSelection()
    {
        selectedTexts.Clear();
        activeSelectionIndices.Clear();
        activeSelectionIndexSet.Clear();

        for (int i = orderedTexts.Count - 1; i >= 0; i--)
        {
            SelectableTMPText text = orderedTexts[i];
            if (text != null)
                text.ClearSelection();
        }
    }

    public bool ApplyLocalRect(
        RectTransform selectionSpace,
        Rect localRect,
        CursorHit anchor,
        CursorHit focus,
        bool dragForward)
    {
        selectedTexts.Clear();

        if (selectionSpace == null)
        {
            ClearSelection();
            return false;
        }

        bool selectionForward = ResolveSelectionDirection(anchor, focus, dragForward);
        if (!CanUseLocalSpatialIndex(selectionSpace))
            return ApplyLocalRectWithoutSpatialIndex(selectionSpace, localRect, anchor, focus, selectionForward);

        QueryLocalCandidates(localRect);
        ClearSelectionsOutsideCurrentQuery();

        for (int i = 0; i < queryCandidates.Count; i++)
        {
            int textIndex = queryCandidates[i];
            SelectableTMPText text = orderedTexts[textIndex];
            if (text == null)
                continue;

            if (TrySelectText(text, anchor, focus, selectionForward, out string selectedText))
            {
                selectedTexts.Add(selectedText);
                AddActiveSelectionIndex(textIndex);
                continue;
            }

            text.ClearSelection();
            RemoveActiveSelectionIndex(textIndex);
        }

        return selectedTexts.Count > 0;
    }

    public bool ApplyScreenRect(
        Rect screenRect,
        CursorHit anchor,
        CursorHit focus,
        bool dragForward)
    {
        selectedTexts.Clear();
        activeSelectionIndices.Clear();
        activeSelectionIndexSet.Clear();

        bool selectionForward = ResolveSelectionDirection(anchor, focus, dragForward);
        for (int i = 0; i < orderedTexts.Count; i++)
        {
            SelectableTMPText text = orderedTexts[i];
            if (text == null)
                continue;

            if (!text.OverlapsScreenRect(screenRect))
            {
                text.ClearSelection();
                continue;
            }

            if (TrySelectText(text, anchor, focus, selectionForward, out string selectedText))
            {
                selectedTexts.Add(selectedText);
                AddActiveSelectionIndex(i);
            }
        }

        return selectedTexts.Count > 0;
    }

    private bool ApplyLocalRectWithoutSpatialIndex(
        RectTransform selectionSpace,
        Rect localRect,
        CursorHit anchor,
        CursorHit focus,
        bool selectionForward)
    {
        activeSelectionIndices.Clear();
        activeSelectionIndexSet.Clear();

        for (int i = 0; i < orderedTexts.Count; i++)
        {
            SelectableTMPText text = orderedTexts[i];
            if (text == null)
                continue;

            if (!text.OverlapsLocalRect(selectionSpace, localRect))
            {
                text.ClearSelection();
                continue;
            }

            if (TrySelectText(text, anchor, focus, selectionForward, out string selectedText))
            {
                selectedTexts.Add(selectedText);
                AddActiveSelectionIndex(i);
            }
        }

        return selectedTexts.Count > 0;
    }

    private void BuildLocalSpatialIndex(RectTransform selectionSpace)
    {
        ClearLocalSpatialIndex();
        if (selectionSpace == null || orderedTexts.Count <= 0)
            return;

        EnsureSpatialCapacity(orderedTexts.Count);
        cachedSelectionSpace = selectionSpace;

        for (int i = 0; i < orderedTexts.Count; i++)
        {
            SelectableTMPText text = orderedTexts[i];
            if (text == null
                || !text.TryGetBoundsInRectTransformSpace(selectionSpace, out Rect bounds))
            {
                continue;
            }

            orderedLocalBounds[i] = bounds;
            hasOrderedLocalBounds[i] = true;
            int firstBucket = GetBucket(bounds.yMin);
            int lastBucket = GetBucket(bounds.yMax);
            for (int bucket = firstBucket; bucket <= lastBucket; bucket++)
            {
                if (!localSpatialBuckets.TryGetValue(bucket, out List<int> indices))
                {
                    indices = new List<int>();
                    localSpatialBuckets.Add(bucket, indices);
                }

                indices.Add(i);
            }
        }

        hasLocalSpatialIndex = localSpatialBuckets.Count > 0;
    }

    private void ClearLocalSpatialIndex()
    {
        localSpatialBuckets.Clear();
        queryCandidates.Clear();
        cachedSelectionSpace = null;
        hasLocalSpatialIndex = false;

        if (hasOrderedLocalBounds.Length > 0)
            Array.Clear(hasOrderedLocalBounds, 0, hasOrderedLocalBounds.Length);
    }

    private bool CanUseLocalSpatialIndex(RectTransform selectionSpace)
    {
        return hasLocalSpatialIndex
            && selectionSpace != null
            && selectionSpace == cachedSelectionSpace;
    }

    private void QueryLocalCandidates(Rect localRect)
    {
        BeginQuery();
        int firstBucket = GetBucket(localRect.yMin);
        int lastBucket = GetBucket(localRect.yMax);

        for (int bucket = firstBucket; bucket <= lastBucket; bucket++)
        {
            if (!localSpatialBuckets.TryGetValue(bucket, out List<int> indices))
                continue;

            for (int i = 0; i < indices.Count; i++)
            {
                int textIndex = indices[i];
                if (queryMarks[textIndex] == queryVersion
                    || !hasOrderedLocalBounds[textIndex]
                    || !localRect.Overlaps(orderedLocalBounds[textIndex], true))
                {
                    continue;
                }

                queryMarks[textIndex] = queryVersion;
                queryCandidates.Add(textIndex);
            }
        }

        queryCandidates.Sort();
    }

    private void QueryLocalCandidates(Vector2 localPosition)
    {
        BeginQuery();
        int bucket = GetBucket(localPosition.y);
        if (!localSpatialBuckets.TryGetValue(bucket, out List<int> indices))
            return;

        for (int i = 0; i < indices.Count; i++)
        {
            int textIndex = indices[i];
            if (queryMarks[textIndex] == queryVersion
                || !hasOrderedLocalBounds[textIndex]
                || !orderedLocalBounds[textIndex].Contains(localPosition))
            {
                continue;
            }

            queryMarks[textIndex] = queryVersion;
            queryCandidates.Add(textIndex);
        }
    }

    private void BeginQuery()
    {
        queryCandidates.Clear();
        if (queryVersion == int.MaxValue)
        {
            Array.Clear(queryMarks, 0, queryMarks.Length);
            queryVersion = 1;
            return;
        }

        queryVersion++;
    }

    private void ClearSelectionsOutsideCurrentQuery()
    {
        for (int i = activeSelectionIndices.Count - 1; i >= 0; i--)
        {
            int textIndex = activeSelectionIndices[i];
            if (textIndex >= 0
                && textIndex < queryMarks.Length
                && queryMarks[textIndex] == queryVersion)
            {
                continue;
            }

            if (textIndex >= 0 && textIndex < orderedTexts.Count && orderedTexts[textIndex] != null)
                orderedTexts[textIndex].ClearSelection();

            activeSelectionIndices.RemoveAt(i);
            activeSelectionIndexSet.Remove(textIndex);
        }
    }

    private void AddActiveSelectionIndex(int textIndex)
    {
        if (activeSelectionIndexSet.Add(textIndex))
            activeSelectionIndices.Add(textIndex);
    }

    private void RemoveActiveSelectionIndex(int textIndex)
    {
        if (!activeSelectionIndexSet.Remove(textIndex))
            return;

        activeSelectionIndices.Remove(textIndex);
    }

    private void EnsureSpatialCapacity(int count)
    {
        if (orderedLocalBounds.Length < count)
            orderedLocalBounds = new Rect[count];

        if (hasOrderedLocalBounds.Length < count)
            hasOrderedLocalBounds = new bool[count];
        else
            Array.Clear(hasOrderedLocalBounds, 0, count);

        if (queryMarks.Length < count)
            queryMarks = new int[count];
    }

    private static int GetBucket(float localY)
    {
        return Mathf.FloorToInt(localY / SpatialBucketHeight);
    }

    private static bool TrySelectText(
        SelectableTMPText text,
        CursorHit anchor,
        CursorHit focus,
        bool selectionForward,
        out string selectedText)
    {
        bool isAnchor = anchor.IsValid && text == anchor.Text;
        bool isFocus = focus.IsValid && text == focus.Text;

        if (isAnchor && isFocus)
        {
            return text.TrySelectBetweenCharacters(
                anchor.CharacterIndex,
                focus.CharacterIndex,
                out selectedText);
        }

        if (isAnchor)
            return text.TrySelectFromCharacter(anchor.CharacterIndex, selectionForward, out selectedText);

        if (isFocus)
            return text.TrySelectFromCharacter(focus.CharacterIndex, !selectionForward, out selectedText);

        return text.TrySelectWholeText(out selectedText);
    }

    private static bool ResolveSelectionDirection(
        CursorHit anchor,
        CursorHit focus,
        bool dragForward)
    {
        if (!anchor.IsValid || !focus.IsValid)
            return dragForward;

        if (anchor.TextIndex != focus.TextIndex)
            return anchor.TextIndex < focus.TextIndex;

        return anchor.CharacterIndex <= focus.CharacterIndex;
    }

    private static int CompareByDocumentPosition(SelectableTMPText a, SelectableTMPText b)
    {
        if (a == b)
            return 0;

        if (a == null)
            return 1;

        if (b == null)
            return -1;

        if (a.TryGetScreenBounds(out Rect aBounds) && b.TryGetScreenBounds(out Rect bBounds))
            return CompareCenters(aBounds.center, bBounds.center);

        return a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex());
    }

    private static int CompareCenters(Vector2 a, Vector2 b)
    {
        float yDelta = a.y - b.y;
        if (Mathf.Abs(yDelta) > 1f)
            return yDelta > 0f ? -1 : 1;

        float xDelta = a.x - b.x;
        if (Mathf.Abs(xDelta) > 1f)
            return xDelta < 0f ? -1 : 1;

        return 0;
    }
}
