#ifndef L2_FX_UNIFIED_MESH_EMITTER_PASS_INCLUDED
#define L2_FX_UNIFIED_MESH_EMITTER_PASS_INCLUDED

// Pass LightMode must stay UniversalForwardOnly. This project's URP is Deferred +
// depth priming: unlit Geometry/UniversalForward never draws. See Tags on
// L2FxUnifiedMeshEmitter.shader. Do not swap the slot to SpriteEmitter to "fix" it.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "../L2FxCoreGeometryTest.hlsl"
#include "../Decompile_Common/L2FxAppRand.hlsl"
#include "../Decompile_Common/L2FxMeshSpawnParticle.hlsl"
#include "../Decompile_Common/L2FxStartLocationRange.hlsl"
#include "../Decompile_Common/L2FxSpritePolar.hlsl"
#include "../Decompile_Common/L2FxPTVD_StartPositionAndOwner.hlsl"
#include "../Decompile_Common/L2FxPTVD_OwnerAndStartPosition.hlsl"
#include "../Decompile_Common/L2FxMeshMotion.hlsl"
#include "../Decompile_Common/L2FxMeshSizeScale.hlsl"
#include "../Decompile_Common/L2FxMeshColorFade.hlsl"
#include "../Decompile_Common/L2FxSpriteColorGammaLinear.hlsl"
#include "../Decompile_Common/L2FxD3d9ColorPath.hlsl"
#include "../Decompile_Common/L2FxMeshSpin.hlsl"
#include "../Decompile_Common/L2FxPTRS_Actor.hlsl"
#include "../Decompile_Common/L2FxPTDS_DrawStyle.hlsl"
#include "../Decompile_Common/L2FxD3d9FixedFunction.hlsl"
#include "../Decompile_Common/Essence/L2FxHE_VectorScale.hlsl"
#include "../Decompile_Common/Essence/L2FxHE_CoordinateSystem.hlsl"
#include "../Decompile_Common/Essence/L2FxHE_Revolution.hlsl"
#include "../Decompile_Common/Essence/L2FxHE_VertMesh.hlsl"
#include "../L2FxAnimNext.hlsl"
#include "../L2FxDistanceFog.hlsl"

TEXTURE2D(_MainTex);
SAMPLER(sampler_MainTex);
#if defined(_USE_SECOND_TEX)
TEXTURE2D(_SecondTex);
SAMPLER(sampler_SecondTex);
#endif
TEXTURE2D(_VertMeshFramePosTex);

