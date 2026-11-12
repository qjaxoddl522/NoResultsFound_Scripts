using System.Collections.Generic;
using System.IO;
using Riten.Native.Cursors;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(OSCursorController))]
public sealed class OSCursorControllerEditor : Editor
{
    private const float MaxPreviewSize = 180f;
    private const float MinPreviewSize = 72f;
    private const string GeneratedRoot = "Assets/Sprites/Cursor/Generated";

    private SerializedProperty targetCanvas;
    private SerializedProperty cursorRoot;
    private SerializedProperty cursorImage;
    private SerializedProperty showOnEnable;
    private SerializedProperty pixelSnap;
    private SerializedProperty clampToCanvas;
    private SerializedProperty hideSystemCursorWhileShown;
    private SerializedProperty cursorSize;

    private SerializedProperty arrowSprite;
    private SerializedProperty handSprite;
    private SerializedProperty textSprite;
    private SerializedProperty busySprite;
    private SerializedProperty busyAnimationSprites;
    private SerializedProperty resizeHorizontalSprite;
    private SerializedProperty resizeVerticalSprite;
    private SerializedProperty resizeDiagonalNWSESprite;
    private SerializedProperty resizeDiagonalNESWSprite;

    private SerializedProperty arrowHotspot;
    private SerializedProperty handHotspot;
    private SerializedProperty textHotspot;
    private SerializedProperty busyHotspot;
    private SerializedProperty resizeHorizontalHotspot;
    private SerializedProperty resizeVerticalHotspot;
    private SerializedProperty resizeDiagonalNWSEHotspot;
    private SerializedProperty resizeDiagonalNESWHotspot;
    private SerializedProperty busyAnimationFps;
    private CursorPack nativeCursorPack;
    private readonly List<string> nativeCursorMessages = new List<string>();

