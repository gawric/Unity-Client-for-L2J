#ifndef L2_FX_DISTANCE_FOG_INCLUDED
#define L2_FX_DISTANCE_FOG_INCLUDED

// Shared with the world shaders. L2EnvWorldLut pushes the outdoor TimeEnv values;
// L2ZoneEnvironment replaces them with the authored camera ZoneInfo indoors.
float4 _L2FogColor;
float _L2FogEnd;
float _L2FogScale;
float _L2FogEnable;

// D3D9 linear fog uses camera-forward view depth, not radial distance.
// Additive and Brighten draws attenuate to black, as in the original capture;
// other blends interpolate to the current environment fog color. Alpha is unchanged.
float3 L2Fx_ApplyDistanceFog(
    float3 rgb,
    float viewAbsZ,
    float distanceFogEnabled,
    float srcBlend,
    float dstBlend)
{
    if (distanceFogEnabled > 0.5 && _L2FogEnable > 0.5)
    {
        float fogEnd = _L2FogEnd > 0.0 ? _L2FogEnd : (12288.0 / 52.5);
        float fogScale = _L2FogScale > 0.0 ? _L2FogScale : (52.5 / 8192.0);
        float factor = saturate((fogEnd - viewAbsZ) * fogScale);
        bool additive = abs(dstBlend - 1.0) < 0.5 || abs(dstBlend - 6.0) < 0.5;
        rgb = additive ? rgb * factor : lerp(_L2FogColor.rgb, rgb, factor);
    }
    return rgb;
}

#endif
