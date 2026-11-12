using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using VolFx;

[CreateAssetMenu(
    fileName = "VolFxUIDitherLut",
    menuName = "OS Desktop/VolFx UI Dither LUT")]
public sealed class VolFxUIDitherLutAssetSO : ScriptableObject
{
    [SerializeField] private Texture2D sourcePalette;
    [SerializeField] private DitherPass.LutGenerator.Gamma gamma;
    [SerializeField] private int lutSize = VolFxUIDitherLutBuilder.LutSize;
    [SerializeField] private int generatorVersion;
    [SerializeField] private string sourceHash = string.Empty;
    [SerializeField] private Texture2D nearestLut;
    [SerializeField] private Texture2D secondLut;
    [SerializeField] private Texture2D measureLut;

    public Texture2D SourcePalette => sourcePalette;
    public DitherPass.LutGenerator.Gamma Gamma => gamma;
    public int LutSize => lutSize;
    public int GeneratorVersion => generatorVersion;
    public string SourceHash => sourceHash;
    public Texture2D NearestLut => nearestLut;
    public Texture2D SecondLut => secondLut;
    public Texture2D MeasureLut => measureLut;
    public bool IsUsable =>
        sourcePalette != null
        && nearestLut != null
        && secondLut != null
        && measureLut != null
        && lutSize == VolFxUIDitherLutBuilder.LutSize;

#if UNITY_EDITOR
    public void SetBakedData(
        Texture2D palette,
        DitherPass.LutGenerator.Gamma nextGamma,
        int version,
        string hash,
        Texture2D nearest,
        Texture2D second,
        Texture2D measure)
    {
        sourcePalette = palette;
        gamma = nextGamma;
        lutSize = VolFxUIDitherLutBuilder.LutSize;
        generatorVersion = version;
        sourceHash = hash ?? string.Empty;
        nearestLut = nearest;
        secondLut = second;
        measureLut = measure;
    }
#endif
}

public static class VolFxUIDitherLutBuilder
{
    public const int LutSize = 16;
    public const int TextureWidth = LutSize * LutSize;
    public const int TextureHeight = LutSize;
    public const int GeneratorVersion = 2;
    private static readonly ProfilerMarker GenerateMarker =
        new ProfilerMarker("VolFxUIDitherLutBuilder.Generate");

    public sealed class Result
    {
        public Texture2D Nearest;
        public Texture2D Second;
        public Texture2D Measure;
        public int UniqueColorCount;
    }

    public static Result Generate(
        Texture2D palette,
        DitherPass.LutGenerator.Gamma gamma,
        HideFlags hideFlags = HideFlags.None)
    {
        using ProfilerMarker.AutoScope profilerScope = GenerateMarker.Auto();

        if (palette == null)
            throw new ArgumentNullException(nameof(palette));

        Color32[] sourcePixels = palette.GetPixels32();
        List<Color> colors = CollectUniqueOpaqueColors(sourcePixels);
        if (colors.Count < 2)
        {
            throw new InvalidOperationException(
                $"Palette '{palette.name}' must contain at least two unique, visible RGB colors.");
        }

        Color[] quantizedColors = new Color[colors.Count];
        for (int i = 0; i < colors.Count; i++)
            quantizedColors[i] = QuantizeToLut(colors[i]);

        int pixelCount = TextureWidth * TextureHeight;
        Color[] nearestPixels = new Color[pixelCount];
        Color[] secondPixels = new Color[pixelCount];
        Color[] measurePixels = new Color[pixelCount];
        Vector3 weights = ResolveWeights(gamma);

        for (int y = 0; y < TextureHeight; y++)
        {
            for (int x = 0; x < TextureWidth; x++)
            {
                int index = y * TextureWidth + x;
                Color lutColor = LutColorAt(x, y);
                FindNearestTwo(
                    lutColor,
                    colors,
                    weights,
                    out int nearestIndex,
                    out int secondIndex,
                    out _,
                    out _);
                nearestPixels[index] = colors[nearestIndex];
                secondPixels[index] = colors[secondIndex];

                FindNearestTwo(
                    lutColor,
                    quantizedColors,
                    weights,
                    out _,
                    out _,
                    out float nearestDistance,
                    out float secondDistance);
                float measure = secondDistance > 0.000001f
                    ? 1f - nearestDistance / secondDistance
                    : 0f;
                measure = Mathf.Clamp01(measure);
                measurePixels[index] = new Color(measure, measure, measure, 1f);
            }
        }

        Result result = new Result
        {
            Nearest = CreateTexture(
                "Nearest LUT",
                nearestPixels,
                FilterMode.Point,
                hideFlags),
            Second = CreateTexture(
                "Second LUT",
                secondPixels,
                FilterMode.Point,
                hideFlags),
            Measure = CreateTexture(
                "Measure LUT",
                measurePixels,
                FilterMode.Bilinear,
                hideFlags),
            UniqueColorCount = colors.Count
        };
        return result;
    }

