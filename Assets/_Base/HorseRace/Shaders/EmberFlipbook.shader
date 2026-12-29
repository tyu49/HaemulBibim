// GGM_Horse의 Hovl/Particles/Explosion을 빌드된 셰이더에서 되살린 것. 모션 벡터로 앞뒤 장을 섞는 불꽃 플립북이다.
Shader "Hovl/Particles/Explosion"
{
    Properties
    {
        _Noise ("Noise", 2D) = "white" {}
        _FinalEmission ("Final Emission", Float) = 1
        _Color ("Color", Color) = (1,1,1,1)
        _GlowColor ("Glow Color", Color) = (1,1,0,1)
        _Opacity ("Opacity", Range(0, 1)) = 1
        _NoisespeedXYNoisepowerZGlowpowerW ("Noise speed XY Noise power Z Glow power W", Vector) = (0.314,0.427,0.001,4)
        _MotionVector ("MotionVector", 2D) = "white" {}
        _MainTex ("MainTex", 2D) = "white" {}
        _TilingXY ("Tiling XY", Vector) = (8,8,0,0)
        _MotionAmount ("MotionAmount", Float) = 0.001
        [MaterialToggle] _Usedepth ("Use depth?", Float) = 0
        _Depthpower ("Depth power", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_MotionVector); SAMPLER(sampler_MotionVector);
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _GlowColor;
                float4 _Noise_ST;
                float4 _NoisespeedXYNoisepowerZGlowpowerW;
                float4 _TilingXY;
                float4 _Color;
                float4 _MotionVector_ST;
                float _MotionAmount;
                float _FinalEmission;
                float _Opacity;
                float _Usedepth;
                float _Depthpower;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0; // xy: UV, z: 발광 세기, w: 플립북 장 번호
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
                float eyeDepth : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.eyeDepth = -TransformWorldToView(positionWS).z;
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            float2 FrameOffset(float index)
            {
                float2 tiles = _TilingXY.xy;
                float count = tiles.x * tiles.y;
                index = round(fmod(index, count));
                index += index < 0 ? count : 0;
                float column = round(fmod(index, tiles.x));
                float row = round(fmod((index - column) / tiles.x, tiles.y));
                return float2(column, trunc(tiles.y - 1) - row) / tiles;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float frame = floor(input.uv.w);
                float blend = frac(input.uv.w);
                float2 tileUV = (input.uv.xy * _MainTex_ST.xy + _MainTex_ST.zw) / _TilingXY.xy;
                float2 currentUV = tileUV + FrameOffset(frame);
                float2 nextUV = tileUV + FrameOffset(frame + 1);

                float2 motion = _MotionAmount * (1 - 2 * SAMPLE_TEXTURE2D(_MotionVector, sampler_MotionVector, currentUV).xy);
                float2 noiseUV = input.uv.xy * _Noise_ST.xy + _Noise_ST.zw + _Time.y * _NoisespeedXYNoisepowerZGlowpowerW.xy;
                float2 noise = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, noiseUV).xy * _NoisespeedXYNoisepowerZGlowpowerW.z;

                half4 current = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, currentUV + blend * motion + noise);
                half4 next = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, nextUV + (blend - 1) * motion + noise);
                float4 color = lerp(current, next, blend);

                float3 glow = pow(abs(color.rgb), _NoisespeedXYNoisepowerZGlowpowerW.w) * input.uv.z * _GlowColor.rgb;
                color.rgb += clamp(glow, 0, 10000);
                color *= _Color * input.color;
                color.rgb *= _FinalEmission;
                color.a *= _Opacity;

                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float fade = saturate((sceneDepth - input.eyeDepth) / _Depthpower);
                color.a *= lerp(1, fade, _Usedepth);
                return color;
            }
            ENDHLSL
        }
    }
}
