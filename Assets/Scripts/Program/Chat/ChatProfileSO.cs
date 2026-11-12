using System;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Serialization;

[CreateAssetMenu(menuName = "Program/Chat Profile")]
public class ChatProfileSO : ScriptableObject
{
    [FormerlySerializedAs("contactId")]
    [SerializeField] private string profileId;
    [SerializeField] private string friendId;
    [Tooltip("채팅 UI에 표시할 로컬라이징 이름입니다. 비어 있으면 Friend ID를 표시합니다.")]
    [SerializeField] private LocalizedString displayName = new LocalizedString();
    [Tooltip("채팅 상대가 입력 중일 때 사용할 로컬라이징 포맷입니다. {0}에는 표시 이름이 들어갑니다.")]
    [SerializeField] private LocalizedString contactTypingFormat = new LocalizedString();
    [SerializeField] private bool startsAsFriend;
    [Tooltip("친구로 처음 추가될 때 완료할 TruthProgress ID입니다. 비워 두면 진행도를 변경하지 않습니다.")]
    [SerializeField] private string friendAddedProgressId;

    public string ProfileId => profileId;
    public string FriendId => !string.IsNullOrWhiteSpace(friendId) ? friendId.Trim() : ProfileId;
    public LocalizedString LocalizedDisplayName => displayName;
    public string DisplayName => ResolveDisplayName();
    public LocalizedString ContactTypingFormat => contactTypingFormat;
    public bool StartsAsFriend => startsAsFriend;
    public string FriendAddedProgressId => friendAddedProgressId;

    private string ResolveDisplayName()
    {
        string fallback = FriendId;
        if (displayName == null || displayName.IsEmpty)
            return fallback;

        try
        {
            string localized = displayName.GetLocalizedString();
            return string.IsNullOrWhiteSpace(localized) ? fallback : localized.Trim();
        }
        catch
        {
            return fallback;
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(profileId))
            profileId = Guid.NewGuid().ToString("N");

        friendAddedProgressId = string.IsNullOrWhiteSpace(friendAddedProgressId)
            ? string.Empty
            : friendAddedProgressId.Trim();
    }
#endif
}