    public static void DestroyResult(Result result, bool immediate)
    {
        if (result == null)
            return;

        DestroyTexture(result.Nearest, immediate);
        DestroyTexture(result.Second, immediate);
        DestroyTexture(result.Measure, immediate);
    }

    private static List<Color> CollectUniqueOpaqueColors(Color32[] sourcePixels)
    {
        List<Color> colors = new List<Color>();
        HashSet<int> seenRgb = new HashSet<int>();
        for (int i = 0; i < sourcePixels.Length; i++)
        {
            Color32 color = sourcePixels[i];
            if (color.a == 0)
                continue;

            int rgb = color.r | color.g << 8 | color.b << 16;
            if (!seenRgb.Add(rgb))
                continue;

            colors.Add(new Color32(color.r, color.g, color.b, 255));
        }

        return colors;
    }

    private static Texture2D CreateTexture(
        string name,
        Color[] pixels,
        FilterMode filterMode,
        HideFlags hideFlags)
    {
        // LUT values are data encoded in sRGB-number space. Keep the texture
        // linear so GPU sampling does not decode it before the shader performs
        // the single intended GammaToLinearSpace conversion.
        Texture2D texture = new Texture2D(
            TextureWidth,
            TextureHeight,
            TextureFormat.RGBA32,
            false,
            true)
        {
            name = name,
            filterMode = filterMode,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = hideFlags
        };
        texture.SetPixels(pixels);
        texture.Apply(false, false);
        return texture;
    }

    private static void FindNearestTwo(
        Color target,
        IReadOnlyList<Color> colors,
        Vector3 weights,
        out int nearestIndex,
        out int secondIndex,
        out float nearestDistance,
        out float secondDistance)
    {
        nearestIndex = 0;
        secondIndex = 1;
        nearestDistance = float.PositiveInfinity;
        secondDistance = float.PositiveInfinity;

        for (int i = 0; i < colors.Count; i++)
        {
            float distance = WeightedDistance(target, colors[i], weights);
            if (distance < nearestDistance)
            {
                secondDistance = nearestDistance;
                secondIndex = nearestIndex;
                nearestDistance = distance;
                nearestIndex = i;
            }
            else if (distance < secondDistance)
            {
                secondDistance = distance;
                secondIndex = i;
            }
        }
    }

    private static float WeightedDistance(Color a, Color b, Vector3 weights)
    {
        float r = (a.r - b.r) * weights.x;
        float g = (a.g - b.g) * weights.y;
        float blue = (a.b - b.b) * weights.z;
        return Mathf.Sqrt(r * r + g * g + blue * blue);
    }

    private static Vector3 ResolveWeights(DitherPass.LutGenerator.Gamma gamma)
    {
        switch (gamma)
        {
            case DitherPass.LutGenerator.Gamma.rec601:
                return new Vector3(0.299f, 0.587f, 0.114f);
            case DitherPass.LutGenerator.Gamma.rec709:
                return new Vector3(0.2126f, 0.7152f, 0.0722f);
            case DitherPass.LutGenerator.Gamma.rec2100:
                return new Vector3(0.2627f, 0.6780f, 0.0593f);
            case DitherPass.LutGenerator.Gamma.average:
                return new Vector3(0.33333f, 0.33333f, 0.33333f);
            default:
                throw new ArgumentOutOfRangeException(nameof(gamma), gamma, null);
        }
    }

    private static Color LutColorAt(int x, int y)
    {
        return new Color(
            (x % LutSize) / (LutSize - 1f),
            y / (LutSize - 1f),
            Mathf.FloorToInt(x / (float)LutSize) / (LutSize - 1f),
            1f);
    }

    private static Color QuantizeToLut(Color color)
    {
        float scale = (LutSize - 1f) / LutSize;
        float offset = 0.5f / LutSize;
        float step = 1f / LutSize;
        int x = Mathf.FloorToInt((Mathf.Min(color.r, 0.999f) * scale + offset) / step);
        int y = Mathf.FloorToInt((Mathf.Min(color.g, 0.999f) * scale + offset) / step);
        int z = Mathf.FloorToInt((Mathf.Min(color.b, 0.999f) * scale + offset) / step);
        return new Color(
            x / (LutSize - 1f),
            y / (LutSize - 1f),
            z / (LutSize - 1f),
            1f);
    }

    private static void DestroyTexture(Texture2D texture, bool immediate)
    {
        if (texture == null)
            return;

        if (immediate)
            UnityEngine.Object.DestroyImmediate(texture);
        else
            UnityEngine.Object.Destroy(texture);
    }
}

public static class VolFxUIDitherLutCache
{
    public readonly struct Set
    {
        public Set(
            Texture2D nearest,
            Texture2D second,
            Texture2D measure,
            bool isBaked)
        {
            Nearest = nearest;
            Second = second;
            Measure = measure;
            IsBaked = isBaked;
        }

        public Texture2D Nearest { get; }
        public Texture2D Second { get; }
        public Texture2D Measure { get; }
        public bool IsBaked { get; }
        public bool IsValid => Nearest != null && Second != null && Measure != null;
    }