    private void OnEnable()
    {
        targetCanvas = serializedObject.FindProperty("targetCanvas");
        cursorRoot = serializedObject.FindProperty("cursorRoot");
        cursorImage = serializedObject.FindProperty("cursorImage");
        showOnEnable = serializedObject.FindProperty("showOnEnable");
        pixelSnap = serializedObject.FindProperty("pixelSnap");
        clampToCanvas = serializedObject.FindProperty("clampToCanvas");
        hideSystemCursorWhileShown = serializedObject.FindProperty("hideSystemCursorWhileShown");
        cursorSize = serializedObject.FindProperty("cursorSize");

        arrowSprite = serializedObject.FindProperty("arrowSprite");
        handSprite = serializedObject.FindProperty("handSprite");
        textSprite = serializedObject.FindProperty("textSprite");
        busySprite = serializedObject.FindProperty("busySprite");
        busyAnimationSprites = serializedObject.FindProperty("busyAnimationSprites");
        resizeHorizontalSprite = serializedObject.FindProperty("resizeHorizontalSprite");
        resizeVerticalSprite = serializedObject.FindProperty("resizeVerticalSprite");
        resizeDiagonalNWSESprite = serializedObject.FindProperty("resizeDiagonalNWSESprite");
        resizeDiagonalNESWSprite = serializedObject.FindProperty("resizeDiagonalNESWSprite");

        arrowHotspot = serializedObject.FindProperty("arrowHotspot");
        handHotspot = serializedObject.FindProperty("handHotspot");
        textHotspot = serializedObject.FindProperty("textHotspot");
        busyHotspot = serializedObject.FindProperty("busyHotspot");
        resizeHorizontalHotspot = serializedObject.FindProperty("resizeHorizontalHotspot");
        resizeVerticalHotspot = serializedObject.FindProperty("resizeVerticalHotspot");
        resizeDiagonalNWSEHotspot = serializedObject.FindProperty("resizeDiagonalNWSEHotspot");
        resizeDiagonalNESWHotspot = serializedObject.FindProperty("resizeDiagonalNESWHotspot");
        busyAnimationFps = serializedObject.FindProperty("busyAnimationFps");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.LabelField("References", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(targetCanvas);
        EditorGUILayout.PropertyField(cursorRoot);
        EditorGUILayout.PropertyField(cursorImage);

        EditorGUILayout.Space(8f);
        DrawNativeCursorPackSection();

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Sprites & Hotspots", EditorStyles.boldLabel);
        DrawCursorEditor("Arrow", arrowSprite, arrowHotspot);
        DrawCursorEditor("Hand", handSprite, handHotspot);
        DrawCursorEditor("Text", textSprite, textHotspot);
        DrawCursorEditor("Busy", busySprite, busyHotspot);
        EditorGUILayout.PropertyField(busyAnimationSprites, new GUIContent("Busy Animation Sprites"), true);
        DrawCursorEditor("Resize Horizontal", resizeHorizontalSprite, resizeHorizontalHotspot);
        DrawCursorEditor("Resize Vertical", resizeVerticalSprite, resizeVerticalHotspot);
        DrawCursorEditor("Resize Diagonal NWSE", resizeDiagonalNWSESprite, resizeDiagonalNWSEHotspot);
        DrawCursorEditor("Resize Diagonal NESW", resizeDiagonalNESWSprite, resizeDiagonalNESWHotspot);

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Behavior", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(showOnEnable);
        EditorGUILayout.PropertyField(pixelSnap);
        EditorGUILayout.PropertyField(clampToCanvas);
        EditorGUILayout.PropertyField(hideSystemCursorWhileShown);
        EditorGUILayout.PropertyField(cursorSize);
        EditorGUILayout.PropertyField(busyAnimationFps);

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawNativeCursorPackSection()
    {
        EditorGUILayout.LabelField("Native Cursor Pack", EditorStyles.boldLabel);
        nativeCursorPack = (CursorPack)EditorGUILayout.ObjectField(
            "Cursor Pack",
            nativeCursorPack,
            typeof(CursorPack),
            false);

        using (new EditorGUI.DisabledScope(nativeCursorPack == null))
        {
            if (GUILayout.Button("Apply To OS Cursor"))
            {
                ApplyNativeCursorPack(nativeCursorPack);
            }
        }

        foreach (string message in nativeCursorMessages)
        {
            EditorGUILayout.HelpBox(message, MessageType.Warning);
        }
    }

    private void ApplyNativeCursorPack(CursorPack cursorPack)
    {
        nativeCursorMessages.Clear();
        if (cursorPack == null)
            return;

        Undo.RecordObject(serializedObject.targetObject, "Apply Native Cursor Pack");
        serializedObject.Update();

        string generatedFolder = $"{GeneratedRoot}/{SanitizeFolderName(cursorPack.name)}";
        EnsureAssetFolder(generatedFolder);

        CursorMapping[] mappings =
        {
            new CursorMapping("Arrow", "Arrow.png", NTCursors.Arrow, arrowSprite, arrowHotspot),
            new CursorMapping("Hand", "Hand.png", NTCursors.Link, handSprite, handHotspot),
            new CursorMapping("Text", "Text.png", NTCursors.IBeam, textSprite, textHotspot),
            new CursorMapping("Busy", "Busy.png", NTCursors.Busy, busySprite, busyHotspot, busyAnimationSprites, busyAnimationFps),
            new CursorMapping("Resize Horizontal", "ResizeHorizontal.png", NTCursors.ResizeHorizontal, resizeHorizontalSprite, resizeHorizontalHotspot),
            new CursorMapping("Resize Vertical", "ResizeVertical.png", NTCursors.ResizeVertical, resizeVerticalSprite, resizeVerticalHotspot),
            new CursorMapping("Resize Diagonal NWSE", "ResizeDiagonalNWSE.png", NTCursors.ResizeDiagonalLeft, resizeDiagonalNWSESprite, resizeDiagonalNWSEHotspot),
            new CursorMapping("Resize Diagonal NESW", "ResizeDiagonalNESW.png", NTCursors.ResizeDiagonalRight, resizeDiagonalNESWSprite, resizeDiagonalNESWHotspot)
        };

        int appliedCount = 0;
        foreach (CursorMapping mapping in mappings)
        {
            if (ApplyNativeCursorMapping(cursorPack, generatedFolder, mapping))
                appliedCount++;
        }

        serializedObject.ApplyModifiedProperties();
        foreach (UnityEngine.Object targetObject in targets)
        {
            EditorUtility.SetDirty(targetObject);
            PrefabUtility.RecordPrefabInstancePropertyModifications(targetObject);
        }

        AssetDatabase.SaveAssets();

        string message = $"Applied {appliedCount}/{mappings.Length} cursors from {cursorPack.name}.";
        if (nativeCursorMessages.Count > 0)
            message += " Some cursor slots were preserved.";

        Debug.Log(message, serializedObject.targetObject);
    }

    private bool ApplyNativeCursorMapping(CursorPack cursorPack, string generatedFolder, CursorMapping mapping)
    {
        VirtualCursorBase nativeCursor = cursorPack.GetCursor(mapping.NativeCursor);
        if (!TryResolveCursorFrame(nativeCursor, mapping.Label, out VirtualCursor resolvedCursor))
            return false;

        Texture2D sourceTexture = resolvedCursor.texture;
        if (sourceTexture == null)
        {
            nativeCursorMessages.Add($"{mapping.Label} skipped: Native cursor texture is missing.");
            return false;
        }

        byte[] pngBytes = EncodeTextureToPng(sourceTexture);
        if (pngBytes == null || pngBytes.Length == 0)
        {
            nativeCursorMessages.Add($"{mapping.Label} skipped: Could not encode texture to PNG.");
            return false;
        }

        string assetPath = $"{generatedFolder}/{mapping.FileName}";
        File.WriteAllBytes(ToFullPath(assetPath), pngBytes);
        ImportCursorSprite(assetPath);

        Sprite generatedSprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        if (generatedSprite == null)
        {
            nativeCursorMessages.Add($"{mapping.Label} skipped: Generated PNG did not import as a Sprite.");
            return false;
        }

        mapping.SpriteProperty.objectReferenceValue = generatedSprite;
        mapping.HotspotProperty.vector2Value = ConvertHotspot(resolvedCursor.hotspot, sourceTexture.width, sourceTexture.height);

        if (mapping.AnimationSpritesProperty != null)
            ApplyAnimationFrames(nativeCursor, generatedFolder, mapping);

        return true;
    }

    private void ApplyAnimationFrames(VirtualCursorBase nativeCursor, string generatedFolder, CursorMapping mapping)
    {
        if (mapping.AnimationSpritesProperty == null)
            return;

        if (nativeCursor == null || !nativeCursor.isAnimated || nativeCursor.frames == null || nativeCursor.frames.Length == 0)
        {
            mapping.AnimationSpritesProperty.arraySize = 0;
            return;
        }

        string frameName = Path.GetFileNameWithoutExtension(mapping.FileName);
        string framesFolder = $"{generatedFolder}/{frameName}Frames";
        EnsureAssetFolder(framesFolder);

        List<Sprite> generatedFrames = new List<Sprite>();
        VirtualCursor[] frames = nativeCursor.frames;
        for (int i = 0; i < frames.Length; i++)
        {
            VirtualCursor frame = frames[i];
            if (frame == null || frame.texture == null)
                continue;

            byte[] pngBytes = EncodeTextureToPng(frame.texture);
            if (pngBytes == null || pngBytes.Length == 0)
                continue;

            string assetPath = $"{framesFolder}/{frameName}_{i:00}.png";
            File.WriteAllBytes(ToFullPath(assetPath), pngBytes);
            ImportCursorSprite(assetPath);

            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sprite != null)
                generatedFrames.Add(sprite);
        }

        mapping.AnimationSpritesProperty.arraySize = generatedFrames.Count;
        for (int i = 0; i < generatedFrames.Count; i++)
        {
            SerializedProperty element = mapping.AnimationSpritesProperty.GetArrayElementAtIndex(i);
            element.objectReferenceValue = generatedFrames[i];
        }

        if (mapping.AnimationFpsProperty != null && nativeCursor.framesPerSecond > 0)
            mapping.AnimationFpsProperty.floatValue = nativeCursor.framesPerSecond;
    }

    private bool TryResolveCursorFrame(VirtualCursorBase nativeCursor, string label, out VirtualCursor resolvedCursor)
    {
        resolvedCursor = null;
        if (nativeCursor == null)
        {
            nativeCursorMessages.Add($"{label} skipped: CursorPack does not contain this NativeCursor entry.");
            return false;
        }

        if (nativeCursor is VirtualCursor staticCursor)
        {
            resolvedCursor = staticCursor;
            return true;
        }

        if (nativeCursor.isAnimated)
        {
            VirtualCursor[] frames = nativeCursor.frames;
            if (frames != null && frames.Length > 0 && frames[0] != null)
            {
                resolvedCursor = frames[0];
                return true;
            }

            nativeCursorMessages.Add($"{label} skipped: Animated cursor has no first frame.");
            return false;
        }

        nativeCursorMessages.Add($"{label} skipped: Unsupported NativeCursor asset type.");
        return false;
    }

    private static byte[] EncodeTextureToPng(Texture2D sourceTexture)
    {
        try
        {
            return sourceTexture.EncodeToPNG();
        }
        catch (UnityException)
        {
            Texture2D readableCopy = CreateReadableCopy(sourceTexture);
            try
            {
                return readableCopy.EncodeToPNG();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(readableCopy);
            }
        }
    }

    private static Texture2D CreateReadableCopy(Texture2D sourceTexture)
    {
        RenderTexture previousActive = RenderTexture.active;
        RenderTexture renderTexture = RenderTexture.GetTemporary(
            sourceTexture.width,
            sourceTexture.height,
            0,
            RenderTextureFormat.ARGB32,
            RenderTextureReadWrite.Default);

        try
        {
            Graphics.Blit(sourceTexture, renderTexture);
            RenderTexture.active = renderTexture;
            Texture2D copy = new Texture2D(sourceTexture.width, sourceTexture.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0f, 0f, sourceTexture.width, sourceTexture.height), 0, 0);
            copy.Apply();
            return copy;
        }
        finally
        {
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(renderTexture);
        }
    }

