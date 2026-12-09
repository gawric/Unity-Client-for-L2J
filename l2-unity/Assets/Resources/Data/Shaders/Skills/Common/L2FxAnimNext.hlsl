#ifndef L2_FX_ANIM_NEXT_INCLUDED
#define L2_FX_ANIM_NEXT_INCLUDED

// UTexture.AnimNext is a texture clock, not particle motion. Root-first frames
// replace _MainTex only when the editor importer resolved the complete chain.
TEXTURE2D_ARRAY(_AnimNextFrames);
SAMPLER(sampler_AnimNextFrames);

int L2Fx_AnimNextFrameIndex(float timeSeconds, float frameCount, float frameRate, float oneTime)
{
    int count = max(1, (int)floor(frameCount + 0.5));
    float tick = floor(max(0.0, timeSeconds) * max(0.0, frameRate));
    if (oneTime > 0.5)
        return clamp((int)tick, 0, count - 1);
    // UE's final AnimNext=None returns to the root. No interpolation is applied.
    return ((int)tick % count + count) % count;
}

half4 L2Fx_AnimNextSample(float2 uv, int frameIndex)
{
    return SAMPLE_TEXTURE2D_ARRAY(
        _AnimNextFrames, sampler_AnimNextFrames, uv, frameIndex);
}

#endif
