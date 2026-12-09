#ifndef L2_FX_MESH_COLOR_FADE_INCLUDED
#define L2_FX_MESH_COLOR_FADE_INCLUDED

// UMeshEmitter runtime ColorScale + FadeIn/FadeOut + Opacity.
//
// CONFIRMED (FadeOut / ColorScale / ColorMultiplier):
//   LineageEffect.m_u004_b_2 / MeshEmitter6 — decompile + live memory + Unity mirror.
//   Example: L2 lifeNorm=0.8933 runtimeColorA8=(0,0,0,27) matches Unity.
//
// CONFIRMED (FadeIn + Opacity, 2026-07-17):
//   it_healing_potion_ta MeshEmitter needlelight + Wave UpdateParticles logs.
//   - FadeIn: age < FadeInEnd -> subtract (FadeInEnd - age) / FadeInEnd
//   - FadeOut: age > FadeOutStart -> subtract (age - start) / (life - start)
//   - Brighten (alphaBlend=0): subtract from RGBA (fade-to-black). Wave/needlelight.
//   - AlphaBlend (alphaBlend=1): subtract from A only — same as L2FxSpriteColorFade_Apply.
//     engine.dll UpdateParticles DrawStyle==PTDS_AlphaBlend: RGB stays ColorMul.
//   - Opacity after fade: Brighten → RGB; AlphaBlend → A (sprite ApplyOpacity / IDA +836).
//   - Wave Opacity=0.5: t=0.0482 -> BGRA(51,73,102,204); post-FadeIn -> (76,98,127,255)
//   - needlelight FadeInEnd=0.03 / FadeOutStart=0.28: Tick1/58 byte-exact match
//
// Pipeline:
//   ColorScale * ColorMultiplier
//   -> FadeIn / FadeOut (A only if AlphaBlend, else RGBA)
//   -> max(0)
//   -> Opacity (A if AlphaBlend, else RGB)
//   -> floor(*255) for hook compare (L2Fx_MeshColorFade_ToByte)
//
// Unity rendering should retain floats; ToByte is for live hook comparisons only.
//
// After this facade (Linear project + atlas sRGB OFF), particle ColorMul midtones
// can look too bright — optional L2FxSpriteColorGammaLinear.hlsl on the material
// toggle _L2SpriteColorGammaToLinear. Verified Wave + needlelight 2026-07-19.
// Do not bake that into this file (fade/A8 must stay engine-accurate).

#include "../L2FxEmitterSpawn.hlsl"

void L2Fx_MeshColorFade_BuildKeys6(
    float4 color0,
    float time1, float4 color1,
    float time2, float4 color2,
    float time3, float4 color3,
    float time4, float4 color4,
    float time5, float4 color5,
    out float times[8],
    out float4 colors[8])
{
    [unroll]
    for (uint i = 0; i < 8; i++)
    {
        times[i] = 999.0;
        colors[i] = float4(1, 1, 1, 1);
    }

    times[0] = 0.0;
    colors[0] = color0;
    times[1] = time1;
    colors[1] = color1;
    times[2] = time2;
    colors[2] = color2;
    times[3] = time3;
    colors[3] = color3;
    times[4] = time4;
    colors[4] = color4;
    times[5] = time5;
    colors[5] = color5;
}

// Full mesh path: FadeIn + FadeOut + Opacity.
// alphaBlend: 1 = PTDS_AlphaBlend (fade/opacity on A, RGB stays milk). 0 = Brighten.
float4 L2Fx_MeshColorFade_Apply(
    float4 colorScale,
    float3 colorMultiplier,
    float ageSeconds,
    float lifetimeSeconds,
    float fadeIn,
    float fadeInEndTime,
    float fadeOut,
    float fadeOutStartTime,
    float opacity,
    float alphaBlend)
{
    float4 color = float4(colorScale.rgb * colorMultiplier, colorScale.a);
    float lifetime = max(lifetimeSeconds, 1e-4);

    float fadeAmount = 0.0;
    if (fadeIn >= 0.5 && fadeInEndTime > 0.0 && ageSeconds < fadeInEndTime)
    {
        fadeAmount += saturate((fadeInEndTime - ageSeconds) / max(1e-4, fadeInEndTime));
    }

    if (fadeOut >= 0.5)
    {
        float start = clamp(fadeOutStartTime, 0.0, lifetime);
        if (ageSeconds > start)
        {
            fadeAmount += saturate((ageSeconds - start) / max(1e-4, lifetime - start));
        }
    }

    fadeAmount = saturate(fadeAmount);
    if (alphaBlend >= 0.5)
    {
        color.a -= fadeAmount;
    }
    else
    {
        color -= fadeAmount;
    }

    color = max(color, 0.0);

    float o = saturate(opacity);
    if (alphaBlend >= 0.5)
    {
        color.a *= o;
    }
    else
    {
        color.rgb *= o;
    }
    return color;
}

