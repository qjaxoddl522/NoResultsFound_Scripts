using System;
using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways]
public sealed class EvidenceBoardStringNetwork : MonoBehaviour
{
    private const string ManagedLineNamePrefix = "EvidenceStringLine_";
    private const string ManagedShadowNamePrefix = "EvidenceStringShadow_";
    private const string StringShaderName = "Darkweb/Evidence Board String";
    private const int MainLineSortingOrder = 20;
    private const int ContactShadowSortingOrder = 10;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
    private static readonly int BlendId = Shader.PropertyToID("_Blend");
    private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
    private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
    private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");
    private static Material fallbackLineMaterial;
    private static Material fallbackShadowMaterial;
    private static MaterialPropertyBlock propertyBlock;

    [Serializable]
    private sealed class PinStringConnection
    {
        [SerializeField] private EvidenceBoardPhotoSlot fromSlot;
        [SerializeField] private EvidenceBoardPhotoSlot toSlot;
        [SerializeField] private bool visible = true;
        [SerializeField] private bool useCustomColor;
        [SerializeField] private Color color = new Color(0.78f, 0.02f, 0.08f, 1f);
        [SerializeField] private bool useCustomWidth;
        [SerializeField, Min(0.0001f)] private float width = 0.006f;
        [SerializeField] private bool useCustomSag;
        [SerializeField, Min(0f)] private float sagAmount = 0.025f;

        public EvidenceBoardPhotoSlot FromSlot => fromSlot;
        public EvidenceBoardPhotoSlot ToSlot => toSlot;
        public bool Visible => visible;
        public Color ResolveColor(Color fallback) => useCustomColor ? color : fallback;
        public float ResolveWidth(float fallback) => useCustomWidth ? Mathf.Max(0.0001f, width) : fallback;
        public float ResolveSag(float fallback) => useCustomSag ? Mathf.Max(0f, sagAmount) : fallback;
    }

    [SerializeField] private Transform linesRoot;
    [SerializeField] private Transform surfaceNormalRoot;
    [SerializeField] private Material lineMaterial;
    [SerializeField] private Color defaultColor = new Color(0.78f, 0.02f, 0.08f, 1f);
    [SerializeField, Min(0.0001f)] private float defaultWidth = 0.006f;
    [SerializeField] private float surfaceOffset = 0.006f;
    [SerializeField] private bool writeLineDepth;
    [SerializeField, Min(0f)] private float defaultSagAmount = 0.025f;
    [SerializeField, Min(0.0001f)] private float sagReferenceLength = 0.75f;
    [SerializeField, Min(1)] private int curveSegments = 12;
    [SerializeField, Range(0f, 1f)] private float verticalSagFalloffStart = 0.25f;
    [SerializeField, Range(0f, 1f)] private float verticalSagFalloffEnd = 0.9f;
    [SerializeField] private ShadowCastingMode shadowCastingMode = ShadowCastingMode.On;
    [SerializeField] private bool receiveShadows = true;
    [SerializeField] private bool drawContactShadow = true;
    [SerializeField] private Color contactShadowColor = new Color(0f, 0f, 0f, 0.45f);
    [SerializeField, Min(0f)] private float contactShadowWidthMultiplier = 1.6f;
    [SerializeField] private Vector3 contactShadowLocalOffset = new Vector3(0.01f, -0.01f, -0.002f);
    [SerializeField] private PinStringConnection[] connections = new PinStringConnection[0];

    private Material depthIgnoredLineMaterial;
    private Material depthIgnoredLineMaterialSource;

    private void OnEnable()
    {
        RefreshLines();
    }

    private void OnDisable()
    {
        SetManagedLinesEnabled(false);
    }

    private void OnDestroy()
    {
        DestroyDepthIgnoredLineMaterial();
    }

    private void OnValidate()
    {
        defaultWidth = Mathf.Max(0.0001f, defaultWidth);
        defaultSagAmount = Mathf.Max(0f, defaultSagAmount);
        sagReferenceLength = Mathf.Max(0.0001f, sagReferenceLength);
        curveSegments = Mathf.Max(1, curveSegments);
        verticalSagFalloffStart = Mathf.Clamp01(verticalSagFalloffStart);
        verticalSagFalloffEnd = Mathf.Clamp01(verticalSagFalloffEnd);
        if (verticalSagFalloffEnd < verticalSagFalloffStart)
            verticalSagFalloffEnd = verticalSagFalloffStart;

        if (isActiveAndEnabled)
            RefreshLines();
    }

