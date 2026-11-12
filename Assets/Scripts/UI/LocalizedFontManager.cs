using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;

[DefaultExecutionOrder(32000)]
public sealed class LocalizedFontManager : MonoBehaviour
{
    private const string ProfileResourceFolder = "Localization";

    private sealed class OriginalTextState
    {
        public TMP_Text Text;
        public TMP_FontAsset Font;
        public Material Material;
        public TMP_FontAsset AppliedFont;
    }

    private static LocalizedFontManager instance;

    private readonly Dictionary<int, OriginalTextState> originalStates =
        new Dictionary<int, OriginalTextState>();
    private readonly HashSet<string> warnedMissingMappings = new HashSet<string>();
    private readonly HashSet<int> warnedAtlasMismatches = new HashSet<int>();
    private readonly Dictionary<LocalizedFontProfile, TMP_FontAsset> runtimeFallbacks =
        new Dictionary<LocalizedFontProfile, TMP_FontAsset>();

    private LocalizedFontProfile[] profiles = System.Array.Empty<LocalizedFontProfile>();
    private LocalizedFontProfile profile;
    private Coroutine scheduledRefresh;
    private Locale scheduledLocale;
    private bool applying;
    private bool fullRefreshPending;
    private bool initialized;
    private bool warnedMissingProfiles;
    private bool textRecoveryPending;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null)
            return;

        GameObject host = new GameObject(nameof(LocalizedFontManager));
        DontDestroyOnLoad(host);
        instance = host.AddComponent<LocalizedFontManager>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        LoadProfiles();
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(HandleTextChanged);
        TMPro_EventManager.TEXT_CHANGED_EVENT.Add(HandleTextChanged);
    }

    private IEnumerator Start()
    {
        yield return LocalizationSettings.InitializationOperation;
        initialized = true;
        ScheduleFullRefresh(LocalizationSettings.SelectedLocale);
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(HandleTextChanged);

        if (scheduledRefresh != null)
            StopCoroutine(scheduledRefresh);

        scheduledRefresh = null;
        scheduledLocale = null;
        fullRefreshPending = false;
        textRecoveryPending = false;
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    private void LoadProfiles()
    {
        profiles = Resources.LoadAll<LocalizedFontProfile>(ProfileResourceFolder);
        if (profiles.Length > 0 || warnedMissingProfiles)
            return;

        warnedMissingProfiles = true;
        Debug.LogWarning(
            $"[{nameof(LocalizedFontManager)}] No localized font profiles found under "
            + $"Resources/{ProfileResourceFolder}.");
    }

    private void HandleSelectedLocaleChanged(Locale locale)
    {
        if (!initialized)
            return;

        ScheduleFullRefresh(locale);
    }

    private void HandleSceneLoaded(Scene _, LoadSceneMode __)
    {
        if (initialized)
            ScheduleFullRefresh(LocalizationSettings.SelectedLocale);
    }

    private void LateUpdate()
    {
        if (applying)
            return;

        Locale locale = LocalizationSettings.SelectedLocale;
        if (locale == null)
            return;

        LocalizedFontProfile targetProfile = FindProfile(locale.Identifier.Code);
        if (targetProfile == null && profile == null && !textRecoveryPending)
            return;

        // Run after program UI/localized strings have finished their frame
        // updates, but before Canvas sends its render callbacks. This keeps
        // TMP mesh generation after the font/material pair has been applied.
        ApplyToAllLoadedTexts(locale);
        textRecoveryPending = false;
    }

    private void HandleTextChanged(Object changedObject)
    {
        if (applying
            || fullRefreshPending
            || !initialized
            || !(changedObject is TMP_Text text))
            return;

        // TMP raises this event from GenerateTextMesh as well. Applying a font
        // synchronously here would replace its material after the old mesh was
        // generated. LateUpdate performs the actual recovery on the next safe
        // frame boundary.
        if (!IsAppliedTextState(text))
            textRecoveryPending = true;
    }

    private void SetBaseFontInternal(
        TMP_Text text,
        TMP_FontAsset font,
        Material material)
    {
        Material resolvedMaterial = IsFontMaterialCompatible(font, material)
            ? material
            : font.material;
        OriginalTextState state = new OriginalTextState
        {
            Text = text,
            Font = font,
            Material = resolvedMaterial
        };
        originalStates[text.GetInstanceID()] = state;

        ApplyFontAndMaterial(text, font, resolvedMaterial, true);

        Locale locale = LocalizationSettings.SelectedLocale;
        if (locale == null)
            return;

        string localeCode = locale.Identifier.Code;
        profile = FindProfile(localeCode);
        if (profile != null)
        {
            EnsureRuntimeFallback(profile);
            ApplyToText(text, locale);
        }
    }

    public void RefreshAll()
    {
        LoadProfiles();
        if (initialized)
            ScheduleFullRefresh(LocalizationSettings.SelectedLocale);
    }

    public static void RegisterHierarchy(Transform root)
    {
        if (instance == null || root == null)
            return;

        Locale locale = LocalizationSettings.SelectedLocale;
        if (locale != null)
            instance.ApplyToLoadedHierarchy(root, locale);
    }

    public static void SetBaseFont(
        TMP_Text text,
        TMP_FontAsset font,
        Material material = null)
    {
        if (instance == null || text == null || font == null)
            return;

        instance.SetBaseFontInternal(
            text,
            font,
            material != null ? material : font.material);
    }

    public static bool IsFontMaterialCompatible(
        TMP_FontAsset font,
        Material material)
    {
        if (font == null || material == null || font.atlasTexture == null)
            return false;

        return material.HasProperty(ShaderUtilities.ID_MainTex)
            && material.GetTexture(ShaderUtilities.ID_MainTex) == font.atlasTexture;
    }

    private void ScheduleFullRefresh(Locale locale)
    {
        scheduledLocale = locale;
        fullRefreshPending = true;

        if (scheduledRefresh == null)
            scheduledRefresh = StartCoroutine(ApplyScheduledRefresh());
    }

    private IEnumerator ApplyScheduledRefresh()
    {
        // Let localized string components finish their own updates first.
        // Locale and scene-load requests received in this frame are coalesced.
        yield return null;

        Locale locale = scheduledLocale;
        scheduledLocale = null;
        try
        {
            ApplyToAllLoadedTexts(locale);
        }
        finally
        {
            scheduledRefresh = null;
            fullRefreshPending = false;
        }
    }

    private void ApplyToAllLoadedTexts(Locale locale)
    {
        if (profiles == null || profiles.Length == 0)
            LoadProfiles();

        string localeCode = locale != null ? locale.Identifier.Code : string.Empty;
        profile = FindProfile(localeCode);
        if (profile != null)
            EnsureRuntimeFallback(profile);

        applying = true;
        try
        {
            if (profile == null)
            {
                RestoreAllOriginals();
                RemoveDestroyedEntries();
                return;
            }

            TMP_Text[] texts = Resources.FindObjectsOfTypeAll<TMP_Text>();
            for (int i = 0; i < texts.Length; i++)
            {
                TMP_Text text = texts[i];
                if (IsLoadedSceneText(text))
                    ApplyToTextInternal(text, locale);
            }

            RemoveDestroyedEntries();
        }
        finally
        {
            applying = false;
        }
    }

    private LocalizedFontProfile FindProfile(string localeCode)
    {
        if (profiles == null || string.IsNullOrWhiteSpace(localeCode))
            return null;

        LocalizedFontProfile bestParent = null;
        int bestParentLength = -1;
        for (int i = 0; i < profiles.Length; i++)
        {
            LocalizedFontProfile candidate = profiles[i];
            if (candidate == null || string.IsNullOrWhiteSpace(candidate.LocaleCode))
                continue;

            if (string.Equals(
                    candidate.LocaleCode,
                    localeCode,
                    System.StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }

            if (localeCode.StartsWith(
                    candidate.LocaleCode + "-",
                    System.StringComparison.OrdinalIgnoreCase)
                && candidate.LocaleCode.Length > bestParentLength)
            {
                bestParent = candidate;
                bestParentLength = candidate.LocaleCode.Length;
            }
        }

        return bestParent;
    }

    private void EnsureRuntimeFallback(LocalizedFontProfile targetProfile)
    {
        if (targetProfile == null
            || targetProfile.DefaultSourceFont == null
            || runtimeFallbacks.ContainsKey(targetProfile))
        {
            return;
        }

        TMP_FontAsset runtimeFallback = TMP_FontAsset.CreateFontAsset(
            targetProfile.DefaultSourceFont,
            targetProfile.SamplingPointSize,
            targetProfile.AtlasPadding,
            GlyphRenderMode.SDFAA,
            targetProfile.AtlasSize,
            targetProfile.AtlasSize,
            AtlasPopulationMode.Dynamic,
            true);
        if (runtimeFallback == null)
        {
            Debug.LogWarning(
                $"[{nameof(LocalizedFontManager)}] Could not create the dynamic fallback font "
                + $"for Locale '{targetProfile.LocaleCode}'.");
            return;
        }

        runtimeFallback.name = $"{targetProfile.LocaleCode} Runtime Fallback";
        runtimeFallbacks.Add(targetProfile, runtimeFallback);
        IReadOnlyList<LocalizedFontProfile.FontMapping> mappings = targetProfile.FontMappings;
        for (int i = 0; i < mappings.Count; i++)
        {
            TMP_FontAsset localizedFont = mappings[i]?.LocalizedFont;
            if (localizedFont == null)
                continue;

            List<TMP_FontAsset> fallbacks = localizedFont.fallbackFontAssetTable;
            if (fallbacks == null)
            {
                fallbacks = new List<TMP_FontAsset>();
                localizedFont.fallbackFontAssetTable = fallbacks;
            }

            if (!fallbacks.Contains(runtimeFallback))
                fallbacks.Add(runtimeFallback);
        }
    }

    private void ApplyToLoadedHierarchy(Transform root, Locale locale)
    {
        if (profiles == null || profiles.Length == 0)
            LoadProfiles();

        string localeCode = locale != null ? locale.Identifier.Code : string.Empty;
        profile = FindProfile(localeCode);
        if (profile != null)
            EnsureRuntimeFallback(profile);

        bool wasApplying = applying;
        applying = true;
        try
        {
            TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
            if (profile == null)
            {
                for (int i = 0; i < texts.Length; i++)
                {
                    TMP_Text text = texts[i];
                    if (text != null
                        && originalStates.TryGetValue(
                            text.GetInstanceID(),
                            out OriginalTextState state))
                    {
                        RestoreOriginal(state);
                    }
                }

                RemoveDestroyedEntries();
                return;
            }

            for (int i = 0; i < texts.Length; i++)
            {
                TMP_Text text = texts[i];
                if (IsLoadedSceneText(text))
                    ApplyToTextInternal(text, locale);
            }

            RemoveDestroyedEntries();
        }
        finally
        {
            applying = wasApplying;
        }
    }

    private void ApplyToText(TMP_Text text, Locale locale)
    {
        if (profile == null || !IsLoadedSceneText(text))
            return;

        applying = true;
        try
        {
            ApplyToTextInternal(text, locale);
        }
        finally
        {
            applying = false;
        }
    }

    private void ApplyToTextInternal(TMP_Text text, Locale locale)
    {
        ValidateFontMaterial(text);

        OriginalTextState state = GetOrCaptureState(text);
        if (state == null || state.Font == null)
            return;

        string localeCode = locale != null ? locale.Identifier.Code : string.Empty;
        if (!profile.IsTargetLocale(localeCode))
        {
            RestoreOriginal(state);
            return;
        }

        if (!profile.TryGetMapping(state.Font, out LocalizedFontProfile.FontMapping mapping)
            || mapping.LocalizedFont == null)
        {
            RestoreOriginal(state);
            WarnMissingMapping(state.Font, text);
            return;
        }

        TMP_FontAsset localizedFont = mapping.LocalizedFont;
        Material localizedMaterial = localizedFont.material;

        ApplyFontAndMaterial(text, localizedFont, localizedMaterial);

        state.AppliedFont = localizedFont;
        ValidateFontMaterial(text);
    }

    private bool IsAppliedTextState(TMP_Text text)
    {
        if (!originalStates.TryGetValue(text.GetInstanceID(), out OriginalTextState state))
            return false;

        // The original font is a known state, but it is not the state that
        // should remain visible while this locale profile is active. Site
        // styling can legitimately restore that font after navigation, so
        // let ApplyToText re-apply the localized font in that case.
        return state.AppliedFont != null
            && text.font == state.AppliedFont
            && IsFontMaterialCompatible(
                state.AppliedFont,
                text.fontSharedMaterial);
    }

    private OriginalTextState GetOrCaptureState(TMP_Text text)
    {
        int id = text.GetInstanceID();
        if (originalStates.TryGetValue(id, out OriginalTextState state))
        {
            bool isOriginalState = text.font == state.Font
                && IsFontMaterialCompatible(
                    state.Font,
                    text.fontSharedMaterial);
            bool isAppliedState = state.AppliedFont != null
                && text.font == state.AppliedFont
                && IsFontMaterialCompatible(
                    state.AppliedFont,
                    text.fontSharedMaterial);
            if (isOriginalState || isAppliedState)
                return state;

            originalStates.Remove(id);
        }

        TMP_FontAsset baseFont = text.font;
        Material baseMaterial = text.fontSharedMaterial;
        if (profile.TryGetBaseMapping(baseFont, out LocalizedFontProfile.FontMapping reverse))
        {
            baseFont = reverse.BaseFont;
            if (baseFont != null)
                baseMaterial = baseFont.material;
        }

        state = new OriginalTextState
        {
            Text = text,
            Font = baseFont,
            Material = baseMaterial
        };
        originalStates.Add(id, state);
        return state;
    }

    private static void RestoreOriginal(OriginalTextState state)
    {
        TMP_Text text = state.Text;
        if (text == null)
            return;

        ApplyFontAndMaterial(text, state.Font, state.Material, true);

        state.AppliedFont = null;
    }

    private static void ApplyFontAndMaterial(
        TMP_Text text,
        TMP_FontAsset font,
        Material material,
        bool forceMaterial = false)
    {
        if (text == null || font == null)
            return;

        bool changed = false;
        if (text.font != font)
        {
            text.font = font;
            changed = true;
        }

        Material resolvedMaterial = IsFontMaterialCompatible(font, material)
            ? material
            : font.material;
        if (resolvedMaterial != null
            && text.fontSharedMaterial != resolvedMaterial
            && (forceMaterial
                || !IsFontMaterialCompatible(font, text.fontSharedMaterial)))
        {
            text.fontSharedMaterial = resolvedMaterial;
            changed = true;
        }

        if (!changed)
            return;

        text.SetMaterialDirty();
        text.SetVerticesDirty();
    }

    private void ValidateFontMaterial(TMP_Text text)
    {
        if (text == null
            || text.font == null
            || IsFontMaterialCompatible(text.font, text.fontSharedMaterial))
        {
            return;
        }

        Material fallbackMaterial = text.font.material;
        if (fallbackMaterial != null)
            ApplyFontAndMaterial(text, text.font, fallbackMaterial);

        int instanceId = text.GetInstanceID();
        if (!warnedAtlasMismatches.Add(instanceId))
            return;

        Debug.LogWarning(
            $"[{nameof(LocalizedFontManager)}] Repaired a font/material atlas mismatch "
            + $"on '{text.name}' using font '{text.font.name}'.",
            text);
    }

    private void WarnMissingMapping(TMP_FontAsset font, TMP_Text text)
    {
        if (font == null || profile == null)
            return;

        string warningKey = $"{profile.GetInstanceID()}:{font.GetInstanceID()}";
        if (!warnedMissingMappings.Add(warningKey))
            return;

        Debug.LogWarning(
            $"[{nameof(LocalizedFontManager)}] Locale '{profile.LocaleCode}' has no font mapping "
            + $"for '{font.name}'. "
            + "The original font will be kept.",
            text);
    }

    private void RestoreAllOriginals()
    {
        foreach (KeyValuePair<int, OriginalTextState> pair in originalStates)
            RestoreOriginal(pair.Value);
    }

    private void RemoveDestroyedEntries()
    {
        List<int> removed = null;
        foreach (KeyValuePair<int, OriginalTextState> pair in originalStates)
        {
            if (pair.Value.Text != null)
                continue;

            if (removed == null)
                removed = new List<int>();
            removed.Add(pair.Key);
        }

        if (removed == null)
            return;

        for (int i = 0; i < removed.Count; i++)
        {
            originalStates.Remove(removed[i]);
            warnedAtlasMismatches.Remove(removed[i]);
        }
    }

    private static bool IsLoadedSceneText(TMP_Text text)
    {
        return text != null
            && text.gameObject != null
            && text.gameObject.scene.IsValid()
            && text.gameObject.scene.isLoaded;
    }

}
