using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace HaemulBibim.Board
{
    // The shower shares one emitter per layer across all strikes. World-space particles can
    // overlap without moving the emitters or creating a new hierarchy on each hit.
    internal sealed class StarMeteorImpact
    {
        readonly ParticleSystem fire, sparks, waves;

        public StarMeteorImpact(Transform parent,Shader shader)
        {
            fire=Layer(parent,shader,"Meteor | flash and fire",0,192,ParticleSystemRenderMode.Billboard,.45f);
            sparks=Layer(parent,shader,"Meteor | incandescent debris",1,384,ParticleSystemRenderMode.Stretch,2.1f);
            waves=Layer(parent,shader,"Meteor | ground blast",2,16,ParticleSystemRenderMode.HorizontalBillboard,0);
        }

        static ParticleSystem Layer(Transform parent,Shader shader,string name,int layer,int capacity,
            ParticleSystemRenderMode mode,float gravity)
        {
            var go=new GameObject(name);
            go.transform.SetParent(parent,false);
            var ps=go.AddComponent<ParticleSystem>();
            ps.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;
            main.playOnAwake=false;
            main.loop=true;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            main.gravityModifier=gravity;
            main.maxParticles=capacity;
            var emission=ps.emission;
            emission.enabled=false;
            var shape=ps.shape;
            shape.enabled=false;
            var fade=ps.colorOverLifetime;
            fade.enabled=true;
            fade.color=new Gradient {
                colorKeys=new[] {new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                alphaKeys=new[] {new GradientAlphaKey(1,0),new GradientAlphaKey(0,1)}
            };
            var renderer=ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode=mode;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.maxParticleSize=.65f;
            renderer.lengthScale=2.5f;
            renderer.velocityScale=.21f;
            renderer.sharedMaterial=new Material(shader);
            renderer.sharedMaterial.SetFloat("_Layer",layer);
            if(layer==1) renderer.sharedMaterial.renderQueue=3010;
            ps.Play(false);
            return ps;
        }

        public void Emit(V position,V travel,float radius,bool heavy,int seed)
        {
            var random=new System.Random(seed);
            float Range(float a,float b)=>Lerp(a,b,(float)random.NextDouble());
            V ground=position+V.up*.32f;
            V sweep=V.ProjectOnPlane(travel,V.up).normalized;
            fire.Emit(new ParticleSystem.EmitParams {
                position=ground+V.up*(radius*.55f),startSize=radius*(heavy ? 7.7f : 4.5f),
                velocity=V.up*radius*2.6f,startLifetime=heavy ? .21f : .12f
            },1);
            for(int i=0;i<(heavy ? 9 : 4);i++)
            {
                V axis=Quaternion.Euler(0,Range(0,360),0)*V.forward;
                fire.Emit(new ParticleSystem.EmitParams {
                    position=ground+axis*Range(0,.75f)*radius+V.up*(radius*.26f),
                    velocity=(sweep*.68f+axis*Range(.8f,3.3f)+V.up*Range(2.5f,6.4f))*radius,
                    startSize=radius*Range(1.4f,3.1f),
                    startLifetime=Range(.23f,heavy ? .51f : .33f)
                },1);
            }
            for(int i=0;i<(heavy ? 44 : 11);i++)
            {
                V axis=Quaternion.Euler(0,Range(0,360),0)*V.forward;
                V scatter=axis*Range(4.5f,14f)+sweep*Range(2,6)+V.up*Range(2.4f,heavy ? 12 : 8);
                sparks.Emit(new ParticleSystem.EmitParams {
                    position=ground+V.up*(radius*.28f),
                    velocity=scatter*Sqrt(radius),startSize=Range(.22f,heavy ? .61f : .38f)*Sqrt(radius),
                    startLifetime=Range(.17f,heavy ? .58f : .37f)
                },1);
            }
            if(heavy)
                waves.Emit(new ParticleSystem.EmitParams {
                    position=ground, startSize=radius*12f, startLifetime=.48f
                },1);
        }

        public void Dispose()
        {
            foreach(var ps in new[]{fire,sparks,waves})
            {
                if(!ps) continue;
                Object.Destroy(ps.GetComponent<ParticleSystemRenderer>().sharedMaterial);
                Object.Destroy(ps.gameObject);
            }
        }
    }
}