    private void LateUpdate()
    {
        RefreshLines();
    }

    private void RefreshLines()
    {
        Transform root = linesRoot != null ? linesRoot : transform;
        int count = connections != null ? connections.Length : 0;

        for (int i = 0; i < count; i++)
        {
            LineRenderer line = GetOrCreateLine(root, i);
            PinStringConnection connection = connections[i];
            if (!TryResolveConnection(connection, out Vector3 from, out Vector3 to))
            {
                line.enabled = false;
                DisableLine(root, ManagedShadowNamePrefix, i);
                continue;
            }

            Color color = EnsureVisibleColor(connection.ResolveColor(defaultColor));
            float width = connection.ResolveWidth(defaultWidth);
            Vector3[] points = BuildStringPoints(from, to, connection);

            ConfigureLineRenderer(line, color, width);
            line.positionCount = points.Length;
            line.SetPositions(points);

            UpdateContactShadow(root, i, points, width);
        }

        DisableUnusedManagedLines(root, count);
    }

    private bool TryResolveConnection(PinStringConnection connection, out Vector3 from, out Vector3 to)
    {
        from = default;
        to = default;

        if (connection == null
            || !connection.Visible
            || connection.FromSlot == null
            || connection.ToSlot == null
            || connection.FromSlot == connection.ToSlot
            || connection.FromSlot.LineAnchor == null
            || connection.ToSlot.LineAnchor == null)
        {
            return false;
        }

        Vector3 offset = ResolveSurfaceOffset();
        from = connection.FromSlot.LineAnchor.position + offset;
        to = connection.ToSlot.LineAnchor.position + offset;
        return true;
    }

    private Vector3 ResolveSurfaceOffset()
    {
        Transform normalRoot = surfaceNormalRoot != null ? surfaceNormalRoot : transform;
        return normalRoot.forward * surfaceOffset;
    }

    private void ConfigureLineRenderer(LineRenderer line, Color color, float width)
    {
        if (line == null)
            return;

        line.enabled = true;
        line.sharedMaterial = ResolveVisibleLineMaterial();
        line.startColor = Color.white;
        line.endColor = Color.white;
        line.widthMultiplier = width;
        line.generateLightingData = true;
        line.shadowCastingMode = shadowCastingMode;
        line.receiveShadows = receiveShadows;
        line.sortingOrder = MainLineSortingOrder;
        ApplyLineColor(line, color);
    }

    private static Color EnsureVisibleColor(Color color)
    {
        if (color.a <= 0f)
            color.a = 1f;
        return color;
    }

    private Vector3[] BuildStringPoints(Vector3 from, Vector3 to, PinStringConnection connection)
    {
        int pointCount = Mathf.Max(2, curveSegments + 1);
        Vector3[] points = new Vector3[pointCount];
        float sag = connection.ResolveSag(CalculateAutomaticSag(from, to));
        Vector3 boardDown = ResolveBoardDown();

        for (int i = 0; i < pointCount; i++)
        {
            float t = i / (float)(pointCount - 1);
            Vector3 point = Vector3.Lerp(from, to, t);
            point += boardDown * (Mathf.Sin(t * Mathf.PI) * sag);
            points[i] = point;
        }

        return points;
    }

    private float CalculateAutomaticSag(Vector3 from, Vector3 to)
    {
        Transform normalRoot = surfaceNormalRoot != null ? surfaceNormalRoot : transform;
        Vector3 line = to - from;
        Vector3 projectedLine = Vector3.ProjectOnPlane(line, normalRoot.forward);
        float projectedLength = projectedLine.magnitude;
        if (projectedLength <= 0.0001f)
            return 0f;

        Vector3 boardDown = ResolveBoardDown();
        float verticalness = Mathf.Abs(Vector3.Dot(projectedLine / projectedLength, boardDown));
        float verticalScale = 1f - ResolveVerticalFalloff(verticalness);
        float lengthScale = Mathf.Clamp01(projectedLength / sagReferenceLength);
        return defaultSagAmount * verticalScale * lengthScale;
    }

