using System;
using UnityEngine;

/// <summary>Search-session state that survives returning a result card to its pool.</summary>
public sealed class SearchResultState
{
    public WebSearchHit Hit { get; }
    public bool IsExpanded { get; private set; }
    public float CollapsedHeight { get; }
    public float Height { get; private set; }
    public float Top { get; internal set; }

    public event Action<SearchResultState, float> HeightChanged;

    public SearchResultState(WebSearchHit hit, float collapsedHeight)
    {
        Hit = hit;
        CollapsedHeight = Mathf.Max(1f, collapsedHeight);
        Height = CollapsedHeight;
    }

    public void RecordLayout(bool expanded, float height)
    {
        float previousHeight = Height;
        IsExpanded = expanded;
        Height = expanded ? Mathf.Max(1f, height) : CollapsedHeight;
        if (!Mathf.Approximately(previousHeight, Height))
            HeightChanged?.Invoke(this, previousHeight);
    }

    public void RestoreExpansion(float estimatedHeight)
    {
        // Keep the previous height offscreen; binding a card always measures its current content.
        RecordLayout(true, estimatedHeight);
    }
}
