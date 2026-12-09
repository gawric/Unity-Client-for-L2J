Shader "Hidden/L2/FxRefractionComposite"
{
    Properties
    {
        [NoScaleOffset] _L2RefractionField ("Refraction Field", 2D) = "black" {}
        [NoScaleOffset] _L2RefractionRegion ("Refraction Region", 2D) = "white" {}
        _L2RefractionScale ("Refraction UV Scale", Vector) = (0.06, 0.06, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Name "L2LargeRefractionComposite"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragComposite

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            TEXTURE2D_X(_L2RefractionField);
            TEXTURE2D_X(_L2RefractionRegion);
            float4 _L2RefractionScale;

            half4 FragComposite(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                half4 field = SAMPLE_TEXTURE2D_X(
                    _L2RefractionField, sampler_LinearClamp, uv);
                half4 original = SAMPLE_TEXTURE2D_X(
                    _BlitTexture, sampler_LinearClamp, uv);
                half originalRegion = SAMPLE_TEXTURE2D_X(
                    _L2RefractionRegion, sampler_LinearClamp, uv).r;

                // High Elf full-screen pixel shader. field.b is the coverage
                // written by texture*vertexColor and SrcAlpha/InvSrcAlpha.
                // Mode 2 supplies 0.06 directly (no PerformanceMode 0.1 factor).
                float2 distortedUv = uv + uv * (field.rg - 0.5h)
                    * (field.b * (half2)_L2RefractionScale.xy);
                half4 distorted = SAMPLE_TEXTURE2D_X(
                    _BlitTexture, sampler_LinearClamp, distortedUv);
                half distortedRegion = SAMPLE_TEXTURE2D_X(
                    _L2RefractionRegion, sampler_LinearClamp, distortedUv).r;

                // Native alpha-region logic, with a dedicated R8 target instead
                // of camera alpha: 0 = refract, 1 = preserve the original scene.
                half3 mixed = lerp(distorted.rgb, original.rgb, distortedRegion);
                half3 result = originalRegion > 0.0h ? original.rgb : mixed;
                return half4(result, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
