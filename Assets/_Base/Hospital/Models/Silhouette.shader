// 함정에 걸린 사람을 벽 너머로도 보이게 그린다. 가장자리가 밝다.
Shader "HaemulBibim/Silhouette"
{
    Properties
    {
        [HDR] _Color ("색", Color) = (3, 0.25, 0.1, 1)
        _Fill ("안쪽 진하기", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+100" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZTest Always
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Fill;
            CBUFFER_END

            struct Attributes { float4 position : POSITION; float3 normal : NORMAL; };
            struct Varyings { float4 position : SV_POSITION; float3 normal : TEXCOORD0; float3 view : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.position.xyz);
                output.position = TransformWorldToHClip(world);
                output.normal = TransformObjectToWorldNormal(input.normal);
                output.view = GetWorldSpaceViewDir(world);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half rim = 1 - saturate(dot(normalize(input.normal), normalize(input.view)));
                half pulse = 0.75 + 0.25 * sin(_Time.y * 9);
                return half4(_Color.rgb * (0.35 + rim) * pulse, saturate(_Fill + rim * 0.8));
            }
            ENDHLSL
        }
    }
}
