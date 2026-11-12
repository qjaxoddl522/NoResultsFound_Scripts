using System;
using System.Collections.Generic;
using UnityEngine;

public static class GalleryImageStore
{
    private static readonly List<Sprite> images = new List<Sprite>();
    private static GalleryImageLibrarySO activeLibrary;
    private static bool initialized;

    public static IReadOnlyList<Sprite> Images => images;
    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForPlaySession()
    {
        images.Clear();
        activeLibrary = null;
        initialized = false;
        Changed = null;
    }

    public static void EnsureInitialized(GalleryImageLibrarySO library, IReadOnlyList<Sprite> fallbackInitialImages = null)
    {
        if (library != null && activeLibrary != library)
        {
            bool preserveRuntimeImages = activeLibrary == null && images.Count > 0;
            activeLibrary = library;
            initialized = true;

            if (preserveRuntimeImages)
                AddImagesInternal(library.InitialImages, true);
            else
                SetImagesInternal(library.InitialImages, true);

            return;
        }

        if (initialized)
        {
            RefreshInitialImages(library, fallbackInitialImages);
            return;
        }

        activeLibrary = library;
        initialized = true;

        if (library != null)
            SetImagesInternal(library.InitialImages, true);
        else
            SetImagesInternal(fallbackInitialImages, true);
    }

    public static void RefreshInitialImages(GalleryImageLibrarySO library, IReadOnlyList<Sprite> fallbackInitialImages = null)
    {
        if (library != null)
        {
            activeLibrary = library;
            initialized = true;
            AddImagesInternal(library.InitialImages, true);
            return;
        }

        if (fallbackInitialImages != null)
        {
            initialized = true;
            AddImagesInternal(fallbackInitialImages, true);
        }
    }

    public static bool Contains(Sprite sprite)
    {
        return sprite != null && images.Contains(sprite);
    }

    public static bool Add(Sprite sprite)
    {
        if (sprite == null || images.Contains(sprite))
            return false;

        images.Add(sprite);
        Changed?.Invoke();
        return true;
    }

    public static void SetImages(IReadOnlyList<Sprite> sprites)
    {
        initialized = true;
        SetImagesInternal(sprites, true);
    }

    public static void AddInitialImages(IReadOnlyList<Sprite> sprites)
    {
        if (!initialized)
            EnsureInitialized(null, sprites);
    }

    private static void SetImagesInternal(IReadOnlyList<Sprite> sprites, bool notify)
    {
        bool changed = images.Count > 0;
        images.Clear();
        changed |= AddImages(sprites);

        if (changed && notify)
            Changed?.Invoke();
    }

    private static void AddImagesInternal(IReadOnlyList<Sprite> sprites, bool notify)
    {
        bool changed = AddImages(sprites);

        if (changed && notify)
            Changed?.Invoke();
    }

    private static bool AddImages(IReadOnlyList<Sprite> sprites)
    {
        bool changed = false;

        if (sprites != null)
        {
            for (int i = 0; i < sprites.Count; i++)
            {
                Sprite sprite = sprites[i];

                if (sprite == null || images.Contains(sprite))
                    continue;

                images.Add(sprite);
                changed = true;
            }
        }

        return changed;
    }
}
