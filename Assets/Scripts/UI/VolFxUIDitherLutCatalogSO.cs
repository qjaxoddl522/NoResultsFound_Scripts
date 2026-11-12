using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[CreateAssetMenu(
    fileName = "VolFxUIDitherLutCatalog",
    menuName = "OS Desktop/VolFx UI Dither LUT Catalog")]
public sealed class VolFxUIDitherLutCatalogSO : ScriptableObject
{
    [SerializeField] private List<VolFxUIDitherLutAssetSO> entries =
        new List<VolFxUIDitherLutAssetSO>();
    [SerializeField] private ShaderVariantCollection shaderVariants;

    public IReadOnlyList<VolFxUIDitherLutAssetSO> Entries => entries;
    public ShaderVariantCollection ShaderVariants => shaderVariants;

#if UNITY_EDITOR
    public void SetEntries(IEnumerable<VolFxUIDitherLutAssetSO> nextEntries)
    {
        entries.Clear();
        if (nextEntries == null)
            return;

        HashSet<VolFxUIDitherLutAssetSO> unique =
            new HashSet<VolFxUIDitherLutAssetSO>();
        foreach (VolFxUIDitherLutAssetSO entry in nextEntries)
        {
            if (entry != null && unique.Add(entry))
                entries.Add(entry);
        }
    }

    public void SetShaderVariants(ShaderVariantCollection variants)
    {
        shaderVariants = variants;
    }
#endif
}
