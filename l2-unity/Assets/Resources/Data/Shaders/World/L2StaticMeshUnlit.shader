// UE2 Shader SelfIllumination main pass and bitmap-masked Specular second pass.
// No Color0, sunlight, Modulate2X or Unity lighting is applied to these draws.
// Main:   SelfIllumination.rgb, Opacity.a, usually SrcAlpha/OneMinusSrcAlpha.
// Second: Specular.rgb, SpecularityMask.a, SrcAlpha/One; additive fog fades to black.
Shader "L2/World/StaticMeshUnlit"
{
    Properties
    {
        [MainTexture] _BaseMap ("SelfIllumination / Specular", 2D) = "white" {}
        _OpacityTex ("Opacity / SpecularityMask", 2D) = "white" {}
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [Toggle] _UseSeparateOpacity ("Use separate opacity texture", Float) = 0
        _Opacity ("Constant opacity", Range(0, 1)) = 1
        [Toggle] _AlphaClip ("Alpha Clip (OB_Masked)", Float) = 0
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
        [HideInInspector] _SrcBlend ("Source blend", Float) = 5
        [HideInInspector] _DstBlend ("Destination blend", Float) = 10
        [HideInInspector] _ZWrite ("Depth write", Float) = 0
        [HideInInspector] _L2AdditiveFog ("Additive fog fades to black", Float) = 0
        [HideInInspector] _FadeEnabled ("UE2 FadeColor", Float) = 0
        [HideInInspector] _FadeColor1 ("Fade Color1", Color) = (0, 0, 0, 0)
        [HideInInspector] _FadeColor2 ("Fade Color2", Color) = (0, 0, 0, 0)
        [HideInInspector] _FadePeriod ("Fade Period", Float) = 1
        [HideInInspector] _FadePhase ("Fade Phase", Float) = 0
        [HideInInspector] _FadeType ("Color Fade Type", Float) = 0
        [HideInInspector] _BasePanVector ("Base TexPanner UV / second", Vector) = (0, 0, 0, 0)
        [HideInInspector] _OpacityPanVector ("Opacity TexPanner UV / second", Vector) = (0, 0, 0, 0)
        [HideInInspector] _BaseRotationEnabled ("Base TexRotator", Float) = 0
        [HideInInspector] _BaseRotationRate ("Base yaw radians / second", Float) = 0
        [HideInInspector] _BaseRotationPhase ("Base yaw radians", Float) = 0
        [HideInInspector] _BaseRotationPivot ("Base normalized pivot", Vector) = (0, 0, 0, 0)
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
        float _Cull;
        float _UseSeparateOpacity;
        float _Opacity;
        float _AlphaClip;
        float _Cutoff;
        float _L2AdditiveFog;
        float _FadeEnabled;
        float4 _FadeColor1;
        float4 _FadeColor2;
        float _FadePeriod;
        float _FadePhase;
        float _FadeType;
        float2 _BasePanVector;
        float2 _OpacityPanVector;
        float _BaseRotationEnabled;
        float _BaseRotationRate;
        float _BaseRotationPhase;
        float2 _BaseRotationPivot;
        float _OpacityRotationEnabled;
        float _OpacityRotationRate;
        float _OpacityRotationPhase;
        float2 _OpacityRotationPivot;
    CBUFFER_END

    float2 L2_PannedUv(float2 uv, float2 velocity)
    {
        // Unreal wraps du/dv after TEXPANNER_PANMAX. In normalized UV this is
        // exactly frac(time * PanRate * direction), with repeat sampling.
        return uv + frac(_Time.y * velocity);
    }

    float2 L2_RotatedUv(float2 uv, float enabled, float rate, float phase, float2 pivot)
    {
        if (enabled <= 0.5)
            return uv;
        // FRotator operator* truncates to integer Unreal units, then wraps at 65536.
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

    float2 L2_UnlitBaseUv(float2 uv)
    {
        uv = L2_PannedUv(uv, _BasePanVector);
        uv = L2_RotatedUv(uv, _BaseRotationEnabled, _BaseRotationRate,
                _BaseRotationPhase, _BaseRotationPivot);
        float4 st = _BaseMap_ST;
        if (abs(st.x) + abs(st.y) < 0.0001)
            st = float4(1, 1, 0, 0);
        return uv * st.xy + st.zw;
    }

    float2 L2_UnlitOpacityUv(float2 uv)
    {
        uv = L2_PannedUv(uv, _OpacityPanVector);
        return L2_RotatedUv(uv, _OpacityRotationEnabled, _OpacityRotationRate,
                _OpacityRotationPhase, _OpacityRotationPivot);
    }

    half3 L2_FadeRgb()
    {
        float time = (_Time.y + _FadePhase) / max(_FadePeriod, 0.000001);
        float percent;
        if (_FadeType > 0.5)
        {
            percent = 0.5 + cos(time * PI * 0.5) * 0.5;
        }
        else
        {
            float cycle = floor(time);
            float fraction = time - cycle;
            percent = fmod(cycle, 2.0) > 0.5 ? fraction : 1.0 - fraction;
        }
        return _FadeColor1.rgb * percent + _FadeColor2.rgb * (1.0 - percent);
    }

    half4 L2_UnlitSample(float2 uv, float2 opacityUv)
    {
        half4 baseColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
        half3 rgb = _FadeEnabled > 0.5 ? L2_FadeRgb() : baseColor.rgb;
        half alpha = _UseSeparateOpacity > 0.5
            ? SAMPLE_TEXTURE2D(_OpacityTex, sampler_OpacityTex, opacityUv).a
            : baseColor.a;
        return half4(rgb, alpha * saturate(_Opacity));
    }

    void L2_UnlitAlphaClip(half alpha)
    {
        if (_AlphaClip > 0.5)
            clip(alpha - _Cutoff);
    }

    float3 L2_UnlitFog(float3 rgb, float viewAbsZ)
    {
        if (_L2AdditiveFog <= 0.5)
            return L2_LinearFog(rgb, viewAbsZ);
        if (_L2FogEnable > 0.5)
        {
            float fogEnd = _L2FogEnd > 0.0 ? _L2FogEnd : (12288.0 / 52.5);
            float fogScale = _L2FogScale > 0.0 ? _L2FogScale : (52.5 / 8192.0);
            rgb *= saturate((fogEnd - viewAbsZ) * fogScale);
        }
        return rgb;
    }
    ENDHLSL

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
        ZWrite [_ZWrite]
        ZTest LEqual
        Blend [_SrcBlend] [_DstBlend]

        Pass
        {
            Name "L2StaticMeshUnlitForwardOnly"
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
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float viewAbsZ : TEXCOORD1;
                float2 opacityUv : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posInputs.positionCS;
                OUT.uv = L2_UnlitBaseUv(IN.uv);
                OUT.opacityUv = L2_UnlitOpacityUv(IN.uv);
                OUT.viewAbsZ = abs(posInputs.positionVS.z);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half4 color = L2_UnlitSample(IN.uv, IN.opacityUv);
                L2_UnlitAlphaClip(color.a);
                color.rgb = L2_UnlitFog(color.rgb, IN.viewAbsZ);
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite [_ZWrite]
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
                OUT.uv = L2_UnlitBaseUv(IN.uv);
                OUT.opacityUv = L2_UnlitOpacityUv(IN.uv);
                return OUT;
            }

            half DepthFrag(DepthVaryings IN) : SV_Target
            {
                L2_UnlitAlphaClip(L2_UnlitSample(IN.uv, IN.opacityUv).a);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode" = "DepthNormalsOnly" }
            ZWrite [_ZWrite]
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
                OUT.uv = L2_UnlitBaseUv(IN.uv);
                OUT.opacityUv = L2_UnlitOpacityUv(IN.uv);
                return OUT;
            }

            half4 DepthNormalsFrag(DNVaryings IN) : SV_Target
            {
                L2_UnlitAlphaClip(L2_UnlitSample(IN.uv, IN.opacityUv).a);
                float3 n = normalize(IN.normalWS);
                return half4(n * 0.5 + 0.5, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