    private float ResolveVerticalFalloff(float verticalness)
    {
        if (verticalSagFalloffEnd <= verticalSagFalloffStart)
            return verticalness >= verticalSagFalloffStart ? 1f : 0f;

        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(
            verticalSagFalloffStart,
            verticalSagFalloffEnd,
            verticalness));
    }

    private Vector3 ResolveBoardDown()
    {
        Transform normalRoot = surfaceNormalRoot != null ? surfaceNormalRoot : transform;
        return -normalRoot.up;
    }

    private void UpdateContactShadow(Transform root, int index, Vector3[] points, float lineWidth)
    {
        LineRenderer shadow = GetOrCreateLine(root, index, ManagedShadowNamePrefix);
        if (!drawContactShadow || contactShadowColor.a <= 0f || contactShadowWidthMultiplier <= 0f)
        {
            shadow.enabled = false;
            return;
        }

        Vector3 offset = ResolveContactShadowOffset();
        float shadowWidth = Mathf.Max(0.0001f, lineWidth * contactShadowWidthMultiplier);

        ConfigureShadowRenderer(shadow, contactShadowColor, shadowWidth);
        shadow.positionCount = points.Length;
        for (int i = 0; i < points.Length; i++)
            shadow.SetPosition(i, points[i] + offset);
    }

    private void ConfigureShadowRenderer(LineRenderer line, Color color, float width)
    {
        if (line == null)
            return;

        line.enabled = true;
        line.sharedMaterial = GetFallbackShadowMaterial();
        line.startColor = Color.white;
        line.endColor = Color.white;
        line.widthMultiplier = width;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.sortingOrder = ContactShadowSortingOrder;
        ApplyLineColor(line, color);
    }

    private LineRenderer GetOrCreateLine(Transform root, int index)
    {
        return GetOrCreateLine(root, index, ManagedLineNamePrefix);
    }

    private LineRenderer GetOrCreateLine(Transform root, int index, string prefix)
    {
        string lineName = GetLineName(prefix, index);
        Transform existing = root.Find(lineName);
        LineRenderer line = existing != null ? existing.GetComponent<LineRenderer>() : null;
        if (line != null)
            return line;

        GameObject lineObject = existing != null ? existing.gameObject : new GameObject(lineName);
        lineObject.transform.SetParent(root, false);
        lineObject.layer = gameObject.layer;

        line = lineObject.GetComponent<LineRenderer>();
        if (line == null)
            line = lineObject.AddComponent<LineRenderer>();

        line.useWorldSpace = true;
        line.alignment = LineAlignment.View;
        line.textureMode = LineTextureMode.Stretch;
        line.generateLightingData = true;
        line.numCapVertices = 2;
        line.numCornerVertices = 2;
        return line;
    }

    private static Material GetFallbackLineMaterial()
    {
        if (fallbackLineMaterial != null)
            return fallbackLineMaterial;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Standard");
        if (shader == null)
            shader = Shader.Find(StringShaderName);
        if (shader == null)
            shader = Shader.Find("Sprites/Default");
        if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Unlit");

        if (shader == null)
            return null;

        fallbackLineMaterial = new Material(shader)
        {
            name = "Evidence Board String Line Fallback",
            hideFlags = HideFlags.HideAndDontSave
        };
        SetMaterialColor(fallbackLineMaterial, Color.white);
        return fallbackLineMaterial;
    }

    private Material ResolveVisibleLineMaterial()
    {
        Material source = lineMaterial != null ? lineMaterial : GetFallbackLineMaterial();
        if (writeLineDepth || source == null)
            return source;

        if (depthIgnoredLineMaterial != null && depthIgnoredLineMaterialSource == source)
            return depthIgnoredLineMaterial;

        DestroyDepthIgnoredLineMaterial();

        depthIgnoredLineMaterialSource = source;
        depthIgnoredLineMaterial = new Material(source)
        {
            name = $"{source.name} (No Depth Write)",
            hideFlags = HideFlags.HideAndDontSave
        };

        ConfigureTransparentMaterial(depthIgnoredLineMaterial);
        depthIgnoredLineMaterial.SetShaderPassEnabled("DepthOnly", false);
        depthIgnoredLineMaterial.SetShaderPassEnabled("DepthNormalsOnly", false);
        depthIgnoredLineMaterial.SetShaderPassEnabled("MotionVectors", false);
        return depthIgnoredLineMaterial;
    }

    private void DestroyDepthIgnoredLineMaterial()
    {
        if (depthIgnoredLineMaterial == null)
            return;

        if (Application.isPlaying)
            Destroy(depthIgnoredLineMaterial);
        else
            DestroyImmediate(depthIgnoredLineMaterial);

        depthIgnoredLineMaterial = null;
        depthIgnoredLineMaterialSource = null;
    }

    private static Material GetFallbackShadowMaterial()
    {
        if (fallbackShadowMaterial != null)
            return fallbackShadowMaterial;

        Shader shader = Shader.Find(StringShaderName);
        if (shader == null)
            shader = Shader.Find("Sprites/Default");
        if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Standard");

        if (shader == null)
            return null;

        fallbackShadowMaterial = new Material(shader)
        {
            name = "Evidence Board String Shadow Fallback",
            hideFlags = HideFlags.HideAndDontSave
        };
        ConfigureTransparentMaterial(fallbackShadowMaterial);
        SetMaterialColor(fallbackShadowMaterial, Color.white);
        return fallbackShadowMaterial;
    }

    private static void ApplyLineColor(LineRenderer line, Color color)
    {
        if (line == null)
            return;

        propertyBlock ??= new MaterialPropertyBlock();
        line.GetPropertyBlock(propertyBlock);
        propertyBlock.SetColor(BaseColorId, color);
        propertyBlock.SetColor(ColorId, color);
        line.SetPropertyBlock(propertyBlock);
    }

    private static void SetMaterialColor(Material material, Color color)
    {
        if (material == null)
            return;

        if (material.HasProperty(BaseColorId))
            material.SetColor(BaseColorId, color);
        if (material.HasProperty(ColorId))
            material.SetColor(ColorId, color);
    }

    private static void ConfigureTransparentMaterial(Material material)
    {
        if (material == null)
            return;

        if (material.HasProperty(SurfaceId))
            material.SetFloat(SurfaceId, 1f);
        if (material.HasProperty(BlendId))
            material.SetFloat(BlendId, 0f);
        if (material.HasProperty(SrcBlendId))
            material.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
        if (material.HasProperty(DstBlendId))
            material.SetFloat(DstBlendId, (float)BlendMode.OneMinusSrcAlpha);
        if (material.HasProperty(ZWriteId))
            material.SetFloat(ZWriteId, 0f);

        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)RenderQueue.Transparent;
    }

    private Vector3 ResolveContactShadowOffset()
    {
        Transform normalRoot = surfaceNormalRoot != null ? surfaceNormalRoot : transform;
        return normalRoot.right * contactShadowLocalOffset.x
            + normalRoot.up * contactShadowLocalOffset.y
            + normalRoot.forward * contactShadowLocalOffset.z;
    }

    private void DisableUnusedManagedLines(Transform root, int usedCount)
    {
        if (root == null)
            return;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child == null || !IsManagedLine(child.name))
                continue;

            if (TryParseLineIndex(child.name, out int index) && index < usedCount)
                continue;

            LineRenderer line = child.GetComponent<LineRenderer>();
            if (line != null)
                line.enabled = false;
        }
    }

    private void SetManagedLinesEnabled(bool enabled)
    {
        Transform root = linesRoot != null ? linesRoot : transform;
        if (root == null)
            return;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child == null || !IsManagedLine(child.name))
                continue;

            LineRenderer line = child.GetComponent<LineRenderer>();
            if (line != null)
                line.enabled = enabled;
        }
    }

    private void DisableLine(Transform root, string prefix, int index)
    {
        if (root == null)
            return;

        Transform child = root.Find(GetLineName(prefix, index));
        LineRenderer line = child != null ? child.GetComponent<LineRenderer>() : null;
        if (line != null)
            line.enabled = false;
    }

    private static string GetLineName(string prefix, int index)
    {
        return $"{prefix}{index:00}";
    }

    private static bool IsManagedLine(string name)
    {
        return !string.IsNullOrEmpty(name)
            && (name.StartsWith(ManagedLineNamePrefix, StringComparison.Ordinal)
                || name.StartsWith(ManagedShadowNamePrefix, StringComparison.Ordinal));
    }

    private static bool TryParseLineIndex(string name, out int index)
    {
        index = -1;
        if (string.IsNullOrEmpty(name))
            return false;

        string suffix;
        if (name.StartsWith(ManagedLineNamePrefix, StringComparison.Ordinal))
            suffix = name.Substring(ManagedLineNamePrefix.Length);
        else if (name.StartsWith(ManagedShadowNamePrefix, StringComparison.Ordinal))
            suffix = name.Substring(ManagedShadowNamePrefix.Length);
        else
            return false;

        return int.TryParse(suffix, out index);
    }
}
