#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using VolFx;
using Object = UnityEngine.Object;

public static class VolFxUIDitherPaletteBaker
{
    public const string OutputFolder =
        "Assets/Resources/Generated/VolFxUIDitherPalettes";
    public const string CatalogPath =
        OutputFolder + "/VolFxUIDitherPaletteCatalog.asset";
    public const string MasterPalettePath =
        "Assets/VolFx/VolFx/Runtime/Passes/Lib/Dither/Data/Palette/" +
        "dither-windows-95-256-colours-1x.png";
    public const int GeneratorVersion = 2;

    private sealed class ColorBox
    {
        public ColorBox(List<Color32> colors)
        {
            Colors = colors;
        }

        public List<Color32> Colors { get; }
    }

    public static bool EnsureGenerated(bool forceRebuild = false)
    {
        Texture2D master =
            AssetDatabase.LoadAssetAtPath<Texture2D>(MasterPalettePath);
        if (master == null)
        {
            throw new InvalidOperationException(
                $"Windows 95 master palette was not found at '{MasterPalettePath}'.");
        }

        EnsureOutputFolders();
        Color32[] masterColors = CollectUniqueOpaqueColors(master);
        string sourceHash = VolFxUIDitherTextureHash.Compute(master);
        VolFxUIDitherPaletteCatalogSO catalog =
            AssetDatabase.LoadAssetAtPath<VolFxUIDitherPaletteCatalogSO>(
                CatalogPath);
        if (!forceRebuild
            && IsCurrent(catalog, sourceHash)
            && !HasOrphanedTextures(catalog))
        {
            VolFxUIDitherPaletteLibrary.ReloadForEditor();
            return false;
        }

        if (catalog == null)
        {
            catalog =
                ScriptableObject.CreateInstance<VolFxUIDitherPaletteCatalogSO>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
        }

        Texture2D palette32 = UpdatePaletteTexture(
            catalog,
            catalog.RetroWeb32,
            "Retro Web 32",
            ReducePalette(masterColors, 32));
        Texture2D palette64 = UpdatePaletteTexture(
            catalog,
            catalog.RetroWeb64,
            "Retro Web 64",
            ReducePalette(masterColors, 64));
        catalog.SetGeneratedData(
            GeneratorVersion,
            sourceHash,
            palette32,
            palette64,
            master);
        RemoveOrphanedTextures(palette32, palette64);
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(
            CatalogPath,
            ImportAssetOptions.ForceSynchronousImport);
        VolFxUIDitherPaletteLibrary.ReloadForEditor();
        RefreshLoadedEffects();
        return true;
    }

    public static Color32[] ReducePalette(
        IReadOnlyList<Color32> source,
        int targetColorCount)
    {
        if (source == null)
            throw new ArgumentNullException(nameof(source));
        if (targetColorCount < 2)
        {
            throw new ArgumentOutOfRangeException(
                nameof(targetColorCount),
                "A palette must contain at least two colors.");
        }

        List<Color32> unique = CollectUniqueOpaqueColors(source);
        if (unique.Count < targetColorCount)
        {
            throw new InvalidOperationException(
                $"The master palette contains {unique.Count} unique visible " +
                $"colors, fewer than the requested {targetColorCount}.");
        }

        List<ColorBox> boxes = new List<ColorBox>
        {
            new ColorBox(unique)
        };
        while (boxes.Count < targetColorCount)
        {
            int splitIndex = FindBoxToSplit(boxes);
            if (splitIndex < 0)
            {
                throw new InvalidOperationException(
                    $"Could not split the master palette into " +
                    $"{targetColorCount} deterministic groups.");
            }

            ColorBox box = boxes[splitIndex];
            int channel = ResolveSplitChannel(box.Colors);
            box.Colors.Sort((left, right) =>
                CompareColors(left, right, channel));
            int middle = box.Colors.Count / 2;
            List<Color32> lower = box.Colors.GetRange(0, middle);
            List<Color32> upper = box.Colors.GetRange(
                middle,
                box.Colors.Count - middle);
            boxes[splitIndex] = new ColorBox(lower);
            boxes.Insert(splitIndex + 1, new ColorBox(upper));
        }

        Color32[] result = new Color32[targetColorCount];
        for (int i = 0; i < boxes.Count; i++)
            result[i] = SelectRepresentative(boxes[i].Colors);
        Array.Sort(result, ComparePaletteOrder);
        return result;
    }

    [MenuItem("Tools/OS Desktop/Rebuild UI Dither Palettes")]
    private static void RebuildFromMenu()
    {
        try
        {
            EnsureGenerated(true);
            EditorUtility.DisplayDialog(
                "UI Dither Palettes",
                "Retro Web 32와 Retro Web 64 팔레트를 다시 생성했습니다.",
                "확인");
        }
        catch (Exception exception)
        {
            EditorUtility.DisplayDialog(
                "UI Dither Palette Generation Failed",
                exception.Message,
                "확인");
        }
    }

    private static bool IsCurrent(
        VolFxUIDitherPaletteCatalogSO catalog,
        string sourceHash)
    {
        return catalog != null
            && catalog.GeneratorVersion == GeneratorVersion
            && string.Equals(
                catalog.SourceHash,
                sourceHash,
                StringComparison.Ordinal)
            && catalog.Windows95_256 != null
            && CountUniqueOpaqueColors(catalog.RetroWeb32) == 32
            && CountUniqueOpaqueColors(catalog.RetroWeb64) == 64;
    }

    private static Color32[] CollectUniqueOpaqueColors(Texture2D texture)
    {
        if (texture == null)
            return Array.Empty<Color32>();

        try
        {
            return CollectUniqueOpaqueColors(texture.GetPixels32()).ToArray();
        }
        catch (UnityException exception)
        {
            throw new InvalidOperationException(
                $"Palette '{texture.name}' must be readable in the Editor.",
                exception);
        }
    }