// Modes are material data, not formula replacements:
// Spawn: 0=None, 1=Z-only SpawnParticle, 2=full XYZ SpawnParticle,
//        3=StartLocationRange coin path.
// Motion: 0=None, 1=ballistic, 2=velocity-loss drag.
// Transform: 0=regular MeshSpin path, 1=PTRS_Actor.
// Size: 0=uniform, 1=XY + sampled Z, 2=full XYZ.
CBUFFER_START(UnityPerMaterial)
    float4 _MainTex_ST;
    float _AnimNextFrameCount;
    float _AnimNextFrameRate;
    float _AnimNextOneTime;
    float4 _SecondTex_ST;
    float _UseSecondTex;
    float _StartTime;
    float _Seed;
    float4 _InitialDelayRange;
    float4 _LifetimeRange;
    float _UseManualAge;
    float _ManualAge;

    float _SpawnMode;
    float _FullTlsShape;
    float _HeLocationShape;
    float _UseRevolution;
    float4 _RevolutionCenterOffsetRangeXUc;
    float4 _RevolutionCenterOffsetRangeYUc;
    float4 _RevolutionCenterOffsetRangeZUc;
    float4 _RevolutionsPerSecondRangeXUc;
    float4 _RevolutionsPerSecondRangeYUc;
    float4 _RevolutionsPerSecondRangeZUc;
    float _UseRevolutionScale;
    float _RevolutionScaleRepeats;
    float _RevolutionScaleCount;
    float4 _RevolutionScaleKey0;
    float4 _RevolutionScaleKey1;
    float4 _RevolutionScaleKey2;
    float4 _RevolutionScaleKey3;
    float4 _RevolutionScaleKey4;
    float4 _RevolutionScaleKey5;
    float4 _RevolutionScaleKey6;
    float4 _SphereRadiusRangeUc;
    float _PtvdMode;
    float _MotionMode;
    float _TransformMode;
    float _SizeMode;
    float _OffsetSource;
    float _SpinSpsMode;

    float _L2FxWorldCalibration;
    float _L2FxMapCoordinates;
    float _StartSize;
    float4 _StartSizeRange;
    float _StartSizeXY;
    float4 _StartSizeZRange;
    float4 _StartSizeRangeXUc;
    float4 _StartSizeRangeYUc;
    float4 _StartSizeRangeZUc;
    float _UseSizeScale;
    float _SizeKeyCount;
    float4 _SizeKey0;
    float4 _SizeKey1;
    float4 _SizeKey2;
    float4 _SizeKey3;
    float4 _SizeKey4;

    float4 _StartLocationOffsetUc;
    float4 _StartLocationOffsetUe;
    float4 _StartLocationZRangeUU;
    float4 _StartLocationRangeXUc;
    float4 _StartLocationRangeYUc;
    float4 _StartLocationRangeZUc;
    float4 _PolarThetaRangeUc;
    float4 _PolarPhiRangeUc;
    float4 _PolarRadiusRangeUc;
    float4 _StartVelocityZRangeUU;
    float4 _StartVelocityRangeXUc;
    float4 _StartVelocityRangeYUc;
    float4 _StartVelocityRangeZUc;
    float4 _AccelerationUc;
    float4 _VelocityLossRangeUc;
    float _CoordinateSystem;
    float _IndependentSprayAccel;
    float4 _MaxAbsVelocityUc;
    float _UseVelocityScale;
    float _VelocityScaleRepeats;
    float _VelocityScaleCount;
    float4 _VelocityScaleKey0;
    float4 _VelocityScaleKey1;
    float4 _VelocityScaleKey2;
    float4 _VelocityScaleKey3;
    float4 _VelocityScaleKey4;
    float4 _VelocityScaleKey5;
    float4 _VelocityScaleKey6;
    float _MeshSpawnRandStateBits;

    float _SpinParticles;
    float4 _StartSpinYawRangeUc;
    float4 _StartSpinPitchRangeUc;
    float4 _StartSpinRollRangeUc;
    float4 _SpsYawPitchRollUc;
    float4 _SpsYawRangeUc;
    float4 _SpsPitchRangeUc;
    float4 _SpsRollRangeUc;
    float4 _SpinCCWorCW;
    float _StartSpinRandStateBits;

    float4 _ColorMultiplier;
    float4 _ColorMulMin;
    float4 _ColorMulMax;
    float _ColorScaleRepeats;
    float _ColorScaleCount;
    float4 _ColorKey0;
    float _ColorKey1Time;
    float4 _ColorKey1;
    float _ColorKey2Time;
    float4 _ColorKey2;
    float _ColorKey3Time;
    float4 _ColorKey3;
    float _ColorKey4Time;
    float4 _ColorKey4;
    float _ColorKey5Time;
    float4 _ColorKey5;
    float _ColorKey6Time;
    float4 _ColorKey6;
    float _ColorKey7Time;
    float4 _ColorKey7;
    float _ColorKey8Time;
    float4 _ColorKey8;
    float _ColorKey9Time;
    float4 _ColorKey9;
    float _ColorKey10Time;
    float4 _ColorKey10;
    float _ColorKey11Time;
    float4 _ColorKey11;
    float _ColorKey12Time;
    float4 _ColorKey12;
    float _ColorKey13Time;
    float4 _ColorKey13;
    float _ColorKey14Time;
    float4 _ColorKey14;
    float _ColorKey15Time;
    float4 _ColorKey15;
    float _FadeIn;
    float _FadeInEndTime;
    float _FadeOut;
    float _FadeOutStartTime;
    float _ColorFadeAlphaBlend;
    float _SrcBlend;
    float _DstBlend;
    float _Opacity;
    float _OpacityRatio;
    float _L2FxDistanceFog;
    float _RgbBoost;
    float _L2SpriteColorGammaToLinear;
    float _IgnoreMainTexAlpha;
    float4 _TextureFactor;
    float _TextureContrast;
    float _TextureFloor;
    float _AlphaClipThreshold;
    float _DebugMeshOut;
    float _VertMeshAnimEnable;
    float _VertMeshFrameCount;
    float _VertMeshSeqRate;
CBUFFER_END

// Remaps timing and appRand values to ParticleGroup GPU slot data only when
// Unity selected an instanced variant. ParticleSingle reads the CBUFFER above.
#include "../L2FxInstancing.hlsl"

