using System;
using UnityEngine;

public sealed class EndingRootRegistry : MonoBehaviour
{
    [SerializeField] private EndingRootRegistration[] roots = Array.Empty<EndingRootRegistration>();

    public bool TryGetRoot(string rootId, out Transform root)
    {
        root = null;

        if (string.IsNullOrWhiteSpace(rootId))
        {
            return false;
        }

        for (int i = 0; i < roots.Length; i++)
        {
            EndingRootRegistration registration = roots[i];
            if (registration != null && registration.Matches(rootId))
            {
                root = registration.Root;
                return root != null;
            }
        }

        return false;
    }
}

[Serializable]
public sealed class EndingRootRegistration
{
    [SerializeField] private string rootId;
    [SerializeField] private Transform root;

    public string RootId => rootId;
    public Transform Root => root;

    public bool Matches(string targetRootId)
    {
        return !string.IsNullOrWhiteSpace(rootId)
            && string.Equals(rootId.Trim(), targetRootId?.Trim(), StringComparison.Ordinal);
    }
}
