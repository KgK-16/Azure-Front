using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace AzureFront.Lab
{
    // Composite before tracers. The expensive integration uses one sample per 2x2 footprint.
    // See Docs/Decisions/Clouds.md.
    public sealed class CloudFeature : ScriptableRendererFeature
    {
        sealed class CloudPass : ScriptableRenderPass
        {
            static readonly int CloudId = Shader.PropertyToID("_AFHalfCloud");
            public Material material;
            public bool full;
            sealed class Draw
            {
                public Material material;
                public int pass;
            }
            public CloudPass()
            {
                renderPassEvent = RenderPassEvent.AfterRenderingSkybox;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                var camera = frame.Get<UniversalCameraData>();
                var depth = resources.cameraDepthTexture;
                if (!depth.IsValid()) return;
                TextureHandle half = default;
                if (!full)
                {
                    var desc = camera.cameraTargetDescriptor;
                    desc.width = (desc.width + 1) / 2;
                    desc.height = (desc.height + 1) / 2;
                    desc.msaaSamples = 1;
                    desc.bindMS = false;
                    desc.depthBufferBits = 0;
                    desc.colorFormat = RenderTextureFormat.ARGBHalf;
                    half = UniversalRenderer.CreateRenderGraphTexture(graph, desc, "AF half atmosphere", false);
                    using var builder = graph.AddRasterRenderPass<Draw>("AF cloud integration", out var draw);
                    draw.material = material;
                    draw.pass = 0;
                    builder.UseTexture(depth);
                    builder.SetRenderAttachment(half, 0, AccessFlags.Write);
                    builder.SetGlobalTextureAfterPass(half, CloudId);
                    builder.SetRenderFunc(static (Draw d, RasterGraphContext c) =>
                        c.cmd.DrawProcedural(Matrix4x4.identity, d.material, d.pass, MeshTopology.Triangles, 3));
                }
                using (var builder = graph.AddRasterRenderPass<Draw>("AF atmosphere composite", out var draw))
                {
                    draw.material = material;
                    draw.pass = full ? 2 : 1;
                    builder.UseTexture(depth);
                    if (!full) builder.UseTexture(half);
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.SetRenderFunc(static (Draw d, RasterGraphContext c) =>
                        c.cmd.DrawProcedural(Matrix4x4.identity, d.material, d.pass, MeshTopology.Triangles, 3));
                }
            }
        }
        CloudPass pass;
        public override void Create() => pass = new CloudPass();
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var camera = renderingData.cameraData.camera;
            if (!camera.TryGetComponent<Atmosphere>(out var air) || !air.isActiveAndEnabled || !air.Material) return;
            pass.material = air.Material;
            pass.full = Atmosphere.Quality == 2;
            renderer.EnqueuePass(pass);
        }
    }
}
