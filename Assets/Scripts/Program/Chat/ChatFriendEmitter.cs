using UnityEngine;

public sealed class ChatFriendEmitter : MonoBehaviour
{
    [SerializeField] private ChatProfileSO profile;
    [SerializeField] private bool addOnStart;

    private void Start()
    {
        if (addOnStart)
            AddFriend();
    }

    public void AddFriend()
    {
        ChatRuntime.AddFriend(profile);
    }

    public void RemoveFriend()
    {
        ChatRuntime.RemoveFriend(profile);
    }

    public void SetFriend(bool isFriend)
    {
        ChatRuntime.SetFriend(profile, isFriend);
    }
}
