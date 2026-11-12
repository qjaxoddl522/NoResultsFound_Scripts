using System.Collections.Generic;
using UnityEngine;

public class MystericPostListController : MonoBehaviour
{
    [SerializeField] private Transform postListRoot;
    [SerializeField] private MystericPostItem postItemPrefab;
    [SerializeField] private MystericPostDataSO[] posts;
    [Tooltip("목록 첫 번째 게시글에 표시할 번호입니다. 아래 게시글은 이 값에서 1씩 감소합니다.")]
    [SerializeField] private int firstPostNumber = 1;
    [Tooltip("Awake에서 posts 배열을 읽어 MystericPostItem 목록을 자동으로 채웁니다.")]
    [SerializeField] private bool populateOnAwake = true;
    [Tooltip("목록을 다시 채우기 전에 이전에 생성된 PostItem들을 지웁니다.")]
    [SerializeField] private bool clearSpawnedItemsBeforePopulate = true;
    [Tooltip("PostList 아래에 있는 원본 MystericPostItem을 템플릿으로만 쓰고 런타임에는 숨깁니다.")]
    [SerializeField] private bool hideTemplateItem = true;

    private readonly List<MystericPostItem> spawnedItems = new List<MystericPostItem>();

    private void Awake()
    {
        CacheReferences();

        if (populateOnAwake)
            Populate();
    }

    private void OnEnable()
    {
        CacheReferences();
    }

    public void Populate()
    {
        CacheReferences();

        if (postListRoot == null || postItemPrefab == null)
            return;

        if (clearSpawnedItemsBeforePopulate)
            ClearSpawnedItems();

        if (hideTemplateItem && IsTemplateInList())
            postItemPrefab.gameObject.SetActive(false);

        if (posts == null)
            return;

        int displayedPostCount = 0;

        for (int i = 0; i < posts.Length; i++)
        {
            if (posts[i] == null)
                continue;

            MystericPostItem item = Instantiate(postItemPrefab, postListRoot, false);
            item.gameObject.SetActive(true);
            item.Configure(posts[i]);
            item.SetDisplayNumber(firstPostNumber - displayedPostCount);
            spawnedItems.Add(item);
            displayedPostCount++;
        }
    }

    public void SetPosts(MystericPostDataSO[] value)
    {
        posts = value;
        Populate();
    }

    public void ClearSpawnedItems()
    {
        for (int i = spawnedItems.Count - 1; i >= 0; i--)
        {
            if (spawnedItems[i] != null)
                Destroy(spawnedItems[i].gameObject);
        }

        spawnedItems.Clear();

        if (postListRoot == null)
            return;

        for (int i = postListRoot.childCount - 1; i >= 0; i--)
        {
            MystericPostItem item = postListRoot.GetChild(i).GetComponent<MystericPostItem>();

            if (item == null || item == postItemPrefab)
                continue;

            Destroy(item.gameObject);
        }
    }

    private void CacheReferences()
    {
        if (postListRoot == null)
            postListRoot = transform;

        if (postItemPrefab == null && postListRoot != null)
            postItemPrefab = postListRoot.GetComponentInChildren<MystericPostItem>(true);
    }

    private bool IsTemplateInList()
    {
        return postItemPrefab != null
            && postItemPrefab.transform.parent == postListRoot;
    }
}
