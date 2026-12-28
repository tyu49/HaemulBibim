// 메인 메뉴의 노을 하늘. 위아래 그라데이션과 해만 그린다.
Shader "HaemulBibim/MenuSky"
{
    Properties
    {
        _Top ("위쪽 색", Color) = (0.20, 0.45, 0.72, 1)
        _Middle ("가운데 색", Color) = (0.98, 0.62, 0.42, 1)
        _Horizon ("지평선 색", Color) = (1.0, 0.86, 0.58, 1)
        _MiddleHeight ("가운데 색 높이", Range(0.02, 0.6)) = 0.14
        _TopHeight ("위쪽 색 높이", Range(0.05, 1)) = 0.42
        _SunDirection ("해 방향", Vector) = (0.1, 0.1, 1, 0)
        _SunColor ("해 색", Color) = (1, 0.95, 0.75, 1)
        _SunSize ("해 크기", Range(0.001, 0.2)) = 0.05
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Top, _Middle, _Horizon, _SunColor;
                float4 _SunDirection;
                float _MiddleHeight, _TopHeight, _SunSize;
            CBUFFER_END

            struct Varyings { float4 position : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(float4 vertex : POSITION)
            {
                Varyings o;
                o.position = TransformObjectToHClip(vertex.xyz);
                o.dir = vertex.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                half3 color = lerp(_Horizon.rgb, _Middle.rgb, smoothstep(0, _MiddleHeight, dir.y));
                color = lerp(color, _Top.rgb, smoothstep(_MiddleHeight, _TopHeight, dir.y));
                float away = distance(dir, normalize(_SunDirection.xyz));
                color += _SunColor.rgb * 0.45 * exp(-away * 6);
                color = lerp(_SunColor.rgb * 2.5, color, smoothstep(_SunSize, _SunSize + 0.004, away));
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