float4 L2Fx_MeshColorFade_Apply(
    float4 colorScale,
    float3 colorMultiplier,
    float ageSeconds,
    float lifetimeSeconds,
    float fadeIn,
    float fadeInEndTime,
    float fadeOut,
    float fadeOutStartTime,
    float opacity)
{
    return L2Fx_MeshColorFade_Apply(
        colorScale,
        colorMultiplier,
        ageSeconds,
        lifetimeSeconds,
        fadeIn,
        fadeInEndTime,
        fadeOut,
        fadeOutStartTime,
        opacity,
        0.0);
}

// Backward-compatible FadeOut-only path (no FadeIn, Opacity=1).
float4 L2Fx_MeshColorFade_Apply(
    float4 colorScale,
    float3 colorMultiplier,
    float ageSeconds,
    float lifetimeSeconds,
    float fadeOut,
    float fadeOutStartTime)
{
    return L2Fx_MeshColorFade_Apply(
        colorScale,
        colorMultiplier,
        ageSeconds,
        lifetimeSeconds,
        0.0,
        0.0,
        fadeOut,
        fadeOutStartTime,
        1.0);
}

float4 L2Fx_MeshColorFade_FullKeys6(
    float ageSeconds,
    float lifetimeSeconds,
    float colorScaleRepeats,
    float3 colorMultiplier,
    float fadeIn,
    float fadeInEndTime,
    float fadeOut,
    float fadeOutStartTime,
    float opacity,
    float4 color0,
    float time1, float4 color1,
    float time2, float4 color2,
    float time3, float4 color3,
    float time4, float4 color4,
    float time5, float4 color5)
{
    float times[8];
    float4 colors[8];
    L2Fx_MeshColorFade_BuildKeys6(
        color0,
        time1, color1,
        time2, color2,
        time3, color3,
        time4, color4,
        time5, color5,
        times,
        colors);

    float lifeNorm = saturate(ageSeconds / max(lifetimeSeconds, 1e-4));
    float4 colorScale = L2Fx_SampleColorScale(
        lifeNorm,
        colorScaleRepeats,
        6,
        times,
        colors,
        true);
    return L2Fx_MeshColorFade_Apply(
        colorScale,
        colorMultiplier,
        ageSeconds,
        lifetimeSeconds,
        fadeIn,
        fadeInEndTime,
        fadeOut,
        fadeOutStartTime,
        opacity,
        0.0);
}

float4 L2Fx_MeshColorFade_FullKeys6(
    float ageSeconds,
    float lifetimeSeconds,
    float colorScaleRepeats,
    float3 colorMultiplier,
    float fadeIn,
    float fadeInEndTime,
    float fadeOut,
    float fadeOutStartTime,
    float opacity,
    float alphaBlend,
    float4 color0,
    float time1, float4 color1,
    float time2, float4 color2,
    float time3, float4 color3,
    float time4, float4 color4,
    float time5, float4 color5)
{
    float times[8];
    float4 colors[8];
    L2Fx_MeshColorFade_BuildKeys6(
        color0,
        time1, color1,
        time2, color2,
        time3, color3,
        time4, color4,
        time5, color5,
        times,
        colors);

    float lifeNorm = saturate(ageSeconds / max(lifetimeSeconds, 1e-4));
    float4 colorScale = L2Fx_SampleColorScale(
        lifeNorm,
        colorScaleRepeats,
        6,
        times,
        colors,
        true);
    return L2Fx_MeshColorFade_Apply(
        colorScale,
        colorMultiplier,
        ageSeconds,
        lifetimeSeconds,
        fadeIn,
        fadeInEndTime,
        fadeOut,
        fadeOutStartTime,
        opacity,
        alphaBlend);
}

// Backward-compatible FullKeys6 (no FadeIn, Opacity=1).
float4 L2Fx_MeshColorFade_FullKeys6(
    float ageSeconds,
    float lifetimeSeconds,
    float colorScaleRepeats,
    float3 colorMultiplier,
    float fadeOut,
    float fadeOutStartTime,
    float4 color0,
    float time1, float4 color1,
    float time2, float4 color2,
    float time3, float4 color3,
    float time4, float4 color4,
    float time5, float4 color5)
{
    return L2Fx_MeshColorFade_FullKeys6(
        ageSeconds,
        lifetimeSeconds,
        colorScaleRepeats,
        colorMultiplier,
        0.0,
        0.0,
        fadeOut,
        fadeOutStartTime,
        1.0,
        color0,
        time1, color1,
        time2, color2,
        time3, color3,
        time4, color4,
        time5, color5);
}

