using UnityEngine;

[CreateAssetMenu(menuName = "Progress/Truth Progress Config")]
public sealed class TruthProgressConfigSO : ScriptableObject
{
    [Header("Stage Progress")]
    [SerializeField, Min(0)] private int officialSiteEnteredPercent = 3;
    [SerializeField, Min(0)] private int communityLoginSuccessPercent = 9;
    [SerializeField, Min(0)] private int orgChartPersonPercent = 8;

    [Header("Floor Progress")]
    [SerializeField, Min(0)] private int chatBRequestSentSuccessFloorPercent = 61;

    public int OfficialSiteEnteredPercent => officialSiteEnteredPercent;
    public int CommunityLoginSuccessPercent => communityLoginSuccessPercent;
    public int OrgChartPersonPercent => orgChartPersonPercent;
    public int ChatBRequestSentSuccessFloorPercent => chatBRequestSentSuccessFloorPercent;
}
