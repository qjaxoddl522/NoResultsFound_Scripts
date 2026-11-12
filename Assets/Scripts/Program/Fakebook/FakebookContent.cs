using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;

[Serializable]
public sealed class FakebookText
{
    [TextArea(1, 8)] public string text;
    public LocalizedString localized = new LocalizedString();
    public string Resolve()
    {
        if (localized != null && !localized.IsEmpty)
        {
            string value = localized.GetLocalizedString();
            if (!string.IsNullOrEmpty(value)) return value;
        }
        return text ?? string.Empty;
    }
    public static implicit operator FakebookText(string value) => new FakebookText { text = value };
}

[CreateAssetMenu(menuName = "Program/Browser/Fakebook Content", fileName = "FakebookContent")]
public sealed class FakebookContent : ScriptableObject
{
    [Tooltip("IDs are save keys. Keep existing IDs when replacing temporary text or images.")]
    public string homeProfileId = "archive";
    public Sprite logo;
    public Color logoColor = Color.white;
    public Sprite messageIcon;
    public FakebookLoginData login = new FakebookLoginData();
    public List<FakebookProfile> profiles = new List<FakebookProfile>();
    public List<FakebookPost> posts = new List<FakebookPost>();
    public List<FakebookConversation> conversations = new List<FakebookConversation>();
    [Header("Interface text (optional Localization table references)")]
    public FakebookText messages = "메시지";
    public FakebookText followers = "팔로워 {0} 명";
    public FakebookText messagePlaceholder = "메시지 입력...";
    public FakebookText readyToSend = "Enter 키로 보내기";
    public FakebookText typing = "작성 중...";
    public FakebookText conversationEnded = "* 대화를 종료하였습니다.";
    public FakebookText emptyFeed = "아직 게시글이 없습니다.";
    public FakebookText emptyMessages = "아직 대화가 없습니다.";
    public FakebookText sendMessage = "메시지 보내기";
    public FakebookText profileLabel = "프로필";
    public FakebookText viewNewPost = "새 게시물 보기";
    public FakebookText viewStoryCard = "저승사자의 이야기 보기";
    public FakebookText storeLinkLabel = FakebookExternalLinks.StoreUrl;
    public FakebookText externalLinkPrompt = "이 링크로 이동하시겠습니까?";
    public FakebookText externalLinkTitle = "링크 이동";
    public FakebookText externalLinkConfirm = "이동";
    public FakebookText externalLinkCancel = "취소";
    public FakebookProfile FindProfile(string id) => profiles.Find(p => p != null && p.id == id);
    public FakebookConversation FindConversation(string id) => conversations.Find(c => c != null && c.id == id);
    public FakebookPost FindPost(string id) => posts.Find(p => p != null && p.id == id);
}

[Serializable]
public sealed class FakebookProfile
{
    public string id;
    public FakebookText displayName = "";
    public Sprite avatar;
    public Color avatarColor = new Color32(102, 113, 211, 255);
    [Min(0)] public int followerCount;
    public List<FakebookText> introduction = new List<FakebookText>();
    public string conversationId;
}

[Serializable]
public sealed class FakebookPost
{
    public string id;
    public string profileId;
    public FakebookText timestamp = "방금";
    public FakebookText body = "";
    public Sprite image;
    [Tooltip("Display a simple illustration until an image is supplied.")]
    public bool placeholderImage;
    public List<FakebookComment> comments = new List<FakebookComment>();
    public FakebookCondition revealWhen = new FakebookCondition();
    public FakebookExternalCard externalCard;
}

[Serializable]
public sealed class FakebookComment
{
    public FakebookText author = "";
    public FakebookText timestamp = "";
    [Tooltip("Optional profile navigation target. Empty means display-only.")]
    public string profileId;
    public Sprite avatar;
    public FakebookText body = "";
}

[Serializable]
public sealed class FakebookConversation
{
    public string id;
    public FakebookText displayName = "";
    public Sprite avatar;
    public Color avatarColor = new Color32(102, 113, 211, 255);
    public List<FakebookMessage> messages = new List<FakebookMessage>();
    public FakebookCondition activateWhen = new FakebookCondition();
    public bool autoOpenOnActivation;
    [Min(0)] public float autoOpenDelay = 1.5f;
    public string completionCardId;
}

[Serializable]
public sealed class FakebookMessage
{
    public string id;
    public bool fromPlayer;
    public FakebookText body = "";
    [Tooltip("Minimum incoming delay. The main chat's text-length timing, scaled by the page's incoming delay multiplier, is used when longer.")]
    [Min(0)] public float delay = 0.8f;
    [Tooltip("Pause this line until the body of this post has been read.")]
    public string waitForPostId;
}

[Serializable]
public sealed class FakebookLoginData
{
    public bool enabled;
    public Sprite background;
    public List<FakebookLoginSlide> backgrounds = new List<FakebookLoginSlide>();
    [Range(0f, 1f)] public float backgroundDim = .5f;
    public string accountId = "NIRAOffice017";
    [Min(1)] public int passwordLength = 8;
    public FakebookText tagline = "친구, 가족, 유명인과 일상을 공유하고 메시지를 보내세요.";
    public FakebookText usernameHint = "아이디";
    public FakebookText passwordHint = "비밀번호";
    public FakebookText loginLabel = "로그인";
}

[Serializable]
public sealed class FakebookLoginSlide
{
    public Sprite image;
    [Min(0f)] public float holdDuration = 3f;
    [Min(.01f)] public float fadeDuration = 1f;
}

public enum FakebookConditionKind { Always, ProfileVisited, MessageDelivered, PostRead, ConversationCompleted }

[Serializable]
public sealed class FakebookCondition
{
    public FakebookConditionKind kind;
    [Tooltip("Stable profile, post or conversation ID, depending on the condition.")]
    public string targetId;
    public string messageId;
}

[Serializable]
public sealed class FakebookExternalCard
{
    public bool enabled;
    public FakebookText title = "FAKEBOOK — 저승사자의 이야기";
    public FakebookText description = "사람들의 피드와 메시지 사이에서 시작된 저승사자의 이야기. 원작 게임 FAKEBOOK을 만나 보세요.";
    public FakebookText button = "Steam 상점에서 보기 ↗";
    public string url = "https://store.steampowered.com/app/3072450/FAKEBOOK/";
}
