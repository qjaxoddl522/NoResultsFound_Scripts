using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Sprites;

public sealed class EvidenceBoardPhotoSurface : MonoBehaviour
{
    private const string PaperObjectName = "PhotoPaper";
    private const string ImageObjectName = "PhotoImage";
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
    private static readonly int BlendId = Shader.PropertyToID("_Blend");
    private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
    private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
    private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");
    private static readonly int CullId = Shader.PropertyToID("_Cull");
    private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

    [SerializeField] private MeshFilter paperMeshFilter;
    [SerializeField] private MeshRenderer paperRenderer;
    [SerializeField] private MeshFilter imageMeshFilter;
    [SerializeField] private MeshRenderer imageRenderer;
    [SerializeField] private Material paperMaterial;
    [SerializeField] private Material imageMaterialTemplate;
    [SerializeField] private Color paperColor = new Color(0.92f, 0.9f, 0.84f, 1f);
    [SerializeField, Min(0f)] private float imageSurfaceOffset = 0.0006f;

    private Mesh paperMesh;
    private Mesh imageMesh;
    private Material runtimeImageMaterial;
    private Material runtimePaperMaterial;

    public Vector2 ApplyPhoto(Sprite sprite, Vector2 maxSize)
    {
        if (sprite == null)
        {
            Clear();
            return Vector2.zero;
        }

        EnsureSurfaces();
        if (paperMeshFilter == null || paperRenderer == null || imageMeshFilter == null || imageRenderer == null)
            return Vector2.zero;

        Vector2 fittedSize = CalculateFittedSize(sprite, maxSize);
        if (fittedSize.x <= 0f || fittedSize.y <= 0f)
        {
            Clear();
            return Vector2.zero;
        }

        BuildQuadMesh(EnsurePaperMesh(), fittedSize, new Vector4(0f, 0f, 1f, 1f), 0f, Vector3.forward);
        BuildPhotoImageMesh(EnsureImageMesh(), fittedSize, ResolveSpriteOuterUv(sprite), imageSurfaceOffset);
        paperMeshFilter.sharedMesh = paperMesh;
        imageMeshFilter.sharedMesh = imageMesh;

        ConfigurePaperRenderer();
        ConfigureImageRenderer(sprite);
        paperRenderer.enabled = true;
        imageRenderer.enabled = true;
        return fittedSize;
    }

    public void Clear()
    {
        if (paperRenderer != null)
            paperRenderer.enabled = false;

        if (imageRenderer != null)
            imageRenderer.enabled = false;

        if (runtimeImageMaterial != null)
        {
            SetMaterialTexture(runtimeImageMaterial, null);
        }
    }

    private void EnsureSurfaces()
    {
        EnsureSurfaceObject(PaperObjectName, ref paperMeshFilter, ref paperRenderer);
        EnsureSurfaceObject(ImageObjectName, ref imageMeshFilter, ref imageRenderer);
    }

    private void EnsureSurfaceObject(string objectName, ref MeshFilter meshFilter, ref MeshRenderer meshRenderer)
    {
        if (meshFilter != null && meshRenderer != null)
            return;

        Transform child = transform.Find(objectName);
        if (child == null)
        {
            GameObject childObject = new GameObject(objectName);
            childObject.layer = gameObject.layer;
            childObject.transform.SetParent(transform, false);
            childObject.transform.localPosition = Vector3.zero;
            childObject.transform.localRotation = Quaternion.identity;
            childObject.transform.localScale = Vector3.one;
            child = childObject.transform;
        }

        if (meshFilter == null)
            meshFilter = child.GetComponent<MeshFilter>();
        if (meshFilter == null)
            meshFilter = child.gameObject.AddComponent<MeshFilter>();

        if (meshRenderer == null)
            meshRenderer = child.GetComponent<MeshRenderer>();
        if (meshRenderer == null)
            meshRenderer = child.gameObject.AddComponent<MeshRenderer>();

        meshRenderer.enabled = false;
        meshRenderer.receiveShadows = true;
        meshRenderer.lightProbeUsage = LightProbeUsage.BlendProbes;
        meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
    }

    private void ConfigurePaperRenderer()
    {
        Material material = GetRuntimePaperMaterial();
        ConfigureLitMaterial(material, paperColor, transparent: false);
        paperRenderer.sharedMaterial = material;
        paperRenderer.shadowCastingMode = ShadowCastingMode.On;
        paperRenderer.receiveShadows = true;
    }

