using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Result offsets and document height, independent of instantiated UI objects.</summary>
public sealed class SearchResultListLayout
{
    private readonly List<SearchResultState> items = new List<SearchResultState>();
    private float spacing;
    private float paddingTop;
    private float paddingBottom;

    public int Count => items.Count;
    public SearchResultState this[int index] => items[index];
    public float TotalHeight { get; private set; }
    public event Action<SearchResultState, float> ItemHeightChanged;

    public void Reset(IReadOnlyList<WebSearchHit> hits, float collapsedHeight,
        float spacing, float paddingTop, float paddingBottom)
    {
        Clear();
        this.spacing = Mathf.Max(0f, spacing);
        this.paddingTop = Mathf.Max(0f, paddingTop);
        this.paddingBottom = Mathf.Max(0f, paddingBottom);

        if (hits != null)
        {
            for (int i = 0; i < hits.Count; i++)
            {
                var state = new SearchResultState(hits[i], collapsedHeight);
                state.HeightChanged += HandleHeightChanged;
                items.Add(state);
            }
        }

        RecalculateFrom(0);
    }

    public void Clear()
    {
        foreach (SearchResultState state in items)
            state.HeightChanged -= HandleHeightChanged;
        items.Clear();
        TotalHeight = 0f;
    }

    public int FindFirstIntersecting(float top)
    {
        int low = 0;
        int high = items.Count;
        while (low < high)
        {
            int mid = low + (high - low) / 2;
            if (items[mid].Top + items[mid].Height <= top)
                low = mid + 1;
            else
                high = mid;
        }
        return low;
    }

    public void GetVisibleRange(float top, float bottom, out int first, out int endExclusive)
    {
        first = FindFirstIntersecting(top);
        endExclusive = first;
        while (endExclusive < items.Count && items[endExclusive].Top < bottom)
            endExclusive++;
    }

    private void HandleHeightChanged(SearchResultState state, float previousHeight)
    {
        int index = items.IndexOf(state);
        if (index < 0)
            return;

        RecalculateFrom(index);
        ItemHeightChanged?.Invoke(state, previousHeight);
    }

    private void RecalculateFrom(int index)
    {
        float top = index == 0
            ? paddingTop
            : items[index - 1].Top + items[index - 1].Height + spacing;

        for (int i = index; i < items.Count; i++)
        {
            items[i].Top = top;
            top += items[i].Height + spacing;
        }

        TotalHeight = items.Count == 0
            ? paddingTop + paddingBottom
            : top - spacing + paddingBottom;
    }
}
