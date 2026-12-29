Shader "Custom/URP/VolumetricSpotBeam"
{
    Properties
    {
        [HDR] _BeamColor ("Beam Color", Color) = (1.0, 0.92, 0.72, 1.0)
        _Intensity ("Intensity", Range(0.0, 5.0)) = 0.85
        _EdgeSoftness ("Edge Softness (Fresnel)", Range(0.5, 8.0)) = 2.6
        _LengthFadeStart ("Length Fade Start", Range(0.0, 1.0)) = 0.08
        _LengthFadeEnd ("Length Fade End", Range(0.0, 1.0)) = 0.98
        _TopFade ("Top Tip Softness", Range(0.01, 0.4)) = 0.08
        _DistancePower ("Length Falloff Power", Range(0.5, 4.0)) = 1.6
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+100"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VolumetricBeam"
            Blend SrcAlpha One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BeamColor;
                half _Intensity;
                half _EdgeSoftness;
                half _LengthFadeStart;
                half _LengthFadeEnd;
                half _TopFade;
                half _DistancePower;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // uv.y = 0 at spotlight apex, 1 at bottom of cone
                half dist = saturate(input.uv.y);

                // Smooth fade in right below the bulb so the tip isn't razor-sharp
                half topFade = smoothstep(0.0, _TopFade, dist);

                // Smooth fade out toward the stage floor
                half bottomFade = 1.0 - smoothstep(_LengthFadeStart, _LengthFadeEnd, dist);
                bottomFade = pow(saturate(bottomFade), _DistancePower);

                // Edge softness via Fresnel (dot of surface normal and view direction)
                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(input.positionWS));
                half ndotv = saturate(abs(dot(normalWS, viewDirWS)));
                half edgeFade = pow(ndotv, _EdgeSoftness);

                half alpha = saturate(topFade * bottomFade * edgeFade * _Intensity * _BeamColor.a);
                half3 color = _BeamColor.rgb * alpha;

                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
