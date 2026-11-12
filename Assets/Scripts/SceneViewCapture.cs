#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class SceneViewCapture
{
    [MenuItem("Tools/Capture/Active Scene View PNG")]
    private static void CaptureActiveSceneView()
    {
        SceneView sceneView = SceneView.lastActiveSceneView;
        if (sceneView == null || sceneView.camera == null)
        {
            Debug.LogWarning("Active Scene View camera not found.");
            return;
        }

        int width = 4096;
        int height = 4096;

        Camera camera = sceneView.camera;
        RenderTexture previousTarget = camera.targetTexture;
        RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        Texture2D image = new Texture2D(width, height, TextureFormat.RGBA32, false);

        try
        {
            camera.targetTexture = rt;
            camera.Render();

            RenderTexture.active = rt;
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();

            string folder = "Captures";
            Directory.CreateDirectory(folder);

            string fileName = $"SceneView_{DateTime.Now:yyyyMMdd_HHmmss}.png";
            string path = Path.Combine(folder, fileName);

            File.WriteAllBytes(path, image.EncodeToPNG());
            Debug.Log($"Scene View captured: {path}");
        }
        finally
        {
            camera.targetTexture = previousTarget;
            RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(image);
        }
    }
}
#endif