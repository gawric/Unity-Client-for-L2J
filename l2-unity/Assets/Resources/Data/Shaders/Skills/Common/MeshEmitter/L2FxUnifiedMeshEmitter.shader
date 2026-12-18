Shader "L2/Effects/MeshEmitter"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        [NoScaleOffset] _AnimNextFrames ("UTexture.AnimNext Frames", 2DArray) = "" {}
        _AnimNextFrameCount ("AnimNext Frame Count", Float) = 0
        _AnimNextFrameRate ("AnimNext Frame Rate", Float) = 0
        [Toggle] _AnimNextOneTime ("AnimNext One-Time Clamp", Float) = 0
        // Empty default: do not use "white". Unity would bind UnityWhite (sRGB) on t1
        // even when the material leaves this slot empty.
        _SecondTex ("Second Texture (D3D9 t1)", 2D) = "" {}
        [Toggle(_USE_SECOND_TEX)] _UseSecondTex ("Use Second Tex MODULATE2X", Float) = 0
        _StartTime ("Start Time", Float) = 0
        _Seed ("Seed", Float) = 0
        _InitialDelayRange ("Initial Delay Min Max", Vector) = (0, 0, 0, 0)
        _LifetimeRange ("Lifetime Min Max", Vector) = (1, 1, 0, 0)
        [Toggle] _UseManualAge ("Use Manual Age", Float) = 0
        _ManualAge ("Manual Age sec", Float) = 0

        [Enum(None,0,ZOnly,1,XYZ,2,LocationRange,3)] _SpawnMode ("Spawn Mode", Float) = 0
        [Toggle] _FullTlsShape ("PTLS Polar Spawn", Float) = 0
        [Enum(Box,0,Sphere,1,Polar,2)] _HeLocationShape ("HE Location Shape", Float) = 0
        [Toggle] _UseRevolution ("UseRevolution", Float) = 0
        _RevolutionCenterOffsetRangeXUc ("Revolution Center X Min Max", Vector) = (0, 0, 0, 0)
        _RevolutionCenterOffsetRangeYUc ("Revolution Center Y Min Max", Vector) = (0, 0, 0, 0)
        _RevolutionCenterOffsetRangeZUc ("Revolution Center Z Min Max", Vector) = (0, 0, 0, 0)
        _RevolutionsPerSecondRangeXUc ("Revolution RPS X Min Max", Vector) = (0, 0, 0, 0)
        _RevolutionsPerSecondRangeYUc ("Revolution RPS Y Min Max", Vector) = (0, 0, 0, 0)
        _RevolutionsPerSecondRangeZUc ("Revolution RPS Z Min Max", Vector) = (0, 0, 0, 0)
        [Toggle] _UseRevolutionScale ("Use RevolutionScale", Float) = 0
        _RevolutionScaleRepeats ("RevolutionScale Repeats", Float) = 0
        _RevolutionScaleCount ("RevolutionScale Key Count", Float) = 1
        _RevolutionScaleKey0 ("RevolutionScale Key 0", Vector) = (0, 1, 1, 1)
        _RevolutionScaleKey1 ("RevolutionScale Key 1", Vector) = (1, 1, 1, 1)
        _RevolutionScaleKey2 ("RevolutionScale Key 2", Vector) = (1, 1, 1, 1)
        _RevolutionScaleKey3 ("RevolutionScale Key 3", Vector) = (1, 1, 1, 1)
        _RevolutionScaleKey4 ("RevolutionScale Key 4", Vector) = (1, 1, 1, 1)
        _RevolutionScaleKey5 ("RevolutionScale Key 5", Vector) = (1, 1, 1, 1)
        _RevolutionScaleKey6 ("RevolutionScale Key 6", Vector) = (1, 1, 1, 1)
        _SphereRadiusRangeUc ("Sphere Radius Min Max", Vector) = (0, 0, 0, 0)
        [Enum(None,0,StartPositionAndOwner,1,OwnerAndStartPosition,2)] _PtvdMode ("GetVelocityDirectionFrom", Float) = 0
        [Enum(None,0,Ballistic,1,Drag,2)] _MotionMode ("Motion Mode", Float) = 0
        [Enum(Regular,0,PTRS_Actor,1)] _TransformMode ("Transform Mode", Float) = 0
        [Enum(Uniform,0,XYPlusZ,1,XYZ,2,UniformRange,3)] _SizeMode ("Size Mode", Float) = 0
        [Enum(Uc,0,Ue,1)] _OffsetSource ("Offset Property Source", Float) = 0
        [Enum(Vector,0,Ranges,1)] _SpinSpsMode ("Spin SPS Source", Float) = 0

        _L2FxWorldCalibration ("World Calibration K", Float) = 1.8
        [Toggle] _L2FxMapCoordinates ("L2Unpacker Map Coordinates UE(Y,Z,X)", Float) = 0
        _StartSize ("StartSize Uniform", Float) = 1
        _StartSizeRange ("StartSize Uniform Min Max", Vector) = (1, 1, 0, 0)
        _StartSizeXY ("StartSize XY", Float) = 1
        _StartSizeZRange ("StartSize Z Min Max", Vector) = (1, 1, 0, 0)
        _StartSizeRangeXUc ("StartSize X Min Max", Vector) = (1, 1, 0, 0)
        _StartSizeRangeYUc ("StartSize Y Min Max", Vector) = (1, 1, 0, 0)
        _StartSizeRangeZUc ("StartSize Z Min Max", Vector) = (1, 1, 0, 0)
        [Toggle] _UseSizeScale ("Use SizeScale", Float) = 0
        _SizeKeyCount ("Size Key Count", Float) = 2
        _SizeKey0 ("Size Key 0 Time Size", Vector) = (0, 1, 0, 0)
        _SizeKey1 ("Size Key 1 Time Size", Vector) = (1, 1, 0, 0)
        _SizeKey2 ("Size Key 2 Time Size", Vector) = (1, 1, 0, 0)
        _SizeKey3 ("Size Key 3 Time Size", Vector) = (1, 1, 0, 0)
        _SizeKey4 ("Size Key 4 Time Size", Vector) = (1, 1, 0, 0)

        _StartLocationOffsetUc ("StartLocationOffset UC XYZ", Vector) = (0, 0, 0, 0)
        _StartLocationOffsetUe ("StartLocationOffset UE XYZ", Vector) = (0, 0, 0, 0)
        _StartLocationZRangeUU ("StartLocation Z Min Max", Vector) = (0, 0, 0, 0)
        _StartLocationRangeXUc ("StartLocation X Min Max", Vector) = (0, 0, 0, 0)
        _StartLocationRangeYUc ("StartLocation Y Min Max", Vector) = (0, 0, 0, 0)
        _StartLocationRangeZUc ("StartLocation Z Min Max", Vector) = (0, 0, 0, 0)
        _PolarThetaRangeUc ("Polar Theta Min Max", Vector) = (0, 360, 0, 0)
        _PolarPhiRangeUc ("Polar Phi Min Max", Vector) = (0, 180, 0, 0)
        _PolarRadiusRangeUc ("Polar Radius UU Min Max", Vector) = (0, 0, 0, 0)
        _StartVelocityZRangeUU ("StartVelocity Z Min Max", Vector) = (0, 0, 0, 0)
        _StartVelocityRangeXUc ("StartVelocity X Min Max", Vector) = (0, 0, 0, 0)
        _StartVelocityRangeYUc ("StartVelocity Y Min Max", Vector) = (0, 0, 0, 0)
        _StartVelocityRangeZUc ("StartVelocity Z Min Max", Vector) = (0, 0, 0, 0)
        _AccelerationUc ("Acceleration UC XYZ", Vector) = (0, 0, 0, 0)
        _VelocityLossRangeUc ("VelocityLoss UC XYZ", Vector) = (0, 0, 0, 0)
        [Enum(Independent,0,Relative,1,Absolute,2,RelativeRotation,3,Spray,4,RelativePosition,5,ScreenAbsolute,6,ScreenRelative,7)] _CoordinateSystem ("CoordinateSystem", Float) = 1
        [Toggle] _IndependentSprayAccel ("IndependentSprayAccel", Float) = 0
        _MaxAbsVelocityUc ("MaxAbsVelocity XYZ", Vector) = (10000, 10000, 10000, 0)
        [Toggle] _UseVelocityScale ("Use VelocityScale", Float) = 0
        _VelocityScaleRepeats ("VelocityScale Repeats", Float) = 0
        _VelocityScaleCount ("VelocityScale Key Count", Float) = 1
        _VelocityScaleKey0 ("VelocityScale Key 0", Vector) = (0, 1, 1, 1)
        _VelocityScaleKey1 ("VelocityScale Key 1", Vector) = (1, 1, 1, 1)
        _VelocityScaleKey2 ("VelocityScale Key 2", Vector) = (1, 1, 1, 1)
        _VelocityScaleKey3 ("VelocityScale Key 3", Vector) = (1, 1, 1, 1)
        _VelocityScaleKey4 ("VelocityScale Key 4", Vector) = (1, 1, 1, 1)
        _VelocityScaleKey5 ("VelocityScale Key 5", Vector) = (1, 1, 1, 1)
        _VelocityScaleKey6 ("VelocityScale Key 6", Vector) = (1, 1, 1, 1)
        _MeshSpawnRandStateBits ("Mesh Spawn appRand TLS", Float) = 0

        [Toggle] _SpinParticles ("SpinParticles", Float) = 0
        _StartSpinYawRangeUc ("StartSpin Yaw Min Max", Vector) = (0, 0, 0, 0)
        _StartSpinPitchRangeUc ("StartSpin Pitch Min Max", Vector) = (0, 0, 0, 0)
        _StartSpinRollRangeUc ("StartSpin Roll Min Max", Vector) = (0, 0, 0, 0)
        _SpsYawPitchRollUc ("SPS Yaw Pitch Roll", Vector) = (0, 0, 0, 0)
        _SpsYawRangeUc ("SPS Yaw Min Max", Vector) = (0, 0, 0, 0)
        _SpsPitchRangeUc ("SPS Pitch Min Max", Vector) = (0, 0, 0, 0)
        _SpsRollRangeUc ("SPS Roll Min Max", Vector) = (0, 0, 0, 0)
        _SpinCCWorCW ("Spin Direction XYZ", Vector) = (0.5, 0.5, 0.5, 0)
        _StartSpinRandStateBits ("StartSpin appRand TLS", Float) = 0

        _ColorMultiplier ("ColorMultiplier RGB", Vector) = (1, 1, 1, 0)
        _ColorMulMin ("ColorMultiplier Min RGB", Vector) = (1, 1, 1, 0)
        _ColorMulMax ("ColorMultiplier Max RGB", Vector) = (1, 1, 1, 0)
        _ColorScaleRepeats ("ColorScale Repeats", Float) = 0
        _ColorScaleCount ("ColorScale Key Count", Float) = 1
        _ColorKey0 ("Color Key 0", Color) = (1, 1, 1, 1)
        _ColorKey1Time ("Color Key 1 Time", Float) = 1
        _ColorKey1 ("Color Key 1", Color) = (1, 1, 1, 1)
        _ColorKey2Time ("Color Key 2 Time", Float) = 1
        _ColorKey2 ("Color Key 2", Color) = (1, 1, 1, 1)
        _ColorKey3Time ("Color Key 3 Time", Float) = 1
        _ColorKey3 ("Color Key 3", Color) = (1, 1, 1, 1)
        _ColorKey4Time ("Color Key 4 Time", Float) = 1
        _ColorKey4 ("Color Key 4", Color) = (1, 1, 1, 1)
        _ColorKey5Time ("Color Key 5 Time", Float) = 1
        _ColorKey5 ("Color Key 5", Color) = (1, 1, 1, 1)
        _ColorKey6Time ("Color Key 6 Time", Float) = 1
        _ColorKey6 ("Color Key 6", Color) = (1, 1, 1, 1)
        _ColorKey7Time ("Color Key 7 Time", Float) = 1
        _ColorKey7 ("Color Key 7", Color) = (1, 1, 1, 1)
        _ColorKey8Time ("Color Key 8 Time", Float) = 1
        _ColorKey8 ("Color Key 8", Color) = (1, 1, 1, 1)
        _ColorKey9Time ("Color Key 9 Time", Float) = 1
        _ColorKey9 ("Color Key 9", Color) = (1, 1, 1, 1)
        _ColorKey10Time ("Color Key 10 Time", Float) = 1
        _ColorKey10 ("Color Key 10", Color) = (1, 1, 1, 1)
        _ColorKey11Time ("Color Key 11 Time", Float) = 1
        _ColorKey11 ("Color Key 11", Color) = (1, 1, 1, 1)
        _ColorKey12Time ("Color Key 12 Time", Float) = 1
        _ColorKey12 ("Color Key 12", Color) = (1, 1, 1, 1)
        _ColorKey13Time ("Color Key 13 Time", Float) = 1
        _ColorKey13 ("Color Key 13", Color) = (1, 1, 1, 1)
        _ColorKey14Time ("Color Key 14 Time", Float) = 1
        _ColorKey14 ("Color Key 14", Color) = (1, 1, 1, 1)
        _ColorKey15Time ("Color Key 15 Time", Float) = 1
        _ColorKey15 ("Color Key 15", Color) = (1, 1, 1, 1)
        [Toggle] _FadeIn ("FadeIn", Float) = 0
        _FadeInEndTime ("FadeIn End Time", Float) = 0
        [Toggle] _FadeOut ("FadeOut", Float) = 0
        _FadeOutStartTime ("FadeOut Start Time", Float) = 0
        [Toggle] _ColorFadeAlphaBlend ("ColorFade AlphaBlend", Float) = 0
        _Opacity ("Opacity", Range(0, 2)) = 1
        _OpacityRatio ("Weather Time Opacity", Range(0, 1)) = 1
        [Toggle] _L2FxDistanceFog ("Original Map Distance Fog", Float) = 0
        _RgbBoost ("RGB Boost", Range(0, 16)) = 1
        [Toggle] _L2SpriteColorGammaToLinear ("Color Gamma To Linear", Float) = 0
        [Toggle] _IgnoreMainTexAlpha ("Ignore Texture Alpha", Float) = 0
        _TextureFactor ("Texture Factor (D3D TFactor)", Color) = (1, 1, 1, 1)
        _TextureContrast ("Texture Contrast", Range(0, 1)) = 1
        _TextureFloor ("Texture Dark Floor", Range(0, 1)) = 0
        _AlphaClipThreshold ("Alpha Clip Threshold (-1 off)", Float) = -1
        [Toggle] _DebugMeshOut ("Debug Mesh Output", Float) = 0
        [Toggle] _ExpandShaderBounds ("Expand CPU Bounds For Vertex Motion", Float) = 0
        [Toggle] _VertMeshAnimEnable ("VertMesh GetFrame Anim", Float) = 0
        _VertMeshFramePosTex ("VertMesh Frame Positions VAT", 2D) = "black" {}
        _VertMeshFrameCount ("VertMesh Frame Count", Float) = 0
        _VertMeshSeqRate ("VertMesh Seq Rate", Float) = 30

        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 0
        [Toggle] _ZWrite ("ZWrite", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
    }

    // URP Deferred (URP_Renderer RenderingMode=2, DepthPriming=On):
    // Unlit Queue=Geometry + LightMode=UniversalForward is skipped (no GBuffer/DepthOnly).
    // Mesh + texture look missing. Do not convert MeshEmitter to SpriteEmitter as a workaround.
    // Required tags: Queue/RenderType=Transparent, UniversalMaterialType=Unlit,
    // LightMode=UniversalForwardOnly. Same rule for item DropMesh (L2DropMeshMasked).
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "UniversalMaterialType" = "Unlit"
            "L2FxGpuInstancing" = "On"
        }

        Blend [_SrcBlend] [_DstBlend]
        ZWrite [_ZWrite]
        ZTest [_ZTest]
        Cull [_Cull]

        Pass
        {
            Name "UnifiedMeshForwardOnly"
            Tags { "LightMode" = "UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ _USE_SECOND_TEX
            #include "L2FxUnifiedMeshEmitter.Pass.hlsl"
            ENDHLSL
        }
    }
    FallBack Off
}
