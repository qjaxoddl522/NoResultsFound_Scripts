using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class InteractionOutlineProxy : MonoBehaviour
{
    [Header("Explicit Proxy")]
    [SerializeField] private MeshFilter explicitProxyMesh;
    [SerializeField] private MeshFilter[] explicitProxyMeshes;
    [SerializeField] private Transform explicitProxyTransform;

    [Header("Automatic Visual Meshes")]
    [SerializeField] private bool useAutomaticVisualMeshes = true;
    [SerializeField, Min(1)] private int maxAutomaticRenderers = 32;
    [SerializeField, Min(100)] private int maxAutomaticVertices = 30000;
    [SerializeField] private bool useRendererBoundsWhenTooHeavy = true;

    [Header("Collider Proxy")]
    [SerializeField] private Collider explicitCollider;
    [SerializeField, Min(0.01f)] private float scaleMultiplier = 1.06f;
    [SerializeField] private Vector3 padding;

    private static Mesh cubeMesh;
    private static Mesh sphereMesh;
    private static Mesh capsuleMesh;

    public void UseExplicitProxyMeshOnly(MeshFilter meshFilter, Transform overrideTransform = null)
    {
        explicitProxyMesh = meshFilter;
        explicitProxyMeshes = null;
        explicitProxyTransform = overrideTransform;
        useAutomaticVisualMeshes = false;
    }

    public void UseExplicitColliderOnly(Collider collider, Vector3 extraPadding = default)
    {
        explicitProxyMesh = null;
        explicitProxyMeshes = null;
        explicitProxyTransform = null;
        explicitCollider = collider;
        padding = extraPadding;
        useAutomaticVisualMeshes = false;
    }

    public void UseAutomaticVisualMeshesOnly()
    {
        explicitProxyMesh = null;
        explicitProxyMeshes = null;
        explicitProxyTransform = null;
        explicitCollider = null;
        useAutomaticVisualMeshes = true;
    }

    public bool TryCollectDrawData(
        RoomInteractable target,
        Collider hitCollider,
        List<InteractionOutlineDrawCommand> commands,
        out string sourceDescription)
    {
        sourceDescription = "None";
        if (commands == null)
        {
            return false;
        }

        int startCount = commands.Count;

        AddExplicitProxyMeshes(commands);
        if (commands.Count > startCount)
        {
            sourceDescription = $"Explicit proxy meshes ({commands.Count - startCount})";
            return true;
        }

        if (useAutomaticVisualMeshes && target != null)
        {
            AutomaticProxySettings settings = new AutomaticProxySettings(
                maxAutomaticRenderers,
                maxAutomaticVertices,
                useRendererBoundsWhenTooHeavy,
                scaleMultiplier);

            if (TryCollectAutomaticVisualDrawData(target, commands, settings, out sourceDescription))
            {
                return true;
            }
        }

        Collider colliderProxy = explicitCollider != null ? explicitCollider : hitCollider;
        if (TryAddColliderDrawData(colliderProxy, scaleMultiplier, padding, commands))
        {
            sourceDescription = commands[commands.Count - 1].SourceName;
            return true;
        }

        sourceDescription = "No drawable proxy data";
        return false;
    }

    public bool TryGetDrawData(Collider hitCollider, out Mesh mesh, out Matrix4x4 matrix)
    {
        List<InteractionOutlineDrawCommand> commands = new List<InteractionOutlineDrawCommand>(1);
        if (TryCollectDrawData(null, hitCollider, commands, out _) && commands.Count > 0)
        {
            mesh = commands[0].Mesh;
            matrix = commands[0].Matrix;
            return true;
        }

        mesh = null;
        matrix = Matrix4x4.identity;
        return false;
    }

    public static bool TryCollectAutomaticVisualDrawData(
        RoomInteractable target,
        List<InteractionOutlineDrawCommand> commands,
        AutomaticProxySettings settings,
        out string sourceDescription)
    {
        sourceDescription = "No automatic visual meshes";
        if (target == null || commands == null)
        {
            return false;
        }

        int startCount = commands.Count;
        settings = settings.Validated();

        MeshFilter[] meshFilters = target.GetComponentsInChildren<MeshFilter>(true);
        SkinnedMeshRenderer[] skinnedRenderers = target.GetComponentsInChildren<SkinnedMeshRenderer>(true);

        int rendererCount = 0;
        int vertexCount = 0;
        bool tooHeavy = false;

        for (int i = 0; i < meshFilters.Length; i++)
        {
            MeshFilter meshFilter = meshFilters[i];
            if (meshFilter == null || meshFilter.sharedMesh == null)
            {
                continue;
            }

            Renderer renderer = meshFilter.GetComponent<Renderer>();
            if (!IsUsableVisualRenderer(renderer))
            {
                continue;
            }

            if (!CanAddAutomaticMesh(meshFilter.sharedMesh, settings, ref rendererCount, ref vertexCount))
            {
                tooHeavy = true;
                break;
            }

            commands.Add(new InteractionOutlineDrawCommand(
                meshFilter.sharedMesh,
                BuildScaledMatrix(meshFilter.transform, settings.ScaleMultiplier),
                meshFilter.name));
        }

        if (!tooHeavy)
        {
            for (int i = 0; i < skinnedRenderers.Length; i++)
            {
                SkinnedMeshRenderer renderer = skinnedRenderers[i];
                if (renderer == null || renderer.sharedMesh == null || !IsUsableVisualRenderer(renderer))
                {
                    continue;
                }

                if (!CanAddAutomaticMesh(renderer.sharedMesh, settings, ref rendererCount, ref vertexCount))
                {
                    tooHeavy = true;
                    break;
                }

                commands.Add(new InteractionOutlineDrawCommand(
                    renderer.sharedMesh,
                    BuildScaledMatrix(renderer.transform, settings.ScaleMultiplier),
                    renderer.name));
            }
        }

        if (commands.Count > startCount && !tooHeavy)
        {
            sourceDescription = $"Automatic visual meshes ({commands.Count - startCount})";
            return true;
        }

        if (tooHeavy)
        {
            commands.RemoveRange(startCount, commands.Count - startCount);

            if (settings.UseRendererBoundsWhenTooHeavy &&
                TryCollectRendererBoundsDrawData(target, commands, settings, out sourceDescription))
            {
                return true;
            }

            sourceDescription = "Automatic visual meshes exceeded budget";
            return false;
        }

        return false;
    }

    public static bool TryAddColliderDrawData(
        Collider collider,
        float multiplier,
        Vector3 localPadding,
        List<InteractionOutlineDrawCommand> commands)
    {
        if (TryGetColliderDrawData(collider, multiplier, localPadding, out Mesh mesh, out Matrix4x4 matrix))
        {
            commands.Add(new InteractionOutlineDrawCommand(mesh, matrix, mesh.name));
            return true;
        }

        return false;
    }

    public static bool TryGetColliderDrawData(Collider collider, float multiplier, Vector3 localPadding, out Mesh mesh, out Matrix4x4 matrix)
    {
        mesh = null;
        matrix = Matrix4x4.identity;

        if (collider == null || !collider.enabled)
        {
            return false;
        }

        multiplier = Mathf.Max(0.01f, multiplier);

        switch (collider)
        {
            case BoxCollider boxCollider:
                mesh = GetCubeMesh();
                Vector3 boxSize = Positive(Vector3.Scale(boxCollider.size + localPadding, Vector3.one * multiplier));
                matrix = boxCollider.transform.localToWorldMatrix * Matrix4x4.TRS(boxCollider.center, Quaternion.identity, boxSize);
                return true;

            case SphereCollider sphereCollider:
                mesh = GetSphereMesh();
                float sphereDiameter = Mathf.Max(0.01f, (sphereCollider.radius * 2f) * multiplier);
                Vector3 sphereSize = Positive(Vector3.one * sphereDiameter + localPadding);
                matrix = sphereCollider.transform.localToWorldMatrix * Matrix4x4.TRS(sphereCollider.center, Quaternion.identity, sphereSize);
                return true;

            case CapsuleCollider capsuleCollider:
                mesh = GetCapsuleMesh();
                float radius = Mathf.Max(0.01f, capsuleCollider.radius * multiplier);
                float height = Mathf.Max(radius * 2f, capsuleCollider.height * multiplier);
                Vector3 capsuleSize = Positive(new Vector3(radius * 2f, height * 0.5f, radius * 2f) + localPadding);
                Quaternion rotation = CapsuleDirectionToRotation(capsuleCollider.direction);
                matrix = capsuleCollider.transform.localToWorldMatrix * Matrix4x4.TRS(capsuleCollider.center, rotation, capsuleSize);
                return true;

            case MeshCollider meshCollider when meshCollider.sharedMesh != null:
                mesh = meshCollider.sharedMesh;
                matrix = meshCollider.transform.localToWorldMatrix * Matrix4x4.Scale(Positive(Vector3.one * multiplier + localPadding));
                return true;

            default:
                return false;
        }
    }

    private void AddExplicitProxyMeshes(List<InteractionOutlineDrawCommand> commands)
    {
        if (explicitProxyMeshes != null)
        {
            for (int i = 0; i < explicitProxyMeshes.Length; i++)
            {
                AddExplicitProxyMesh(explicitProxyMeshes[i], null, commands);
            }
        }

        AddExplicitProxyMesh(explicitProxyMesh, explicitProxyTransform, commands);
    }

    private void AddExplicitProxyMesh(
        MeshFilter meshFilter,
        Transform overrideTransform,
        List<InteractionOutlineDrawCommand> commands)
    {
        if (meshFilter == null || meshFilter.sharedMesh == null)
        {
            return;
        }

        Transform proxyTransform = overrideTransform != null ? overrideTransform : meshFilter.transform;
        commands.Add(new InteractionOutlineDrawCommand(
            meshFilter.sharedMesh,
            BuildScaledMatrix(proxyTransform, scaleMultiplier),
            meshFilter.name));
    }

    private static bool TryCollectRendererBoundsDrawData(
        RoomInteractable target,
        List<InteractionOutlineDrawCommand> commands,
        AutomaticProxySettings settings,
        out string sourceDescription)
    {
        sourceDescription = "No renderer bounds";
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        int startCount = commands.Count;
        int count = 0;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (!IsUsableVisualRenderer(renderer))
            {
                continue;
            }

            Bounds bounds = renderer.bounds;
            if (bounds.size.sqrMagnitude <= 0.0001f)
            {
                continue;
            }

            commands.Add(new InteractionOutlineDrawCommand(
                GetCubeMesh(),
                Matrix4x4.TRS(bounds.center, Quaternion.identity, bounds.size * settings.ScaleMultiplier),
                $"{renderer.name} Bounds"));

            count++;
            if (count >= settings.MaxAutomaticRenderers)
            {
                break;
            }
        }

        if (commands.Count > startCount)
        {
            sourceDescription = $"Renderer bounds proxies ({commands.Count - startCount})";
            return true;
        }

        return false;
    }

    private static bool IsUsableVisualRenderer(Renderer renderer)
    {
        if (renderer == null || !renderer.enabled)
        {
            return false;
        }

        if (renderer is ParticleSystemRenderer || renderer is LineRenderer || renderer is TrailRenderer)
        {
            return false;
        }

        return true;
    }

    private static bool CanAddAutomaticMesh(
        Mesh mesh,
        AutomaticProxySettings settings,
        ref int rendererCount,
        ref int vertexCount)
    {
        if (mesh == null)
        {
            return false;
        }

        int nextRendererCount = rendererCount + 1;
        int nextVertexCount = vertexCount + mesh.vertexCount;
        if (nextRendererCount > settings.MaxAutomaticRenderers || nextVertexCount > settings.MaxAutomaticVertices)
        {
            return false;
        }

        rendererCount = nextRendererCount;
        vertexCount = nextVertexCount;
        return true;
    }

    private static Matrix4x4 BuildScaledMatrix(Transform transform, float multiplier)
    {
        if (transform == null)
        {
            return Matrix4x4.identity;
        }

        return transform.localToWorldMatrix * Matrix4x4.Scale(Vector3.one * Mathf.Max(0.01f, multiplier));
    }

    private static Vector3 Positive(Vector3 value)
    {
        return new Vector3(
            Mathf.Max(0.01f, value.x),
            Mathf.Max(0.01f, value.y),
            Mathf.Max(0.01f, value.z));
    }

    private static Quaternion CapsuleDirectionToRotation(int direction)
    {
        return direction switch
        {
            0 => Quaternion.Euler(0f, 0f, 90f),
            2 => Quaternion.Euler(90f, 0f, 0f),
            _ => Quaternion.identity
        };
    }

    private static Mesh GetCubeMesh()
    {
        if (cubeMesh != null)
        {
            return cubeMesh;
        }

        cubeMesh = new Mesh
        {
            name = "Interaction Outline Cube Proxy",
            vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, -0.5f, -0.5f),
                new Vector3(0.5f, 0.5f, -0.5f), new Vector3(-0.5f, 0.5f, -0.5f),
                new Vector3(-0.5f, -0.5f, 0.5f), new Vector3(0.5f, -0.5f, 0.5f),
                new Vector3(0.5f, 0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f)
            },
            triangles = new[]
            {
                0, 2, 1, 0, 3, 2,
                4, 5, 6, 4, 6, 7,
                0, 1, 5, 0, 5, 4,
                2, 3, 7, 2, 7, 6,
                1, 2, 6, 1, 6, 5,
                3, 0, 4, 3, 4, 7
            }
        };
        cubeMesh.RecalculateNormals();
        cubeMesh.RecalculateBounds();
        return cubeMesh;
    }

    private static Mesh GetSphereMesh()
    {
        if (sphereMesh != null)
        {
            return sphereMesh;
        }

        sphereMesh = BuildUvSphere("Interaction Outline Sphere Proxy", 16, 8, 0.5f);
        return sphereMesh;
    }

    private static Mesh GetCapsuleMesh()
    {
        if (capsuleMesh != null)
        {
            return capsuleMesh;
        }

        capsuleMesh = BuildCapsule("Interaction Outline Capsule Proxy", 16, 6, 0.5f, 2f);
        return capsuleMesh;
    }

    private static Mesh BuildUvSphere(string meshName, int segments, int rings, float radius)
    {
        List<Vector3> vertices = new List<Vector3>();
        List<int> triangles = new List<int>();

        for (int ring = 0; ring <= rings; ring++)
        {
            float v = ring / (float)rings;
            float phi = Mathf.PI * v;
            float y = Mathf.Cos(phi) * radius;
            float r = Mathf.Sin(phi) * radius;

            for (int segment = 0; segment <= segments; segment++)
            {
                float u = segment / (float)segments;
                float theta = u * Mathf.PI * 2f;
                vertices.Add(new Vector3(Mathf.Cos(theta) * r, y, Mathf.Sin(theta) * r));
            }
        }

        for (int ring = 0; ring < rings; ring++)
        {
            for (int segment = 0; segment < segments; segment++)
            {
                int current = ring * (segments + 1) + segment;
                int next = current + segments + 1;
                triangles.Add(current);
                triangles.Add(next);
                triangles.Add(current + 1);
                triangles.Add(current + 1);
                triangles.Add(next);
                triangles.Add(next + 1);
            }
        }

        Mesh mesh = new Mesh { name = meshName };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Mesh BuildCapsule(string meshName, int segments, int hemisphereRings, float radius, float height)
    {
        List<Vector3> vertices = new List<Vector3>();
        List<int> triangles = new List<int>();
        float cylinderHalfHeight = Mathf.Max(0f, (height * 0.5f) - radius);

        for (int ring = 0; ring <= hemisphereRings * 2; ring++)
        {
            float v = ring / (float)(hemisphereRings * 2);
            float phi = Mathf.PI * v;
            float y = Mathf.Cos(phi) * radius;
            float r = Mathf.Sin(phi) * radius;
            y += y >= 0f ? cylinderHalfHeight : -cylinderHalfHeight;

            for (int segment = 0; segment <= segments; segment++)
            {
                float u = segment / (float)segments;
                float theta = u * Mathf.PI * 2f;
                vertices.Add(new Vector3(Mathf.Cos(theta) * r, y, Mathf.Sin(theta) * r));
            }
        }

        int rings = hemisphereRings * 2;
        for (int ring = 0; ring < rings; ring++)
        {
            for (int segment = 0; segment < segments; segment++)
            {
                int current = ring * (segments + 1) + segment;
                int next = current + segments + 1;
                triangles.Add(current);
                triangles.Add(next);
                triangles.Add(current + 1);
                triangles.Add(current + 1);
                triangles.Add(next);
                triangles.Add(next + 1);
            }
        }

        Mesh mesh = new Mesh { name = meshName };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    public readonly struct AutomaticProxySettings
    {
        public AutomaticProxySettings(
            int maxAutomaticRenderers,
            int maxAutomaticVertices,
            bool useRendererBoundsWhenTooHeavy,
            float scaleMultiplier)
        {
            MaxAutomaticRenderers = maxAutomaticRenderers;
            MaxAutomaticVertices = maxAutomaticVertices;
            UseRendererBoundsWhenTooHeavy = useRendererBoundsWhenTooHeavy;
            ScaleMultiplier = scaleMultiplier;
        }

        public int MaxAutomaticRenderers { get; }
        public int MaxAutomaticVertices { get; }
        public bool UseRendererBoundsWhenTooHeavy { get; }
        public float ScaleMultiplier { get; }

        public AutomaticProxySettings Validated()
        {
            return new AutomaticProxySettings(
                Mathf.Max(1, MaxAutomaticRenderers),
                Mathf.Max(100, MaxAutomaticVertices),
                UseRendererBoundsWhenTooHeavy,
                Mathf.Max(0.01f, ScaleMultiplier));
        }
    }
}
