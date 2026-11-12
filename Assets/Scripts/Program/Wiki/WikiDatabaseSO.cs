using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "WikiDatabase", menuName = "Darkweb/Wiki/Database")]
public sealed class WikiDatabaseSO : ScriptableObject
{
    [SerializeField] private WikiEntrySO[] entries = Array.Empty<WikiEntrySO>();

    public IReadOnlyList<WikiEntrySO> Entries => entries ?? Array.Empty<WikiEntrySO>();

    public bool TryGetRandomEntry(out WikiEntrySO entry)
    {
        entry = null;
        if (entries == null)
            return false;

        int eligibleCount = 0;
        for (int i = 0; i < entries.Length; i++)
        {
            WikiEntrySO candidate = entries[i];
            if (candidate == null || !candidate.IncludeInRandomSelection)
                continue;

            eligibleCount++;
            if (UnityEngine.Random.Range(0, eligibleCount) == 0)
                entry = candidate;
        }

        return entry != null;
    }

    public bool TryFindExactEntry(string query, out WikiEntrySO entry)
    {
        entry = null;
        string normalizedQuery = WikiEntrySO.NormalizeSearchTerm(query);
        if (normalizedQuery.Length == 0 || entries == null)
            return false;

        for (int i = 0; i < entries.Length; i++)
        {
            WikiEntrySO candidate = entries[i];
            if (candidate == null || !candidate.MatchesExact(normalizedQuery))
                continue;

            entry = candidate;
            return true;
        }

        return false;
    }

    public List<WikiEntrySO> SearchExact(string query)
    {
        var results = new List<WikiEntrySO>();
        string normalizedQuery = WikiEntrySO.NormalizeSearchTerm(query);
        if (normalizedQuery.Length == 0 || entries == null)
            return results;

        var addedEntries = new HashSet<WikiEntrySO>();
        for (int i = 0; i < entries.Length; i++)
        {
            WikiEntrySO candidate = entries[i];
            if (candidate == null
                || !candidate.MatchesExact(normalizedQuery)
                || !addedEntries.Add(candidate))
            {
                continue;
            }

            results.Add(candidate);
        }

        return results;
    }

    public bool TryFindEntry(string stableKey, out WikiEntrySO entry)
    {
        entry = null;
        string normalizedKey = WikiEntrySO.NormalizeSearchTerm(stableKey);
        string normalizedTitleKey = WikiEntrySO.NormalizeTitleSearchKey(stableKey);
        if (normalizedKey.Length == 0 || entries == null)
            return false;

        for (int i = 0; i < entries.Length; i++)
        {
            WikiEntrySO candidate = entries[i];
            if (candidate == null)
                continue;

            if (!string.Equals(candidate.EntryId, normalizedKey, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(candidate.name, normalizedKey, StringComparison.Ordinal)
                && !string.Equals(
                    WikiEntrySO.NormalizeTitleSearchKey(candidate.EntryName),
                    normalizedTitleKey,
                    StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            entry = candidate;
            return true;
        }

        return false;
    }
}