    private static List<Color32> CollectUniqueOpaqueColors(
        IReadOnlyList<Color32> source)
    {
        List<Color32> colors = new List<Color32>();
        HashSet<int> seen = new HashSet<int>();
        for (int i = 0; i < source.Count; i++)
        {
            Color32 color = source[i];
            if (color.a == 0)
                continue;

            int packed = PackRgb(color);
            if (!seen.Add(packed))
                continue;

            color.a = 255;
            colors.Add(color);
        }

        colors.Sort((left, right) => PackRgb(left).CompareTo(PackRgb(right)));
        return colors;
    }

    private static int CountUniqueOpaqueColors(Texture2D texture)
    {
        return texture != null
            ? CollectUniqueOpaqueColors(texture).Length
            : 0;
    }

    private static int FindBoxToSplit(IReadOnlyList<ColorBox> boxes)
    {
        int bestIndex = -1;
        int bestRange = -1;
        int bestPopulation = -1;
        for (int i = 0; i < boxes.Count; i++)
        {
            List<Color32> colors = boxes[i].Colors;
            if (colors.Count < 2)
                continue;

            int range = ResolveLargestRange(colors);
            if (range > bestRange
                || range == bestRange && colors.Count > bestPopulation)
            {
                bestIndex = i;
                bestRange = range;
                bestPopulation = colors.Count;
            }
        }

        return bestIndex;
    }

    private static int ResolveSplitChannel(IReadOnlyList<Color32> colors)
    {
        ResolveRanges(colors, out int red, out int green, out int blue);
        if (red >= green && red >= blue)
            return 0;
        return green >= blue ? 1 : 2;
    }

    private static int ResolveLargestRange(IReadOnlyList<Color32> colors)
    {
        ResolveRanges(colors, out int red, out int green, out int blue);
        return Mathf.Max(red, Mathf.Max(green, blue));
    }

    private static void ResolveRanges(
        IReadOnlyList<Color32> colors,
        out int red,
        out int green,
        out int blue)
    {
        byte minR = 255;
        byte minG = 255;
        byte minB = 255;
        byte maxR = 0;
        byte maxG = 0;
        byte maxB = 0;
        for (int i = 0; i < colors.Count; i++)
        {
            Color32 color = colors[i];
            minR = Math.Min(minR, color.r);
            minG = Math.Min(minG, color.g);
            minB = Math.Min(minB, color.b);
            maxR = Math.Max(maxR, color.r);
            maxG = Math.Max(maxG, color.g);
            maxB = Math.Max(maxB, color.b);
        }

        red = maxR - minR;
        green = maxG - minG;
        blue = maxB - minB;
    }

    private static int CompareColors(
        Color32 left,
        Color32 right,
        int primaryChannel)
    {
        for (int offset = 0; offset < 3; offset++)
        {
            int channel = (primaryChannel + offset) % 3;
            int comparison =
                GetChannel(left, channel).CompareTo(GetChannel(right, channel));
            if (comparison != 0)
                return comparison;
        }

        return 0;
    }

    private static int GetChannel(Color32 color, int channel)
    {
        switch (channel)
        {
            case 0:
                return color.r;
            case 1:
                return color.g;
            default:
                return color.b;
        }
    }

    private static Color32 SelectRepresentative(IReadOnlyList<Color32> colors)
    {
        double sumR = 0;
        double sumG = 0;
        double sumB = 0;
        for (int i = 0; i < colors.Count; i++)
        {
            sumR += colors[i].r;
            sumG += colors[i].g;
            sumB += colors[i].b;
        }

        double averageR = sumR / colors.Count;
        double averageG = sumG / colors.Count;
        double averageB = sumB / colors.Count;
        Color32 best = colors[0];
        double bestDistance = double.PositiveInfinity;
        for (int i = 0; i < colors.Count; i++)
        {
            Color32 candidate = colors[i];
            double red = candidate.r - averageR;
            double green = candidate.g - averageG;
            double blue = candidate.b - averageB;
            double distance = red * red + green * green + blue * blue;
            if (distance < bestDistance
                || Math.Abs(distance - bestDistance) < 0.000001
                && PackRgb(candidate) < PackRgb(best))
            {
                best = candidate;
                bestDistance = distance;
            }
        }

        best.a = 255;
        return best;
    }

    private static int ComparePaletteOrder(Color32 left, Color32 right)
    {
        int leftLuminance = left.r * 2126 + left.g * 7152 + left.b * 722;
        int rightLuminance = right.r * 2126 + right.g * 7152 + right.b * 722;
        int comparison = leftLuminance.CompareTo(rightLuminance);
        return comparison != 0
            ? comparison
            : PackRgb(left).CompareTo(PackRgb(right));
    }

    private static Texture2D UpdatePaletteTexture(
        VolFxUIDitherPaletteCatalogSO catalog,
        Texture2D existing,
        string name,
        Color32[] colors)
    {
        bool canReuse = existing != null
            && AssetDatabase.IsSubAsset(existing)
            && string.Equals(
                AssetDatabase.GetAssetPath(existing),
                CatalogPath,
                StringComparison.Ordinal);
        Texture2D texture = canReuse
            ? existing
            : new Texture2D(
                colors.Length,
                1,
                TextureFormat.RGBA32,
                false,
                false);

        if (texture.width != colors.Length
            || texture.height != 1
            || texture.format != TextureFormat.RGBA32)
        {
            texture.Reinitialize(
                colors.Length,
                1,
                TextureFormat.RGBA32,
                false);
        }

        texture.name = name;
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.hideFlags = HideFlags.HideInHierarchy;
        texture.SetPixels32(colors);
        texture.Apply(false, false);

        if (!canReuse)
        {
            AssetDatabase.AddObjectToAsset(texture, catalog);
        }
        else
        {
            EditorUtility.SetDirty(texture);
        }

        return texture;
    }

