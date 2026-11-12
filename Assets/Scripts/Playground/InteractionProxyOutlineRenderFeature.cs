using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

public sealed class InteractionProxyOutlineRenderFeature : ScriptableRendererFeature
{
    [SerializeField] private Shader outlineShader;

    private Material outlineMaterial;
    private OutlinePass outlinePass;

    public override void Create()
    {
        if (outlineShader == null)
        {
            outlineShader = Shader.Find("Hidden/Darkweb/InteractionProxyOutline");
        }

        if (outlineMaterial == null && outlineShader != null)
        {
            outlineMaterial = CoreUtils.CreateEngineMaterial(outlineShader);
        }

        outlinePass = new OutlinePass(outlineMaterial)
        {
            renderPassEvent = RenderPassEvent.AfterRenderingTransparents
        };
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (outlineMaterial == null || renderingData.cameraData.cameraType != CameraType.Game)
        {
            return;
        }

        bool hasDrawData = InteractionProxyOutlineController.TryGetDrawData(out _, out int commandCount, out _, out _) &&
            commandCount > 0;
        bool debugEnabled = InteractionProxyOutlineController.DebugMode != InteractionProxyOutlineController.OutlineDebugMode.Off;

        if (!hasDrawData && !debugEnabled)
        {
            return;
        }

        renderer.EnqueuePass(outlinePass);
    }

    protected override void Dispose(bool disposing)
    {
        CoreUtils.Destroy(outlineMaterial);
    }

    private sealed class OutlinePass : ScriptableRenderPass
    {
        private static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
        private static readonly int OutlineThicknessId = Shader.PropertyToID("_OutlineThickness");
        private static readonly int DebugModeId = Shader.PropertyToID("_DebugMode");
        private static readonly int MaskZTestId = Shader.PropertyToID("_MaskZTest");
        private static readonly int MaskTextureId = Shader.PropertyToID("_InteractionOutlineMaskTexture");

        private readonly Material material;

        private sealed class PassData
        {
            public TextureHandle ColorTexture;
            public TextureHandle DepthTexture;
            public TextureHandle MaskTexture;
            public InteractionOutlineDrawCommand[] Commands;
            public int CommandCount;
            public Material Material;
            public Color OutlineColor;
            public int ThicknessPixels;
            public int DebugMode;
            public int MaskZTest;
            public bool HasDrawData;
        }

        public OutlinePass(Material material)
        {
            this.material = material;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (material == null)
            {
                return;
            }

            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
            TextureHandle colorTexture = resourceData.activeColorTexture;
            TextureHandle depthTexture = resourceData.activeDepthTexture;

            if (!colorTexture.IsValid())
            {
                return;
            }

            bool hasDrawData = InteractionProxyOutlineController.TryGetDrawData(
                out InteractionOutlineDrawCommand[] commands,
                out int commandCount,
                out Color outlineColor,
                out int thicknessPixels) && commandCount > 0;
            InteractionProxyOutlineController.OutlineDebugMode debugMode = InteractionProxyOutlineController.DebugMode;

            if (!hasDrawData && debugMode == InteractionProxyOutlineController.OutlineDebugMode.Off)
            {
                return;
            }

            TextureHandle maskTexture = TextureHandle.nullHandle;
            if (hasDrawData)
            {
                TextureDesc maskDesc = colorTexture.GetDescriptor(renderGraph);
                maskDesc.name = "Interaction Proxy Outline Mask";
                maskDesc.clearBuffer = true;
                maskDesc.clearColor = Color.black;
                maskDesc.colorFormat = GraphicsFormat.R8_UNorm;
                maskDesc.depthBufferBits = DepthBits.None;
                maskDesc.msaaSamples = MSAASamples.None;
                maskTexture = renderGraph.CreateTexture(maskDesc);
            }

            using (var builder = renderGraph.AddUnsafePass<PassData>("Interaction Proxy Outline", out PassData passData))
            {
                passData.ColorTexture = colorTexture;
                passData.DepthTexture = depthTexture;
                passData.MaskTexture = maskTexture;
                passData.Commands = commands;
                passData.CommandCount = commandCount;
                passData.Material = material;
                passData.OutlineColor = hasDrawData ? outlineColor : Color.magenta;
                passData.ThicknessPixels = Mathf.Max(1, thicknessPixels);
                passData.DebugMode = (int)debugMode;
                passData.MaskZTest = debugMode == InteractionProxyOutlineController.OutlineDebugMode.MaskPreview
                    ? (int)CompareFunction.Always
                    : (int)CompareFunction.LessEqual;
                passData.HasDrawData = hasDrawData;

                builder.UseTexture(colorTexture, AccessFlags.Write);
                if (depthTexture.IsValid())
                {
                    builder.UseTexture(depthTexture, AccessFlags.Read);
                }

                if (maskTexture.IsValid())
                {
                    builder.UseTexture(maskTexture, AccessFlags.ReadWrite);
                }

                builder.AllowPassCulling(false);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (PassData data, UnsafeGraphContext context) =>
                {
                    data.Material.SetFloat(DebugModeId, data.DebugMode);

                    if (data.DebugMode == (int)InteractionProxyOutlineController.OutlineDebugMode.FeatureTint)
                    {
                        context.cmd.SetRenderTarget(data.ColorTexture);
                        context.cmd.DrawProcedural(Matrix4x4.identity, data.Material, 2, MeshTopology.Triangles, 3, 1);
                        return;
                    }

                    if (!data.HasDrawData || !data.MaskTexture.IsValid() || data.Commands == null)
                    {
                        return;
                    }

                    data.Material.SetFloat(MaskZTestId, data.MaskZTest);
                    data.Material.SetColor(OutlineColorId, data.OutlineColor);
                    data.Material.SetFloat(OutlineThicknessId, data.ThicknessPixels);

                    if (data.DebugMode == (int)InteractionProxyOutlineController.OutlineDebugMode.DirectProxy)
                    {
                        context.cmd.SetRenderTarget(data.ColorTexture);
                        DrawCommands(context.cmd, data);
                        return;
                    }

                    if (data.DepthTexture.IsValid())
                    {
                        context.cmd.SetRenderTarget(data.MaskTexture, data.DepthTexture);
                    }
                    else
                    {
                        context.cmd.SetRenderTarget(data.MaskTexture);
                    }

                    context.cmd.ClearRenderTarget(RTClearFlags.Color, Color.black, 1f, 0);
                    DrawCommands(context.cmd, data);

                    context.cmd.SetGlobalTexture(MaskTextureId, data.MaskTexture);
                    context.cmd.SetRenderTarget(data.ColorTexture);
                    context.cmd.DrawProcedural(Matrix4x4.identity, data.Material, 1, MeshTopology.Triangles, 3, 1);
                });
            }
        }

        private static void DrawCommands(UnsafeCommandBuffer commandBuffer, PassData data)
        {
            int count = Mathf.Min(data.CommandCount, data.Commands.Length);
            for (int i = 0; i < count; i++)
            {
                InteractionOutlineDrawCommand command = data.Commands[i];
                if (!command.IsValid)
                {
                    continue;
                }

                commandBuffer.DrawMesh(command.Mesh, command.Matrix, data.Material, 0, data.DebugMode == (int)InteractionProxyOutlineController.OutlineDebugMode.DirectProxy ? 3 : 0);
            }
        }
    }
}