struct Attributes
{
    float4 positionOS : POSITION;
    float2 uv : TEXCOORD0;
    uint vertexId : SV_VertexID;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 positionHCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    half4 color : COLOR0;
    nointerpolation float4 debugData : TEXCOORD1;
    float viewAbsZ : TEXCOORD2;
};

float L2FxUnified_ResolveAge(float lifetime, float delay)
{
    if (_UseManualAge > 0.5)
        return _ManualAge;
    return _StartTime > 0.0
        ? L2Fx_AgeSeconds(_Time.y, _StartTime, delay)
        : max(0.0, _Time.y - delay);
}

float L2FxUnified_ResolveSizeScale(float ageNorm)
{
    return L2Fx_MeshSizeScale_ScalarFromKeys5(
        ageNorm,
        _UseSizeScale,
        0.0,
        1.0,
        0.0,
        (int)clamp(_SizeKeyCount, 1.0, 5.0),
        _SizeKey0.x, _SizeKey0.y,
        _SizeKey1.x, _SizeKey1.y,
        _SizeKey2.x, _SizeKey2.y,
        _SizeKey3.x, _SizeKey3.y,
        _SizeKey4.x, _SizeKey4.y);
}

// Sprite _ColorFadeAlphaBlend: PTDS_AlphaBlend fades A only.
// Existing mesh mats may not serialize the toggle; SrcAlpha/InvSrcAlpha is that draw style.
float L2FxUnified_ResolveColorFadeAlphaBlend()
{
    if (_ColorFadeAlphaBlend >= 0.5)
        return 1.0;
    if (abs(_SrcBlend - 5.0) < 0.5 && abs(_DstBlend - 10.0) < 0.5)
        return 1.0;
    return 0.0;
}

float4 L2FxUnified_ResolveColor(float ageSeconds, float lifetime, float3 colorMul)
{
    float4 color = L2Fx_MeshColorFade_FullKeys16(
        ageSeconds,
        lifetime,
        _ColorScaleRepeats,
        _ColorScaleCount,
        colorMul,
        _FadeIn,
        _FadeInEndTime,
        _FadeOut,
        _FadeOutStartTime,
        _Opacity,
        L2FxUnified_ResolveColorFadeAlphaBlend(),
        _ColorKey0,
        _ColorKey1Time, _ColorKey1,
        _ColorKey2Time, _ColorKey2,
        _ColorKey3Time, _ColorKey3,
        _ColorKey4Time, _ColorKey4,
        _ColorKey5Time, _ColorKey5,
        _ColorKey6Time, _ColorKey6,
        _ColorKey7Time, _ColorKey7,
        _ColorKey8Time, _ColorKey8,
        _ColorKey9Time, _ColorKey9,
        _ColorKey10Time, _ColorKey10,
        _ColorKey11Time, _ColorKey11,
        _ColorKey12Time, _ColorKey12,
        _ColorKey13Time, _ColorKey13,
        _ColorKey14Time, _ColorKey14,
        _ColorKey15Time, _ColorKey15);
    return L2Fx_SpriteColor_ApplyGammaToLinearIfEnabled(
        color,
        L2Fx_D3d9EffectiveGammaToggle(_L2SpriteColorGammaToLinear));
}

