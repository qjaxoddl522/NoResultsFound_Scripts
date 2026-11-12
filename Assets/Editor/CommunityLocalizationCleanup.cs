using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine.Localization.Tables;

// PostData owns which comments exist; localization owns their translated text.
public static class CommunityLocalizationCleanup
{
    private static readonly Regex CommentKey = new Regex(
        @"^community\.post\.(.+)\.comment\.(\d+)$", RegexOptions.Compiled);

    public static int Reconcile(
        SharedTableData sharedData,
        IReadOnlyList<StringTable> tables,
        IReadOnlyDictionary<string, int> commentCounts,
        ISet<string> removedPostIds)
    {
        int removed = 0;
        foreach (var entry in new List<SharedTableData.SharedTableEntry>(sharedData.Entries))
        {
            bool remove = false;
            if (removedPostIds != null)
            {
                foreach (string postId in removedPostIds)
                {
                    if (entry.Key.StartsWith("community.post." + postId + ".", StringComparison.Ordinal))
                    {
                        remove = true;
                        break;
                    }
                }
            }

            Match match = CommentKey.Match(entry.Key);
            if (match.Success && commentCounts.TryGetValue(match.Groups[1].Value, out int count)
                && int.TryParse(match.Groups[2].Value, out int index) && index >= count)
                remove = true;

            if (!remove)
                continue;
            foreach (StringTable table in tables)
                if (table != null) table.RemoveEntry(entry.Id);
            sharedData.RemoveKey(entry.Id);
            removed++;
        }

        // Also bound locales which are not part of this particular sheet import.
        foreach (var pair in commentCounts)
        {
            string key = "community.post." + pair.Key + ".commentCount";
            foreach (StringTable table in tables)
            {
                var entry = table != null ? table.GetEntry(key) : null;
                if (entry != null && int.TryParse(entry.Value, out int count) && count > pair.Value)
                    entry.Value = pair.Value.ToString();
            }
        }
        return removed;
    }

    public static void PruneLocaleComments(SharedTableData sharedData, StringTable table,
        string postId, int commentCount)
    {
        string prefix = "community.post." + postId + ".comment.";
        foreach (var entry in sharedData.Entries)
        {
            if (entry.Key.StartsWith(prefix, StringComparison.Ordinal)
                && int.TryParse(entry.Key.Substring(prefix.Length), out int index)
                && index >= commentCount)
                table.RemoveEntry(entry.Id);
        }
    }
}
