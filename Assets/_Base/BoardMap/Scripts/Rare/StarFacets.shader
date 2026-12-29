Shader "HaemulBibim/StarFacets"
{
    Properties
    {
        _Glow ("Glow", Float) = 0
        _Arc ("Arc", Float) = 0
        _Depth ("Depth", Float) = 1
        _Dst ("Destination", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Cull Off
            Blend One [_Dst]
            ZWrite [_Depth]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Glow;
            float _Arc;
            CBUFFER_END
            struct A { float4 pos : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 world : TEXCOORD0; half3 color : COLOR; float2 uv : TEXCOORD1; };
            V vert(A a)
            {
                UNITY_SETUP_INSTANCE_ID(a);
                V o;
                o.world = TransformObjectToWorld(a.pos.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.uv = a.uv;
                o.color = a.color.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    o.color = SRGBToLinear(o.color);
                #endif
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                if (_Arc > 2.5)
                {
                    half d = abs(i.uv.y*2-1);
                    return half4(3.7, .008 + 2.6*exp2(-28*d*d), .004 + 1.6*exp2(-42*d*d), 1);
                }
                if (_Arc > 1.5)
                {
                    half across = abs(i.uv.y*2-1);
                    half heat = exp2(-5*across) * saturate((1-across)*6);
                    return half4(half3(5,.023,.003)*heat,1);
                }
                if (_Arc > 0)
                {
                    float d = abs(i.uv.y*2-1);
                    half falloff = exp2(-7*d) * saturate((1-i.uv.x)*6);
                    return half4((i.color*2.8 + 2.4*exp2(-26*d))*falloff,1);
                }
                if (_Glow > 0 && _Glow < 2) return half4(i.color * _Glow, 1);
                float3 n = normalize(cross(ddy(i.world),ddx(i.world)));
                float3 eye = GetWorldSpaceNormalizeViewDir(i.world);
                if(dot(n,eye)<0) n=-n;
                half k = saturate(dot(n,normalize(float3(-.35,.75,-.65))));
                half rim = pow(1-saturate(dot(n,eye)),3);
                if (_Glow >= 2)
                {
                    half core = pow(saturate(dot(n,eye)), 3);
                    return half4(lerp(half3(1.5,.036,.001),i.color*_Glow,core+.16*k),1);
                }
                return half4(i.color * (half3(.58,.5,.52)+.65*k + .28*rim),1);
            }
            ENDHLSL
        }
    }
}
