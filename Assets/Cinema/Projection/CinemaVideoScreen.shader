Shader "Cinema/Video Screen"
{
    Properties
    {
        _VideoTex("Video", 2D) = "black" {}
        [HideInInspector] _ScreenBounds("Bounds", Vector) = (0,0,1,1)
        [HideInInspector] _PictureArea("Fit", Vector) = (1,1,0,0)
        [HideInInspector] _SourceArea("Source crop", Vector) = (1,1,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_VideoTex);
            SAMPLER(sampler_VideoTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _ScreenBounds;
            float4 _PictureArea;
            float4 _SourceArea;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = (input.positionOS.xy - _ScreenBounds.xy) / _ScreenBounds.zw;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = (input.uv - .5) / _PictureArea.xy + .5;
                if (any(uv < 0) || any(uv > 1)) return half4(0, 0, 0, 1);
                uv = uv * _SourceArea.xy + _SourceArea.zw;
                return SAMPLE_TEXTURE2D(_VideoTex, sampler_VideoTex, uv);
            }
            ENDHLSL
        }
    }
}
