// D3D9 FF Modulate2X + linear fog (mosque / terrain draws).
// Building: mesh UV, _L2StaticMeshAmbient.
// Floor:   world XZ / 128 UU, _L2TerrainAmbient.
// OB_Masked: _AlphaClip + _Cutoff. TwoSided: Cull Off.
// DepthPriming: DepthOnly / DepthNormalsOnly / ForwardOnly share GetVertexPositionInputs.
Shader "L2/World/StaticMeshModulate2X"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        _OpacityTex ("Opacity", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [Toggle] _L2FloorMode ("Floor (world UV + TerrainAmbient)", Float) = 0
        _L2WorldUvPerTileUu ("World UV tile size (UU)", Float) = 128
        [Toggle] _AlphaClip ("Alpha Clip (AlphaTest / OB_Masked)", Float) = 0
        _Cutoff ("Alpha Cutoff (AlphaRef / 255)", Range(0, 1)) = 0.5
        [HideInInspector] _UseSeparateOpacity ("Separate Opacity", Float) = 0
        [HideInInspector] _L2AlphaBlend ("Texture bAlphaTexture", Float) = 0
        [HideInInspector] _SrcBlend ("Source blend", Float) = 1
        [HideInInspector] _DstBlend ("Destination blend", Float) = 0
        [HideInInspector] _ZWrite ("Depth write", Float) = 1
        [HideInInspector] _L2HasSunMask ("L2 Sun Mask", Float) = 0
        [HideInInspector] _L2HasInstance ("StaticMeshInstance present", Float) = 1
        [HideInInspector] _L2SunAffect ("Actor bSunAffect", Float) = 0
        [HideInInspector] _L2UnlitFallback ("Unresolved no-instance lighting", Float) = 0
        [HideInInspector] _L2RejectedSunInstance ("Rejected instance uses half ambient", Float) = 0
        [HideInInspector] _L2ActorDiffuse ("Actor diffuse, flag 0x80 clear", Float) = 0
        [HideInInspector] _L2ActorDiffuseColor ("Actor diffuse byte/255", Color) = (1, 1, 1, 1)
        [HideInInspector] _L2InstanceColor ("Instance vertex color is Color0", Float) = 0
        [HideInInspector] _BasePanVector ("Diffuse TexPanner UV / second", Vector) = (0, 0, 0, 0)
        [HideInInspector] _BaseRotationEnabled ("Diffuse TexRotator", Float) = 0
        [HideInInspector] _BaseRotationRate ("Diffuse yaw radians / second", Float) = 0
        [HideInInspector] _BaseRotationPhase ("Diffuse yaw radians", Float) = 0
        [HideInInspector] _BaseRotationPivot ("Diffuse normalized pivot", Vector) = (0, 0, 0, 0)
        [HideInInspector] _OpacityRotationEnabled ("Opacity TexRotator", Float) = 0
        [HideInInspector] _OpacityRotationRate ("Opacity yaw radians / second", Float) = 0
        [HideInInspector] _OpacityRotationPhase ("Opacity yaw radians", Float) = 0
        [HideInInspector] _OpacityRotationPivot ("Opacity normalized pivot", Vector) = (0, 0, 0, 0)
        [HideInInspector] _MainTex ("BaseMap", 2D) = "white" {}
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "L2Modulate2XLighting.hlsl"

    TEXTURE2D(_BaseMap);
    SAMPLER(sampler_BaseMap);
    TEXTURE2D(_OpacityTex);
    SAMPLER(sampler_OpacityTex);

    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        float4 _BaseColor;
        float _Cull;
        float _L2FloorMode;
        float _L2WorldUvPerTileUu;
        float _AlphaClip;
        float _Cutoff;
        float _UseSeparateOpacity;
        float _L2AlphaBlend;
        float _L2HasSunMask;
        float _L2HasInstance;
        float _L2SunAffect;
        float _L2UnlitFallback;
        float _L2RejectedSunInstance;
        float _L2ActorDiffuse;
        float4 _L2ActorDiffuseColor;
        float _L2InstanceColor;
        float2 _BasePanVector;
        float _BaseRotationEnabled;
        float _BaseRotationRate;
        float _BaseRotationPhase;
        float2 _BaseRotationPivot;
        float _OpacityRotationEnabled;
        float _OpacityRotationRate;
        float _OpacityRotationPhase;
        float2 _OpacityRotationPivot;
    CBUFFER_END

    float2 L2_ModulateRotatedUv(float2 uv, float enabled, float rate, float phase, float2 pivot)
    {
        if (enabled <= 0.5)
            return uv;
        float units = fmod(trunc(_Time.y * rate), 65536.0);
        if (units < 0.0)
            units += 65536.0;
        float angle = phase + units * (2.0 * PI / 65536.0);
        float sine, cosine;
        sincos(angle, sine, cosine);
        float2 delta = uv - pivot;
        return float2(delta.x * cosine - delta.y * sine,
                      delta.x * sine + delta.y * cosine) + pivot;
    }

    half L2_SurfaceAlpha(half baseAlpha, float2 baseUv, float2 opacityUv)
    {
        return _UseSeparateOpacity > 0.5
            ? SAMPLE_TEXTURE2D(_OpacityTex, sampler_OpacityTex, opacityUv).a
            : baseAlpha;
    }

    void L2_AlphaClip(half baseAlpha, float2 baseUv, float2 opacityUv)
    {
        if (_AlphaClip > 0.5)
            clip(L2_SurfaceAlpha(baseAlpha, baseUv, opacityUv) - _Cutoff);
    }

    float2 L2_MeshUv(float2 uv)
    {
        // UE2 wraps TexPanner at TEXPANNER_PANMAX; repeat sampling makes the
        // normalized offset equivalent to frac(time * direction * PanRate).
        uv += frac(_Time.y * _BasePanVector);
        uv = L2_ModulateRotatedUv(uv, _BaseRotationEnabled, _BaseRotationRate,
                _BaseRotationPhase, _BaseRotationPivot);
        float4 st = _BaseMap_ST;
        if (abs(st.x) + abs(st.y) < 0.0001)
            st = float4(1, 1, 0, 0);
        return uv * st.xy + st.zw;
    }

    float2 L2_ModulateOpacityUv(float2 uv)
    {
        return L2_ModulateRotatedUv(uv, _OpacityRotationEnabled, _OpacityRotationRate,
                _OpacityRotationPhase, _OpacityRotationPivot);
    }
    ENDHLSL

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "UniversalMaterialType" = "Unlit"
            "IgnoreProjector" = "True"
        }

        Cull [_Cull]
        ZWrite [_ZWrite]
        ZTest LEqual
        Blend [_SrcBlend] [_DstBlend]

        Pass
        {
            Name "L2StaticMeshForwardOnly"
            Tags { "LightMode" = "UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 2.0
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float3 normalOS : NORMAL;
                float4 sunMask : TEXCOORD3;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                float viewAbsZ : TEXCOORD1;
                float3 sun : TEXCOORD2;
                float3 sunDebug : TEXCOORD3;
                float2 opacityUv : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posInputs.positionCS;
                OUT.opacityUv = L2_ModulateOpacityUv(IN.uv);

                if (_L2FloorMode > 0.5)
                {
                    float tileUu = max(_L2WorldUvPerTileUu, 1.0);
                    float2 worldUu = posInputs.positionWS.xz * 52.5;
                    OUT.uv = worldUu / tileUu;
                }
                else
                {
                    OUT.uv = L2_MeshUv(IN.uv);
                }

                float3 vtx = IN.color.rgb;
                if (_L2HasInstance > 0.5 && _L2InstanceColor <= 0.5
                    && max(max(vtx.r, vtx.g), vtx.b) < 0.001)
                    vtx = float3(1, 1, 1);
                OUT.color = float4(vtx, IN.color.a);
                OUT.sun = L2_StaticMeshMaskedSun(
                    IN.sunMask.x,
                    TransformObjectToWorldNormal(IN.normalOS));
                OUT.sunDebug = L2_StaticMeshSunDebugColor(IN.sunMask.x, OUT.sun);
                OUT.viewAbsZ = abs(posInputs.positionVS.z);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                L2_AlphaClip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a, IN.uv, IN.opacityUv);

                float3 rgb;
                if (_L2FloorMode > 0.5)
                {
                    rgb = L2_Modulate2XFog(tex.rgb * _BaseColor.rgb, IN.color.rgb, _L2TerrainAmbient.rgb, IN.viewAbsZ, _L2TerrainIntensity);
                }
                else
                {
                    float3 ambient = L2_OrWhite(_L2StaticMeshAmbient.rgb);
                    float3 color0;
                    if (_L2RejectedSunInstance > 0.5)
                    {
                        // sub_20960150 rejects the incompatible validated instance, then
                        // sees the original actor+0x268 ref and selects ambient >> 1.
                        color0 = ambient * 0.5;
                    }
                    else if (_L2UnlitFallback > 0.5)
                    {
                        // Explicit builder fallback only: no instance, omitted bSunAffect,
                        // no local-light stream. Color0=0.5 preserves albedo under Modulate2X.
                        color0 = float3(0.5, 0.5, 0.5);
                    }
                    else if (_L2HasSunMask > 0.5)
                    {
                        float3 localBase = _L2InstanceColor > 0.5 ? IN.color.rgb : float3(0, 0, 0);
                        color0 = saturate(localBase + ambient * 0.5 + IN.sun);
                    }
                    else if (_L2InstanceColor > 0.5)
                    {
                        // CalculateStaticMeshLighting writes local light to the vertex stream.
                        // The original vertex stage then adds GetStaticMeshAmbientColor >> 1.
                        color0 = saturate(IN.color.rgb + ambient * 0.5);
                    }
                    else if (_L2ActorDiffuse > 0.5)
                    {
                        // silen_statue, actor flag 0x80 clear. Logged bytes 249,249,249
                        // shifted right by 1. Modulate2X still multiplies by 2.
                        color0 = _L2ActorDiffuseColor.rgb;
                    }
                    else if (_L2HasInstance <= 0.5)
                    {
                        // Main-pass no-instance sun-aware branch:
                        // (StaticMeshAmbient >> 1) + trunc(HSVStaticMeshSunLight * 32).
                        // The non-sun self-light branch is rejected unless fallback is explicit.
                        color0 = _L2SunAffect > 0.5
                            ? L2_StaticMeshColor0(float3(0, 0, 0), ambient)
                            : float3(0, 0, 0);
                    }
                    else
                    {
                        color0 = saturate(IN.color.rgb * ambient * 0.5);
                    }
                    rgb = L2_LinearFog(L2_Modulate2X(tex.rgb * _BaseColor.rgb, color0), IN.viewAbsZ);
                    if (_L2SunMaskDebug > 0.5 && _L2HasSunMask > 0.5)
                        rgb = lerp(IN.sunDebug, tex.rgb * _BaseColor.rgb, 0.18);
                }

                half alpha = _L2AlphaBlend > 0.5
                    ? L2_SurfaceAlpha(tex.a, IN.uv, IN.opacityUv) * _BaseColor.a : 1;
                return half4(rgb, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma target 2.0
            #pragma multi_compile_instancing

            struct DepthAttrs
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 opacityUv : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            DepthVaryings DepthVert(DepthAttrs IN)
            {
                DepthVaryings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionCS = GetVertexPositionInputs(IN.positionOS.xyz).positionCS;
                OUT.uv = L2_MeshUv(IN.uv);
                OUT.opacityUv = L2_ModulateOpacityUv(IN.uv);
                return OUT;
            }

            half DepthFrag(DepthVaryings IN) : SV_Target
            {
                L2_AlphaClip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a, IN.uv, IN.opacityUv);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode" = "DepthNormalsOnly" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma target 2.0
            #pragma multi_compile_instancing

            struct DNAttrs
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DNVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float2 opacityUv : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            DNVaryings DepthNormalsVert(DNAttrs IN)
            {
                DNVaryings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionCS = GetVertexPositionInputs(IN.positionOS.xyz).positionCS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = L2_MeshUv(IN.uv);
                OUT.opacityUv = L2_ModulateOpacityUv(IN.uv);
                return OUT;
            }

            half4 DepthNormalsFrag(DNVaryings IN) : SV_Target
            {
                L2_AlphaClip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a, IN.uv, IN.opacityUv);
                float3 n = normalize(IN.normalWS);
                return half4(n * 0.5 + 0.5, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
