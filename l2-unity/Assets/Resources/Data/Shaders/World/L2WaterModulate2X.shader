// D3D9 FF water. Default: the Ertheia sheet captured in 16_24.
// _L2UseTexPanner: original StaticMesh Shader -> TexPanner -> Texture chain,
// with actor Color0/masks, original opacity and a separate transparent pass.
// The two paths deliberately retain their original texture-stage formulas.
Shader "L2/World/WaterModulate2X"
{
    Properties
    {
        [MainTexture] _BaseMap ("StaticMesh Diffuse", 2D) = "white" {}
        _WaterMap ("Ocean atlas (20 frames)", 2D) = "white" {}
        _DetailMap ("base1", 2D) = "white" {}
        [Toggle] _L2UseTexPanner ("Original StaticMesh material path", Float) = 0
        _L2PanVector ("TexPanner UV velocity", Vector) = (0, 0, 0, 0)
        _AnimNextFrames ("UTexture.AnimNext frames", 2DArray) = "" {}
        _AnimNextFrameCount ("AnimNext frame count", Float) = 0
        _AnimNextFrameRate ("AnimNext frames per second", Float) = 0
        [Toggle] _AnimNextOneTime ("AnimNext one-time playback", Float) = 0
        _L2Opacity ("Original ConstantColor alpha", Range(0, 1)) = 1
        [Toggle] _L2ZWrite ("Original ZWrite", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0
        [HideInInspector] _SrcBlend ("Original source blend", Float) = 5
        [HideInInspector] _DstBlend ("Original destination blend", Float) = 10
        [HideInInspector] _L2AdditiveFog ("Brighten fog fades to black", Float) = 0
        [HideInInspector] _L2HasSunMask ("L2 Sun Mask", Float) = 0
        [HideInInspector] _L2HasInstance ("StaticMeshInstance present", Float) = 1
        [HideInInspector] _L2SunAffect ("Actor bSunAffect", Float) = 0
        [HideInInspector] _L2UnlitFallback ("Unresolved no-instance lighting", Float) = 0
        [HideInInspector] _L2RejectedSunInstance ("Rejected instance uses half ambient", Float) = 0
        [HideInInspector] _L2ActorDiffuse ("Actor diffuse", Float) = 0
        [HideInInspector] _L2ActorDiffuseColor ("Actor diffuse byte/255", Color) = (1, 1, 1, 1)
        [HideInInspector] _L2InstanceColor ("Instance vertex color is Color0", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "UniversalMaterialType" = "Unlit"
            "IgnoreProjector" = "True"
        }

        Cull [_Cull]
        ZWrite [_L2ZWrite]
        ZTest LEqual
        Blend [_SrcBlend] [_DstBlend]
        ColorMask RGBA

        Pass
        {
            Name "L2WaterForwardOnly"
            Tags { "LightMode" = "UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "L2WaterCommon.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float3 normalOS : NORMAL;
                float4 sunMask : TEXCOORD3;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 sheetUv : TEXCOORD0;
                float viewAbsZ : TEXCOORD1;
                float2 meshUv : TEXCOORD2;
                float3 sun : TEXCOORD3;
                float4 color : COLOR;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posInputs.positionCS;
                float2 uv = L2_WaterSheetUv(posInputs.positionWS);
                OUT.sheetUv = uv * _WaterMap_ST.xy + _WaterMap_ST.zw;
                float4 st = _BaseMap_ST;
                if (abs(st.x) + abs(st.y) < 0.0001)
                    st = float4(1, 1, 0, 0);
                OUT.meshUv = IN.uv * st.xy + st.zw;
                OUT.viewAbsZ = abs(posInputs.positionVS.z);
                OUT.color = IN.color;
                OUT.sun = L2_StaticMeshMaskedSun(
                    IN.sunMask.x, TransformObjectToWorldNormal(IN.normalOS));
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float time = _Time.y;
                if (_L2UseTexPanner > 0.5)
                {
                    float2 uv = IN.meshUv + _L2PanVector.xy * time;
                    half4 tex = L2_WaterStaticSample(uv, time);
                    float3 color0 = L2_WaterStaticColor0(IN.color.rgb, IN.sun);
                    float3 rgb = L2_WaterStaticFog(
                        L2_Modulate2X(tex.rgb, color0), IN.viewAbsZ);
                    return half4(rgb, tex.a * (half)_L2Opacity);
                }

                // Each Ertheia sheet owns UV 0-1. Pan and the 22.5 deg rotator
                // run inside that tile. Rotating the raw world UV spins every
                // wave around one point and draws the petal across the sea.
                float2 local = IN.sheetUv - floor(IN.sheetUv);
                float2 uv0 = L2_WaterAtlasUv(L2_WaterRotate(L2_WaterOceanS(local, time)), time);
                float2 uv1 = L2_WaterAtlasUv(L2_WaterOscillator0(local, time), time);
                half4 c0 = SAMPLE_TEXTURE2D(_WaterMap, sampler_WaterMap, uv0);
                half4 c1 = SAMPLE_TEXTURE2D(_WaterMap, sampler_WaterMap, uv1);
                half4 baseMap = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, float2(0.5, 0.5));
                half4 water = L2_WaterCombine(c0, c1, baseMap, c1, L2_WaterFactor());
                clip(water.a - (half)_Cutoff - 1e-5);
                float3 rgb = L2_LinearFog(water.rgb, IN.viewAbsZ);
                return half4(rgb, water.a);
            }
            ENDHLSL
        }

        // StaticMesh water is transparent: do not include it in opaque depth or
        // normals. These passes preserve the original sheet's depth behavior.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma target 3.5
            #include "L2WaterCommon.hlsl"

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
            };

            float4 DepthVert(DepthAttributes IN) : SV_POSITION
            {
                return GetVertexPositionInputs(IN.positionOS.xyz).positionCS;
            }

            half4 DepthFrag() : SV_Target
            {
                clip(-_L2UseTexPanner);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode" = "DepthNormalsOnly" }

            HLSLPROGRAM
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma target 3.5
            #include "L2WaterCommon.hlsl"

            struct DepthNormalsAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct DepthNormalsVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            DepthNormalsVaryings DepthNormalsVert(DepthNormalsAttributes IN)
            {
                DepthNormalsVaryings OUT;
                OUT.positionCS = GetVertexPositionInputs(IN.positionOS.xyz).positionCS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            half4 DepthNormalsFrag(DepthNormalsVaryings IN) : SV_Target
            {
                clip(-_L2UseTexPanner);
                float3 normal = normalize(IN.normalWS);
                return half4(normal * 0.5 + 0.5, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
