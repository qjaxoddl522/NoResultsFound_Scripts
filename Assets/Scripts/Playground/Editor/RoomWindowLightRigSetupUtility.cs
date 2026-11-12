using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class RoomWindowLightRigSetupUtility
{
    private const string MenuPath = "Tools/Darkweb/Playground/Apply Window Light Rig To Selected";
    private const string WindowRootName = "WindowGlass";
    private const string MaterialFolderPath = "Assets/Materials/WindowLight";
    private const string SoftRectTexturePath = MaterialFolderPath + "/T_WindowLightSoftRect.png";
    private const string FrameBleedTexturePath = MaterialFolderPath + "/T_WindowLightFrameBleed.png";
    private const string ExteriorGlowMaterialPath = MaterialFolderPath + "/M_WindowExteriorGlow.mat";
    private const string FrameBleedMaterialPath = MaterialFolderPath + "/M_WindowFrameBleed.mat";
    private const string FloorPatchMaterialPath = MaterialFolderPath + "/M_WindowLightPatch.mat";
    private const string BeamMaterialPath = MaterialFolderPath + "/M_WindowBeamVolume.mat";

    private static readonly Vector3 WindowPlaneRotation = new Vector3(0f, -90f, 0f);
    private static readonly Vector3 FloorPlaneRotation = new Vector3(-90f, 0f, 0f);

    [MenuItem(MenuPath)]
    public static void ApplyToSelected()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid())
        {
            Debug.LogError("No active scene is available.");
            return;
        }

        Transform windowRoot = FindWindowRoot(Selection.activeGameObject, scene);
        if (windowRoot == null)
        {
            Debug.LogError($"Could not find a '{WindowRootName}' object in the selection or active scene.");
            return;
        }

        Material exteriorGlowMaterial = EnsureTransparentUnlitMaterial(
            ExteriorGlowMaterialPath,
            "M_WindowExteriorGlow",
            null,
            new Color(1f, 0.96f, 0.84f, 1f));
        Material frameBleedMaterial = EnsureTransparentUnlitMaterial(
            FrameBleedMaterialPath,
            "M_WindowFrameBleed",
            EnsureFrameBleedTexture(),
            new Color(1f, 0.96f, 0.84f, 0.55f));
        Material floorPatchMaterial = EnsureTransparentUnlitMaterial(
            FloorPatchMaterialPath,
            "M_WindowLightPatch",
            EnsureSoftRectTexture(),
            new Color(1f, 0.92f, 0.72f, 0.28f));
        Material beamMaterial = EnsureTransparentUnlitMaterial(
            BeamMaterialPath,
            "M_WindowBeamVolume",
            EnsureSoftRectTexture(),
            new Color(1f, 0.94f, 0.78f, 0.16f));

        Renderer exteriorGlow = EnsureQuadRenderer(
            windowRoot,
            "WindowExteriorGlow",
            new Vector3(0.025f, 0f, -0.203f),
            WindowPlaneRotation,
            new Vector3(0.92f, 0.58f, 1f),
            exteriorGlowMaterial);

        Renderer frameBleed = EnsureQuadRenderer(
            windowRoot,
            "WindowFrameBleed",
            new Vector3(0.02f, 0f, -0.203f),
            WindowPlaneRotation,
            new Vector3(1.08f, 0.74f, 1f),
            frameBleedMaterial);

        Renderer floorPatch = EnsureQuadRenderer(
            windowRoot,
            "FloorLightPatch",
            new Vector3(-0.78f, -1.02f, -0.203f),
            FloorPlaneRotation,
            new Vector3(1.18f, 0.72f, 1f),
            floorPatchMaterial);

        Renderer beamVolume = EnsureQuadRenderer(
            windowRoot,
            "WindowBeamVolume",
            new Vector3(-0.38f, -0.28f, -0.203f),
            new Vector3(-18f, -90f, 0f),
            new Vector3(1.08f, 0.92f, 1f),
            beamMaterial);

        Light spotLight = EnsureSpotLight(windowRoot);
        RoomDayTimeController timeController = FindSceneComponent<RoomDayTimeController>(scene);
        RoomWindowLightController controller = EnsureController(windowRoot, timeController, exteriorGlow, frameBleed, floorPatch, beamVolume, spotLight);

        EditorUtility.SetDirty(windowRoot.gameObject);
        EditorUtility.SetDirty(controller);
        EditorSceneManager.MarkSceneDirty(scene);

        Selection.activeGameObject = windowRoot.gameObject;
        EditorGUIUtility.PingObject(windowRoot.gameObject);
        Debug.Log("Applied window light rig to WindowGlass. Use the child transforms and RoomWindowLightController values for final visual tuning.", windowRoot.gameObject);
    }

    private static RoomWindowLightController EnsureController(
        Transform windowRoot,
        RoomDayTimeController timeController,
        Renderer exteriorGlow,
        Renderer frameBleed,
        Renderer floorPatch,
        Renderer beamVolume,
        Light spotLight)
    {
        RoomWindowLightController controller = windowRoot.GetComponent<RoomWindowLightController>();
        if (controller == null)
            controller = Undo.AddComponent<RoomWindowLightController>(windowRoot.gameObject);

        Undo.RecordObject(controller, "Configure Window Light Controller");
        controller.SetRigReferences(timeController, exteriorGlow, frameBleed, floorPatch, beamVolume, spotLight);
        return controller;
    }

    private static Renderer EnsureQuadRenderer(
        Transform parent,
        string childName,
        Vector3 localPosition,
        Vector3 localEulerAngles,
        Vector3 localScale,
        Material material)
    {
        Transform child = parent.Find(childName);
        GameObject childObject;
        if (child == null)
        {
            childObject = GameObject.CreatePrimitive(PrimitiveType.Quad);
            childObject.name = childName;
            Undo.RegisterCreatedObjectUndo(childObject, $"Create {childName}");
            Undo.SetTransformParent(childObject.transform, parent, $"Parent {childName}");

            Collider collider = childObject.GetComponent<Collider>();
            if (collider != null)
                Undo.DestroyObjectImmediate(collider);
        }
        else
        {
            childObject = child.gameObject;
        }

        childObject.layer = parent.gameObject.layer;
        Transform childTransform = childObject.transform;
        Undo.RecordObject(childTransform, $"Configure {childName} Transform");
        childTransform.localPosition = localPosition;
        childTransform.localRotation = Quaternion.Euler(localEulerAngles);
        childTransform.localScale = localScale;

        MeshFilter meshFilter = childObject.GetComponent<MeshFilter>();
        MeshRenderer meshRenderer = childObject.GetComponent<MeshRenderer>();
        if (meshFilter == null)
            meshFilter = Undo.AddComponent<MeshFilter>(childObject);
        if (meshRenderer == null)
            meshRenderer = Undo.AddComponent<MeshRenderer>(childObject);

        if (meshFilter.sharedMesh == null)
            meshFilter.sharedMesh = GetQuadMesh();

        Undo.RecordObject(meshRenderer, $"Configure {childName} Renderer");
        meshRenderer.sharedMaterial = material;
        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        meshRenderer.allowOcclusionWhenDynamic = false;
        EditorUtility.SetDirty(childObject);

        return meshRenderer;
    }

    private static Light EnsureSpotLight(Transform parent)
    {
        Transform child = parent.Find("WindowSpotLight");
        GameObject childObject;
        if (child == null)
        {
            childObject = new GameObject("WindowSpotLight");
            Undo.RegisterCreatedObjectUndo(childObject, "Create Window Spot Light");
            Undo.SetTransformParent(childObject.transform, parent, "Parent Window Spot Light");
        }
        else
        {
            childObject = child.gameObject;
        }

        childObject.layer = parent.gameObject.layer;
        Transform childTransform = childObject.transform;
        Undo.RecordObject(childTransform, "Configure Window Spot Light Transform");
        childTransform.localPosition = new Vector3(-0.08f, 0f, -0.203f);
        childTransform.localRotation = Quaternion.Euler(0f, -90f, 0f);
        childTransform.localScale = Vector3.one;

        Light spotLight = childObject.GetComponent<Light>();
        if (spotLight == null)
            spotLight = Undo.AddComponent<Light>(childObject);

        Undo.RecordObject(spotLight, "Configure Window Spot Light");
        spotLight.type = LightType.Spot;
        spotLight.color = new Color(1f, 0.96f, 0.84f, 1f);
        spotLight.intensity = 0f;
        spotLight.range = 4f;
        spotLight.spotAngle = 58f;
        spotLight.innerSpotAngle = 34f;
        spotLight.shadows = LightShadows.None;
        spotLight.renderMode = LightRenderMode.Auto;
        EditorUtility.SetDirty(childObject);

        return spotLight;
    }

    private static Material EnsureTransparentUnlitMaterial(string assetPath, string materialName, Texture2D texture, Color baseColor)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
            shader = Shader.Find("Unlit/Transparent");

        if (material == null)
        {
            material = new Material(shader);
            material.name = materialName;
            AssetDatabase.CreateAsset(material, assetPath);
        }
        else if (shader != null && material.shader != shader)
        {
            material.shader = shader;
        }

        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = (int)RenderQueue.Transparent;
        SetFloatIfPresent(material, "_Surface", 1f);
        SetFloatIfPresent(material, "_Blend", 0f);
        SetFloatIfPresent(material, "_SrcBlend", (float)BlendMode.SrcAlpha);
        SetFloatIfPresent(material, "_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        SetFloatIfPresent(material, "_ZWrite", 0f);
        SetFloatIfPresent(material, "_Cull", (float)CullMode.Off);
        SetColorIfPresent(material, "_BaseColor", baseColor);
        SetColorIfPresent(material, "_Color", baseColor);
        SetTextureIfPresent(material, "_BaseMap", texture);
        SetTextureIfPresent(material, "_MainTex", texture);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.DisableKeyword("_ALPHATEST_ON");
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Texture2D EnsureSoftRectTexture()
    {
        EnsureMaterialFolder();

        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(SoftRectTexturePath);
        if (existing != null)
            return existing;

        const int size = 128;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = Mathf.Abs(((x + 0.5f) / size) * 2f - 1f);
                float v = Mathf.Abs(((y + 0.5f) / size) * 2f - 1f);
                float edge = Mathf.Max(u, v);
                float alpha = 1f - Mathf.SmoothStep(0.68f, 1f, edge);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        return SaveTextureAsset(texture, SoftRectTexturePath);
    }

    private static Texture2D EnsureFrameBleedTexture()
    {
        EnsureMaterialFolder();

        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(FrameBleedTexturePath);
        if (existing != null)
            return existing;

        const int size = 128;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = Mathf.Abs(((x + 0.5f) / size) * 2f - 1f);
                float v = Mathf.Abs(((y + 0.5f) / size) * 2f - 1f);
                float edge = Mathf.Max(u, v);
                float innerFade = Mathf.SmoothStep(0.42f, 0.72f, edge);
                float outerFade = 1f - Mathf.SmoothStep(0.86f, 1f, edge);
                float alpha = innerFade * outerFade;
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        return SaveTextureAsset(texture, FrameBleedTexturePath);
    }

    private static Texture2D SaveTextureAsset(Texture2D texture, string assetPath)
    {
        texture.Apply(false, false);
        File.WriteAllBytes(assetPath, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(assetPath);

        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Default;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
    }

    private static void EnsureMaterialFolder()
    {
        if (AssetDatabase.IsValidFolder(MaterialFolderPath))
            return;

        if (!AssetDatabase.IsValidFolder("Assets/Materials"))
            AssetDatabase.CreateFolder("Assets", "Materials");

        AssetDatabase.CreateFolder("Assets/Materials", "WindowLight");
    }

    private static Transform FindWindowRoot(GameObject selectedObject, Scene scene)
    {
        if (selectedObject != null)
        {
            Transform current = selectedObject.transform;
            while (current != null)
            {
                if (current.name == WindowRootName)
                    return current;

                current = current.parent;
            }

            Transform child = FindChildByName(selectedObject.transform, WindowRootName);
            if (child != null)
                return child;
        }

        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            Transform match = FindChildByName(roots[i].transform, WindowRootName);
            if (match != null)
                return match;
        }

        return null;
    }

    private static Transform FindChildByName(Transform root, string childName)
    {
        if (root == null)
            return null;

        Transform[] children = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i] != null && children[i].name == childName)
                return children[i];
        }

        return null;
    }

    private static T FindSceneComponent<T>(Scene scene) where T : Component
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            T component = roots[i].GetComponentInChildren<T>(true);
            if (component != null)
                return component;
        }

        return null;
    }

    private static Mesh GetQuadMesh()
    {
        GameObject temporaryQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Mesh mesh = temporaryQuad.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(temporaryQuad);
        return mesh;
    }

    private static void SetFloatIfPresent(Material material, string propertyName, float value)
    {
        if (material.HasProperty(propertyName))
            material.SetFloat(propertyName, value);
    }

    private static void SetColorIfPresent(Material material, string propertyName, Color value)
    {
        if (material.HasProperty(propertyName))
            material.SetColor(propertyName, value);
    }

    private static void SetTextureIfPresent(Material material, string propertyName, Texture texture)
    {
        if (material.HasProperty(propertyName))
            material.SetTexture(propertyName, texture);
    }
}
