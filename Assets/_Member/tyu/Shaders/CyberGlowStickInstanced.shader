Shader "HaemulBibim/Tyu/CyberGlowStickInstanced"
{
    Properties
    {
        [HDR] _GlowColor ("Fallback Glow Color", Color) = (0.3, 2.8, 0.9, 1.0)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        LOD 100

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _GlowColor;
        CBUFFER_END

        float _CyberDomeStickDim;

        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(float4, _InstanceColor)
            UNITY_DEFINE_INSTANCED_PROP(float4, _JumpParams)
        UNITY_INSTANCING_BUFFER_END(Props)

        float Hash11(float p)
        {
            p = frac(p * 0.1031);
            p *= p + 33.33;
            p *= p + p;
            return frac(p);
        }

        float3 ApplyStickWaveOS(float3 positionOS, float4 jumpParams)
        {
            float speed = max(0.5, jumpParams.y);
            float cycle = _Time.y * speed + jumpParams.x;
            float beatIdx = floor(cycle);
            float beatFrac = frac(cycle);

            float randTrigger = Hash11(beatIdx * 1.37 + jumpParams.x * 13.71);
            float randAmp = lerp(0.55, 1.15, Hash11(beatIdx * 2.91 + jumpParams.x * 7.13));
            float willJump = step(jumpParams.w, randTrigger);

            float airT = saturate(beatFrac / 0.68);
            float arc = sin(airT * 3.14159265) * step(beatFrac, 0.68);
            float jumpY = arc * jumpParams.z * randAmp * willJump;

            // 응원봉을 리듬에 맞춰 앞뒤로 흔드는 모션
            float wave = sin(cycle * 6.2831853) * 0.18;
            float3 p = positionOS;
            p.x += wave * (positionOS.y + 0.5);
            p.y += jumpY + abs(wave) * 0.25;
            return p;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                float4 jumpParams = UNITY_ACCESS_INSTANCED_PROP(Props, _JumpParams);
                float3 posOS = ApplyStickWaveOS(input.positionOS.xyz, jumpParams);
                output.positionCS = TransformObjectToHClip(posOS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float4 instCol = UNITY_ACCESS_INSTANCED_PROP(Props, _InstanceColor);
                half3 col = instCol.a > 0.01 ? instCol.rgb : _GlowColor.rgb;
                float dim = _CyberDomeStickDim > 0.001 ? _CyberDomeStickDim : 1.0;
                return half4(col * dim, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }

            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float4 jumpParams = UNITY_ACCESS_INSTANCED_PROP(Props, _JumpParams);
                float3 posOS = ApplyStickWaveOS(input.positionOS.xyz, jumpParams);
                output.positionCS = TransformObjectToHClip(posOS);
                return output;
            }

            half4 DepthFrag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