    private void ConfigureImageRenderer(Sprite sprite)
    {
        Material material = GetRuntimeImageMaterial();
        ConfigureLitMaterial(material, Color.white, transparent: true);
        SetMaterialTexture(material, sprite.texture);

        imageRenderer.sharedMaterial = material;
        imageRenderer.shadowCastingMode = ShadowCastingMode.Off;
        imageRenderer.receiveShadows = true;
    }

    private Material GetRuntimePaperMaterial()
    {
        if (runtimePaperMaterial != null)
            return runtimePaperMaterial;

        if (paperMaterial != null)
        {
            runtimePaperMaterial = new Material(paperMaterial)
            {
                name = "Evidence Board Photo Paper Runtime",
                hideFlags = HideFlags.HideAndDontSave
            };
            return runtimePaperMaterial;
        }

        Shader shader = ResolveLitShader();
        if (shader == null)
            return null;

        runtimePaperMaterial = new Material(shader)
        {
            name = "Evidence Board Photo Paper Runtime",
            hideFlags = HideFlags.HideAndDontSave
        };
        return runtimePaperMaterial;
    }

    private Material GetRuntimeImageMaterial()
    {
        if (runtimeImageMaterial != null)
            return runtimeImageMaterial;

        if (imageMaterialTemplate != null)
        {
            runtimeImageMaterial = new Material(imageMaterialTemplate)
            {
                name = "Evidence Board Photo Image Runtime",
                hideFlags = HideFlags.HideAndDontSave
            };
            return runtimeImageMaterial;
        }

        Shader shader = ResolveLitShader();
        if (shader == null)
            return null;

        runtimeImageMaterial = new Material(shader)
        {
            name = "Evidence Board Photo Image Runtime",
            hideFlags = HideFlags.HideAndDontSave
        };
        return runtimeImageMaterial;
    }

    private Mesh EnsurePaperMesh()
    {
        if (paperMesh != null)
            return paperMesh;

        paperMesh = new Mesh
        {
            name = "Evidence Board Photo Paper Mesh",
            hideFlags = HideFlags.HideAndDontSave
        };
        return paperMesh;
    }

    private Mesh EnsureImageMesh()
    {
        if (imageMesh != null)
            return imageMesh;

        imageMesh = new Mesh
        {
            name = "Evidence Board Photo Image Mesh",
            hideFlags = HideFlags.HideAndDontSave
        };
        return imageMesh;
    }

    private static Vector2 CalculateFittedSize(Sprite sprite, Vector2 maxSize)
    {
        Vector2 spriteSize = sprite.bounds.size;
        if (spriteSize.x <= 0f || spriteSize.y <= 0f || maxSize.x <= 0f || maxSize.y <= 0f)
            return Vector2.zero;

        float scale = Mathf.Min(maxSize.x / spriteSize.x, maxSize.y / spriteSize.y);
        return spriteSize * scale;
    }

    private static Vector4 ResolveSpriteOuterUv(Sprite sprite)
    {
        Vector4 outerUv = DataUtility.GetOuterUV(sprite);
        if (outerUv.z > outerUv.x && outerUv.w > outerUv.y)
            return outerUv;

        Texture texture = sprite.texture;
        Rect rect = sprite.textureRect;
        if (texture == null || texture.width <= 0 || texture.height <= 0)
            return new Vector4(0f, 0f, 1f, 1f);

        return new Vector4(
            rect.xMin / texture.width,
            rect.yMin / texture.height,
            rect.xMax / texture.width,
            rect.yMax / texture.height);
    }

    private static void BuildQuadMesh(Mesh mesh, Vector2 size, Vector4 uv, float z, Vector3 normal)
    {
        float halfWidth = size.x * 0.5f;
        float halfHeight = size.y * 0.5f;

        mesh.Clear();
        mesh.vertices = new[]
        {
            new Vector3(-halfWidth, -halfHeight, z),
            new Vector3(halfWidth, -halfHeight, z),
            new Vector3(-halfWidth, halfHeight, z),
            new Vector3(halfWidth, halfHeight, z)
        };
        mesh.uv = new[]
        {
            new Vector2(uv.x, uv.y),
            new Vector2(uv.z, uv.y),
            new Vector2(uv.x, uv.w),
            new Vector2(uv.z, uv.w)
        };
        mesh.triangles = new[] { 0, 1, 2, 2, 1, 3 };
        mesh.normals = new[] { normal, normal, normal, normal };
        mesh.tangents = new[]
        {
            new Vector4(1f, 0f, 0f, 1f),
            new Vector4(1f, 0f, 0f, 1f),
            new Vector4(1f, 0f, 0f, 1f),
            new Vector4(1f, 0f, 0f, 1f)
        };
        mesh.RecalculateBounds();
    }

