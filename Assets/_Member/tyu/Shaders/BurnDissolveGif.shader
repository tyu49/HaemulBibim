Shader "HaemulBibim/Tyu/BurnDissolveGif"
{
    Properties
    {
        _MainTex ("GIF Frame Texture", 2D) = "white" {}
        _BurnProgress ("Burn Progress (0=Intact, 1=Burned)", Range(0, 1)) = 0
        _EdgeWidth ("Burn Edge Width", Range(0.01, 0.25)) = 0.15
        _AshWidth ("Ash Width", Range(0.01, 0.18)) = 0.11
        _NoiseScale ("Noise Scale", Float) = 18.0
        _NoiseStrength ("Noise Strength", Range(0, 0.45)) = 0.24
        [HDR] _EmberColor ("Ember Color", Color) = (2.4, 0.58, 0.05, 1)
        _AshColor ("Ash Color", Color) = (0.03, 0.03, 0.03, 1)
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
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _BurnProgress;
                float _EdgeWidth;
                float _AshWidth;
                float _NoiseScale;
                float _NoiseStrength;
                float4 _EmberColor;
                float4 _AshColor;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));

                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float FbmNoise(float2 p)
            {
                float v = 0.0;
                float amp = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    v += ValueNoise(p) * amp;
                    p *= 2.03;
                    amp *= 0.5;
                }
                return v;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 col = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                clip(col.a - 0.1);

                float noise = FbmNoise(input.uv * _NoiseScale);
                float threshold = lerp(-_NoiseStrength - _EdgeWidth, 1.0 + _EdgeWidth + _NoiseStrength, _BurnProgress);
                float burnCoord = input.uv.y + (noise - 0.5) * _NoiseStrength;
                float diff = burnCoord - threshold;

                // 아래(y=0)에서 위로 타며 사라짐
                clip(diff);

                float ashMask = 1.0 - smoothstep(0.0, _AshWidth, diff);
                float emberMask = 1.0 - smoothstep(_AshWidth * 0.65, _EdgeWidth, diff);

                half3 result = col.rgb;
                result = lerp(result, _EmberColor.rgb, emberMask);
                result = lerp(result, _AshColor.rgb, ashMask * 0.97);

                return half4(result, 1.0);
            }
            ENDHLSL
        }
    }
}
