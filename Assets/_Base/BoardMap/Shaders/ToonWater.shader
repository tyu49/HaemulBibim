// 로우폴리 카툰풍 물. 강, 호수, 바다, 폭포가 함께 쓴다.
// 물체와 만나는 곳의 흰 거품, 얕은 곳의 짙은 색, 물결 줄무늬는 Depth/Opaque Texture로 만든다.
Shader "HaemulBibim/ToonWater"
{
    Properties
    {
        [Header(Color)]
        _WaterColor ("물 색", Color) = (0.36, 0.90, 0.93, 1)
        _FarColor ("먼 물 색", Color) = (0.24, 0.74, 0.86, 1)
        _SubmergedTint ("잠긴 부분 색조", Color) = (0.20, 0.50, 0.68, 1)
        _HorizonColor ("수평선 색 (멀리서 하늘과 섞임)", Color) = (0.42, 0.66, 0.73, 1)
        _HorizonStart ("수평선 시작 거리 (0이면 끔)", Float) = 0
        _HorizonEnd ("수평선 끝 거리", Float) = 190
        _FadeDepth ("바닥이 사라지는 깊이", Float) = 1.6
        [Header(Foam)]
        _FoamColor ("거품 색", Color) = (1, 1, 1, 1)
        _FoamWidth ("거품 두께", Float) = 0.38
        _FoamNoise ("거품 불규칙함", Range(0, 1)) = 0.6
        [Header(Streak)]
        _StreakScale ("줄무늬 크기", Float) = 0.28
        _StreakWidth ("줄무늬 두께", Range(0, 0.2)) = 0.05
        _StreakAmount ("줄무늬 진하기", Range(0, 1)) = 0.75
        _Speed ("흐름 속도", Float) = 0.35
        [Header(Waterfall)]
        [Toggle(_WATERFALL)] _Waterfall ("폭포 (UV 방향으로 흐름)", Float) = 0
        _FallFoam ("폭포 아래 거품 높이", Float) = 1.2
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-50" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ToonWater"
            Tags { "LightMode"="UniversalForward" }
            ZWrite On
            Blend Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _WATERFALL
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _WaterColor, _FarColor, _SubmergedTint, _FoamColor, _HorizonColor;
                float _FadeDepth, _FoamWidth, _FoamNoise, _StreakScale, _StreakWidth, _StreakAmount, _Speed, _Waterfall, _FallFoam, _HorizonStart, _HorizonEnd;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            float2 Hash2(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash2(i).x, Hash2(i + float2(1, 0)).x, f.x),
                            lerp(Hash2(i + float2(0, 1)).x, Hash2(i + 1).x, f.x), f.y);
            }

            // 보로노이 셀 경계까지의 거리. 0에 가까운 곳이 물결 줄무늬가 된다.
            float VoronoiEdge(float2 p, float t)
            {
                float2 n = floor(p), f = frac(p), mg = 0, mr = 0;
                float md = 8;
                for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    float2 g = float2(i, j);
                    float2 r = g + 0.5 + 0.4 * sin(t + 6.2831 * Hash2(n + g)) - f;
                    float d = dot(r, r);
                    if (d < md) { md = d; mr = r; mg = g; }
                }
                md = 8;
                for (int y = -2; y <= 2; y++)
                for (int x = -2; x <= 2; x++)
                {
                    float2 g = mg + float2(x, y);
                    float2 r = g + 0.5 + 0.4 * sin(t + 6.2831 * Hash2(n + g)) - f;
                    if (dot(mr - r, mr - r) > 0.00001) md = min(md, dot(0.5 * (mr + r), normalize(r - mr)));
                }
                return md;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                float surfaceEye = LinearEyeDepth(i.positionWS, GetWorldToViewMatrix());
                float sceneEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float diff = max(0, sceneEye - surfaceEye);
                float t = _Time.y * _Speed;

            #if defined(_WATERFALL)
                float2 p = float2(i.uv.x * 1.6, i.uv.y * 0.35 + t * 3);
                float n = Noise(p) * 0.65 + Noise(p * float2(2.3, 1.7) + 7) * 0.35;
                float foam = step(0.60, n) * 0.85;
                float edge = _FallFoam * (0.55 + 0.9 * Noise(float2(i.uv.x * 2.2, t * 4)));
                foam = max(foam, step(i.uv.y, edge));
                half3 color = lerp(_WaterColor.rgb, _FarColor.rgb, step(n, 0.36));
            #else
                float2 w = i.positionWS.xz;
                half3 deep = lerp(_WaterColor.rgb, _FarColor.rgb, saturate((surfaceEye - 60) / 200));
                half3 under = SampleSceneColor(screenUV) * 0.35 + _SubmergedTint.rgb * 0.65;
                half3 color = lerp(under, deep, smoothstep(0, 1, saturate(diff / _FadeDepth)));

                // 물결 줄무늬: 한쪽으로 늘인 보로노이 경계를 노이즈로 끊어 준다.
                float2 warp = float2(Noise(w * 0.35 + t), Noise(w * 0.35 - t + 9)) - 0.5;
                float2 sp = float2(w.x * 0.45 + w.y * 0.15, w.y) * _StreakScale + warp * 0.9;
                float e = VoronoiEdge(sp, t * 1.6);
                float mask = smoothstep(0.30, 0.75, Noise(w * _StreakScale * 1.3 + float2(t * 0.4, 0)));
                float streak = step(e, _StreakWidth * mask) * _StreakAmount;
                color = lerp(color, _FoamColor.rgb, streak);

                float width = _FoamWidth * (1 - _FoamNoise + 2 * _FoamNoise * Noise(w * 1.7 + t * 0.8));
                float foam = step(diff, width);
            #endif

                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half shade = lerp(0.72, 1.0, light.shadowAttenuation);
                half3 result = lerp(color, _FoamColor.rgb, foam) * shade;
                if (_HorizonStart > 0)
                    result = lerp(result, _HorizonColor.rgb, smoothstep(_HorizonStart, _HorizonEnd, length(i.positionWS.xz * float2(1, 1.21))));
                return half4(result, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
