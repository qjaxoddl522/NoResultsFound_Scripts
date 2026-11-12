using System;
using TMPro;
using UnityEngine;

public class MystericPostItem : MonoBehaviour
{
    [SerializeField] private MystericPostDataSO data;
    [SerializeField] private int displayNumber;
    [SerializeField] private string title;
    [SerializeField] private string nickname;
    [SerializeField] private int viewCount;
    [SerializeField] private TMP_Text numberText;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text nicknameText;
    [SerializeField] private TMP_Text viewCountText;

    public MystericPostDataSO Data => data;
    public int DisplayNumber => displayNumber;
    public string Title => data != null ? data.Title : title;
    public string Nickname => data != null ? data.Nickname : nickname;
    public int ViewCount => data != null ? data.ViewCount : viewCount;

    private void Awake()
    {
        CacheReferences();
        PullInitialTextValues();
        RefreshView();
    }

    private void OnEnable()
    {
        CacheReferences();
        RefreshView();
    }

    public void Configure(MystericPostDataSO data)
    {
        this.data = data;

        CacheReferences();
        RefreshView();
    }

    public void SetDisplayNumber(int value)
    {
        displayNumber = value;
        RefreshView();
    }

    public void SetTitle(string value)
    {
        title = value ?? string.Empty;
        RefreshView();
    }

    public void SetNickname(string value)
    {
        nickname = value ?? string.Empty;
        RefreshView();
    }

    public void SetViewCount(int value)
    {
        viewCount = Mathf.Max(0, value);
        RefreshView();
    }

    public void SetData(int displayNumber, string title, string nickname, int viewCount)
    {
        this.displayNumber = displayNumber;
        this.title = title ?? string.Empty;
        this.nickname = nickname ?? string.Empty;
        this.viewCount = Mathf.Max(0, viewCount);
        RefreshView();
    }

    private void CacheReferences()
    {
        if (numberText == null)
            numberText = FindText("Num", "Number", "PostNumber", "Text_Number");

        if (titleText == null)
            titleText = FindText("Title", "PostTitle", "Text_Title");

        if (nicknameText == null)
            nicknameText = FindText("Nickname", "Nick", "Writer", "Author", "Text_Nickname");

        if (viewCountText == null)
            viewCountText = FindText("View", "Views", "ViewCount", "Text_View", "Text_Views");
    }

    private void PullInitialTextValues()
    {
        if (displayNumber == 0 && numberText != null && int.TryParse(numberText.text, out int parsedNumber))
            displayNumber = parsedNumber;

        if (string.IsNullOrEmpty(title) && titleText != null)
            title = titleText.text;

        if (string.IsNullOrEmpty(nickname) && nicknameText != null)
            nickname = nicknameText.text;

        if (viewCount == 0 && viewCountText != null && int.TryParse(viewCountText.text, out int parsedViewCount))
            viewCount = parsedViewCount;
    }

    private void RefreshView()
    {
        if (numberText != null)
            numberText.text = DisplayNumber.ToString();

        if (titleText != null)
            titleText.text = Title;

        if (nicknameText != null)
            nicknameText.text = Nickname;

        if (viewCountText != null)
            viewCountText.text = ViewCount.ToString();
    }

    private TMP_Text FindText(params string[] names)
    {
        Transform found = FindChild(transform, names);

        if (found == null)
            return null;

        TMP_Text text = found.GetComponent<TMP_Text>();
        return text != null ? text : found.GetComponentInChildren<TMP_Text>(true);
    }

    private static Transform FindChild(Transform root, params string[] names)
    {
        if (root == null)
            return null;

        for (int i = 0; i < names.Length; i++)
        {
            if (string.Equals(root.name, names[i], StringComparison.OrdinalIgnoreCase))
                return root;
        }

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChild(root.GetChild(i), names);

            if (found != null)
                return found;
        }

        return null;
    }
}
