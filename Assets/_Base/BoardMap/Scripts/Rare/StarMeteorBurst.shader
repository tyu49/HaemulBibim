Shader "HaemulBibim/Star Meteor Burst"
{
    Properties { _Layer("Layer (Plume / Sparks / Wave)", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Layer;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }
            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * .1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),
                            lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.uv*2-1;
                float life = i.color.a;
                float age = 1-life;
                float r = length(p);
                if (_Layer > 1.5)
                {
                    float sweep = 1-exp2(-3.6*age);
                    float n = Noise(p*5+age*.65);
                    float radius = lerp(.13,.86,sweep)+(n-.5)*(.04+.075*age);
                    float width = lerp(.16,.034,age);
                    float crest = saturate(1-abs(r-radius)/width);
                    float aftershock = saturate(1-abs(r-radius+.115)/.045)*.26;
                    float wake = saturate(1-abs(r-radius+.04)/.17)*.16;
                    float fade = saturate(age*18)*life*life*smoothstep(.23,.63,n);
                    half3 heat = half3(3.9,1.55,.38)*crest*crest + half3(2.9,.41,.04)*(aftershock+wake);
                    return half4(heat*fade*i.color.rgb,0);
                }
                if (_Layer > .5)
                {
                    float taper = 1-abs(p.x);
                    float spark = saturate(taper-abs(p.y)*1.15);
                    half edge = smoothstep(.015,.29,spark)*life;
                    half core = smoothstep(.33,.83,spark)*life;
                    // A dark orange shoulder keeps the streak visible against sunlit roofs.
                    half3 heat = half3(.69,.14,.014)*edge + half3(4.1,1.88,.36)*core;
                    return half4(heat*i.color.rgb,edge*.88);
                }
                float noise = Noise(p*3.6 + float2(0,age*-1.8))*.7 + Noise(p*8.5+age)*.3;
                float flame = saturate((1-r)*1.35 + (noise-.56)*.89 - age*.62);
                float core = smoothstep(.12,.86,flame);
                float aura = exp2(-7*r*r)*saturate((1-r)*8);
                half3 color = lerp(half3(3.4,.29,.018),half3(5.15,2.65,.75),core);
                return half4((color*flame*flame + half3(.83,.19,.028)*aura)*life*i.color.rgb,0);
            }
            ENDHLSL
        }
    }
}
