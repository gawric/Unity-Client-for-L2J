// UNR SkyZoneInfo BSP: unlit authored texels, camera-relative transform.
// Drawn by L2SkyRenderPass after world depth; all sky fragments stay at far plane.
Shader "L2/World/LocalSky"
{
    Properties
    {
        [MainTexture] _BaseMap ("Diffuse", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
        [HideInInspector] _SrcBlend ("Source Blend", Float) = 1
        [HideInInspector] _DstBlend ("Destination Blend", Float) = 0
        [HideInInspector] _MainTex ("BaseMap", 2D) = "white" {}
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Transparent"
            "UniversalMaterialType" = "Unlit"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "L2LocalSkyForwardOnly"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull [_Cull]
            ZWrite Off
            ZTest LEqual
            Blend [_SrcBlend] [_DstBlend]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 2.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float _Cull;
                float _SrcBlend;
                float _DstBlend;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetVertexPositionInputs(input.positionOS.xyz).positionCS;
#if UNITY_REVERSED_Z
                output.positionCS.z = UNITY_RAW_FAR_CLIP_VALUE;
#else
                output.positionCS.z = output.positionCS.w;
#endif
                float4 st = _BaseMap_ST;
                if (abs(st.x) + abs(st.y) < 0.0001)
                    st = float4(1, 1, 0, 0);
                output.uv = input.uv * st.xy + st.zw;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 diffuse = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                return half4(diffuse.rgb * _BaseColor.rgb, diffuse.a * _BaseColor.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
