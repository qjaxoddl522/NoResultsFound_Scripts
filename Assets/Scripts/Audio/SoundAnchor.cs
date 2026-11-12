using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class SoundAnchor : MonoBehaviour
{
    private static readonly Dictionary<string, SoundAnchor> anchorsById =
        new Dictionary<string, SoundAnchor>(StringComparer.Ordinal);

    [SerializeField] private string anchorId;

    public string AnchorId => anchorId;

    public static bool TryGet(string id, out SoundAnchor anchor)
    {
        anchor = null;

        if (string.IsNullOrWhiteSpace(id))
            return false;

        return anchorsById.TryGetValue(id.Trim(), out anchor) && anchor != null;
    }

    private void OnEnable()
    {
        Register();
    }

    private void OnDisable()
    {
        Unregister();
    }

    private void OnValidate()
    {
        if (Application.isPlaying)
        {
            Unregister();
            Register();
        }
    }

    private void Register()
    {
        if (string.IsNullOrWhiteSpace(anchorId))
            return;

        string normalizedId = anchorId.Trim();
        if (anchorsById.TryGetValue(normalizedId, out SoundAnchor existing)
            && existing != null
            && existing != this)
        {
            Debug.LogWarning($"Duplicate SoundAnchor id '{normalizedId}' on {name}. Keeping the latest enabled anchor.", this);
        }

        anchorsById[normalizedId] = this;
    }

    private void Unregister()
    {
        if (string.IsNullOrWhiteSpace(anchorId))
            return;

        string normalizedId = anchorId.Trim();
        if (anchorsById.TryGetValue(normalizedId, out SoundAnchor existing) && existing == this)
            anchorsById.Remove(normalizedId);
    }
}