    private static Vector2 ConvertHotspot(Vector2 uvHotspot, int width, int height)
    {
        float pixelX = Mathf.Clamp(Mathf.Round(uvHotspot.x * width), 0f, width);
        float pixelY = Mathf.Clamp(Mathf.Round(uvHotspot.y * height), 0f, height);
        return new Vector2(pixelX, pixelY);
    }

    private static void ImportCursorSprite(string assetPath)
    {
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null)
            return;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.isReadable = true;
        importer.mipmapEnabled = false;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.alphaIsTransparency = true;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.SaveAndReimport();
    }

    private static void EnsureAssetFolder(string assetFolder)
    {
        Directory.CreateDirectory(ToFullPath(assetFolder));
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
    }

    private static string ToFullPath(string assetPath)
    {
        string relativePath = assetPath.Replace('/', Path.DirectorySeparatorChar);
        return Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), relativePath));
    }

    private static string SanitizeFolderName(string folderName)
    {
        if (string.IsNullOrWhiteSpace(folderName))
            return "CursorPack";

        string sanitized = folderName;
        foreach (char invalidChar in Path.GetInvalidFileNameChars())
            sanitized = sanitized.Replace(invalidChar, '_');

        return sanitized.Trim();
    }

    private void DrawCursorEditor(string label, SerializedProperty spriteProperty, SerializedProperty hotspotProperty)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.PropertyField(spriteProperty, new GUIContent($"{label} Sprite"));

        Sprite sprite = spriteProperty.objectReferenceValue as Sprite;
        if (sprite != null)
        {
            DrawHotspotPreview(sprite, hotspotProperty);
        }
        else
        {
            EditorGUILayout.HelpBox("Assign a sprite to edit its hotspot directly in the preview.", MessageType.Info);
        }

        EditorGUILayout.PropertyField(hotspotProperty, new GUIContent($"{label} Hotspot"));
        EditorGUILayout.EndVertical();
    }

    private void DrawHotspotPreview(Sprite sprite, SerializedProperty hotspotProperty)
    {
        Rect spriteRect = sprite.rect;
        if (sprite.texture == null || spriteRect.width <= 0f || spriteRect.height <= 0f)
            return;

        float availableWidth = Mathf.Max(MinPreviewSize, EditorGUIUtility.currentViewWidth - 54f);
        float previewWidth = Mathf.Min(MaxPreviewSize, availableWidth);
        float previewHeight = previewWidth * (spriteRect.height / spriteRect.width);
        if (previewHeight > MaxPreviewSize)
        {
            previewHeight = MaxPreviewSize;
            previewWidth = previewHeight * (spriteRect.width / spriteRect.height);
        }

        Rect outerRect = GUILayoutUtility.GetRect(previewWidth, previewHeight, GUILayout.ExpandWidth(false));
        Rect previewRect = new Rect(
            outerRect.x + Mathf.Max(0f, (outerRect.width - previewWidth) * 0.5f),
            outerRect.y,
            previewWidth,
            previewHeight);

        DrawCheckerboard(previewRect);
        DrawSprite(sprite, previewRect);
        HandleHotspotInput(spriteRect, previewRect, hotspotProperty);
        DrawHotspotMarker(spriteRect, previewRect, hotspotProperty.vector2Value);
    }

    private static void DrawSprite(Sprite sprite, Rect previewRect)
    {
        Texture2D texture = sprite.texture;
        Rect textureRect = GetSafeTextureRect(sprite);
        Rect texCoords = new Rect(
            textureRect.x / texture.width,
            textureRect.y / texture.height,
            textureRect.width / texture.width,
            textureRect.height / texture.height);

        GUI.DrawTextureWithTexCoords(previewRect, texture, texCoords, true);
    }

    private static Rect GetSafeTextureRect(Sprite sprite)
    {
        try
        {
            return sprite.textureRect;
        }
        catch (UnityException)
        {
            return sprite.rect;
        }
    }

    private void HandleHotspotInput(Rect spriteRect, Rect previewRect, SerializedProperty hotspotProperty)
    {
        int controlId = GUIUtility.GetControlID(FocusType.Passive);
        Event currentEvent = Event.current;

        bool wantsMouse =
            currentEvent.button == 0
            && (currentEvent.type == EventType.MouseDown || currentEvent.type == EventType.MouseDrag)
            && previewRect.Contains(currentEvent.mousePosition);

        if (wantsMouse)
        {
            GUIUtility.hotControl = controlId;
            SetHotspotFromMouse(spriteRect, previewRect, hotspotProperty, currentEvent.mousePosition);
            currentEvent.Use();
            Repaint();
        }
        else if (currentEvent.type == EventType.MouseUp && GUIUtility.hotControl == controlId)
        {
            GUIUtility.hotControl = 0;
            currentEvent.Use();
        }
    }

    private void SetHotspotFromMouse(Rect spriteRect, Rect previewRect, SerializedProperty hotspotProperty, Vector2 mousePosition)
    {
        float normalizedX = Mathf.InverseLerp(previewRect.xMin, previewRect.xMax, mousePosition.x);
        float normalizedY = Mathf.InverseLerp(previewRect.yMin, previewRect.yMax, mousePosition.y);

        Vector2 hotspot = new Vector2(
            Mathf.Round(Mathf.Clamp01(normalizedX) * spriteRect.width),
            Mathf.Round(Mathf.Clamp01(normalizedY) * spriteRect.height));

        hotspotProperty.vector2Value = hotspot;
        serializedObject.ApplyModifiedProperties();
    }

    private static void DrawHotspotMarker(Rect spriteRect, Rect previewRect, Vector2 hotspot)
    {
        float markerX = previewRect.xMin + Mathf.Clamp01(hotspot.x / spriteRect.width) * previewRect.width;
        float markerY = previewRect.yMin + Mathf.Clamp01(hotspot.y / spriteRect.height) * previewRect.height;
        Vector3 marker = new Vector3(markerX, markerY, 0f);

        Handles.BeginGUI();
        Color previousColor = Handles.color;
        Handles.color = Color.black;
        Handles.DrawLine(marker + Vector3.left * 7f + Vector3.down, marker + Vector3.right * 7f + Vector3.down);
        Handles.DrawLine(marker + Vector3.up * 7f + Vector3.left, marker + Vector3.down * 7f + Vector3.left);
        Handles.color = Color.white;
        Handles.DrawLine(marker + Vector3.left * 7f, marker + Vector3.right * 7f);
        Handles.DrawLine(marker + Vector3.up * 7f, marker + Vector3.down * 7f);
        Handles.color = previousColor;
        Handles.EndGUI();

        Rect labelRect = new Rect(previewRect.xMin, previewRect.yMax + 2f, previewRect.width, EditorGUIUtility.singleLineHeight);
        EditorGUI.LabelField(labelRect, $"Hotspot: {hotspot.x:0}, {hotspot.y:0}", EditorStyles.miniLabel);
        GUILayout.Space(EditorGUIUtility.singleLineHeight + 2f);
    }

    private static void DrawCheckerboard(Rect rect)
    {
        EditorGUI.DrawRect(rect, new Color(0.22f, 0.22f, 0.22f));

        const float cellSize = 8f;
        Color light = new Color(0.36f, 0.36f, 0.36f);
        for (float y = rect.yMin; y < rect.yMax; y += cellSize)
        {
            for (float x = rect.xMin; x < rect.xMax; x += cellSize)
            {
                int ix = Mathf.FloorToInt((x - rect.xMin) / cellSize);
                int iy = Mathf.FloorToInt((y - rect.yMin) / cellSize);
                if ((ix + iy) % 2 == 0)
                {
                    Rect cellRect = new Rect(x, y, Mathf.Min(cellSize, rect.xMax - x), Mathf.Min(cellSize, rect.yMax - y));
                    EditorGUI.DrawRect(cellRect, light);
                }
            }
        }
    }

    private readonly struct CursorMapping
    {
        public CursorMapping(
            string label,
            string fileName,
            NTCursors nativeCursor,
            SerializedProperty spriteProperty,
            SerializedProperty hotspotProperty,
            SerializedProperty animationSpritesProperty = null,
            SerializedProperty animationFpsProperty = null)
        {
            Label = label;
            FileName = fileName;
            NativeCursor = nativeCursor;
            SpriteProperty = spriteProperty;
            HotspotProperty = hotspotProperty;
            AnimationSpritesProperty = animationSpritesProperty;
            AnimationFpsProperty = animationFpsProperty;
        }

        public readonly string Label;
        public readonly string FileName;
        public readonly NTCursors NativeCursor;
        public readonly SerializedProperty SpriteProperty;
        public readonly SerializedProperty HotspotProperty;
        public readonly SerializedProperty AnimationSpritesProperty;
        public readonly SerializedProperty AnimationFpsProperty;
    }
}
