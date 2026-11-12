using System;
using UnityEngine;
#if UNITY_EDITOR
using System.IO;
using UnityEditor;
#endif

[CreateAssetMenu(menuName = "Program/Web/Post Data")]
public class PostDataSO : ScriptableObject
{
    [SerializeField] private int postNumber;
    [SerializeField] private string postId;
    [SerializeField] private string authorId;
    [SerializeField] private string dateText;
    [SerializeField] private string title;
    [SerializeField, TextArea(3, 12)] private string content;
    [SerializeField] private string[] comments = Array.Empty<string>();
    [SerializeField] private int[] commentParentIndices = Array.Empty<int>();
    [SerializeField] private Sprite[] commentImageSprites = Array.Empty<Sprite>();
    [SerializeField] private Sprite imageSprite;
    [SerializeField, Range(0f, 1f)] private float imageFilterStrength = 1f;
    [SerializeField] private string imageFileName;
    [SerializeField] private string[] commentImageFileNames = Array.Empty<string>();
    [SerializeField] private string moderatedBy;
    [SerializeField] private string moderationReason;
    [SerializeField, Tooltip("Include this normal post in the Steam community-reading achievement denominator.")]
    private bool achievementEligible = true;

    public int PostNumber => postNumber;
    public string PostId => NormalizeFileName(postId);
    public string AuthorId => authorId;
    public string DateText => dateText;
    public string Title => title;
    public string Content => content;
    public string[] Comments => comments ?? Array.Empty<string>();
    public Sprite ImageSprite => imageSprite;
    public float ImageFilterStrength => Mathf.Clamp01(imageFilterStrength);
    public string ImageFileName => NormalizeFileName(imageFileName);
    public string ModeratedBy => moderatedBy;
    public string ModerationReason => moderationReason;
    public bool AchievementEligible => achievementEligible;

    public int GetCommentParentIndex(int index)
    {
        string[] currentComments = comments ?? Array.Empty<string>();
        int[] parents = commentParentIndices ?? Array.Empty<int>();
        if (index < 0
            || index >= currentComments.Length
            || parents.Length != currentComments.Length)
        {
            return -1;
        }

        int parentIndex = parents[index];
        if (parentIndex < 0
            || parentIndex >= index
            || parentIndex >= parents.Length
            || parents[parentIndex] >= 0)
        {
            return -1;
        }

        return parentIndex;
    }

    public bool IsReplyComment(int index)
    {
        return GetCommentParentIndex(index) >= 0;
    }

    public bool TryGetCommentImageSprite(int index, out Sprite sprite)
    {
        Sprite[] sprites = commentImageSprites ?? Array.Empty<Sprite>();
        sprite = index >= 0 && index < sprites.Length ? sprites[index] : null;
        return sprite != null;
    }

    public bool TryGetCommentImageFileName(int index, out string fileName)
    {
        string[] fileNames = commentImageFileNames ?? Array.Empty<string>();
        fileName = index >= 0 && index < fileNames.Length ? NormalizeFileName(fileNames[index]) : string.Empty;
        return !string.IsNullOrEmpty(fileName);
    }

    public string ResolveImageSourceId(string siteAddress)
    {
        string manual = ImageFileName;
        if (!string.IsNullOrEmpty(manual))
            return manual;

        return BuildAutoImageSourceId(siteAddress, "main");
    }

    public bool TryGetCommentImageSourceId(int index, string siteAddress, out string sourceId)
    {
        if (TryGetCommentImageFileName(index, out sourceId))
            return true;

        if (index < 0)
        {
            sourceId = string.Empty;
            return false;
        }

        sourceId = BuildAutoImageSourceId(siteAddress, $"comment:{index}");
        return !string.IsNullOrEmpty(sourceId);
    }

    public void SetData(
        int postNumber,
        string authorId,
        string dateText,
        string title,
        string content,
        string[] comments,
        Sprite imageSprite = null,
        Sprite[] commentImageSprites = null,
        string moderatedBy = null,
        string moderationReason = null,
        string imageFileName = null,
        string[] commentImageFileNames = null,
        string postId = null,
        int[] commentParentIndices = null,
        float imageFilterStrength = 1f)
    {
        this.postNumber = Mathf.Max(0, postNumber);
        this.postId = postId ?? string.Empty;
        this.authorId = authorId ?? string.Empty;
        this.dateText = dateText ?? string.Empty;
        this.title = title ?? string.Empty;
        this.content = content ?? string.Empty;
        this.comments = comments ?? Array.Empty<string>();
        this.commentParentIndices = NormalizeCommentParentIndices(
            this.comments.Length,
            commentParentIndices);
        this.imageSprite = imageSprite;
        this.imageFilterStrength = Mathf.Clamp01(imageFilterStrength);
        this.imageFileName = imageFileName ?? string.Empty;
        this.commentImageSprites = NormalizeCommentImageSprites(this.comments.Length, commentImageSprites);
        this.commentImageFileNames = NormalizeCommentImageFileNames(this.comments.Length, commentImageFileNames);
        this.moderatedBy = moderatedBy ?? string.Empty;
        this.moderationReason = moderationReason ?? string.Empty;
    }

    private static int[] NormalizeCommentParentIndices(int commentCount, int[] parentIndices)
    {
        if (commentCount <= 0)
            return Array.Empty<int>();

        int[] normalized = new int[commentCount];
        for (int i = 0; i < normalized.Length; i++)
            normalized[i] = -1;

        if (parentIndices == null || parentIndices.Length != commentCount)
            return normalized;

        for (int i = 0; i < commentCount; i++)
        {
            int parentIndex = parentIndices[i];
            if (parentIndex >= 0
                && parentIndex < i
                && parentIndices[parentIndex] < 0
                && normalized[parentIndex] < 0)
            {
                normalized[i] = parentIndex;
            }
        }

        return normalized;
    }