void L2FxUnified_ResolveSpawn(
    out float3 locationUe,
    out float3 velocityUe,
    out float3 sizeUe,
    out float3 colorMul,
    out float lifetime,
    out float delay)
{
    float3 offsetUe = _OffsetSource > 0.5
        ? _StartLocationOffsetUe.xyz
        : _StartLocationOffsetUc.xyz;
    locationUe = offsetUe;
    velocityUe = float3(0.0, 0.0, 0.0);
    sizeUe = float3(_StartSize, _StartSize, _StartSize);
    colorMul = _ColorMultiplier.xyz;
    lifetime = max(L2Fx_RandomLifetime(
        _LifetimeRange.xy, _Seed, _StartTime, 7.0), 1e-4);
    delay = L2Fx_RandomInitialDelay(
        _InitialDelayRange.xy, _Seed, _StartTime, 3.0);

    uint state = asuint(_MeshSpawnRandStateBits);

    if (_SpawnMode > 1.5 && _SpawnMode < 2.5)
    {
        float3 sampledLocation;
        float sampledLifetime;
        float sampledDelay;
        if (state != 0u)
        {
            if (_FullTlsShape > 0.5)
            {
                L2Fx_MeshSpawnParticle_SampleVelPolarSize(
                    _StartVelocityRangeXUc.xy,
                    _StartVelocityRangeYUc.xy,
                    _StartVelocityRangeZUc.xy,
                    _PolarThetaRangeUc.xy,
                    _PolarPhiRangeUc.xy,
                    _PolarRadiusRangeUc.xy,
                    float2(_ColorMulMin.x, _ColorMulMax.x),
                    float2(_ColorMulMin.y, _ColorMulMax.y),
                    float2(_ColorMulMin.z, _ColorMulMax.z),
                    _LifetimeRange.xy,
                    _InitialDelayRange.xy,
                    float2(1.0, 1.0),
                    _StartSizeRangeXUc.xy,
                    _StartSizeRangeYUc.xy,
                    _StartSizeRangeZUc.xy,
                    state,
                    velocityUe,
                    sampledLocation,
                    colorMul,
                    sampledLifetime,
                    sampledDelay,
                    sizeUe);
            }
            else
            {
                L2Fx_MeshSpawnParticle_SampleLocVelSize(
                    _StartVelocityRangeXUc.xy,
                    _StartVelocityRangeYUc.xy,
                    _StartVelocityRangeZUc.xy,
                    _StartLocationRangeXUc.xy,
                    _StartLocationRangeYUc.xy,
                    _StartLocationRangeZUc.xy,
                    float2(_ColorMulMin.x, _ColorMulMax.x),
                    float2(_ColorMulMin.y, _ColorMulMax.y),
                    float2(_ColorMulMin.z, _ColorMulMax.z),
                    _LifetimeRange.xy,
                    _InitialDelayRange.xy,
                    float2(1.0, 1.0),
                    _StartSizeRangeXUc.xy,
                    _StartSizeRangeYUc.xy,
                    _StartSizeRangeZUc.xy,
                    state,
                    velocityUe,
                    sampledLocation,
                    colorMul,
                    sampledLifetime,
                    sampledDelay,
                    sizeUe);
            }
            locationUe = offsetUe + sampledLocation;
            lifetime = max(sampledLifetime, 1e-4);
            delay = sampledDelay;
        }
        else
        {
            velocityUe = float3(
                L2Fx_RandomRange(_StartVelocityRangeXUc.xy, _Seed, _StartTime, 17.0),
                L2Fx_RandomRange(_StartVelocityRangeYUc.xy, _Seed, _StartTime, 19.0),
                L2Fx_RandomRange(_StartVelocityRangeZUc.xy, _Seed, _StartTime, 23.0));
            if (_FullTlsShape > 0.5)
            {
                locationUe = offsetUe + L2Fx_SpritePolar_CartesianUe(
                    L2Fx_RandomRange(_PolarThetaRangeUc.xy, _Seed, _StartTime, 29.0),
                    L2Fx_RandomRange(_PolarPhiRangeUc.xy, _Seed, _StartTime, 31.0),
                    L2Fx_RandomRange(_PolarRadiusRangeUc.xy, _Seed, _StartTime, 37.0));
            }
            else
            {
                locationUe += float3(
                    L2Fx_RandomRange(_StartLocationRangeXUc.xy, _Seed, _StartTime, 29.0),
                    L2Fx_RandomRange(_StartLocationRangeYUc.xy, _Seed, _StartTime, 31.0),
                    L2Fx_RandomRange(_StartLocationRangeZUc.xy, _Seed, _StartTime, 37.0));
            }
            sizeUe = float3(
                L2Fx_RandomRange(_StartSizeRangeXUc.xy, _Seed, _StartTime, 41.0),
                L2Fx_RandomRange(_StartSizeRangeYUc.xy, _Seed, _StartTime, 43.0),
                L2Fx_RandomRange(_StartSizeRangeZUc.xy, _Seed, _StartTime, 47.0));
            colorMul = _ColorMulMin.xyz;
        }
        return;
    }

    if (_SpawnMode > 2.5)
    {
        if (state != 0u)
        {
            lifetime = max(L2Fx_FRange_GetRand(_LifetimeRange.xy, state), 1e-4);
            velocityUe.z = L2Fx_FRange_GetRand(_StartVelocityRangeZUc.xy, state);
            locationUe = L2Fx_StartLocationRange_ApplyUe(
                offsetUe,
                _StartLocationRangeXUc.xy,
                _StartLocationRangeYUc.xy,
                _StartLocationRangeZUc.xy,
                state);
        }
        else
        {
            velocityUe.z = L2Fx_RandomRange(
                _StartVelocityRangeZUc.xy, _Seed, _StartTime, 17.0);
        }
        return;
    }

    if (_SpawnMode > 0.5)
    {
        float sampledLocZ;
        float sampledVelZ;
        float sampledSizeZ;
        if (state != 0u)
        {
            L2Fx_MeshSpawnParticle_SampleLocVelSizeZ(
                _StartLocationZRangeUU.xy,
                _StartVelocityZRangeUU.xy,
                _StartSizeZRange.xy,
                float2(_StartSizeXY, _StartSizeXY),
                float2(_ColorMultiplier.x, _ColorMultiplier.x),
                float2(_ColorMultiplier.y, _ColorMultiplier.y),
                float2(_ColorMultiplier.z, _ColorMultiplier.z),
                _LifetimeRange.xy,
                _InitialDelayRange.xy,
                float2(1.0, 1.0),
                state,
                sampledLocZ,
                sampledVelZ,
                sampledSizeZ);
        }
        else
        {
            sampledLocZ = L2Fx_RandomRange(
                _StartLocationZRangeUU.xy, _Seed, _StartTime, 13.0);
            sampledVelZ = L2Fx_RandomRange(
                _StartVelocityZRangeUU.xy, _Seed, _StartTime, 17.0);
            sampledSizeZ = L2Fx_RandomRange(
                _StartSizeZRange.xy, _Seed, _StartTime, 11.0);
        }
        locationUe.z += sampledLocZ;
        velocityUe.z = sampledVelZ;
        sizeUe = float3(_StartSizeXY, _StartSizeXY, sampledSizeZ);
        return;
    }

    velocityUe = float3(
        L2Fx_RandomRange(_StartVelocityRangeXUc.xy, _Seed, _StartTime, 17.0),
        L2Fx_RandomRange(_StartVelocityRangeYUc.xy, _Seed, _StartTime, 19.0),
        L2Fx_RandomRange(_StartVelocityRangeZUc.xy, _Seed, _StartTime, 23.0));
    if (_SizeMode > 2.5)
    {
        float uniformSize = L2Fx_RandomRange(
            _StartSizeRange.xy, _Seed, _StartTime, 11.0);
        sizeUe = float3(uniformSize, uniformSize, uniformSize);
    }
    else if (_SizeMode > 1.5)
    {
        sizeUe = float3(
            L2Fx_RandomRange(_StartSizeRangeXUc.xy, _Seed, _StartTime, 29.0),
            L2Fx_RandomRange(_StartSizeRangeYUc.xy, _Seed, _StartTime, 31.0),
            L2Fx_RandomRange(_StartSizeRangeZUc.xy, _Seed, _StartTime, 37.0));
    }
    else if (_SizeMode > 0.5)
    {
        float sampledSizeZ = L2Fx_RandomRange(
            _StartSizeZRange.xy, _Seed, _StartTime, 11.0);
        sizeUe = float3(_StartSizeXY, _StartSizeXY, sampledSizeZ);
    }
}

