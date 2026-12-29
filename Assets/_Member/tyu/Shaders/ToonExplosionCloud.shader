Shader "HaemulBibim/Tyu/ToonExplosionCloud"
{
    Properties
    {
        [HDR] _CoreColor ("Core Flash Color", Color) = (2.4, 2.1, 0.75, 1)
        [HDR] _FlameColor ("Flame Rim Color", Color) = (2.0, 0.65, 0.08, 1)
        _SmokeColor ("Dark Smoke Color", Color) = (0.07, 0.05, 0.05, 1)
        _Heat ("Heat (1=Core Flame, 0=Dark Smoke)", Range(0, 1)) = 0.75
        _Dissolve ("Dissolve (0=Solid, 1=Gone)", Range(0, 1)) = 0.0
        _NoiseScale ("Noise Scale", Float) = 3.5
    }

    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        LOD 100
        Cull Off

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posOS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float4 _FlameColor;
                float4 _SmokeColor;
                float _Heat;
                float _Dissolve;
                float _NoiseScale;
            CBUFFER_END

            float Hash31(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Noise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float n000 = Hash31(i + float3(0, 0, 0));
                float n100 = Hash31(i + float3(1, 0, 0));
                float n010 = Hash31(i + float3(0, 1, 0));
                float n110 = Hash31(i + float3(1, 1, 0));
                float n001 = Hash31(i + float3(0, 0, 1));
                float n101 = Hash31(i + float3(1, 0, 1));
                float n011 = Hash31(i + float3(0, 1, 1));
                float n111 = Hash31(i + float3(1, 1, 1));

                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);

                float nxy0 = lerp(nx00, nx10, f.y);
                float nxy1 = lerp(nx01, nx11, f.y);

                return lerp(nxy0, nxy1, f.z);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                float n = Noise3D(input.positionOS.xyz * _NoiseScale + float3(0.0, _Time.y * 1.4, 0.0));
                float3 displaced = input.positionOS.xyz + input.normalOS * ((n - 0.5) * 0.22);

                VertexPositionInputs posInputs = GetVertexPositionInputs(displaced);
                output.positionCS = posInputs.positionCS;
                output.posOS = input.positionOS.xyz;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetWorldSpaceViewDir(posInputs.positionWS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 nWS = normalize(input.normalWS);
                float3 vWS = normalize(input.viewDirWS);
                float fresnel = 1.0 - saturate(dot(nWS, vWS));

                float n1 = Noise3D(input.posOS * (_NoiseScale * 1.35));
                float n2 = Noise3D(input.posOS * (_NoiseScale * 2.8) + float3(1.7, 3.1, 2.3));
                float noise = n1 * 0.65 + n2 * 0.35;

                // 카툰 스타일 구멍 뚫림 디졸브
                clip(noise - _Dissolve);

                // 셀 셰이딩 계단식 3톤: 짙은 검정 연기 / 쨍한 주황 불꽃 림 / 밝은 노랑 코어
                float rimSignal = fresnel * 0.85 + noise * 0.45 + _Heat * 0.65;
                float flameBand = step(0.82, rimSignal);
                float coreBand = step(1.25, rimSignal + _Heat * 0.35);

                // 디졸브 경계에도 선명한 주황 불꽃 테두리 강조
                float dissolveEdge = 1.0 - step(0.08, noise - _Dissolve);
                flameBand = saturate(flameBand + dissolveEdge * _Heat);

                half3 col = _SmokeColor.rgb;
                col = lerp(col, _FlameColor.rgb, flameBand);
                col = lerp(col, _CoreColor.rgb, coreBand);

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