    private static int PackRgb(Color32 color)
    {
        return color.r << 16 | color.g << 8 | color.b;
    }

    private static bool HasOrphanedTextures(
        VolFxUIDitherPaletteCatalogSO catalog)
    {
        if (catalog == null)
            return false;

        bool found32 = false;
        bool found64 = false;
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(CatalogPath);
        for (int i = 0; i < assets.Length; i++)
        {
            if (!(assets[i] is Texture2D texture))
                continue;

            if (texture == catalog.RetroWeb32)
                found32 = true;
            else if (texture == catalog.RetroWeb64)
                found64 = true;
            else
                return true;
        }

        return !found32 || !found64;
    }

    private static void RemoveOrphanedTextures(
        Texture2D palette32,
        Texture2D palette64)
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(CatalogPath);
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Texture2D texture
                && texture != palette32
                && texture != palette64)
            {
                Object.DestroyImmediate(texture, true);
            }
        }
    }

    private static void RefreshLoadedEffects()
    {
        VolFxUIDitherEffect[] effects =
            Resources.FindObjectsOfTypeAll<VolFxUIDitherEffect>();
        for (int i = 0; i < effects.Length; i++)
        {
            if (effects[i] != null)
                effects[i].RefreshMaterial();
        }
    }

    private static void EnsureOutputFolders()
    {
        EnsureFolder("Assets", "Resources");
        EnsureFolder("Assets/Resources", "Generated");
        EnsureFolder("Assets/Resources/Generated", "VolFxUIDitherPalettes");
    }

    private static void EnsureFolder(string parent, string child)
    {
        string path = parent + "/" + child;
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder(parent, child);
    }
}

internal static class VolFxUIDitherTextureHash
{
    public static string Compute(Texture2D texture)
    {
        if (texture == null)
            return string.Empty;

        Color32[] pixels;
        try
        {
            pixels = texture.GetPixels32();
        }
        catch (UnityException exception)
        {
            throw new InvalidOperationException(
                $"Texture '{texture.name}' must be readable in the Editor.",
                exception);
        }

        byte[] data = new byte[8 + pixels.Length * 4];
        WriteInt32(data, 0, texture.width);
        WriteInt32(data, 4, texture.height);
        for (int i = 0; i < pixels.Length; i++)
        {
            int offset = 8 + i * 4;
            Color32 color = pixels[i];
            data[offset] = color.r;
            data[offset + 1] = color.g;
            data[offset + 2] = color.b;
            data[offset + 3] = color.a;
        }

        using MD5 md5 = MD5.Create();
        byte[] digest = md5.ComputeHash(data);
        StringBuilder builder = new StringBuilder(digest.Length * 2);
        for (int i = 0; i < digest.Length; i++)
            builder.Append(digest[i].ToString("x2"));
        return builder.ToString();
    }

    private static void WriteInt32(byte[] destination, int offset, int value)
    {
        destination[offset] = (byte)value;
        destination[offset + 1] = (byte)(value >> 8);
        destination[offset + 2] = (byte)(value >> 16);
        destination[offset + 3] = (byte)(value >> 24);
    }
}

[InitializeOnLoad]
internal static class VolFxUIDitherPaletteInitializer
{
    static VolFxUIDitherPaletteInitializer()
    {
        EditorApplication.delayCall -= EnsurePaletteAssets;
        EditorApplication.delayCall += EnsurePaletteAssets;
    }

    private static void EnsurePaletteAssets()
    {
        EditorApplication.delayCall -= EnsurePaletteAssets;
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        try
        {
            VolFxUIDitherPaletteBaker.EnsureGenerated();
        }
        catch (Exception exception)
        {
            Debug.LogError(
                "[UI Dither Palette] Automatic generation failed: " +
                exception.Message);
        }
    }
}

public static class VolFxUIDitherLutBaker
{
    public const string OutputFolder =
        "Assets/Resources/Generated/VolFxUIDitherLuts";
    public const string CatalogPath =
        OutputFolder + "/VolFxUIDitherLutCatalog.asset";
    public const string ShaderVariantsPath =
        OutputFolder + "/VolFxUIDitherShaderVariants.shadervariants";

    public enum BakeStatus
    {
        Missing,
        OutOfDate,
        Baked
    }

    public readonly struct BakeReport
    {
        public BakeReport(bool changed, int requiredCount, List<string> errors)
        {
            Changed = changed;
            RequiredCount = requiredCount;
            Errors = errors;
        }

        public bool Changed { get; }
        public int RequiredCount { get; }
        public List<string> Errors { get; }
        public bool Succeeded => Errors == null || Errors.Count == 0;
    }