void L2FxUnified_ResolveSpin(
    float ageSeconds,
    out float3 startSpinC012,
    out float3 spinRateC012)
{
    startSpinC012 = float3(0.0, 0.0, 0.0);
    spinRateC012 = float3(0.0, 0.0, 0.0);
    if (_SpinParticles <= 0.5)
        return;

    uint state = asuint(_StartSpinRandStateBits);
    float3 spinCcwOrCw = _SpinCCWorCW.xyz;
    if (state != 0u)
    {
        if (_SpinSpsMode > 0.5)
        {
            L2Fx_MeshSpin_SpawnYawPitchRollUruFromAppRandState(
                _StartSpinYawRangeUc.xy,
                _StartSpinPitchRangeUc.xy,
                _StartSpinRollRangeUc.xy,
                _SpsYawRangeUc.xy,
                _SpsPitchRangeUc.xy,
                _SpsRollRangeUc.xy,
                spinCcwOrCw,
                state,
                startSpinC012,
                spinRateC012);
            return;
        }

        uint spinState = state;
        float3 startSpinUc = L2Fx_FRangeVector_GetRandYawPitchRoll(
            _StartSpinYawRangeUc.xy,
            _StartSpinPitchRangeUc.xy,
            _StartSpinRollRangeUc.xy,
            spinState);
        L2Fx_FRangeVector_GetRandYawPitchRoll(
            _SpsYawRangeUc.xy,
            _SpsPitchRangeUc.xy,
            _SpsRollRangeUc.xy,
            spinState);
        float3 spinsPerSecondUc = _SpsYawPitchRollUc.xyz;
        L2Fx_MeshSpin_ApplySpinCCWorCW_Uc(spinsPerSecondUc, spinCcwOrCw, spinState);
        startSpinC012 = startSpinUc * L2FX_MESH_SPIN_UC_TO_URU;
        spinRateC012 =
            L2Fx_MeshSpin_VelocityYawPitchRollUruPerSecond(spinsPerSecondUc);
        return;
    }

    startSpinC012 = L2Fx_MeshSpin_StartYawPitchRollUruFromMappedRanges(
        _StartSpinYawRangeUc.xy,
        _StartSpinPitchRangeUc.xy,
        _StartSpinRollRangeUc.xy,
        _Seed,
        _StartTime);
    float3 spsUc = _SpinSpsMode > 0.5
        ? float3(
            L2Fx_RandomRange(_SpsYawRangeUc.xy, _Seed, _StartTime, 41.0),
            L2Fx_RandomRange(_SpsPitchRangeUc.xy, _Seed, _StartTime, 43.0),
            L2Fx_RandomRange(_SpsRollRangeUc.xy, _Seed, _StartTime, 47.0))
        : _SpsYawPitchRollUc.xyz;
    spinRateC012 = L2Fx_MeshSpin_VelocityYawPitchRollUruPerSecond(
        L2Fx_MeshSpin_ApplySpinCCWorCW_Hashed(
            spsUc, spinCcwOrCw, _Seed, _StartTime));
}

