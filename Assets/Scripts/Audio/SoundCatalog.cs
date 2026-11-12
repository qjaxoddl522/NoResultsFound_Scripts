using System;
using System.Collections.Generic;
using UnityEngine;

public enum SoundBus
{
    Bgm,
    Sfx
}

[Serializable]
public sealed class SoundDefinition
{
    [SerializeField] private string id;
    [SerializeField] private SoundBus bus = SoundBus.Sfx;
    [SerializeField] private AudioClip clip;
    [Range(0f, 1f)]
    [SerializeField] private float volume = 1f;
    [Range(0.1f, 3f)]
    [SerializeField] private float pitch = 1f;
    [Range(0f, 1f)]
    [SerializeField] private float spatialBlend;
    [SerializeField] private float minDistance = 1f;
    [Min(0.01f)]
    [SerializeField] private float maxDistance = 500f;
    [SerializeField] private AudioRolloffMode rolloffMode = AudioRolloffMode.Logarithmic;

    public string Id => id;
    public SoundBus Bus => bus;
    public AudioClip Clip => clip;
    public float Volume => Mathf.Clamp01(volume);
    public float Pitch => Mathf.Max(0.1f, pitch);
    public float SpatialBlend => Mathf.Clamp01(spatialBlend);
    public float MinDistance => minDistance;
    public float MaxDistance => Mathf.Max(MinDistance + 0.01f, maxDistance);
    public AudioRolloffMode RolloffMode => rolloffMode;
}

[CreateAssetMenu(fileName = "SoundCatalog", menuName = "Darkweb/Audio/Sound Catalog")]
public sealed class SoundCatalog : ScriptableObject
{
    [SerializeField] private SoundDefinition[] sounds = Array.Empty<SoundDefinition>();

    public IReadOnlyList<SoundDefinition> Sounds => sounds;

    public bool TryGet(string id, SoundBus bus, out SoundDefinition definition)
    {
        definition = null;
        if (string.IsNullOrWhiteSpace(id) || sounds == null)
            return false;

        string normalizedId = id.Trim();
        for (int i = 0; i < sounds.Length; i++)
        {
            SoundDefinition candidate = sounds[i];
            if (candidate == null || candidate.Bus != bus)
                continue;

            if (!string.Equals(candidate.Id, normalizedId, StringComparison.Ordinal))
                continue;

            definition = candidate;
            return true;
        }

        return false;
    }
}