    private readonly struct Key : IEquatable<Key>
    {
        private readonly Texture2D palette;
        private readonly DitherPass.LutGenerator.Gamma gamma;

        public Key(Texture2D palette, DitherPass.LutGenerator.Gamma gamma)
        {
            this.palette = palette;
            this.gamma = gamma;
        }

        public bool Equals(Key other)
        {
            return palette == other.palette && gamma == other.gamma;
        }

        public override bool Equals(object obj)
        {
            return obj is Key other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return ((palette != null ? palette.GetInstanceID() : 0) * 397)
                    ^ (int)gamma;
            }
        }
    }

    private const string CatalogResourcePath =
        "Generated/VolFxUIDitherLuts/VolFxUIDitherLutCatalog";

    private static readonly Dictionary<Key, Set> Sets =
        new Dictionary<Key, Set>();
    private static readonly List<VolFxUIDitherLutBuilder.Result> RuntimeResults =
        new List<VolFxUIDitherLutBuilder.Result>();
    private static readonly HashSet<int> MissingWarnings = new HashSet<int>();
    private static bool initialized;
    private static int runtimeGenerationCount;

    public static int RuntimeGenerationCount => runtimeGenerationCount;

    public static bool TryGet(
        Texture2D palette,
        DitherPass.LutGenerator.Gamma gamma,
        out Set set)
    {
        set = default;
        if (palette == null)
            return false;

        EnsureInitialized();
        Key key = new Key(palette, gamma);
        if (Sets.TryGetValue(key, out set) && set.IsValid)
            return true;

#if UNITY_EDITOR
        try
        {
            VolFxUIDitherLutBuilder.Result generated =
                VolFxUIDitherLutBuilder.Generate(
                    palette,
                    gamma,
                    HideFlags.HideAndDontSave);
            RuntimeResults.Add(generated);
            set = new Set(
                generated.Nearest,
                generated.Second,
                generated.Measure,
                false);
            Sets[key] = set;
            runtimeGenerationCount++;
            return true;
        }
        catch (Exception exception)
        {
            WarnMissingOnce(
                palette,
                gamma,
                $"Editor preview LUT generation failed: {exception.Message}");
            return false;
        }
#else
        WarnMissingOnce(
            palette,
            gamma,
            "No baked LUT was found. The original UI material will be used.");
        return false;
#endif
    }

    public static bool HasRuntimePreview(
        Texture2D palette,
        DitherPass.LutGenerator.Gamma gamma)
    {
        EnsureInitialized();
        return Sets.TryGetValue(new Key(palette, gamma), out Set set)
            && set.IsValid
            && !set.IsBaked;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Preload()
    {
        EnsureInitialized();
        VolFxUIDitherLutCatalogSO catalog = LoadCatalog();
        if (catalog != null && catalog.ShaderVariants != null)
            catalog.ShaderVariants.WarmUp();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ClearRuntimeResults();
        Sets.Clear();
        MissingWarnings.Clear();
        initialized = false;
        runtimeGenerationCount = 0;
    }

    private static void EnsureInitialized()
    {
        if (initialized)
            return;

        initialized = true;
        VolFxUIDitherLutCatalogSO catalog = LoadCatalog();
        if (catalog == null)
            return;

        IReadOnlyList<VolFxUIDitherLutAssetSO> entries = catalog.Entries;
        for (int i = 0; i < entries.Count; i++)
        {
            VolFxUIDitherLutAssetSO entry = entries[i];
            if (entry == null || !entry.IsUsable)
                continue;

            Sets[new Key(entry.SourcePalette, entry.Gamma)] = new Set(
                entry.NearestLut,
                entry.SecondLut,
                entry.MeasureLut,
                true);
        }
    }

    private static VolFxUIDitherLutCatalogSO LoadCatalog()
    {
        return Resources.Load<VolFxUIDitherLutCatalogSO>(CatalogResourcePath);
    }

    private static void WarnMissingOnce(
        Texture2D palette,
        DitherPass.LutGenerator.Gamma gamma,
        string reason)
    {
        int key = unchecked(palette.GetInstanceID() * 397 ^ (int)gamma);
        if (!MissingWarnings.Add(key))
            return;

        Debug.LogWarning(
            $"[{nameof(VolFxUIDitherLutCache)}] Palette '{palette.name}' ({gamma}): {reason}");
    }

    private static void ClearRuntimeResults()
    {
        bool immediate = !Application.isPlaying;
        for (int i = 0; i < RuntimeResults.Count; i++)
            VolFxUIDitherLutBuilder.DestroyResult(RuntimeResults[i], immediate);
        RuntimeResults.Clear();
    }

#if UNITY_EDITOR
    public static void ReloadBakedCatalogForEditor()
    {
        ClearRuntimeResults();
        Sets.Clear();
        MissingWarnings.Clear();
        initialized = false;
        runtimeGenerationCount = 0;
        EnsureInitialized();
    }
#endif
}
