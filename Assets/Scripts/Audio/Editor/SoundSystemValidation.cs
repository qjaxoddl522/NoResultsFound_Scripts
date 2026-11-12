#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class SoundSystemValidation
{
    public const string ActiveCatalogPath =
        "Assets/Sounds/Catalogs/ActiveSoundCatalog.asset";
    public const string ReserveCatalogPath =
        "Assets/Sounds/Catalogs/ReserveSoundCatalog.asset";
    public const string SoundEssentialsPath =
        "Assets/Sounds/SoundEssentials.prefab";

    private static readonly IReadOnlyDictionary<string, SoundBus> ExpectedActiveSounds =
        new Dictionary<string, SoundBus>(StringComparer.Ordinal)
        {
            [SoundIds.BgmTitle] = SoundBus.Bgm,
            [SoundIds.BgmIntroEpilogue] = SoundBus.Bgm,
            [SoundIds.CrtTransition] = SoundBus.Sfx,
            [SoundIds.CrtMumbling] = SoundBus.Sfx,
            [SoundIds.ComputerStartup] = SoundBus.Sfx,
            [SoundIds.Keyboard1] = SoundBus.Sfx,
            [SoundIds.Keyboard2] = SoundBus.Sfx,
            [SoundIds.Keyboard3] = SoundBus.Sfx,
            [SoundIds.Keyboard4] = SoundBus.Sfx,
            [SoundIds.Keyboard5] = SoundBus.Sfx,
            [SoundIds.Keyboard6] = SoundBus.Sfx,
            [SoundIds.Keyboard7] = SoundBus.Sfx,
            [SoundIds.Keyboard8] = SoundBus.Sfx,
            [SoundIds.Enter] = SoundBus.Sfx,
            [SoundIds.Space] = SoundBus.Sfx,
            [SoundIds.Backspace] = SoundBus.Sfx,
            [SoundIds.MouseClick] = SoundBus.Sfx,
            [SoundIds.ChatAlarm] = SoundBus.Sfx
        };

    private static readonly IReadOnlyDictionary<string, string> ExpectedActiveClipPaths =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [SoundIds.BgmTitle] = "Assets/Sounds/BGM_Title.mp3",
            [SoundIds.BgmIntroEpilogue] = "Assets/Sounds/BGM_NoResultsFound_horror.wav",
            [SoundIds.CrtTransition] = "Assets/Sounds/transition_CRT.mp3",
            [SoundIds.CrtMumbling] = "Assets/Sounds/mumbling_CRT.mp3",
            [SoundIds.ComputerStartup] = "Assets/Sounds/computerstartup.wav",
            [SoundIds.Keyboard1] = "Assets/Sounds/SejinSounds/03_keyboardSound1.wav",
            [SoundIds.Keyboard2] = "Assets/Sounds/SejinSounds/03_keyboardSound2.wav",
            [SoundIds.Keyboard3] = "Assets/Sounds/SejinSounds/03_keyboardSound3.wav",
            [SoundIds.Keyboard4] = "Assets/Sounds/SejinSounds/03_keyboardSound4.wav",
            [SoundIds.Keyboard5] = "Assets/Sounds/SejinSounds/03_keyboardSound5.wav",
            [SoundIds.Keyboard6] = "Assets/Sounds/SejinSounds/03_keyboardSound6.wav",
            [SoundIds.Keyboard7] = "Assets/Sounds/SejinSounds/03_keyboardSound7.wav",
            [SoundIds.Keyboard8] = "Assets/Sounds/SejinSounds/03_keyboardSound8.wav",
            [SoundIds.Enter] = "Assets/Sounds/SejinSounds/04_enterSound.wav",
            [SoundIds.Space] = "Assets/Sounds/SejinSounds/05_spacebarSound.wav",
            [SoundIds.Backspace] = "Assets/Sounds/SejinSounds/06_backspaceSound.wav",
            [SoundIds.MouseClick] = "Assets/Sounds/SejinSounds/07_mouseClick.wav",
            [SoundIds.ChatAlarm] = "Assets/Sounds/SejinSounds/08_chatAlarm.wav"
        };

    private static readonly string[] ExpectedTypingIds =
    {
        SoundIds.Keyboard1,
        SoundIds.Keyboard2,
        SoundIds.Keyboard3,
        SoundIds.Keyboard4,
        SoundIds.Keyboard5,
        SoundIds.Keyboard6,
        SoundIds.Keyboard7,
        SoundIds.Keyboard8
    };

    private static readonly string[] ExpectedBuildScenes =
    {
        "Assets/Scenes/TitleScene.unity",
        "Assets/Scenes/IntroNewsScene.unity",
        "Assets/Scenes/IntroSignatureScene.unity",
        "Assets/Scenes/IntroBootingScene.unity",
        "Assets/Scenes/OS.unity",
        "Assets/Scenes/EndingScene/EndingTest.unity",
        "Assets/Scenes/EndingChoiceScene.unity",
        "Assets/Scenes/EndingEpilogueScene.unity"
    };

    private static readonly string[] ForbiddenSoundOverrideProperties =
    {
        "activeCatalog",
        "namedBgm",
        "namedSfx",
        "interactionSfxRules",
        "soundEventRules",
        "proximityLoopRules",
        "footstepLoopSfxId",
        "footstepOneShotSfxId",
        "mouseClickSfxId",
        "typingSfxId",
        "typingSfxIds",
        "backspaceSfxId",
        "enterSfxId",
        "spaceSfxId"
    };

    public static List<string> CollectActiveErrors()
    {
        List<string> errors = new List<string>();
        SoundCatalog activeCatalog =
            AssetDatabase.LoadAssetAtPath<SoundCatalog>(ActiveCatalogPath);
        ValidateActiveCatalog(activeCatalog, errors);
        ValidateSoundEssentials(activeCatalog, errors);
        ValidateBuildScenes(errors);
        ValidateNoSceneSoundOverrides(errors);
        ValidateActiveControllersUseIds(errors);
        ValidateNoSerializedAudioSources(errors);
        return errors;
    }

    public static List<string> CollectReserveWarnings()
    {
        List<string> warnings = new List<string>();
        SoundCatalog reserveCatalog =
            AssetDatabase.LoadAssetAtPath<SoundCatalog>(ReserveCatalogPath);
        if (reserveCatalog == null)
        {
            warnings.Add($"Reserve catalog is missing: {ReserveCatalogPath}");
            return warnings;
        }

        HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
        IReadOnlyList<SoundDefinition> sounds = reserveCatalog.Sounds;
        for (int i = 0; i < sounds.Count; i++)
        {
            SoundDefinition sound = sounds[i];
            if (sound == null)
            {
                warnings.Add($"Reserve catalog entry {i} is null.");
                continue;
            }

            if (string.IsNullOrWhiteSpace(sound.Id))
                warnings.Add($"Reserve catalog entry {i} has an empty id.");
            else if (!ids.Add(sound.Id.Trim()))
                warnings.Add($"Reserve catalog has duplicate id '{sound.Id}'.");

            if (sound.Clip == null)
                warnings.Add($"Reserve sound '{sound.Id}' has no clip.");
        }

        SoundCatalog activeCatalog =
            AssetDatabase.LoadAssetAtPath<SoundCatalog>(ActiveCatalogPath);
        HashSet<string> cataloguedClipPaths = CollectClipPaths(activeCatalog);
        cataloguedClipPaths.UnionWith(CollectClipPaths(reserveCatalog));
        string[] audioGuids = AssetDatabase.FindAssets(
            "t:AudioClip",
            new[] { "Assets/Sounds" });
        foreach (string guid in audioGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!cataloguedClipPaths.Contains(path))
                warnings.Add($"Audio file is not registered in either catalog: {path}");
        }

        return warnings;
    }

    [MenuItem("Darkweb/Audio/Validate Sound System")]
    public static void ValidateFromMenu()
    {
        List<string> errors = CollectActiveErrors();
        List<string> warnings = CollectReserveWarnings();
        foreach (string warning in warnings)
            Debug.LogWarning($"[SoundValidation] {warning}");

        if (errors.Count == 0)
        {
            Debug.Log("[SoundValidation] Active sound system is valid.");
            return;
        }

        foreach (string error in errors)
            Debug.LogError($"[SoundValidation] {error}");
    }

    private static void ValidateActiveCatalog(
        SoundCatalog activeCatalog,
        ICollection<string> errors)
    {
        if (activeCatalog == null)
        {
            errors.Add($"Active catalog is missing: {ActiveCatalogPath}");
            return;
        }

        HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
        IReadOnlyList<SoundDefinition> sounds = activeCatalog.Sounds;
        for (int i = 0; i < sounds.Count; i++)
        {
            SoundDefinition sound = sounds[i];
            if (sound == null)
            {
                errors.Add($"Active catalog entry {i} is null.");
                continue;
            }

            string id = sound.Id?.Trim();
            if (string.IsNullOrEmpty(id))
            {
                errors.Add($"Active catalog entry {i} has an empty id.");
                continue;
            }

            if (!ids.Add(id))
                errors.Add($"Active catalog has duplicate id '{id}'.");
            if (sound.Clip == null)
                errors.Add($"Active sound '{id}' has no clip.");
            if (!ExpectedActiveSounds.TryGetValue(id, out SoundBus expectedBus))
                errors.Add($"Unexpected active sound id '{id}'.");
            else if (sound.Bus != expectedBus)
                errors.Add($"Active sound '{id}' must use bus {expectedBus}.");

            if (sound.Clip != null
                && ExpectedActiveClipPaths.TryGetValue(id, out string expectedPath))
            {
                string actualPath = AssetDatabase.GetAssetPath(sound.Clip);
                if (!string.Equals(actualPath, expectedPath, StringComparison.Ordinal))
                {
                    errors.Add(
                        $"Active sound '{id}' must use '{expectedPath}'; "
                        + $"found '{actualPath}'.");
                }

                if ((id == SoundIds.Space || id == SoundIds.ChatAlarm)
                    && AssetImporter.GetAtPath(actualPath) is AudioImporter importer
                    && !importer.defaultSampleSettings.preloadAudioData)
                {
                    errors.Add($"Chat sound '{id}' must preload audio data so its first short playback is not missed.");
                }
            }

            float expectedVolume = id switch
            {
                SoundIds.BgmTitle => 0.3f,
                SoundIds.BgmIntroEpilogue => 0.55f,
                SoundIds.CrtTransition => 0.65f,
                SoundIds.CrtMumbling => 0.4f,
                SoundIds.ComputerStartup => 0.6f,
                _ => 1f
            };
            float expectedPitch = id == SoundIds.CrtMumbling ? 0.92f : 1f;
            if (!Mathf.Approximately(sound.Volume, expectedVolume))
                errors.Add($"Active sound '{id}' has unexpected volume {sound.Volume}.");
            if (!Mathf.Approximately(sound.Pitch, expectedPitch))
                errors.Add($"Active sound '{id}' has unexpected pitch {sound.Pitch}.");
        }

        foreach (KeyValuePair<string, SoundBus> expected in ExpectedActiveSounds)
        {
            if (!ids.Contains(expected.Key))
                errors.Add($"Required active sound id is missing: {expected.Key}");
        }

        if (sounds.Count != ExpectedActiveSounds.Count)
        {
            errors.Add(
                $"Active catalog must contain exactly {ExpectedActiveSounds.Count} sounds; "
                + $"found {sounds.Count}.");
        }
    }

    private static void ValidateSoundEssentials(
        SoundCatalog activeCatalog,
        ICollection<string> errors)
    {
        GameObject soundRoot =
            AssetDatabase.LoadAssetAtPath<GameObject>(SoundEssentialsPath);
        if (soundRoot == null)
        {
            errors.Add($"SoundEssentials is missing: {SoundEssentialsPath}");
            return;
        }

        SoundManager[] managers =
            soundRoot.GetComponentsInChildren<SoundManager>(true);
        SoundEventRouter[] routers =
            soundRoot.GetComponentsInChildren<SoundEventRouter>(true);
        if (managers.Length != 1)
            errors.Add($"SoundEssentials must contain one SoundManager; found {managers.Length}.");
        if (routers.Length != 1)
            errors.Add($"SoundEssentials must contain one SoundEventRouter; found {routers.Length}.");
        if (managers.Length == 1 && managers[0].ActiveCatalog != activeCatalog)
            errors.Add("SoundManager does not reference ActiveSoundCatalog.");

        string[] dependencies =
            AssetDatabase.GetDependencies(SoundEssentialsPath, true);
        if (dependencies.Contains(ReserveCatalogPath, StringComparer.Ordinal))
            errors.Add("SoundEssentials must not reference ReserveSoundCatalog.");

        ValidateNoForbiddenOverridesInAsset(SoundEssentialsPath, errors);

        if (routers.Length != 1)
            return;

        SerializedObject router = new SerializedObject(routers[0]);
        RequireArraySize(router, "interactionSfxRules", 0, errors);
        RequireArraySize(router, "proximityLoopRules", 0, errors);
        RequireArraySize(router, "soundEventRules", 2, errors);
        RequireArraySize(router, "typingSfxIds", 8, errors);
        RequireBool(router, "enableOSInputSounds", true, errors);
        RequireBool(router, "ignoreKeyboardWhenInputFieldIsNotFocused", false, errors);
        RequireInt(router, "typingPlaybackMode", 0, errors);
        RequireString(router, "mouseClickSfxId", SoundIds.MouseClick, errors);
        RequireString(router, "backspaceSfxId", SoundIds.Backspace, errors);
        RequireString(router, "enterSfxId", SoundIds.Enter, errors);
        RequireString(router, "spaceSfxId", SoundIds.Space, errors);
        RequireString(router, "footstepLoopSfxId", string.Empty, errors);
        RequireString(router, "footstepOneShotSfxId", string.Empty, errors);

        SerializedProperty typingIds = router.FindProperty("typingSfxIds");
        if (typingIds != null && typingIds.arraySize == ExpectedTypingIds.Length)
        {
            for (int i = 0; i < ExpectedTypingIds.Length; i++)
            {
                string actualId = typingIds.GetArrayElementAtIndex(i).stringValue;
                if (!string.Equals(actualId, ExpectedTypingIds[i], StringComparison.Ordinal))
                {
                    errors.Add(
                        $"SoundEventRouter.typingSfxIds[{i}] must be "
                        + $"'{ExpectedTypingIds[i]}'; found '{actualId}'.");
                }
            }
        }

        SerializedProperty eventRules = router.FindProperty("soundEventRules");
        if (eventRules != null && eventRules.arraySize == 2)
        {
            SerializedProperty chatAlertRule = eventRules.GetArrayElementAtIndex(0);
            RequireRelativeString(
                chatAlertRule,
                "eventId",
                SoundEventIds.ChatMessageReceived,
                errors);
            RequireRelativeString(chatAlertRule, "sfxId", SoundIds.ChatAlarm, errors);
            SerializedProperty chatAlertPositionMode =
                chatAlertRule.FindPropertyRelative("positionMode");
            if (chatAlertPositionMode == null || chatAlertPositionMode.enumValueIndex != 0)
                errors.Add("Chat alert sound rule must use 2D position mode.");

            SerializedProperty contactMessageRule = eventRules.GetArrayElementAtIndex(1);
            RequireRelativeString(
                contactMessageRule,
                "eventId",
                SoundEventIds.ChatContactMessageAppeared,
                errors);
            RequireRelativeString(contactMessageRule, "sfxId", SoundIds.Space, errors);
            SerializedProperty contactMessagePositionMode =
                contactMessageRule.FindPropertyRelative("positionMode");
            if (contactMessagePositionMode == null || contactMessagePositionMode.enumValueIndex != 0)
                errors.Add("Contact message appearance sound rule must use 2D position mode.");
        }
    }

    private static void ValidateBuildScenes(ICollection<string> errors)
    {
        string[] enabledScenes = EditorBuildSettings.scenes
            .Where(scene => scene.enabled)
            .Select(scene => scene.path)
            .ToArray();
        if (!enabledScenes.SequenceEqual(ExpectedBuildScenes, StringComparer.Ordinal))
        {
            errors.Add(
                "Enabled build scenes must match the approved 8-scene order: "
                + string.Join(", ", ExpectedBuildScenes));
        }
    }

    private static void ValidateNoSceneSoundOverrides(ICollection<string> errors)
    {
        ValidateNoForbiddenOverridesInAsset("Assets/Scenes/OS.unity", errors);
        ValidateNoForbiddenOverridesInAsset(
            "Assets/Scenes/EndingChoiceScene.unity",
            errors);
    }

    private static void ValidateNoForbiddenOverridesInAsset(
        string assetPath,
        ICollection<string> errors)
    {
        if (!File.Exists(assetPath))
        {
            errors.Add($"Cannot inspect missing asset: {assetPath}");
            return;
        }

        string yaml = File.ReadAllText(assetPath);
        foreach (string propertyName in ForbiddenSoundOverrideProperties)
        {
            if (!yaml.Contains($"propertyPath: {propertyName}", StringComparison.Ordinal)
                && !yaml.Contains($"propertyPath: '{propertyName}", StringComparison.Ordinal))
            {
                continue;
            }

            errors.Add(
                $"{assetPath} contains forbidden sound override '{propertyName}'.");
        }
    }

    private static void ValidateActiveControllersUseIds(ICollection<string> errors)
    {
        Type[] controllerTypes =
        {
            typeof(TitleMenuController),
            typeof(IntroNewsSceneController),
            typeof(IntroBootingSceneController),
            typeof(EndingEpilogueSceneController)
        };

        foreach (Type type in controllerTypes)
        {
            FieldInfo directClip = type
                .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .FirstOrDefault(field => field.FieldType == typeof(AudioClip));
            if (directClip != null)
            {
                errors.Add(
                    $"{type.Name} still has direct AudioClip field '{directClip.Name}'.");
            }
        }
    }

    private static void ValidateNoSerializedAudioSources(ICollection<string> errors)
    {
        string[] dependencies = AssetDatabase.GetDependencies(
            ExpectedBuildScenes,
            true);
        foreach (string path in dependencies)
        {
            string extension = Path.GetExtension(path);
            if (!string.Equals(extension, ".unity", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(extension, ".prefab", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!File.Exists(path))
                continue;

            string yaml = File.ReadAllText(path);
            if (yaml.Contains("--- !u!82 &", StringComparison.Ordinal))
                errors.Add($"Active scene dependency contains a serialized AudioSource: {path}");
        }
    }

    private static void RequireArraySize(
        SerializedObject target,
        string propertyName,
        int expectedSize,
        ICollection<string> errors)
    {
        SerializedProperty property = target.FindProperty(propertyName);
        if (property == null || !property.isArray || property.arraySize != expectedSize)
        {
            int actualSize = property != null && property.isArray
                ? property.arraySize
                : -1;
            errors.Add(
                $"SoundEventRouter.{propertyName} must have size {expectedSize}; "
                + $"found {actualSize}.");
        }
    }

    private static void RequireString(
        SerializedObject target,
        string propertyName,
        string expectedValue,
        ICollection<string> errors)
    {
        SerializedProperty property = target.FindProperty(propertyName);
        string actualValue = property?.stringValue ?? string.Empty;
        if (!string.Equals(actualValue, expectedValue, StringComparison.Ordinal))
        {
            errors.Add(
                $"SoundEventRouter.{propertyName} must be '{expectedValue}'; "
                + $"found '{actualValue}'.");
        }
    }

    private static void RequireBool(
        SerializedObject target,
        string propertyName,
        bool expectedValue,
        ICollection<string> errors)
    {
        SerializedProperty property = target.FindProperty(propertyName);
        if (property == null || property.boolValue != expectedValue)
        {
            errors.Add(
                $"SoundEventRouter.{propertyName} must be {expectedValue}.");
        }
    }

    private static void RequireInt(
        SerializedObject target,
        string propertyName,
        int expectedValue,
        ICollection<string> errors)
    {
        SerializedProperty property = target.FindProperty(propertyName);
        if (property == null || property.intValue != expectedValue)
        {
            int actualValue = property?.intValue ?? -1;
            errors.Add(
                $"SoundEventRouter.{propertyName} must be {expectedValue}; "
                + $"found {actualValue}.");
        }
    }

    private static void RequireRelativeString(
        SerializedProperty parent,
        string propertyName,
        string expectedValue,
        ICollection<string> errors)
    {
        SerializedProperty property = parent?.FindPropertyRelative(propertyName);
        string actualValue = property?.stringValue ?? string.Empty;
        if (!string.Equals(actualValue, expectedValue, StringComparison.Ordinal))
        {
            errors.Add(
                $"Sound event {propertyName} must be '{expectedValue}'; "
                + $"found '{actualValue}'.");
        }
    }

    private static HashSet<string> CollectClipPaths(SoundCatalog catalog)
    {
        HashSet<string> paths = new HashSet<string>(StringComparer.Ordinal);
        if (catalog == null)
            return paths;

        foreach (SoundDefinition sound in catalog.Sounds)
        {
            if (sound?.Clip == null)
                continue;

            paths.Add(AssetDatabase.GetAssetPath(sound.Clip));
        }

        return paths;
    }
}

public sealed class SoundSystemBuildValidator : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        foreach (string warning in SoundSystemValidation.CollectReserveWarnings())
            Debug.LogWarning($"[SoundValidation] {warning}");

        List<string> errors = SoundSystemValidation.CollectActiveErrors();
        if (errors.Count > 0)
        {
            throw new BuildFailedException(
                "Active sound system validation failed:\n- "
                + string.Join("\n- ", errors));
        }
    }
}

#endif