float4 L2Fx_MeshColorFade_SampleKeys16(
    float normalizedAge,
    float colorScaleRepeats,
    uint colorScaleCount,
    float colorScaleTimes[18],
    float4 colorScaleColors[18])
{
    if (colorScaleCount == 0)
        return float4(1, 1, 1, 1);
    float sp = frac((colorScaleRepeats + 1.0) * normalizedAge);
    uint idx = 0;
    while (idx < colorScaleCount && colorScaleTimes[idx] < sp)
        idx++;

    float4 prevCol;
    float prevT;
    float4 nextCol;
    float nextT;
    if (idx == 0)
    {
        prevCol = float4(1, 1, 1, 1);
        prevT = 0.0;
        nextCol = colorScaleColors[0];
        nextT = colorScaleTimes[0];
    }
    else
    {
        prevCol = colorScaleColors[idx - 1];
        prevT = colorScaleTimes[idx - 1];
        nextCol = (idx < colorScaleCount) ? colorScaleColors[idx] : prevCol;
        nextT = (idx < colorScaleCount) ? colorScaleTimes[idx] : prevT + 1e-4;
    }
    float ts = (sp - prevT) / max(nextT - prevT, 1e-4);
    float4 col = lerp(prevCol, nextCol, ts);
    col.a = 1.0; // Mesh ColorScale alpha is supplied by fade/opacity.
    return col;
}

void L2Fx_MeshColorFade_BuildKeys16(
    float4 color0,
    float time1, float4 color1,
    float time2, float4 color2,
    float time3, float4 color3,
    float time4, float4 color4,
    float time5, float4 color5,
    float time6, float4 color6,
    float time7, float4 color7,
    float time8, float4 color8,
    float time9, float4 color9,
    float time10, float4 color10,
    float time11, float4 color11,
    float time12, float4 color12,
    float time13, float4 color13,
    float time14, float4 color14,
    float time15, float4 color15,
    out float times[18],
    out float4 colors[18])
{
    [unroll]
    for (uint i = 0; i < 18; i++)
    {
        times[i] = 999.0;
        colors[i] = float4(1, 1, 1, 1);
    }
    times[0] = 0.0; colors[0] = color0;
    times[1] = time1; colors[1] = color1;
    times[2] = time2; colors[2] = color2;
    times[3] = time3; colors[3] = color3;
    times[4] = time4; colors[4] = color4;
    times[5] = time5; colors[5] = color5;
    times[6] = time6; colors[6] = color6;
    times[7] = time7; colors[7] = color7;
    times[8] = time8; colors[8] = color8;
    times[9] = time9; colors[9] = color9;
    times[10] = time10; colors[10] = color10;
    times[11] = time11; colors[11] = color11;
    times[12] = time12; colors[12] = color12;
    times[13] = time13; colors[13] = color13;
    times[14] = time14; colors[14] = color14;
    times[15] = time15; colors[15] = color15;
}

float4 L2Fx_MeshColorFade_FullKeys16(
    float ageSeconds,
    float lifetimeSeconds,
    float colorScaleRepeats,
    float colorScaleCount,
    float3 colorMultiplier,
    float fadeIn,
    float fadeInEndTime,
    float fadeOut,
    float fadeOutStartTime,
    float opacity,
    float alphaBlend,
    float4 color0,
    float time1, float4 color1,
    float time2, float4 color2,
    float time3, float4 color3,
    float time4, float4 color4,
    float time5, float4 color5,
    float time6, float4 color6,
    float time7, float4 color7,
    float time8, float4 color8,
    float time9, float4 color9,
    float time10, float4 color10,
    float time11, float4 color11,
    float time12, float4 color12,
    float time13, float4 color13,
    float time14, float4 color14,
    float time15, float4 color15)
{
    float times[18];
    float4 colors[18];
    L2Fx_MeshColorFade_BuildKeys16(
        color0,
        time1, color1, time2, color2, time3, color3, time4, color4,
        time5, color5, time6, color6, time7, color7, time8, color8,
        time9, color9, time10, color10, time11, color11, time12, color12,
        time13, color13, time14, color14, time15, color15,
        times, colors);
    float lifeNorm = saturate(ageSeconds / max(lifetimeSeconds, 1e-4));
    float4 colorScale = L2Fx_MeshColorFade_SampleKeys16(
        lifeNorm,
        colorScaleRepeats,
        (uint)clamp(colorScaleCount, 0.0, 16.0),
        times,
        colors);
    return L2Fx_MeshColorFade_Apply(
        colorScale,
        colorMultiplier,
        ageSeconds,
        lifetimeSeconds,
        fadeIn,
        fadeInEndTime,
        fadeOut,
        fadeOutStartTime,
        opacity,
        alphaBlend);
}

uint4 L2Fx_MeshColorFade_ToByte(float4 color)
{
    return (uint4)floor(saturate(color) * 255.0);
}

#endif // L2_FX_MESH_COLOR_FADE_INCLUDED