    private readonly struct Combination : IEquatable<Combination>
    {
        public Combination(
            Texture2D palette,
            DitherPass.LutGenerator.Gamma gamma)
        {
            Palette = palette;
            Gamma = gamma;
        }

        public Texture2D Palette { get; }
        public DitherPass.LutGenerator.Gamma Gamma { get; }

        public bool Equals(Combination other)
        {
            return Palette == other.Palette && Gamma == other.Gamma;
        }

        public override bool Equals(object obj)
        {
            return obj is Combination other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return ((Palette != null ? Palette.GetInstanceID() : 0) * 397)
                    ^ (int)Gamma;
            }
        }
    }

    public static BakeReport EnsureAllRequiredLuts(bool forceRebuild = false)
    {
        bool palettesChanged;
        try
        {
            palettesChanged =
                VolFxUIDitherPaletteBaker.EnsureGenerated(forceRebuild);
        }
        catch (Exception exception)
        {
            return new BakeReport(
                false,
                0,
                new List<string> { exception.Message });
        }

        HashSet<Combination> combinations = CollectRequiredCombinations();
        return BakeCombinations(
            combinations,
            forceRebuild,
            palettesChanged);
    }

    public static BakeReport EnsureForEffects(
        IEnumerable<VolFxUIDitherEffect> effects,
        bool forceRebuild = false)
    {
        bool palettesChanged;
        try
        {
            palettesChanged =
                VolFxUIDitherPaletteBaker.EnsureGenerated(forceRebuild);
        }
        catch (Exception exception)
        {
            return new BakeReport(
                false,
                0,
                new List<string> { exception.Message });
        }

        HashSet<Combination> combinations = new HashSet<Combination>();
        if (effects != null)
        {
            foreach (VolFxUIDitherEffect effect in effects)
                AddEffectCombination(effect, combinations);
        }

        return BakeCombinations(
            combinations,
            forceRebuild,
            palettesChanged);
    }

    public static BakeStatus GetStatus(
        Texture2D palette,
        DitherPass.LutGenerator.Gamma gamma)
    {
        if (palette == null)
            return BakeStatus.Missing;

        VolFxUIDitherLutAssetSO entry = FindEntry(palette, gamma);
        if (entry == null)
            return BakeStatus.Missing;

        return IsCurrent(entry, palette, gamma)
            ? BakeStatus.Baked
            : BakeStatus.OutOfDate;
    }

    [MenuItem("Tools/OS Desktop/Rebuild UI Dither LUTs")]
    private static void RebuildAllFromMenu()
    {
        BakeReport report = EnsureAllRequiredLuts(true);
        if (!report.Succeeded)
        {
            EditorUtility.DisplayDialog(
                "UI Dither LUT Bake Failed",
                string.Join("\n", report.Errors),
                "확인");
            return;
        }

        EditorUtility.DisplayDialog(
            "UI Dither LUT Bake",
            $"{report.RequiredCount}개 팔레트 조합을 생성했습니다.",
            "확인");
    }

    private static BakeReport BakeCombinations(
        HashSet<Combination> combinations,
        bool forceRebuild,
        bool initialChanged)
    {
        List<string> errors = new List<string>();
        if (combinations == null)
            combinations = new HashSet<Combination>();

        EnsureOutputFolders();
        VolFxUIDitherLutCatalogSO catalog =
            AssetDatabase.LoadAssetAtPath<VolFxUIDitherLutCatalogSO>(CatalogPath);
        bool changed = initialChanged;
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<VolFxUIDitherLutCatalogSO>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
            changed = true;
        }

        List<VolFxUIDitherLutAssetSO> entries =
            new List<VolFxUIDitherLutAssetSO>();
        if (catalog.Entries != null)
        {
            for (int i = 0; i < catalog.Entries.Count; i++)
            {
                VolFxUIDitherLutAssetSO entry = catalog.Entries[i];
                if (entry != null && !entries.Contains(entry))
                    entries.Add(entry);
            }
        }

        int completed = 0;
        try
        {
            foreach (Combination combination in combinations)
            {
                completed++;
                EditorUtility.DisplayProgressBar(
                    "UI Dither LUT Bake",
                    combination.Palette != null
                        ? combination.Palette.name
                        : "Invalid palette",
                    combinations.Count > 0
                        ? completed / (float)combinations.Count
                        : 1f);

                if (combination.Palette == null)
                    continue;

                VolFxUIDitherLutAssetSO entry =
                    FindEntry(entries, combination.Palette, combination.Gamma);
                if (entry != null
                    && !forceRebuild
                    && IsCurrent(entry, combination.Palette, combination.Gamma))
                {
                    changed |= RemoveOrphanedTextures(entry);
                    continue;
                }

                try
                {
                    if (entry == null)
                    {
                        entry = ScriptableObject.CreateInstance<
                            VolFxUIDitherLutAssetSO>();
                        string entryPath = BuildEntryPath(
                            combination.Palette,
                            combination.Gamma);
                        AssetDatabase.CreateAsset(entry, entryPath);
                        entries.Add(entry);
                    }

                    VolFxUIDitherLutBuilder.Result generated =
                        VolFxUIDitherLutBuilder.Generate(
                            combination.Palette,
                            combination.Gamma);
                    Texture2D nearest = UpdateBakedTexture(
                        entry,
                        entry.NearestLut,
                        generated.Nearest,
                        "Nearest LUT");
                    Texture2D second = UpdateBakedTexture(
                        entry,
                        entry.SecondLut,
                        generated.Second,
                        "Second LUT");
                    Texture2D measure = UpdateBakedTexture(
                        entry,
                        entry.MeasureLut,
                        generated.Measure,
                        "Measure LUT");

                    entry.SetBakedData(
                        combination.Palette,
                        combination.Gamma,
                        VolFxUIDitherLutBuilder.GeneratorVersion,
                        GetSourceHash(combination.Palette),
                        nearest,
                        second,
                        measure);
                    RemoveOrphanedTextures(entry);
                    EditorUtility.SetDirty(entry);
                    changed = true;
                }
                catch (Exception exception)
                {
                    errors.Add(
                        $"{combination.Palette.name} ({combination.Gamma}): " +
                        exception.Message);
                }
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        ShaderVariantCollection variants =
            EnsureShaderVariants(forceRebuild, ref changed, errors);
        catalog.SetEntries(entries);
        catalog.SetShaderVariants(variants);
        EditorUtility.SetDirty(catalog);

        if (changed)
        {
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(
                CatalogPath,
                ImportAssetOptions.ForceSynchronousImport);
            VolFxUIDitherLutCache.ReloadBakedCatalogForEditor();
            RefreshLoadedEffects();
        }

        return new BakeReport(changed, combinations.Count, errors);
    }

    private static void RefreshLoadedEffects()
    {
        VolFxUIDitherEffect[] loaded =
            Resources.FindObjectsOfTypeAll<VolFxUIDitherEffect>();
        for (int i = 0; i < loaded.Length; i++)
        {
            if (loaded[i] != null)
                loaded[i].RefreshMaterial();
        }
    }

    private static HashSet<Combination> CollectRequiredCombinations()
    {
        HashSet<Combination> combinations = new HashSet<Combination>();
        string scriptGuid = FindEffectScriptGuid();

        string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab");
        for (int i = 0; i < prefabGuids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(prefabGuids[i]);
            if (!AssetTextMayContainScript(path, scriptGuid))
                continue;

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
                continue;

            VolFxUIDitherEffect[] effects =
                prefab.GetComponentsInChildren<VolFxUIDitherEffect>(true);
            AddEffects(effects, combinations);
        }

        string[] sceneGuids = AssetDatabase.FindAssets("t:Scene");
        for (int i = 0; i < sceneGuids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(sceneGuids[i]);
            if (!AssetTextMayContainScript(path, scriptGuid))
                continue;

            Scene previewScene = default;
            try
            {
                previewScene = EditorSceneManager.OpenPreviewScene(path);
                GameObject[] roots = previewScene.GetRootGameObjects();
                for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
                {
                    VolFxUIDitherEffect[] effects =
                        roots[rootIndex].GetComponentsInChildren<
                            VolFxUIDitherEffect>(true);
                    AddEffects(effects, combinations);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning(
                    $"[UI Dither LUT] Could not inspect scene '{path}': " +
                    exception.Message);
            }
            finally
            {
                if (previewScene.IsValid())
                    EditorSceneManager.ClosePreviewScene(previewScene);
            }
        }

        return combinations;
    }

    private static void AddEffects(
        IEnumerable<VolFxUIDitherEffect> effects,
        HashSet<Combination> combinations)
    {
        if (effects == null)
            return;

        foreach (VolFxUIDitherEffect effect in effects)
            AddEffectCombination(effect, combinations);
    }

    private static void AddEffectCombination(
        VolFxUIDitherEffect effect,
        HashSet<Combination> combinations)
    {
        if (effect == null || effect.Palette == null)
            return;

        combinations.Add(new Combination(effect.Palette, effect.PaletteGamma));
    }

    private static VolFxUIDitherLutAssetSO FindEntry(
        Texture2D palette,
        DitherPass.LutGenerator.Gamma gamma)
    {
        VolFxUIDitherLutCatalogSO catalog =
            AssetDatabase.LoadAssetAtPath<VolFxUIDitherLutCatalogSO>(CatalogPath);
        return catalog != null
            ? FindEntry(catalog.Entries, palette, gamma)
            : null;
    }

    private static VolFxUIDitherLutAssetSO FindEntry(
        IReadOnlyList<VolFxUIDitherLutAssetSO> entries,
        Texture2D palette,
        DitherPass.LutGenerator.Gamma gamma)
    {
        if (entries == null)
            return null;

        for (int i = 0; i < entries.Count; i++)
        {
            VolFxUIDitherLutAssetSO entry = entries[i];
            if (entry != null
                && entry.SourcePalette == palette
                && entry.Gamma == gamma)
            {
                return entry;
            }
        }

        return null;
    }

    private static bool IsCurrent(
        VolFxUIDitherLutAssetSO entry,
        Texture2D palette,
        DitherPass.LutGenerator.Gamma gamma)
    {
        return entry != null
            && entry.IsUsable
            && entry.SourcePalette == palette
            && entry.Gamma == gamma
            && entry.GeneratorVersion
                == VolFxUIDitherLutBuilder.GeneratorVersion
            && string.Equals(
                entry.SourceHash,
                GetSourceHash(palette),
                StringComparison.Ordinal);
    }

    private static string GetSourceHash(Texture2D palette)
    {
        return VolFxUIDitherTextureHash.Compute(palette);
    }

    private static string BuildEntryPath(
        Texture2D palette,
        DitherPass.LutGenerator.Gamma gamma)
    {
        string palettePath = AssetDatabase.GetAssetPath(palette);
        string guid = AssetDatabase.AssetPathToGUID(palettePath);
        if (string.IsNullOrEmpty(guid))
            guid = Math.Abs(palette.GetInstanceID()).ToString();

        return $"{OutputFolder}/{guid}_{gamma}_x16.asset";
    }

    private static Texture2D UpdateBakedTexture(
        VolFxUIDitherLutAssetSO entry,
        Texture2D existing,
        Texture2D generated,
        string name)
    {
        string entryPath = AssetDatabase.GetAssetPath(entry);
        bool canReuse = existing != null
            && AssetDatabase.IsSubAsset(existing)
            && string.Equals(
                AssetDatabase.GetAssetPath(existing),
                entryPath,
                StringComparison.Ordinal);
        if (!canReuse)
        {
            generated.name = name;
            generated.hideFlags = HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(generated, entry);
            return generated;
        }

        if (existing.width != generated.width
            || existing.height != generated.height
            || existing.format != generated.format)
        {
            existing.Reinitialize(
                generated.width,
                generated.height,
                generated.format,
                false);
        }

        existing.name = name;
        existing.filterMode = generated.filterMode;
        existing.wrapMode = generated.wrapMode;
        existing.hideFlags = HideFlags.HideInHierarchy;
        existing.SetPixels32(generated.GetPixels32());
        existing.Apply(false, false);
        EditorUtility.SetDirty(existing);
        Object.DestroyImmediate(generated);
        return existing;
    }

    private static bool RemoveOrphanedTextures(
        VolFxUIDitherLutAssetSO entry)
    {
        string path = AssetDatabase.GetAssetPath(entry);
        if (string.IsNullOrEmpty(path))
            return false;

        bool changed = false;
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Texture2D texture
                && texture != entry.NearestLut
                && texture != entry.SecondLut
                && texture != entry.MeasureLut)
            {
                Object.DestroyImmediate(texture, true);
                changed = true;
            }
        }

        return changed;
    }

    private static ShaderVariantCollection EnsureShaderVariants(
        bool forceRebuild,
        ref bool changed,
        List<string> errors)
    {
        ShaderVariantCollection variants =
            AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(
                ShaderVariantsPath);
        if (variants != null && !forceRebuild)
            return variants;

        if (variants == null)
        {
            variants = new ShaderVariantCollection
            {
                name = "VolFx UI Dither Shader Variants"
            };
            AssetDatabase.CreateAsset(variants, ShaderVariantsPath);
        }
        else
        {
            variants.Clear();
        }

        Shader shader = Shader.Find("UI/VolFx Pixel Dither");
        if (shader == null)
        {
            errors.Add("Shader 'UI/VolFx Pixel Dither' was not found.");
            return variants;
        }

        AddVariant(variants, shader, Array.Empty<string>(), errors);
        AddVariant(
            variants,
            shader,
            new[] { "UNITY_UI_CLIP_RECT" },
            errors);
        AddVariant(
            variants,
            shader,
            new[] { "UNITY_UI_ALPHACLIP" },
            errors);
        AddVariant(
            variants,
            shader,
            new[] { "UNITY_UI_CLIP_RECT", "UNITY_UI_ALPHACLIP" },
            errors);
        EditorUtility.SetDirty(variants);
        changed = true;
        return variants;
    }

    private static void AddVariant(
        ShaderVariantCollection variants,
        Shader shader,
        string[] keywords,
        List<string> errors)
    {
        try
        {
            variants.Add(
                new ShaderVariantCollection.ShaderVariant(
                    shader,
                    PassType.Normal,
                    keywords));
        }
        catch (Exception exception)
        {
            errors.Add(
                $"Could not register shader variant " +
                $"[{string.Join(", ", keywords)}]: {exception.Message}");
        }
    }

    private static string FindEffectScriptGuid()
    {
        string[] guids =
            AssetDatabase.FindAssets("VolFxUIDitherEffect t:MonoScript");
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
            if (script != null
                && script.GetClass() == typeof(VolFxUIDitherEffect))
            {
                return guids[i];
            }
        }

        return string.Empty;
    }

    private static bool AssetTextMayContainScript(
        string assetPath,
        string scriptGuid)
    {
        if (string.IsNullOrEmpty(scriptGuid)
            || string.IsNullOrEmpty(assetPath)
            || !File.Exists(assetPath))
        {
            return true;
        }

        try
        {
            using (FileStream stream = File.OpenRead(assetPath))
            using (StreamReader reader = new StreamReader(stream))
            {
                char[] prefix = new char[5];
                int read = reader.Read(prefix, 0, prefix.Length);
                string start = new string(prefix, 0, read);
                if (!start.StartsWith("%YAML", StringComparison.Ordinal))
                    return true;

                string remainder = reader.ReadToEnd();
                return remainder.IndexOf(
                    scriptGuid,
                    StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }
        catch
        {
            return true;
        }
    }

    private static void EnsureOutputFolders()
    {
        EnsureFolder("Assets", "Resources");
        EnsureFolder("Assets/Resources", "Generated");
        EnsureFolder("Assets/Resources/Generated", "VolFxUIDitherLuts");
    }

    private static void EnsureFolder(string parent, string child)
    {
        string path = parent + "/" + child;
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder(parent, child);
    }
}

[InitializeOnLoad]
internal static class VolFxUIDitherPlayModeBaker
{
    private static bool resumeAfterBake;
    private static bool skipNextPreflight;

    static VolFxUIDitherPlayModeBaker()
    {
        EditorApplication.playModeStateChanged -= HandlePlayModeStateChanged;
        EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
    }

    private static void HandlePlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode)
        {
            if (skipNextPreflight)
            {
                skipNextPreflight = false;
                return;
            }

            VolFxUIDitherLutBaker.BakeReport report =
                VolFxUIDitherLutBaker.EnsureAllRequiredLuts();
            if (!report.Succeeded)
            {
                EditorApplication.isPlaying = false;
                Debug.LogError(
                    "[UI Dither LUT] Play Mode was cancelled:\n"
                    + string.Join("\n", report.Errors));
                return;
            }

            if (report.Changed)
            {
                resumeAfterBake = true;
                EditorApplication.isPlaying = false;
                EditorApplication.update -= ResumePlayModeWhenReady;
                EditorApplication.update += ResumePlayModeWhenReady;
                Debug.Log(
                    $"[UI Dither LUT] Baked {report.RequiredCount} palette " +
                    "combination(s). Play Mode will resume automatically.");
            }
        }
    }

    private static void ResumePlayModeWhenReady()
    {
        if (!resumeAfterBake)
        {
            EditorApplication.update -= ResumePlayModeWhenReady;
            return;
        }

        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        EditorApplication.update -= ResumePlayModeWhenReady;
        resumeAfterBake = false;
        skipNextPreflight = true;
        EditorApplication.EnterPlaymode();
    }
}

