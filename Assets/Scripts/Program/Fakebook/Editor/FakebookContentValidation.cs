#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

public static class FakebookContentValidation
{
    public static List<string> Validate(FakebookContent data)
    {
        var errors = new List<string>();
        var ids = new HashSet<string>();
        void Id(string id, string path)
        {
            if (string.IsNullOrEmpty(id) || !Regex.IsMatch(id, @"^[a-zA-Z0-9_-]+$") || !ids.Add(id)) errors.Add(path + ": 고유한 영문·숫자 ID가 필요합니다: " + id);
        }
        void Text(FakebookText text, string path)
        {
            foreach (string target in FakebookMentionLinks.Targets(text?.Resolve()))
                if (data.FindProfile(target) == null) errors.Add(path + ": 없는 멘션 프로필 " + target);
        }
        void Condition(FakebookCondition c, string path)
        {
            if (c == null) return;
            bool valid = c.kind == FakebookConditionKind.Always
                || c.kind == FakebookConditionKind.ProfileVisited && data.FindProfile(c.targetId) != null
                || c.kind == FakebookConditionKind.PostRead && data.FindPost(c.targetId) != null
                || c.kind == FakebookConditionKind.ConversationCompleted && data.FindConversation(c.targetId) != null
                || c.kind == FakebookConditionKind.MessageDelivered && data.FindConversation(c.targetId)?.messages.Exists(m => m.id == c.messageId) == true;
            if (!valid) errors.Add(path + ": 잘못된 조건 참조 " + c.targetId + "/" + c.messageId);
        }
        if (data.FindProfile(data.homeProfileId) == null) errors.Add("homeProfileId: 공식 프로필이 없습니다.");
        if (data.login.enabled && (string.IsNullOrEmpty(data.login.accountId) || data.login.passwordLength < 1)) errors.Add("로그인 고정 문자열 설정이 비어 있습니다.");
        foreach (var p in data.profiles)
        {
            Id(p.id, "profile");
            if (!string.IsNullOrEmpty(p.conversationId) && data.FindConversation(p.conversationId) == null) errors.Add(p.id + ": 없는 대화 " + p.conversationId);
            foreach (var t in p.introduction) Text(t, p.id);
        }
        ids.Clear();
        foreach (var p in data.posts)
        {
            Id(p.id, "post");
            if (data.FindProfile(p.profileId) == null) errors.Add(p.id + ": 없는 작성자 " + p.profileId);
            Text(p.body, p.id); Condition(p.revealWhen, p.id);
            foreach (var comment in p.comments)
            {
                Text(comment.body, p.id + "/comment");
                if (!string.IsNullOrEmpty(comment.profileId) && data.FindProfile(comment.profileId) == null) errors.Add(p.id + ": 없는 댓글 프로필 " + comment.profileId);
            }
            if (p.externalCard != null && p.externalCard.enabled && !FakebookExternalLinks.IsSteamStoreUrl(p.externalCard.url)) errors.Add(p.id + ": 잘못된 Steam URL");
        }
        ids.Clear();
        foreach (var c in data.conversations)
        {
            Id(c.id, "conversation"); Condition(c.activateWhen, c.id);
            if (!string.IsNullOrEmpty(c.completionCardId) && data.FindPost(c.completionCardId)?.externalCard?.enabled != true) errors.Add(c.id + ": 잘못된 종료 카드");
            var messageIds = new HashSet<string>();
            foreach (var m in c.messages)
            {
                if (string.IsNullOrEmpty(m.id) || !messageIds.Add(m.id)) errors.Add(c.id + ": 중복/빈 메시지 ID " + m.id);
                if (!string.IsNullOrEmpty(m.waitForPostId) && data.FindPost(m.waitForPostId) == null) errors.Add(c.id + ": 없는 확인 대상 게시물 " + m.waitForPostId);
            }
        }
        return errors;
    }
}

[CustomEditor(typeof(FakebookContent))]
public sealed class FakebookContentInspector : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        foreach (string error in FakebookContentValidation.Validate((FakebookContent)target)) EditorGUILayout.HelpBox(error, MessageType.Error);
    }
}
#endif
