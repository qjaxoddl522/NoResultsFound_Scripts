using TMPro;
using UnityEngine;

public enum SiteFontRole
{
    Regular,
    Bold,
    Accent
}

[CreateAssetMenu(
    fileName = "SiteFontProfile",
    menuName = "OS Desktop/Site Font Profile")]
public sealed class SiteFontProfileSO : ScriptableObject
{
    [Header("역할 판정 기준 (현재 페이지의 원본 폰트)")]
    [SerializeField, InspectorName("원본 일반 폰트")]
    [Tooltip("이 폰트를 사용하던 텍스트를 일반 역할로 분류합니다.")]
    private TMP_FontAsset sourceRegularFont;
    [SerializeField, InspectorName("원본 굵은 폰트")]
    [Tooltip("이 폰트를 사용하던 텍스트와 Bold 스타일 텍스트를 굵은 역할로 분류합니다.")]
    private TMP_FontAsset sourceBoldFont;
    [SerializeField, InspectorName("원본 강조 폰트")]
    [Tooltip("이 폰트를 사용하던 텍스트를 강조 역할로 분류합니다.")]
    private TMP_FontAsset sourceAccentFont;

    [Header("실제로 표시할 폰트")]
    [SerializeField, InspectorName("일반 폰트")]
    private TMP_FontAsset regularFont;
    [SerializeField, InspectorName("굵은 폰트")]
    private TMP_FontAsset boldFont;
    [SerializeField, InspectorName("강조 폰트")]
    private TMP_FontAsset accentFont;

    [SerializeField, HideInInspector]
    private TMP_FontAsset lastBakedRegularFont;
    [SerializeField, HideInInspector]
    private TMP_FontAsset lastBakedBoldFont;
    [SerializeField, HideInInspector]
    private TMP_FontAsset lastBakedAccentFont;

    [Header("머티리얼")]
    [SerializeField]
    [InspectorName("새 폰트의 기본 머티리얼 사용")]
    [Tooltip("이전 폰트 Atlas의 머티리얼이 남지 않도록 새 폰트의 기본 머티리얼을 사용합니다.")]
    private bool resetMaterialToFontDefault = true;

    public TMP_FontAsset SourceRegularFont => sourceRegularFont;
    public TMP_FontAsset SourceBoldFont => sourceBoldFont;
    public TMP_FontAsset SourceAccentFont => sourceAccentFont;
    public TMP_FontAsset RegularFont => regularFont;
    public TMP_FontAsset BoldFont => boldFont;
    public TMP_FontAsset AccentFont => accentFont;
    public bool ResetMaterialToFontDefault => resetMaterialToFontDefault;

    public SiteFontRole ResolveRole(TMP_Text text)
    {
        if (text == null)
            return SiteFontRole.Regular;

        TMP_FontAsset current = text.font;
        if (Matches(
            current,
            sourceAccentFont,
            accentFont,
            lastBakedAccentFont))
        {
            return SiteFontRole.Accent;
        }

        if (Matches(
                current,
                sourceBoldFont,
                boldFont,
                lastBakedBoldFont)
            || (text.fontStyle & FontStyles.Bold) != 0)
        {
            return SiteFontRole.Bold;
        }

        return SiteFontRole.Regular;
    }

    public TMP_FontAsset ResolveFont(SiteFontRole role)
    {
        switch (role)
        {
            case SiteFontRole.Bold:
                return boldFont != null ? boldFont : regularFont;
            case SiteFontRole.Accent:
                return accentFont != null ? accentFont : regularFont;
            default:
                return regularFont;
        }
    }

    public bool Apply(TMP_Text text)
    {
        return text != null && Apply(text, ResolveRole(text));
    }

    public bool Apply(TMP_Text text, SiteFontRole role)
    {
        if (text == null)
            return false;

        TMP_FontAsset targetFont = ResolveFont(role);
        if (targetFont == null)
            return false;

        bool changed = false;
        if (text.font != targetFont)
        {
            text.font = targetFont;
            changed = true;
        }

        if (resetMaterialToFontDefault
            && targetFont.material != null
            && text.fontSharedMaterial != targetFont.material)
        {
            text.fontSharedMaterial = targetFont.material;
            changed = true;
        }

        if (changed)
            text.SetVerticesDirty();

        return changed;
    }

    public int ApplyToHierarchy(GameObject root)
    {
        if (root == null)
            return 0;

        TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
        int changedCount = 0;
        for (int i = 0; i < texts.Length; i++)
        {
            if (Apply(texts[i]))
                changedCount++;
        }

        return changedCount;
    }

    public void ResetTargetsToSourceFonts()
    {
        regularFont = sourceRegularFont;
        boldFont = sourceBoldFont != null
            ? sourceBoldFont
            : sourceRegularFont;
        accentFont = sourceAccentFont != null
            ? sourceAccentFont
            : sourceRegularFont;
    }

    public void RecordBakedTargets()
    {
        lastBakedRegularFont = regularFont;
        lastBakedBoldFont = ResolveFont(SiteFontRole.Bold);
        lastBakedAccentFont = ResolveFont(SiteFontRole.Accent);
    }

    private static bool Matches(
        TMP_FontAsset current,
        TMP_FontAsset source,
        TMP_FontAsset replacement,
        TMP_FontAsset lastBaked)
    {
        return current != null
            && (current == source
                || current == replacement
                || current == lastBaked);
    }
}
