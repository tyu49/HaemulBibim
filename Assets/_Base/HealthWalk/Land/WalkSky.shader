// 건강걷기의 하늘. 지평선 색을 안개와 맞추고 둥근 해를 띄운다.
Shader "HaemulBibim/WalkSky"
{
    Properties
    {
        _Top ("위", Color) = (0.20, 0.56, 0.92, 1)
        _Middle ("가운데", Color) = (0.48, 0.78, 0.97, 1)
        _Horizon ("지평선 (안개 색과 같게)", Color) = (0.72, 0.88, 0.96, 1)
        _SunColor ("해", Color) = (1, 0.97, 0.82, 1)
        _SunSize ("해 크기", Range(0.9, 1)) = 0.9965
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
                float _SunSize;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };
            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.direction = positionOS.xyz;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.direction);
                half3 sky = lerp(_Horizon.rgb, _Middle.rgb, smoothstep(0.0, 0.22, d.y));
                sky = lerp(sky, _Top.rgb, smoothstep(0.2, 0.85, d.y));
                float sun = dot(d, normalize(_MainLightPosition.xyz));
                sky += _SunColor.rgb * pow(saturate(sun), 60) * 0.22;
                sky = lerp(sky, _SunColor.rgb * 1.25, smoothstep(_SunSize, _SunSize + 0.0012, sun));
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