    private static void BuildPhotoImageMesh(Mesh mesh, Vector2 size, Vector4 uv, float surfaceOffset)
    {
        float offset = Mathf.Max(0.00001f, Mathf.Abs(surfaceOffset));
        float halfWidth = size.x * 0.5f;
        float halfHeight = size.y * 0.5f;

        mesh.Clear();
        mesh.vertices = new[]
        {
            new Vector3(-halfWidth, -halfHeight, offset),
            new Vector3(halfWidth, -halfHeight, offset),
            new Vector3(-halfWidth, halfHeight, offset),
            new Vector3(halfWidth, halfHeight, offset),
            new Vector3(-halfWidth, -halfHeight, -offset),
            new Vector3(halfWidth, -halfHeight, -offset),
            new Vector3(-halfWidth, halfHeight, -offset),
            new Vector3(halfWidth, halfHeight, -offset)
        };
        mesh.uv = new[]
        {
            new Vector2(uv.x, uv.y),
            new Vector2(uv.z, uv.y),
            new Vector2(uv.x, uv.w),
            new Vector2(uv.z, uv.w),
            new Vector2(uv.x, uv.y),
            new Vector2(uv.z, uv.y),
            new Vector2(uv.x, uv.w),
            new Vector2(uv.z, uv.w)
        };
        mesh.triangles = new[]
        {
            0, 1, 2, 2, 1, 3,
            4, 6, 5, 6, 7, 5
        };
        mesh.normals = new[]
        {
            Vector3.forward,
            Vector3.forward,
            Vector3.forward,
            Vector3.forward,
            Vector3.back,
            Vector3.back,
            Vector3.back,
            Vector3.back
        };
        mesh.tangents = new[]
        {
            new Vector4(1f, 0f, 0f, 1f),
            new Vector4(1f, 0f, 0f, 1f),
            new Vector4(1f, 0f, 0f, 1f),
            new Vector4(1f, 0f, 0f, 1f),
            new Vector4(-1f, 0f, 0f, 1f),
            new Vector4(-1f, 0f, 0f, 1f),
            new Vector4(-1f, 0f, 0f, 1f),
            new Vector4(-1f, 0f, 0f, 1f)
        };
        mesh.RecalculateBounds();
    }

    private static Shader ResolveLitShader()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Standard");
        return shader;
    }

    private static void ConfigureLitMaterial(Material material, Color color, bool transparent)
    {
        if (material == null)
            return;

        SetMaterialColor(material, color);

        if (material.HasProperty(SmoothnessId))
            material.SetFloat(SmoothnessId, 0.25f);
        if (material.HasProperty(CullId))
            material.SetFloat(CullId, 0f);
        if (material.HasProperty(SurfaceId))
            material.SetFloat(SurfaceId, transparent ? 1f : 0f);
        if (material.HasProperty(BlendId))
            material.SetFloat(BlendId, 0f);
        if (material.HasProperty(SrcBlendId))
            material.SetFloat(SrcBlendId, transparent ? (float)BlendMode.SrcAlpha : (float)BlendMode.One);
        if (material.HasProperty(DstBlendId))
            material.SetFloat(DstBlendId, transparent ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.Zero);
        if (material.HasProperty(ZWriteId))
            material.SetFloat(ZWriteId, transparent ? 0f : 1f);

        if (transparent)
        {
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
        }
        else
        {
            material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = -1;
        }
    }

    private static void SetMaterialColor(Material material, Color color)
    {
        if (material.HasProperty(BaseColorId))
            material.SetColor(BaseColorId, color);
        if (material.HasProperty(ColorId))
            material.SetColor(ColorId, color);
    }

    private static void SetMaterialTexture(Material material, Texture texture)
    {
        if (material == null)
            return;

        if (material.HasProperty(BaseMapId))
            material.SetTexture(BaseMapId, texture);
        if (material.HasProperty(MainTexId))
            material.SetTexture(MainTexId, texture);

        material.mainTexture = texture;
    }

    private void OnDestroy()
    {
        DestroyRuntimeObject(runtimeImageMaterial);
        DestroyRuntimeObject(runtimePaperMaterial);
        DestroyRuntimeObject(paperMesh);
        DestroyRuntimeObject(imageMesh);
    }

    private static void DestroyRuntimeObject(Object target)
    {
        if (target == null)
            return;

        if (Application.isPlaying)
            Destroy(target);
        else
            DestroyImmediate(target);
    }
}
