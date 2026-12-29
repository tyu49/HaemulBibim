// 원본의 볼류메트릭 안개에서 빛 기여를 뺀 부분. 높이에 따라 옅어지는 안개가 뒤쪽 색을 최대 10%쯤 어둡게 한다.
// 공용 렌더러 설정을 건드리지 않으려고 경주 카메라 앞의 Quad로 그린다.
Shader "HorseRace/HeightFog"
{
    Properties
    {
        _BaseHeight("안개가 가장 짙은 높이", Float) = 0
        _MaximumHeight("안개가 사라지는 높이", Float) = 50
        _Density("농도", Range(0, 1)) = 0.2
        _AttenuationDistance("감쇠 거리", Float) = 128
        _Distance("최대 거리", Float) = 64
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+900" "RenderType" = "Transparent" }
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            Blend Zero SrcAlpha, Zero One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _BaseHeight, _MaximumHeight, _Density, _AttenuationDistance, _Distance;
            CBUFFER_END

            float4 Vert(float4 positionOS : POSITION) : SV_POSITION
            {
                return float4(positionOS.xy * 2.0, UNITY_NEAR_CLIP_VALUE, 1.0);
            }

            half4 Frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(positionCS);
                float depth = LoadSceneDepth(uint2(positionCS.xy));
            #if !UNITY_REVERSED_Z
                depth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, depth);
            #endif
                float3 toSurface = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP) - _WorldSpaceCameraPos;
                float surfaceDistance = max(length(toSurface), 1e-4);
                float rayLength = min(surfaceDistance, _Distance);
                float slope = toSurface.y / surfaceDistance;

                const int Steps = 8;
                float amount = 0.0;
                for (int i = 0; i < Steps; i++)
                {
                    float height = _WorldSpaceCameraPos.y + slope * rayLength * (i + 0.5) / Steps;
                    amount += 1.0 - saturate((height - _BaseHeight) / (_MaximumHeight - _BaseHeight));
                }
                float opticalDepth = _Density / _AttenuationDistance * rayLength * amount / Steps;
                return half4(0, 0, 0, exp(-opticalDepth));
            }
            ENDHLSL
        }
    }
}