internal sealed class VolFxUIDitherBuildPreprocessor :
    IPreprocessBuildWithReport
{
    public int callbackOrder => -1000;

    public void OnPreprocessBuild(BuildReport report)
    {
        VolFxUIDitherLutBaker.BakeReport bakeReport =
            VolFxUIDitherLutBaker.EnsureAllRequiredLuts();
        if (!bakeReport.Succeeded)
        {
            throw new BuildFailedException(
                "UI Dither LUT bake failed:\n"
                + string.Join("\n", bakeReport.Errors));
        }
    }
}

[CustomEditor(typeof(VolFxUIDitherEffect))]
[CanEditMultipleObjects]
public sealed class VolFxUIDitherEffectEditor : Editor
{
    private const string DefaultPatternPath =
        "Assets/VolFx/VolFx/Runtime/Passes/Lib/Dither/Data/Pattern/" +
        "dither-pattern-a.png";

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.PropertyField(
                serializedObject.FindProperty("m_Script"));
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("공통 팔레트", EditorStyles.boldLabel);
        SerializedProperty paletteSource =
            serializedObject.FindProperty("paletteSource");
        SerializedProperty palettePreset =
            serializedObject.FindProperty("palettePreset");
        EditorGUILayout.PropertyField(
            paletteSource,
            new GUIContent(
                "팔레트 방식",
                "Preset은 공통 팔레트, Custom Texture는 직접 지정한 팔레트를 사용합니다."));

