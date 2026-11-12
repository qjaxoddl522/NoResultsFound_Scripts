using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

[CreateAssetMenu(menuName = "OS/Program Definition")]
public class OSProgramDefinition : ScriptableObject
{
    [SerializeField] private string saveId = string.Empty;
    [SerializeField] private LocalizedString localizedDisplayName;
    [SerializeField] private Sprite icon;
    [SerializeField] private GameObject programPrefab;
    [SerializeField] private bool allowMultipleInstances;
    [SerializeField] private bool orgChartSubmissionProgram;
    [Tooltip("채팅 첨부를 실제로 수신했을 때 켤 플래그입니다. 비어 있으면 기존 프로그램 설치 방식으로 동작합니다.")]
    [SerializeField] private StoryFlagSO attachmentReceivedFlag;
    [Tooltip("뒤쪽 항목부터 검사하며, 조건 플래그가 켜진 첫 항목의 프리팹과 표시 정보를 사용합니다.")]
    [SerializeField] private List<OSProgramProgressVariant> progressVariants =
        new List<OSProgramProgressVariant>();

    public string SaveId => string.IsNullOrWhiteSpace(saveId) ? name : saveId.Trim();
    public LocalizedString LocalizedDisplayName => localizedDisplayName;
    public string DisplayName => GetDisplayName();
    public Sprite Icon
    {
        get
        {
            OSProgramDefinition presentation = ResolvePresentationSource();
            return presentation != null ? presentation.icon : icon;
        }
    }
    public GameObject ProgramPrefab
    {
        get
        {
            OSProgramProgressVariant variant = ResolveProgressVariant();
            return variant != null && variant.ProgramPrefab != null
                ? variant.ProgramPrefab
                : programPrefab;
        }
    }
    public GameObject DefaultProgramPrefab => programPrefab;
    public bool AllowMultipleInstances => allowMultipleInstances;
    public bool IsOrgChartSubmissionProgram => orgChartSubmissionProgram;
    public bool UsesAttachmentReceivedFlag => attachmentReceivedFlag != null;
    public bool IsAttachmentReceived => attachmentReceivedFlag == null
        || (StoryFlagStore.Instance != null && StoryFlagStore.Instance.IsFlagSet(attachmentReceivedFlag));

    public void MarkAttachmentReceived()
    {
        if (attachmentReceivedFlag == null || StoryFlagStore.Instance == null)
            return;

        StoryFlagStore.Instance.SetFlag(attachmentReceivedFlag, true);
    }

    public string GetDisplayName()
    {
        OSProgramDefinition presentation = ResolvePresentationSource();
        return presentation != null
            ? presentation.GetOwnDisplayName()
            : GetOwnDisplayName();
    }

    public bool UsesProgressFlag(StoryFlagSO flag)
    {
        if (flag == null || progressVariants == null)
            return false;

        for (int i = 0; i < progressVariants.Count; i++)
        {
            OSProgramProgressVariant variant = progressVariants[i];
            if (variant != null && variant.RequiredFlag == flag)
                return true;
        }

        return false;
    }

    private string GetOwnDisplayName()
    {
        if (HasLocalizedDisplayName)
        {
#if UNITY_EDITOR
            // Editor previews can refresh while LocalizationSettings is rebuilding
            // during a player build. Avoid asking the string database for a table
            // before an editor locale has been selected.
            if (!Application.isPlaying && LocalizationSettings.SelectedLocale == null)
                return name;
#endif
            string localizedName = localizedDisplayName.GetLocalizedString();
            if (!string.IsNullOrWhiteSpace(localizedName))
                return localizedName;
        }

        return name;
    }

    public void RegisterDisplayNameChanged(LocalizedString.ChangeHandler handler)
    {
        if (handler == null)
            return;

        OSProgramDefinition presentation = ResolvePresentationSource();
        if (presentation != null)
        {
            presentation.RegisterOwnDisplayNameChanged(handler);
            return;
        }

        RegisterOwnDisplayNameChanged(handler);
    }

    private void RegisterOwnDisplayNameChanged(LocalizedString.ChangeHandler handler)
    {
        if (!HasLocalizedDisplayName)
        {
            handler(name);
            return;
        }

        localizedDisplayName.StringChanged += handler;
        localizedDisplayName.RefreshString();
    }

    public void UnregisterDisplayNameChanged(LocalizedString.ChangeHandler handler)
    {
        if (handler == null)
            return;

        // 진행 도중 표시 소스가 바뀔 수 있으므로 모든 후보에서 해제합니다.
        UnregisterOwnDisplayNameChanged(handler);
        if (progressVariants == null)
            return;

        for (int i = 0; i < progressVariants.Count; i++)
        {
            OSProgramDefinition presentation = progressVariants[i]?.PresentationSource;
            if (presentation != null && presentation != this)
                presentation.UnregisterOwnDisplayNameChanged(handler);
        }
    }

    private void UnregisterOwnDisplayNameChanged(LocalizedString.ChangeHandler handler)
    {
        if (HasLocalizedDisplayName)
            localizedDisplayName.StringChanged -= handler;
    }

    public static OSProgramDefinition FindBySaveId(string targetSaveId)
    {
        string normalizedTarget = NormalizeSaveId(targetSaveId);
        if (string.IsNullOrEmpty(normalizedTarget))
            return null;

        OSProgramDefinition[] definitions = Resources.FindObjectsOfTypeAll<OSProgramDefinition>();
        for (int i = 0; i < definitions.Length; i++)
        {
            OSProgramDefinition definition = definitions[i];
            if (definition != null && NormalizeSaveId(definition.SaveId) == normalizedTarget)
                return definition;
        }

        return null;
    }

    private static string NormalizeSaveId(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim().ToLowerInvariant();
    }

    private OSProgramProgressVariant ResolveProgressVariant()
    {
        StoryFlagStore flagStore = StoryFlagStore.Instance;
        if (flagStore == null || progressVariants == null)
            return null;

        for (int i = progressVariants.Count - 1; i >= 0; i--)
        {
            OSProgramProgressVariant variant = progressVariants[i];
            if (variant != null
                && variant.RequiredFlag != null
                && flagStore.IsFlagSet(variant.RequiredFlag))
            {
                return variant;
            }
        }

        return null;
    }

    private OSProgramDefinition ResolvePresentationSource()
    {
        OSProgramProgressVariant variant = ResolveProgressVariant();
        OSProgramDefinition presentation = variant?.PresentationSource;
        return presentation != this ? presentation : null;
    }

    private bool HasLocalizedDisplayName => localizedDisplayName != null && !localizedDisplayName.IsEmpty;
}

[Serializable]
public sealed class OSProgramProgressVariant
{
    [SerializeField] private StoryFlagSO requiredFlag;
    [SerializeField] private GameObject programPrefab;
    [Tooltip("비어 있으면 기본 프로그램의 이름과 아이콘을 유지합니다.")]
    [SerializeField] private OSProgramDefinition presentationSource;

    public StoryFlagSO RequiredFlag => requiredFlag;
    public GameObject ProgramPrefab => programPrefab;
    public OSProgramDefinition PresentationSource => presentationSource;
}