Varyings vert(Attributes IN)
{
    UNITY_SETUP_INSTANCE_ID(IN);
    Varyings OUT;

    float3 locationUe;
    float3 velocityUe;
    float3 sizeUe;
    float3 colorMul;
    float lifetime;
    float delay;
    L2FxUnified_ResolveSpawn(
        locationUe, velocityUe, sizeUe, colorMul, lifetime, delay);
    locationUe = L2Fx_ApplySpawnLocationAddUe(locationUe);
    if (_PtvdMode > 1.5)
        velocityUe = L2FxPTVD_OwnerAndStartPosition(
            velocityUe, locationUe, float3(0.0, 0.0, 0.0));
    else if (_PtvdMode > 0.5)
        velocityUe = L2FxPTVD_StartPositionAndOwner(
            velocityUe, locationUe, float3(0.0, 0.0, 0.0));
    // SpawnMode 2 samples Size FRangeVector XYZ for TLS, then returns.
    // SizeMode 0 = UniformSize: keep X only (L2Fx_MeshSize_ApplyUniformSize).
    if (_SizeMode < 0.5)
        sizeUe = L2Fx_MeshSize_ApplyUniformSize(sizeUe);

    float ageSeconds = L2FxUnified_ResolveAge(lifetime, delay);
    float ageNorm = saturate(ageSeconds / lifetime);
    float sizeScale = L2FxUnified_ResolveSizeScale(ageNorm);
    float3 finalSizeUe = float3(
        L2Fx_GetFinalMeshScale(sizeUe.x, sizeScale, _L2FxWorldCalibration),
        L2Fx_GetFinalMeshScale(sizeUe.y, sizeScale, _L2FxWorldCalibration),
        L2Fx_GetFinalMeshScale(sizeUe.z, sizeScale, _L2FxWorldCalibration));

    float3 startSpinC012;
    float3 spinRateC012;
    L2FxUnified_ResolveSpin(ageSeconds, startSpinC012, spinRateC012);

    bool vertMeshAnim = _VertMeshAnimEnable > 0.5 && _VertMeshFrameCount > 0.5;
    float3 meshPositionOS = IN.positionOS.xyz;
    if (vertMeshAnim)
    {
        float animTime = L2FxHE_VertMesh_AnimTimeFromAge(
            ageSeconds, _VertMeshSeqRate, _VertMeshFrameCount);
        float3 frameUu = L2FxHE_VertMesh_GetFramePos(
            _VertMeshFramePosTex, (float)IN.vertexId, animTime, _VertMeshFrameCount);
        meshPositionOS = L2FxHE_VertMesh_FrameToLocalMeshOS(
            frameUu, L2FxHE_VertMesh_MeshScale(sizeUe, sizeScale, _L2FxWorldCalibration));
    }

    float3 localMeshOS;
    if (_TransformMode > 0.5)
    {
        localMeshOS = L2FxPTRSActor_TransformLocalMeshUnity(
            meshPositionOS,
            vertMeshAnim ? float3(1.0, 1.0, 1.0) : finalSizeUe,
            spinRateC012,
            startSpinC012,
            ageSeconds);
    }
    else
    {
        // Skills use the viewer basis UE(X,Z,Y). Map PSKX import restores native
        // USX Y before UE(Y,Z,X); unsigned StartSizeRange follows those native axes.
        float3 sizeUnity = _L2FxMapCoordinates > 0.5
            ? float3(finalSizeUe.y, finalSizeUe.z, finalSizeUe.x)
            : float3(finalSizeUe.x, finalSizeUe.z, finalSizeUe.y);
        // VertMesh already applied UU→meters * StartSize * sprite K (1.1).
        localMeshOS = vertMeshAnim ? meshPositionOS : meshPositionOS * sizeUnity;
        if (_SpinParticles > 0.5)
        {
            float3 yawPitchRollUru = L2Fx_MeshSpin_EvaluateYawPitchRollUru(
                startSpinC012, spinRateC012, ageSeconds);
            float3 pitchYawRollRadians =
                L2Fx_MeshSpin_YawPitchRollToPitchYawRoll(
                    L2Fx_MeshSpin_YawPitchRollUruToRadians(yawPitchRollUru));
            localMeshOS = L2Fx_MeshSpin_RotateUnityLocalPositionPitchYawRoll(
                localMeshOS, pitchYawRollRadians);
        }
    }

    float3 evaluatedLocationUe = locationUe;
    float3 accelerationUe;
    float3 velocityLossUe;
    L2FxHE_IndependentSprayAccel_Resolve(
        _CoordinateSystem,
        _IndependentSprayAccel,
        _AccelerationUc.xyz,
        _VelocityLossRangeUc.xyz,
        accelerationUe,
        velocityLossUe);
    bool maxAbsClamps = L2FxHE_MaxAbsWouldClamp(
        velocityUe,
        accelerationUe,
        velocityLossUe,
        _MaxAbsVelocityUc.xyz,
        ageSeconds,
        _MotionMode);
    if (_UseVelocityScale > 0.5 || maxAbsClamps)
    {
        float velocityScaleTimes[7];
        float3 velocityScaleValues[7];
        L2FxHE_VectorScale_BuildKeys7(
            _VelocityScaleKey0,
            _VelocityScaleKey1,
            _VelocityScaleKey2,
            _VelocityScaleKey3,
            _VelocityScaleKey4,
            _VelocityScaleKey5,
            _VelocityScaleKey6,
            velocityScaleTimes,
            velocityScaleValues);
        evaluatedLocationUe += L2FxHE_VectorScale_IntegrateVelocityMidpoint16(
            velocityUe,
            accelerationUe,
            velocityLossUe,
            _MaxAbsVelocityUc.xyz,
            ageSeconds,
            lifetime,
            _MotionMode,
            _UseVelocityScale,
            _VelocityScaleRepeats,
            (uint)clamp(_VelocityScaleCount, 0.0, 7.0),
            velocityScaleTimes,
            velocityScaleValues);
    }
    else if (_MotionMode > 1.5)
    {
        evaluatedLocationUe = L2Fx_MeshMotion_EvaluatePositionUeWithDrag(
            locationUe,
            velocityUe,
            accelerationUe,
            velocityLossUe,
            ageSeconds);
    }
    else if (_MotionMode > 0.5)
    {
        evaluatedLocationUe = L2Fx_MeshMotion_EvaluatePositionUe(
            locationUe,
            velocityUe,
            accelerationUe,
            ageSeconds);
    }

    uint revState = asuint(_MeshSpawnRandStateBits) ^ 0xA5A5u;
    float3 revCenter = L2Fx_FRangeVector_GetRandYawPitchRoll(
        _RevolutionCenterOffsetRangeXUc.xy,
        _RevolutionCenterOffsetRangeYUc.xy,
        _RevolutionCenterOffsetRangeZUc.xy,
        revState);
    float3 rps = L2Fx_FRangeVector_GetRandYawPitchRoll(
        _RevolutionsPerSecondRangeXUc.xy,
        _RevolutionsPerSecondRangeYUc.xy,
        _RevolutionsPerSecondRangeZUc.xy,
        revState);
    float revolutionScaleTimes[7];
    float3 revolutionScaleValues[7];
    L2FxHE_VectorScale_BuildKeys7(
        _RevolutionScaleKey0,
        _RevolutionScaleKey1,
        _RevolutionScaleKey2,
        _RevolutionScaleKey3,
        _RevolutionScaleKey4,
        _RevolutionScaleKey5,
        _RevolutionScaleKey6,
        revolutionScaleTimes,
        revolutionScaleValues);
    float3 integratedRevolutionMultiplierSeconds =
        L2FxHE_VectorScale_IntegrateMultiplierMidpoint32(
            ageSeconds,
            lifetime,
            _UseRevolutionScale,
            _RevolutionScaleRepeats,
            (uint)clamp(_RevolutionScaleCount, 0.0, 7.0),
            revolutionScaleTimes,
            revolutionScaleValues);
    evaluatedLocationUe = L2FxHE_Revolution_ApplyIntegratedMultiplierUe(
        _UseRevolution,
        evaluatedLocationUe,
        revCenter,
        rps,
        integratedRevolutionMultiplierSeconds);

    float3 motionOS = L2Fx_UcPositionToUnityMeters(
        evaluatedLocationUe, _L2FxWorldCalibration);
    float3 positionWS = TransformObjectToWorld(motionOS + localMeshOS);
    OUT.positionHCS = TransformWorldToHClip(positionWS);
    OUT.viewAbsZ = abs(TransformWorldToView(positionWS).z);
    OUT.uv = IN.uv * _MainTex_ST.xy + _MainTex_ST.zw;

    float visible = (_UseManualAge > 0.5
        || (ageSeconds >= 0.0 && ageSeconds < lifetime)) ? 1.0 : 0.0;
    OUT.color = (half4)(
        L2FxUnified_ResolveColor(ageSeconds, lifetime, colorMul) * visible);
    OUT.debugData = float4(localMeshOS, ageSeconds);
    return OUT;
}

