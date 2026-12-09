using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Native Refraction=2: particles write a region and an RGBA field, then one
/// full-screen pass refracts the copied scene. Ordinary refraction and all
/// other FX keep using L2FxCompositorRenderPass.
/// </summary>
public sealed class L2LargeRefractionRenderPass : ScriptableRenderPass
{
    static readonly int FieldPassId = Shader.PropertyToID("_L2FxRefractionFieldPass");
    static readonly int LargeActiveId = Shader.PropertyToID("_L2FxLargeRefractionActive");
    static readonly int FieldTextureId = Shader.PropertyToID("_L2RefractionField");
    static readonly int RegionTextureId = Shader.PropertyToID("_L2RefractionRegion");
    static readonly int ScaleId = Shader.PropertyToID("_L2RefractionScale");
    static readonly ShaderTagId FieldTag = new ShaderTagId("L2RefractionField");
    static readonly ProfilingSampler Sampler = new ProfilingSampler("L2 Large Refraction");

    readonly L2FxCompositorSettings _settings;
    readonly Material _compositeMaterial;
    FilteringSettings _filtering;

    RTHandle _scene;
    RTHandle _field;
    RTHandle _region;

    public L2LargeRefractionRenderPass(
        L2FxCompositorSettings settings,
        Material compositeMaterial)
    {
        _settings = settings;
        _compositeMaterial = compositeMaterial;
        _filtering = new FilteringSettings(
            RenderQueueRange.transparent,
            settings.effectLayerMask);
        renderPassEvent = (RenderPassEvent)((int)settings.renderPassEvent - 1);
    }

    public override void Execute(
        ScriptableRenderContext context,
        ref RenderingData renderingData)
    {
        RTHandle cameraColor = renderingData.cameraData.renderer.cameraColorTargetHandle;

        // Without a uniform GPU-queue large emitter, leave the old direct path
        // untouched. In particular, do not consume the queue here: the ordinary
        // compositor still has to draw every remaining effect.
        if (!ShouldRun(ref renderingData) ||
            _compositeMaterial == null ||
            cameraColor == null ||
            !L2FxGpuDrawQueue.TryGetUniformLargeRefractionScale(out Vector2 scale))
        {
            ResetGlobals();
            return;
        }

        EnsureTargets(ref renderingData);
        if (_scene == null || _field == null || _region == null)
        {
            ResetGlobals();
            return;
        }

        CommandBuffer cmd = CommandBufferPool.Get("L2 Large Refraction");
        using (new ProfilingScope(cmd, Sampler))
        {
            // Native uses scene alpha as a region mask. Unity sky and transparent
            // clouds rewrite that alpha, so keep the equivalent mask separately:
            // R=1 outside, R=0 on the large-refraction particle quads.
            CoreUtils.SetRenderTarget(cmd, _region, ClearFlag.Color, Color.white);
            L2FxGpuDrawQueue.FlushLargeRefractionRegion(cmd);
            context.ExecuteCommandBuffer(cmd);
            cmd.Clear();

            // The second DrawCall reads the scene before visible refraction.
            cmd.CopyTexture(cameraColor, _scene);

            // Field and region are single-sample, color-only targets. Camera depth
            // can have another size or MSAA count and must not be attached here.
            CoreUtils.SetRenderTarget(cmd, _field, ClearFlag.Color, Color.clear);

            cmd.SetGlobalFloat(FieldPassId, 1f);
            cmd.SetGlobalFloat(LargeActiveId, 1f);
            context.ExecuteCommandBuffer(cmd);
            cmd.Clear();

            DrawingSettings drawing = CreateDrawingSettings(
                FieldTag,
                ref renderingData,
                SortingCriteria.SortingLayer | SortingCriteria.RenderQueue);
            drawing.perObjectData = PerObjectData.None;
            context.DrawRenderers(renderingData.cullResults, ref drawing, ref _filtering);

            // Shader pass 1 is the field pass; pass 0 remains the fallback and
            // the ordinary visible-effect path. Pass 2 already wrote the region.
            L2FxGpuDrawQueue.FlushLargeRefraction(cmd);
            cmd.SetGlobalFloat(FieldPassId, 0f);
            context.ExecuteCommandBuffer(cmd);
            cmd.Clear();

            _compositeMaterial.SetTexture(FieldTextureId, _field.rt);
            _compositeMaterial.SetTexture(RegionTextureId, _region.rt);
            _compositeMaterial.SetVector(ScaleId, new Vector4(scale.x, scale.y, 0f, 0f));
            Blitter.BlitCameraTexture(cmd, _scene, cameraColor, _compositeMaterial, 0);

            // LargeActive stays 1 through the immediately following ordinary FX
            // pass, so already-consumed large particles cannot draw a second time.
            context.ExecuteCommandBuffer(cmd);
        }

        CommandBufferPool.Release(cmd);
    }

    void EnsureTargets(ref RenderingData renderingData)
    {
        RenderTextureDescriptor sceneDesc = renderingData.cameraData.cameraTargetDescriptor;
        sceneDesc.msaaSamples = 1;
        sceneDesc.depthBufferBits = 0;
        RenderingUtils.ReAllocateIfNeeded(
            ref _scene,
            sceneDesc,
            FilterMode.Bilinear,
            TextureWrapMode.Clamp,
            name: "_L2RefractionScene");

        RenderTextureDescriptor fieldDesc = sceneDesc;
        fieldDesc.graphicsFormat = GraphicsFormat.R8G8B8A8_UNorm;
        fieldDesc.sRGB = false;
        RenderingUtils.ReAllocateIfNeeded(
            ref _field,
            fieldDesc,
            FilterMode.Bilinear,
            TextureWrapMode.Clamp,
            name: "_L2RefractionField");

        RenderTextureDescriptor regionDesc = sceneDesc;
        regionDesc.graphicsFormat = GraphicsFormat.R8_UNorm;
        regionDesc.sRGB = false;
        RenderingUtils.ReAllocateIfNeeded(
            ref _region,
            regionDesc,
            FilterMode.Bilinear,
            TextureWrapMode.Clamp,
            name: "_L2RefractionRegion");
    }

    bool ShouldRun(ref RenderingData renderingData)
    {
        if (_settings == null ||
            !_settings.enableD3D9Compositor ||
            !_settings.directCameraColor)
        {
            return false;
        }

        CameraType type = renderingData.cameraData.camera.cameraType;
        return !_settings.gameCameraOnly ||
               type == CameraType.Game ||
               type == CameraType.VR;
    }

    static void ResetGlobals()
    {
        Shader.SetGlobalFloat(FieldPassId, 0f);
        Shader.SetGlobalFloat(LargeActiveId, 0f);
    }

    public override void OnCameraCleanup(CommandBuffer cmd)
    {
        if (cmd != null)
        {
            cmd.SetGlobalFloat(FieldPassId, 0f);
            cmd.SetGlobalFloat(LargeActiveId, 0f);
        }
    }

    public void Dispose()
    {
        _scene?.Release();
        _scene = null;
        _field?.Release();
        _field = null;
        _region?.Release();
        _region = null;
        ResetGlobals();
    }
}
