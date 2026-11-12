using UnityEngine;

public enum VolFxUIDitherPaletteSource
{
    [InspectorName("대표 팔레트 프리셋")]
    Preset,
    [InspectorName("커스텀 텍스처")]
    CustomTexture
}

public enum VolFxUIDitherPalettePreset
{
    [InspectorName("Retro Web 32")]
    RetroWeb32,
    [InspectorName("Retro Web 64")]
    RetroWeb64,
    [InspectorName("Windows 95 256")]
    Windows95_256
}

public enum VolFxUIDitherSampling
{
    [InspectorName("Nearest (선명한 픽셀)")]
    Nearest,
    [InspectorName("Bilinear (일반 보간)")]
    Bilinear,
    [InspectorName("Soft 4-Tap (부드러운 저화질)")]
    Soft4Tap
}

[CreateAssetMenu(
    fileName = "VolFxUIDitherPaletteCatalog",
    menuName = "OS Desktop/VolFx UI Dither Palette Catalog")]
public sealed class VolFxUIDitherPaletteCatalogSO : ScriptableObject
{
    [SerializeField] private int generatorVersion;
    [SerializeField] private string sourceHash = string.Empty;
    [SerializeField] private Texture2D retroWeb32;
    [SerializeField] private Texture2D retroWeb64;
    [SerializeField] private Texture2D windows95_256;

    public int GeneratorVersion => generatorVersion;
    public string SourceHash => sourceHash;
    public Texture2D RetroWeb32 => retroWeb32;
    public Texture2D RetroWeb64 => retroWeb64;
    public Texture2D Windows95_256 => windows95_256;

    public Texture2D Resolve(VolFxUIDitherPalettePreset preset)
    {
        switch (preset)
        {
            case VolFxUIDitherPalettePreset.RetroWeb32:
                return retroWeb32;
            case VolFxUIDitherPalettePreset.RetroWeb64:
                return retroWeb64;
            case VolFxUIDitherPalettePreset.Windows95_256:
                return windows95_256;
            default:
                return null;
        }
    }

#if UNITY_EDITOR
    public void SetGeneratedData(
        int version,
        string hash,
        Texture2D palette32,
        Texture2D palette64,
        Texture2D palette256)
    {
        generatorVersion = version;
        sourceHash = hash ?? string.Empty;
        retroWeb32 = palette32;
        retroWeb64 = palette64;
        windows95_256 = palette256;
    }
#endif
}

public static class VolFxUIDitherPaletteLibrary
{
    private const string CatalogResourcePath =
        "Generated/VolFxUIDitherPalettes/VolFxUIDitherPaletteCatalog";

    private static VolFxUIDitherPaletteCatalogSO catalog;

    public static Texture2D Resolve(VolFxUIDitherPalettePreset preset)
    {
        EnsureLoaded();
        return catalog != null ? catalog.Resolve(preset) : null;
    }

    public static bool IsReady
    {
        get
        {
            EnsureLoaded();
            return catalog != null
                && catalog.RetroWeb32 != null
                && catalog.RetroWeb64 != null
                && catalog.Windows95_256 != null;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        catalog = null;
    }

    private static void EnsureLoaded()
    {
        if (catalog == null)
        {
            catalog = Resources.Load<VolFxUIDitherPaletteCatalogSO>(
                CatalogResourcePath);
        }
    }

#if UNITY_EDITOR
    public static void ReloadForEditor()
    {
        catalog = null;
        EnsureLoaded();
    }
#endif
}
