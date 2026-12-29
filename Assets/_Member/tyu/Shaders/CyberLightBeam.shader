Shader "HaemulBibim/Tyu/CyberLightBeam"
{
    Properties
    {
        [HDR] _BeamColor ("Beam Color", Color) = (0.45, 0.95, 1.1, 0.24)
        _SoftEdge ("Edge Softness", Range(0.5, 4.0)) = 2.0
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ForwardBeam"
            Tags { "LightMode"="UniversalForward" }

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
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                float height01 : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BeamColor;
                float _SoftEdge;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetWorldSpaceViewDir(posInputs.positionWS);
                output.height01 = saturate(input.uv.y);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 nWS = normalize(input.normalWS);
                float3 vWS = normalize(input.viewDirWS);
                float facing = pow(abs(dot(nWS, vWS)), _SoftEdge);
                float lengthFade = smoothstep(0.0, 0.18, input.height01) * smoothstep(1.0, 0.15, input.height01);
                float alpha = _BeamColor.a * facing * lengthFade;
                return half4(_BeamColor.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
