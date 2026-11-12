using UnityEngine;
using UnityEngine.UI;

public class OSWallpaperManager : MonoBehaviour
{
    [SerializeField] private Image wallpaperImage;
    [SerializeField] private bool preserveAspect = true;

    private Sprite ownedWallpaperSprite;
    private Texture2D ownedWallpaperTexture;

    public Sprite CurrentWallpaper => wallpaperImage != null ? wallpaperImage.sprite : null;

    private void Awake()
    {
        CacheReferences();
        ApplyImageSettings();
    }

    private void OnDestroy()
    {
        ReleaseOwnedWallpaper();
    }

    public void SetWallpaper(Sprite sprite)
    {
        if (sprite == null)
            return;

        CacheReferences();

        if (wallpaperImage == null)
        {
            Debug.LogWarning("Wallpaper Image가 연결되어 있지 않습니다.", this);
            return;
        }

        Sprite wallpaperSprite = CreateOwnedSprite(sprite);

        if (wallpaperSprite == null)
            wallpaperSprite = sprite;

        ReleaseOwnedWallpaper();
        ownedWallpaperSprite = wallpaperSprite != sprite ? wallpaperSprite : null;
        ownedWallpaperTexture = ownedWallpaperSprite != null ? ownedWallpaperSprite.texture : null;

        wallpaperImage.sprite = wallpaperSprite;
        wallpaperImage.enabled = true;
        Color color = wallpaperImage.color;
        color.a = 1f;
        wallpaperImage.color = color;
        ApplyImageSettings();
    }

    private Sprite CreateOwnedSprite(Sprite source)
    {
        if (source == null || source.texture == null)
            return null;

        Rect sourceRect = source.rect;
        int width = Mathf.RoundToInt(sourceRect.width);
        int height = Mathf.RoundToInt(sourceRect.height);

        if (width <= 0 || height <= 0)
            return null;

        Texture2D copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
        RenderTexture previous = RenderTexture.active;
        RenderTexture temporary = RenderTexture.GetTemporary(source.texture.width, source.texture.height, 0, RenderTextureFormat.ARGB32);

        try
        {
            Graphics.Blit(source.texture, temporary);
            RenderTexture.active = temporary;
            copy.ReadPixels(sourceRect, 0, 0);
            copy.Apply(false, false);
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(temporary);
        }

        copy.name = source.texture.name + "_WallpaperCopy";

        Vector2 pivot = new Vector2(
            source.pivot.x / sourceRect.width,
            source.pivot.y / sourceRect.height);

        Sprite clone = Sprite.Create(
            copy,
            new Rect(0f, 0f, width, height),
            pivot,
            source.pixelsPerUnit,
            0,
            SpriteMeshType.FullRect,
            source.border);
        clone.name = source.name + "_WallpaperCopy";
        return clone;
    }

    private void ReleaseOwnedWallpaper()
    {
        if (ownedWallpaperSprite != null)
            Destroy(ownedWallpaperSprite);

        if (ownedWallpaperTexture != null)
            Destroy(ownedWallpaperTexture);

        ownedWallpaperSprite = null;
        ownedWallpaperTexture = null;
    }

    private void CacheReferences()
    {
        if (wallpaperImage != null)
            return;

        Transform background = FindChildByName(transform, "BackgroundImage");
        if (background == null)
            background = FindChildByName(transform, "Background");

        if (background != null)
            wallpaperImage = background.GetComponent<Image>();
    }

    private void ApplyImageSettings()
    {
        if (wallpaperImage == null)
            return;

        wallpaperImage.preserveAspect = preserveAspect;
    }

    private static Transform FindChildByName(Transform root, string childName)
    {
        if (root == null)
            return null;

        if (root.name == childName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildByName(root.GetChild(i), childName);
            if (found != null)
                return found;
        }

        return null;
    }
}