        bool sourceMixed = paletteSource.hasMultipleDifferentValues;
        VolFxUIDitherPaletteSource source =
            (VolFxUIDitherPaletteSource)paletteSource.enumValueIndex;
        if (sourceMixed || source == VolFxUIDitherPaletteSource.Preset)
        {
            EditorGUILayout.PropertyField(
                palettePreset,
                new GUIContent(
                    "대표 팔레트",
                    "사진에서 색을 추출하지 않는 고정 공통 팔레트입니다."));
        }

        if (sourceMixed
            || source == VolFxUIDitherPaletteSource.CustomTexture)
        {
            EditorGUILayout.PropertyField(
                serializedObject.FindProperty("palette"),
                new GUIContent("커스텀 팔레트"));
        }

        EditorGUILayout.PropertyField(
            serializedObject.FindProperty("pattern"),
            new GUIContent("디더 패턴"));
        EditorGUILayout.PropertyField(
            serializedObject.FindProperty("paletteGamma"),
            new GUIContent(
                "색 거리",
                "일반 사진에는 Rec.709를 권장합니다."));

        DrawMonochromeSection();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("효과", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(
            serializedObject.FindProperty("impact"),
            new GUIContent(
                "Impact",
                "0은 정확한 원본, 1은 전체 저화질 효과입니다."));
        EditorGUILayout.PropertyField(
            serializedObject.FindProperty("ditherPower"),
            new GUIContent(
                "디더 강도",
                "0은 가장 가까운 팔레트색만 사용합니다."));
        EditorGUILayout.PropertyField(
            serializedObject.FindProperty("pixelate"),
            new GUIContent("픽셀화"));
        EditorGUILayout.PropertyField(
            serializedObject.FindProperty("verticalPixels"),
            new GUIContent(
                "세로 해상도",
                "값이 작을수록 사진 화질이 낮아집니다."));

        SerializedProperty sampling =
            serializedObject.FindProperty("sampling");
        EditorGUILayout.PropertyField(
            sampling,
            new GUIContent(
                "축소 샘플링",
                "Soft 4-Tap은 오래된 GIF처럼 주변색을 부드럽게 섞습니다."));
        if (sampling.hasMultipleDifferentValues
            || (VolFxUIDitherSampling)sampling.enumValueIndex
            == VolFxUIDitherSampling.Soft4Tap)
        {
            EditorGUILayout.PropertyField(
                serializedObject.FindProperty("prefilterStrength"),
                new GUIContent("부드러운 축소 강도"));
        }

        EditorGUILayout.Space();
        if (GUILayout.Button("Retro Web 32 기본값으로 초기화"))
            ApplyRetroWeb32Defaults();

        serializedObject.ApplyModifiedProperties();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("공유 LUT 상태", EditorStyles.boldLabel);

        bool anyMissing = false;
        bool anyOutOfDate = false;
        bool anyRuntimePreview = false;
        List<VolFxUIDitherEffect> effects =
            new List<VolFxUIDitherEffect>();
        for (int i = 0; i < targets.Length; i++)
        {
            VolFxUIDitherEffect effect =
                targets[i] as VolFxUIDitherEffect;
            if (effect == null)
                continue;

            effects.Add(effect);
            VolFxUIDitherLutBaker.BakeStatus status =
                VolFxUIDitherLutBaker.GetStatus(
                    effect.Palette,
                    effect.PaletteGamma);
            anyMissing |= status == VolFxUIDitherLutBaker.BakeStatus.Missing;
            anyOutOfDate |=
                status == VolFxUIDitherLutBaker.BakeStatus.OutOfDate;
            anyRuntimePreview |=
                VolFxUIDitherLutCache.HasRuntimePreview(
                    effect.Palette,
                    effect.PaletteGamma);
        }

        string statusText = anyOutOfDate
            ? "갱신 필요"
            : anyMissing
                ? "없음"
                : "생성 완료";
        if (anyRuntimePreview)
            statusText += " / Editor 임시 미리보기";

        MessageType messageType = anyOutOfDate || anyMissing
            ? MessageType.Warning
            : MessageType.Info;
        EditorGUILayout.HelpBox(
            $"상태: {statusText}\n" +
            "Play Mode와 Build 전에 필요한 팔레트와 LUT를 자동 생성합니다.",
            messageType);

        using (new EditorGUI.DisabledScope(effects.Count == 0))
        {
            if (GUILayout.Button("선택 항목 LUT 다시 생성"))
            {
                VolFxUIDitherLutBaker.BakeReport report =
                    VolFxUIDitherLutBaker.EnsureForEffects(effects, true);
                if (!report.Succeeded)
                {
                    EditorUtility.DisplayDialog(
                        "UI Dither LUT Bake Failed",
                        string.Join("\n", report.Errors),
                        "확인");
                }
            }
        }
    }

