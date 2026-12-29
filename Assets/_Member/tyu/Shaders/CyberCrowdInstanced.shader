Shader "HaemulBibim/Tyu/CyberCrowdInstanced"
{
    Properties
    {
        _BaseColor ("Fallback Base Color", Color) = (0.3, 0.85, 1.0, 1.0)
        _RimColor ("Neon Rim Color", Color) = (0.2, 0.95, 1.0, 1.0)
        _RimPower ("Rim Power", Range(1.0, 6.0)) = 2.6
        _RimStrength ("Rim Strength", Range(0.0, 2.0)) = 0.75
        _AmbientMin ("Ambient Floor", Range(0.1, 0.8)) = 0.38
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        LOD 100

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _RimColor;
            float _RimPower;
            float _RimStrength;
            float _AmbientMin;
        CBUFFER_END

        float _CyberDomeCrowdDim;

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

        float3 ApplyCrowdJumpOS(float3 positionOS, float4 jumpParams)
        {
            // jumpParams: x=phase, y=speed, z=maxHeight, w=activeThreshold
            float speed = max(0.5, jumpParams.y);
            float cycle = _Time.y * speed + jumpParams.x;
            float beatIdx = floor(cycle);
            float beatFrac = frac(cycle);

            // 매 주기마다 랜덤하게 점프 여부와 점프 높이 편차 결정
            float randTrigger = Hash11(beatIdx * 1.37 + jumpParams.x * 13.71);
            float randAmp = lerp(0.55, 1.15, Hash11(beatIdx * 2.91 + jumpParams.x * 7.13));
            float willJump = step(jumpParams.w, randTrigger);

            // 전체 주기의 68% 동안 포물선 점프, 나머지 32%는 착지 대기
            float airT = saturate(beatFrac / 0.68);
            float arc = sin(airT * 3.14159265) * step(beatFrac, 0.68);
            float jumpY = arc * jumpParams.z * randAmp * willJump;

            // 점프 정점에서 살짝 늘어나고 착지 시 살짝 눌리는 탄성
            float squash = 1.0 + (arc - 0.18 * step(0.68, beatFrac) * step(beatFrac, 0.82)) * 0.12 * willJump;
            float invSq = rsqrt(max(0.5, squash));

            float3 p = positionOS;
            p.x *= invSq;
            p.z *= invSq;
            p.y = p.y * squash + jumpY;
            return p;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float4 jumpParams = UNITY_ACCESS_INSTANCED_PROP(Props, _JumpParams);
                float3 posOS = ApplyCrowdJumpOS(input.positionOS.xyz, jumpParams);

                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                output.positionCS = posInputs.positionCS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetWorldSpaceViewDir(posInputs.positionWS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float4 instCol = UNITY_ACCESS_INSTANCED_PROP(Props, _InstanceColor);
                half3 albedo = instCol.a > 0.01 ? instCol.rgb : _BaseColor.rgb;

                float3 nWS = normalize(input.normalWS);
                float3 vWS = normalize(input.viewDirWS);
                Light mainLight = GetMainLight();
                float ndl = saturate(dot(nWS, normalize(mainLight.direction)) * 0.5 + 0.5);
                float shade = lerp(_AmbientMin, 1.0, ndl);

                float rim = pow(1.0 - saturate(dot(nWS, vWS)), _RimPower) * _RimStrength;
                half3 col = albedo * shade + _RimColor.rgb * rim;
                float dim = _CyberDomeCrowdDim > 0.001 ? _CyberDomeCrowdDim : 1.0;
                col *= dim;
                return half4(col, 1.0);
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
                float3 posOS = ApplyCrowdJumpOS(input.positionOS.xyz, jumpParams);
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