half4 frag(Varyings IN) : SV_Target
{
    bool animNext = _AnimNextFrameCount > 1.5 && _AnimNextFrameRate > 0.0;
    int animFrame = L2Fx_AnimNextFrameIndex(
        _Time.y, _AnimNextFrameCount, _AnimNextFrameRate, _AnimNextOneTime);
    half4 tex = animNext
        ? L2Fx_AnimNextSample(IN.uv, animFrame)
        : SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
    half texAlpha = _IgnoreMainTexAlpha > 0.5 ? 1.0h : tex.a;
    if (_AlphaClipThreshold >= 0.0 && _IgnoreMainTexAlpha < 0.5)
        clip(tex.a - (half)_AlphaClipThreshold);

    half4 color;
#if defined(_USE_SECOND_TEX)
    float2 uv1 = IN.uv * _SecondTex_ST.xy + _SecondTex_ST.zw;
    half4 tex1 = SAMPLE_TEXTURE2D(_SecondTex, sampler_SecondTex, uv1);
    color = L2Fx_D3d9_Modulate2xTwoTexTFactor(tex, tex1, IN.color);
    if (_IgnoreMainTexAlpha > 0.5)
        color.a = IN.color.a;
#else
    half3 compressed = lerp(
        (half)_TextureFloor.xxx,
        tex.rgb,
        saturate((half)_TextureContrast));
    color = half4(
        compressed * (half3)_TextureFactor.rgb * IN.color.rgb *
            (half)L2Fx_D3d9EffectiveRgbBoost(_RgbBoost),
        texAlpha * IN.color.a * (half)_TextureFactor.a);
#endif
    // UParticleEmitter.OpacityRatio is independent of authored Opacity. Apply
    // it to RGB for additive/modulated draws, and to coverage for alpha blend.
    half weatherRatio = (half)saturate(_OpacityRatio);
    if (abs(_SrcBlend - 5.0) >= 0.5 || abs(_DstBlend - 10.0) >= 0.5)
        color.rgb *= weatherRatio;
    color.a *= weatherRatio;
    color.rgb = (half3)L2Fx_ApplyDistanceFog(
        color.rgb, IN.viewAbsZ, _L2FxDistanceFog, _SrcBlend, _DstBlend);
    color.rgb += (half3)(IN.debugData.xyz * (_DebugMeshOut * 1e-10));
    return color;
}

#endif