    private void DrawMonochromeSection()
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("흑백 처리", EditorStyles.boldLabel);

        SerializedProperty enabled =
            serializedObject.FindProperty("monochromeEnabled");
        EditorGUILayout.PropertyField(
            enabled,
            new GUIContent(
                "흑백 사용",
                "기존 팔레트 처리 전에 명도와 흑백 톤을 조정합니다."));

        if (!enabled.hasMultipleDifferentValues && !enabled.boolValue)
            return;

        SerializedProperty preset =
            serializedObject.FindProperty("monochromePreset");
        EditorGUI.BeginChangeCheck();
        EditorGUILayout.PropertyField(
            preset,
            new GUIContent("흑백 프리셋"));
        bool presetChanged = EditorGUI.EndChangeCheck();

        if (presetChanged && !preset.hasMultipleDifferentValues)
        {
            serializedObject.ApplyModifiedProperties();
            ApplyMonochromePresetToTargets(
                (VolFxUIMonochromePreset)preset.enumValueIndex);
            serializedObject.Update();
            preset = serializedObject.FindProperty("monochromePreset");
        }

        using (new EditorGUI.DisabledScope(preset.hasMultipleDifferentValues))
        {
            if (GUILayout.Button("현재 흑백 프리셋 다시 적용"))
            {
                serializedObject.ApplyModifiedProperties();
                ApplyMonochromePresetToTargets(
                    (VolFxUIMonochromePreset)preset.enumValueIndex);
                serializedObject.Update();
            }
        }

