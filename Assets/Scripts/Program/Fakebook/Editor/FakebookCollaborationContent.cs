#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public static class FakebookCollaborationContent
{
    public const string Official = "collab-nineocto";
    public const string Reporter = "deathlion";
    public const string Conversation = "collab-227-interview";
    public static void Populate(FakebookContent data)
    {
        data.profiles.Clear(); data.posts.Clear(); data.conversations.Clear();
        var reporterAvatar = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Gameplay/Fakebook_GrimReaper.png");
        data.homeProfileId = Official;
        data.storeLinkLabel = FakebookExternalLinks.StoreUrl;
        data.logo = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Gameplay/Fakebook_Logo.png");
        data.logoColor = new Color32(71, 97, 255, 255);
        data.messageIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Gameplay/Fakebook_Message.png");
        data.login = new FakebookLoginData { enabled = true, backgroundDim = .5f };
        data.conversationEnded = "* 대화를 종료하였습니다.";
        // Original LoginBG sequence: classroom, cat, dinner, drinks, mountain,
        // childhood photo, brief hands photo, sunset; loops after 26.95 seconds.
        float[] holds = { 3f, 3.016667f, 3.033334f, 3f, 3.05f, 2.95f, .133333f, 1.666667f };
        float[] fades = { 1f, .966666f, 1f, .983333f, 1f, 1f, .15f, 1f };
        for (int i = 0; i < holds.Length; i++)
            data.login.backgrounds.Add(new FakebookLoginSlide {
                image = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Sprites/Gameplay/Fakebook_Login_{i + 1:D2}.png"),
                holdDuration = holds[i], fadeDuration = fades[i]
            });
        data.login.background = data.login.backgrounds[0].image;
        data.profiles.Add(new FakebookProfile {
            id = Official, displayName = "아홉개의문어다리교",
            avatar = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Browser/FakebookNineOctoAvatar.png"), followerCount = 228,
            introduction = { "더 나은 빛을 향한 조용한 약속", "새벽을 기다리는 사람들의\n공식 안내처" }
        });
        data.profiles.Add(new FakebookProfile {
            id = Reporter, displayName = "저승사자", followerCount = 2, conversationId = Conversation,
            avatar = reporterAvatar,
            introduction = { "내 친구, 가족, 연예인의 비밀", "무엇이든 찾아내드립니다", "제보 문의 : [[steam]]" }
        });
        data.posts.Add(new FakebookPost {
            id = "collab-cult-volunteers", profileId = Official, timestamp = "2년 전",
            image = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Photos/Wiki/Great_Inversion_Festival_Img.png"),
            comments = {
                new FakebookComment { profileId = Reporter, author = "저승사자", timestamp = "9일 전", body = "아홉개의 문어다리교와 관련된 사건에 대해 조사중입니다. 당시 교단의 활동에 대해 아시는 분은 제 프로필을 방문해주세요." }
            }
        });
        data.posts.Add(new FakebookPost {
            id = "collab-cult-gathering", profileId = Official, timestamp = "2년 전",
            image = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Photos/NineOctoOfficial/Portraits/NineOcto_Portrait_MaskGroup_04.png")
        });
        data.posts.Add(new FakebookPost {
            id = "collab-cult-knit-hats", profileId = Official, timestamp = "2년 전",
            image = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Photos/NineOctoOfficial/Portraits/NineOcto_Portrait_MaskGroup_03.png")
        });
        data.posts.Add(new FakebookPost {
            id = "collab-cult-doctrine", profileId = Official, timestamp = "2년 전",
            image = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Photos/NineOctoOfficial/Church/NineOcto_Church_Official_09.png"),
            body = "문어신은 모든 곳에 존재합니다\n\n세상은 세가지 요소로 이루어져 있습니다.\n흑과 백, 그리고 시간이라는 요소이지요.\n\n그 날이 되는 순간, 모든 시간 속에 있던 문어신이 나타나 백을 흑으로 덮고 세상의 균형을 되찾으려 할 것 입니다.",
            comments = {
                new FakebookComment { profileId = Reporter, author = "저승사자", timestamp = "9일 전", body = "문어다리교의 교리와 사건 전 기록을 찾고 있습니다. 이 글의 내용이나 교단 사정에 대해 아시는 분은 제 프로필로 오셔서 DM을 보내 주세요. 작은 단서라도 좋습니다." }
            }
        });
        data.posts.Add(new FakebookPost {
            id = "collab-channel-opening", profileId = Reporter, timestamp = "10일 전",
            body = "남들이 숨기는 이야기, 대신 찾아드립니다.\n\n혼자 묻어두기 아까운 이야기가 있다면 저의 프로필을 참고해주세요. 작은 제보라도 끝까지 파헤쳐 이곳에 올리겠습니다. 제보자는 철저히 보호됩니다.\n\n팔로우해 두세요. 첫 번째 이야기는 당신의 제보일지 모릅니다.",
            comments = {
                new FakebookComment { author = "조춘복", timestamp = "9일 전", body = "2년전,,, [[profile:collab-nineocto]] 의식서 사람이 227명이나죽었는데~~ 전부익사!!!끝??? 캬아악~퉷!!! 이게 수사냐.쓰벌... 내식구도 거기 있었어.. 좃..같은~~색희들...즬얼한다...~~!!재수사 해달라는데,,,글쓴양반이 좀파해쳐바줘요... 부탁함미다" }
            }
        });
        data.conversations.Add(new FakebookConversation {
            id = Conversation, displayName = "저승사자", activateWhen = Condition(FakebookConditionKind.ProfileVisited, Reporter),
            avatar = reporterAvatar,
            autoOpenOnActivation = true, autoOpenDelay = 5f,
            messages = {
                Message("collab-dialogue-v2-01", false, "제 프로필에 방문해 주셔서 감사합니다."),
                Message("collab-dialogue-v2-02", false, "혹시 아홉개의문어다리교 사건에 대해 알고 계신 게 있나요?"),
                Message("collab-dialogue-v2-03", true, "아직은 없습니다."),
                Message("collab-dialogue-v2-04", true, "저는 종교기록연구원에서 관련 기록을 정리하고 있습니다."),
                Message("collab-dialogue-v2-05", true, "이 사건에도 숨겨진 비밀이 있다고 생각하나요?"),
                Message("collab-dialogue-v2-06", false, "있어야겠죠."),
                Message("collab-dialogue-v2-07", false, "그래야 사람들이 보고 관심을 가질 테니까요."),
                Message("collab-dialogue-v2-08", false, "그리고 제 팔로워도 늘겠죠."),
                Message("collab-dialogue-v2-09", true, "그게 진실을 밝히는 방법이라고 생각합니까?"),
                Message("collab-dialogue-v2-10", false, "진실이라고 해도 아무도 보지 않으면 묻힐 뿐이니까요."),
                Message("collab-dialogue-v2-11", false, "확인되는 내용이 있다면 좌측 프로필의 제보 링크로 보내주세요.")
            }
        });
    }
    private static FakebookCondition Condition(FakebookConditionKind kind, string target, string message = null)
        => new FakebookCondition { kind = kind, targetId = target, messageId = message };
    private static FakebookMessage Message(string id, bool player, string text)
        => new FakebookMessage { id = id, fromPlayer = player, body = text };

    [MenuItem("Tools/Fakebook/Install Korean Collaboration Content")]
    public static void Install()
    {
        var content = AssetDatabase.LoadAssetAtPath<FakebookContent>(FakebookSetupEditor.ContentPath);
        Undo.RecordObject(content, "Install Fakebook collaboration content");
        Populate(content);
        FakebookLocalizationSync.SyncContent(content, false);
        EditorUtility.SetDirty(content);
        AssetDatabase.SaveAssets();
    }
    [MenuItem("Tools/Fakebook/Reset Fakebook Test Progress Only")]
    public static void ResetProgress()
    {
        WebsiteSessionState.ClearSite(FakebookProgress.Site);
        Debug.Log("Fakebook 전용 로그인·대화·탐색 상태를 초기화했습니다. 페이지를 다시 열면 처음부터 확인할 수 있습니다. 다른 사이트와 본편 진행은 유지됩니다.");
    }
}
#endif