    private static Sprite[] NormalizeCommentImageSprites(int commentCount, Sprite[] sprites)
    {
        if (commentCount <= 0)
            return Array.Empty<Sprite>();

        Sprite[] normalized = new Sprite[commentCount];
        if (sprites == null)
            return normalized;

        int count = Mathf.Min(commentCount, sprites.Length);
        for (int i = 0; i < count; i++)
            normalized[i] = sprites[i];

        return normalized;
    }

    private static string[] NormalizeCommentImageFileNames(int commentCount, string[] fileNames)
    {
        if (commentCount <= 0)
            return Array.Empty<string>();

        string[] normalized = new string[commentCount];
        if (fileNames == null)
            return normalized;

        int count = Mathf.Min(commentCount, fileNames.Length);
        for (int i = 0; i < count; i++)
            normalized[i] = NormalizeFileName(fileNames[i]);

        return normalized;
    }

    private static string NormalizeFileName(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }

    private string BuildAutoImageSourceId(string siteAddress, string suffix)
    {
        string siteKey = WebRuntime.NormalizeSiteKey(siteAddress);
        if (string.IsNullOrEmpty(siteKey))
            siteKey = "unknown-site";

        string postKey = postNumber > 0 ? postNumber.ToString() : NormalizeFileName(name);
        if (string.IsNullOrEmpty(postKey))
            postKey = "unknown-post";

        string normalizedSuffix = NormalizeFileName(suffix);
        if (string.IsNullOrEmpty(normalizedSuffix))
            return string.Empty;

        return $"community:{siteKey}:post:{postKey}:{normalizedSuffix}";
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        int commentCount = comments != null ? comments.Length : 0;
        commentParentIndices = NormalizeCommentParentIndices(commentCount, commentParentIndices);
        commentImageSprites = NormalizeCommentImageSprites(commentCount, commentImageSprites);
        imageFileName = NormalizeFileName(imageFileName);
        postId = NormalizeFileName(postId);
        imageFilterStrength = Mathf.Clamp01(imageFilterStrength);
        commentImageFileNames = NormalizeCommentImageFileNames(commentCount, commentImageFileNames);
    }

    [ContextMenu("Resolve Comment Image Tags")]
    private void ResolveCommentImageTags()
    {
        commentImageSprites = ResolveCommentImageSpritesForEditor(comments, commentImageSprites, true);
        EditorUtility.SetDirty(this);
        AssetDatabase.SaveAssetIfDirty(this);
    }

    private Sprite[] ResolveCommentImageSpritesForEditor(string[] comments, Sprite[] existingSprites, bool logWarnings)
    {
        int commentCount = comments != null ? comments.Length : 0;
        Sprite[] resolvedSprites = NormalizeCommentImageSprites(commentCount, existingSprites);

        for (int i = 0; i < commentCount; i++)
        {
            string comment = comments[i] != null ? comments[i].Trim() : string.Empty;
            if (!TryGetCommentImageReference(comment, out string spriteReference))
            {
                resolvedSprites[i] = null;
                continue;
            }

            Sprite sprite = ResolveSpriteForEditor(spriteReference);
            if (sprite != null)
            {
                resolvedSprites[i] = sprite;
                continue;
            }

            resolvedSprites[i] = null;
            if (logWarnings)
                Debug.LogWarning($"{name}: comment image sprite not found for '{spriteReference}' at comment index {i}.", this);
        }

        return resolvedSprites;
    }

    private static bool TryGetCommentImageReference(string comment, out string spriteReference)
    {
        spriteReference = string.Empty;

        if (string.IsNullOrWhiteSpace(comment)
            || !comment.StartsWith("[[image:", StringComparison.OrdinalIgnoreCase)
            || !comment.EndsWith("]]", StringComparison.Ordinal))
            return false;

        spriteReference = comment.Substring("[[image:".Length, comment.Length - "[[image:".Length - "]]".Length).Trim();
        return !string.IsNullOrWhiteSpace(spriteReference);
    }

    private static Sprite ResolveSpriteForEditor(string reference)
    {
        if (string.IsNullOrWhiteSpace(reference))
            return null;

        string normalized = reference.Trim().Replace('\\', '/');
        if (normalized.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
        {
            Sprite directSprite = AssetDatabase.LoadAssetAtPath<Sprite>(normalized);
            if (directSprite != null)
                return directSprite;

            UnityEngine.Object[] directAssets = AssetDatabase.LoadAllAssetsAtPath(normalized);
            for (int i = 0; i < directAssets.Length; i++)
            {
                if (directAssets[i] is Sprite sprite)
                    return sprite;
            }
        }

        string key = Path.GetFileNameWithoutExtension(normalized);
        string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { "Assets/Sprites" });
        Array.Sort(guids, StringComparer.Ordinal);

        for (int i = 0; i < guids.Length; i++)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guids[i]);
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            Array.Sort(assets, CompareUnityObjectsByName);

            for (int j = 0; j < assets.Length; j++)
            {
                if (assets[j] is Sprite sprite
                    && (string.Equals(sprite.name, key, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(Path.GetFileNameWithoutExtension(assetPath), key, StringComparison.OrdinalIgnoreCase)))
                    return sprite;
            }
        }

        return null;
    }

    private static int CompareUnityObjectsByName(UnityEngine.Object a, UnityEngine.Object b)
    {
        string left = a != null ? a.name : string.Empty;
        string right = b != null ? b.name : string.Empty;
        return string.Compare(left, right, StringComparison.Ordinal);
    }
#endif
}
