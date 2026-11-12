using UnityEngine;

[CreateAssetMenu(menuName = "Program/Mysteric/Mysteric Post Data")]
public class MystericPostDataSO : ScriptableObject
{
    [SerializeField] private string title;
    [SerializeField] private string nickname;
    [SerializeField] private int viewCount;

    public string Title => title;
    public string Nickname => nickname;
    public int ViewCount => viewCount;

    public void SetTitle(string value)
    {
        title = value ?? string.Empty;
    }

    public void SetNickname(string value)
    {
        nickname = value ?? string.Empty;
    }

    public void SetViewCount(int value)
    {
        viewCount = Mathf.Max(0, value);
    }

    public void SetData(string title, string nickname, int viewCount)
    {
        SetTitle(title);
        SetNickname(nickname);
        SetViewCount(viewCount);
    }
}
