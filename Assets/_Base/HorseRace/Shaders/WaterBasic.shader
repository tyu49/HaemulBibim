// GGM_Horse의 FX/Water (Basic)을 빌드된 셰이더에서 되살린 것. 물결 두 겹의 각도로 반사색과 수평선 색을 섞는다.
Shader "FX/Water (Basic)"
{
    Properties
    {
        _horizonColor ("Horizon color", Color) = (0.172,0.463,0.435,0)
        _WaveScale ("Wave scale", Range(0.02, 0.15)) = 0.07
        [NoScaleOffset] _ColorControl ("Reflective color (RGB) fresnel (A)", 2D) = "" {}
        [NoScaleOffset] _BumpMap ("Waves Normalmap", 2D) = "" {}
        WaveSpeed ("Wave speed (map1 x,y; map2 x,y)", Vector) = (19,9,-16,-7)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_ColorControl); SAMPLER(sampler_ColorControl);

            CBUFFER_START(UnityPerMaterial)
                float4 _horizonColor;
                float4 WaveSpeed;
                float4 _WaveOffset;
                float _WaveScale;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 wave : TEXCOORD0;
                float3 viewDir : TEXCOORD1;
            };

            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                float4 wave = positionWS.xzxz * _WaveScale + _WaveOffset;
                output.wave = float4(wave.xy * float2(0.4, 0.45), wave.wz);
                output.viewDir = normalize(_WorldSpaceCameraPos - positionWS).xzy;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half3 bump1 = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.wave.xy));
                half3 bump2 = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.wave.zw));
                half fresnel = dot(input.viewDir, (bump1 + bump2) * 0.5);
                half4 water = SAMPLE_TEXTURE2D(_ColorControl, sampler_ColorControl, fresnel.xx);
                return half4(lerp(water.rgb, _horizonColor.rgb, water.a), _horizonColor.a);
            }
            ENDHLSL
        }
    }
}
