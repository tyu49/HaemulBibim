// GGM_Horse의 HorseRace/FireTrail을 빌드된 셰이더에서 되살린 것. 파티클을 중심에서 키우고 둥글게 번지는 빛으로 그린다.
Shader "HorseRace/FireTrail"
{
    Properties
    {
        _FireSize ("Fire Size", Range(0, 5)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _FireSize;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 uv : TEXCOORD0;
                float3 center : TEXCOORD1;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS = input.center + (positionWS - input.center) * max(_FireSize, 0);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv.xy;
                output.color = input.color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half glow = max(1 - length(input.uv * 2 - 1), 0);
                return half4(input.color.rgb * 1.6, glow * glow * input.color.a);
            }
            ENDHLSL
        }
    }
}