        EditorGUILayout.PropertyField(
            serializedObject.FindProperty("monochromeAmount"),
            new GUIContent("흑백 강도"));
        EditorGUILayout.PropertyField(
            serializedObject.FindProperty("monochromeLuminanceMode"),
            new GUIContent("명도 방식"));
        EditorGUILayout.PropertyField(
            serializedObject.FindProperty("monochromeExposure"),
            new GUIContent("노출"));
        EditorGUILayout.PropertyField(
            serializedObject.FindProperty("monochromeContrast"),
            new GUIContent("대비"));
        EditorGUILayout.PropertyField(
            serializedObject.FindProperty("monochromeGamma"),
            new GUIContent("감마"));
        EditorGUILayout.PropertyField(
            serializedObject.FindProperty("monochromeBlackPoint"),
            new GUIContent("검은점"));
        EditorGUILayout.PropertyField(
            serializedObject.FindProperty("monochromeWhitePoint"),
            new GUIContent("흰점"));

        SerializedProperty posterize =
            serializedObject.FindProperty("monochromePosterize");
        EditorGUILayout.PropertyField(
            posterize,
            new GUIContent("계조 제한"));
        if (posterize.hasMultipleDifferentValues || posterize.boolValue)
        {
            EditorGUILayout.PropertyField(
                serializedObject.FindProperty("monochromeToneSteps"),
                new GUIContent("계조 단계"));
            EditorGUILayout.PropertyField(
                serializedObject.FindProperty("monochromeHighlightProtection"),
                new GUIContent("밝은 배경 보호", "밝은 회색과 흰색의 계조 제한을 줄여 배경을 부드럽게 유지합니다."));
        }

        EditorGUILayout.PropertyField(
            serializedObject.FindProperty("monochromeThresholdAmount"),
            new GUIContent("임계값 적용 강도"));
        EditorGUILayout.PropertyField(
            serializedObject.FindProperty("monochromeThreshold"),
            new GUIContent("흑백 임계값"));
        EditorGUILayout.PropertyField(
            serializedObject.FindProperty("monochromeGrain"),
            new GUIContent("입자 강도"));
        EditorGUILayout.PropertyField(
            serializedObject.FindProperty("monochromeShadowTint"),
            new GUIContent("암부 색조"));
        EditorGUILayout.PropertyField(
            serializedObject.FindProperty("monochromeHighlightTint"),
            new GUIContent("명부 색조"));
        EditorGUILayout.PropertyField(
            serializedObject.FindProperty("applyPaletteAfterMonochrome"),
            new GUIContent(
                "현재 팔레트와 결합",
                "흑백 처리 결과를 현재 선택한 색상 팔레트로 한 번 더 제한합니다."));
    }

    private void ApplyMonochromePresetToTargets(
        VolFxUIMonochromePreset preset)
    {
        Undo.RecordObjects(targets, "Apply UI Dither Monochrome Preset");
        for (int i = 0; i < targets.Length; i++)
        {
            VolFxUIDitherEffect effect = targets[i] as VolFxUIDitherEffect;
            if (effect == null)
                continue;

            effect.ApplyMonochromePreset(preset);
            effect.RefreshMaterial();
            EditorUtility.SetDirty(effect);
        }
    }

    private void ApplyRetroWeb32Defaults()
    {
        Texture2D pattern =
            AssetDatabase.LoadAssetAtPath<Texture2D>(DefaultPatternPath);
        Undo.RecordObjects(targets, "Reset UI Dither to Retro Web 32");
        for (int i = 0; i < targets.Length; i++)
        {
            VolFxUIDitherEffect effect =
                targets[i] as VolFxUIDitherEffect;
            if (effect == null)
                continue;

            SerializedObject item = new SerializedObject(effect);
            item.FindProperty("paletteSource").enumValueIndex =
                (int)VolFxUIDitherPaletteSource.Preset;
            item.FindProperty("palettePreset").enumValueIndex =
                (int)VolFxUIDitherPalettePreset.RetroWeb32;
            item.FindProperty("pattern").objectReferenceValue = pattern;
            item.FindProperty("paletteGamma").enumValueIndex =
                (int)DitherPass.LutGenerator.Gamma.rec709;
            item.FindProperty("impact").floatValue = 1f;
            item.FindProperty("ditherPower").floatValue = 0.45f;
            item.FindProperty("pixelate").boolValue = true;
            item.FindProperty("verticalPixels").intValue = 192;
            item.FindProperty("sampling").enumValueIndex =
                (int)VolFxUIDitherSampling.Soft4Tap;
            item.FindProperty("prefilterStrength").floatValue = 0.6f;
            item.FindProperty("monochromeEnabled").boolValue = false;
            item.ApplyModifiedProperties();
            effect.RefreshMaterial();
            EditorUtility.SetDirty(effect);
        }

        serializedObject.Update();
    }
}
#endif
