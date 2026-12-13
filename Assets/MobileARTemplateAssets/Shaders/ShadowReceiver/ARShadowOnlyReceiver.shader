Shader "AR/ShadowOnlyReceiver"
{
    Properties
    {
        [HDR] _ShadowColor ("Shadow Color", Color) = (0, 0, 0, 1)
        _ShadowAlpha ("Shadow Opacity", Range(0, 1)) = 0.85
        _DepthBias ("AR Occlusion Depth Bias (m)", Range(0, 0.2)) = 0.05
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
        }

        Pass
        {
            Name "ShadowOnly"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            // AR environment depth can mark the detected floor as nearer than this coplanar
            // shadow overlay. Draw this shadow-only pass regardless of camera depth; object
            // renderers continue to use the regular AR occlusion path.
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            // Match the transparent ShadowReceiver Shader Graph. URP must sample the
            // main-light shadow map for this transparent receiver, not the opaque-only
            // screen-space shadow texture.
            #define _SURFACE_TYPE_TRANSPARENT 1

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShadowColor;
                half _ShadowAlpha;
                float _DepthBias;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
                float3 planeNormalWS = TransformObjectToWorldNormal(float3(0, 1, 0));
                float4 biasedPositionCS = TransformWorldToHClip(positionInputs.positionWS + planeNormalWS * _DepthBias);

                // Bias only the depth test. Keep screen position and world position unchanged so the shadow
                // remains on the detected surface while passing noisy AR environment depth.
                output.positionCS = positionInputs.positionCS;
                output.positionCS.z = (biasedPositionCS.z / biasedPositionCS.w) * output.positionCS.w;
                output.positionWS = positionInputs.positionWS;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                half shadowAttenuation = MainLightShadow(
                    shadowCoord,
                    input.positionWS,
                    half4(1.0h, 1.0h, 1.0h, 1.0h),
                    _MainLightOcclusionProbes);
                half shadowAmount = saturate(1.0h - shadowAttenuation);
                half alpha = shadowAmount * _ShadowAlpha * _ShadowColor.a;

                return half4(_ShadowColor.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
