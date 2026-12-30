using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace HaemulBibim.Board
{
    public sealed partial class StarEventView
    {
        GameObject world;
        BoardEraMap era;
        Material solid, glow, lightning;
        Mesh honey, taco, discoBall, puff;
        Transform giant;
        V center, giantHome;
        float extent;
        double risenAt, rainTime;
        Matrix4x4[] drops;
        readonly List<Charred> scorch = new List<Charred>();
        readonly List<GameObject> flames = new List<GameObject>();
        Transform[] dust;
        float bearScale;

        void PrepareWorld(BoardEraMap map)
        {
            if(world) return;
            era=map;
            world=new GameObject("Star effects - "+map.Title);
            var graph=map.Graph;
            Bounds area=new Bounds(graph[0].StandPoint.position,V.zero);
            for(int i=1;i<graph.Count;i++) area.Encapsulate(graph[i].StandPoint.position);
            center=area.center;
            extent=Max(22,Max(area.extents.x,area.extents.z));
            bearScale=extent/34;
            giantHome=new V(center.x,area.min.y-3,area.max.z+bearScale*12);
            solid=new Material(assets.facets){enableInstancing=true};
            glow=new Material(assets.facets);
            glow.SetFloat("_Glow",1.8f);
            lightning=new Material(assets.facets){renderQueue=3000};
            lightning.SetFloat("_Arc",1);
            lightning.SetFloat("_Dst",1);
            lightning.SetFloat("_Depth",0);
            puff=StarModels.Puff();
        }

        Transform Prop(string label,Transform parent,Mesh mesh,Material material)
        {
            var part=new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer));
            part.transform.SetParent(parent,false);
            part.GetComponent<MeshFilter>().sharedMesh=mesh;
            part.GetComponent<MeshRenderer>().sharedMaterial=material;
            return part.transform;
        }
        void StartRain()
        {
            if(!taco) taco=StarModels.Taco();
            rainTime=start;
            drops=new Matrix4x4[drops==null?420:680];
        }
        void Rain(float t)
        {
            // The near field follows the current player's neighbourhood to keep rain visible in close shots.
            float width=extent*2.45f;
            for(int i=0;i<drops.Length;i++)
            {
                bool near=i<70;
                float size=near?19:width;
                V origin=near ? follow.Center : center;
                float phase=t*(.92f+(i%8)*.035f);
                float y=Repeat(i*7.719f-phase*7.4f,23);
                float x=Repeat(i*1.3247179f,1)*size-size*.5f;
                float z=Repeat(i*.75487767f,1)*size-size*.5f;
                V point=origin+new V(x+Sin(i+phase*2)*.58f,y-1.3f,z);
                float s=(.45f+(i%5)*.08f)*Clamp01(y)*Clamp01(t*4)*Clamp01((StarTiming.Weather-t)/1.5f);
                drops[i]=Matrix4x4.TRS(point,Quaternion.Euler(phase*115+i,phase*81+i*71,i*13+phase*103),V.one*s);
            }
            if(SystemInfo.supportsInstancing)
            {
                var rp=new RenderParams(solid){shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false};
                Graphics.RenderMeshInstanced(rp,taco,0,drops);
            }
            else
            {
                for(int i=0;i<drops.Length;i++)Graphics.RenderMesh(new RenderParams(solid),taco,0,drops[i]);
            }
        }

        void StartGiant(double when)
        {
            if(!giant)
            {
                honey=StarModels.Bear();
                giant=Prop("The smiling giant",world.transform,honey,solid);
                giant.localScale=V.one*bearScale;
                giant.position=giantHome-V.up*42*bearScale;
            }
            risenAt=when;
            dust=new Transform[44];
            for(int i=0;i<dust.Length;i++)dust[i]=Prop("Debris",transient.transform,puff,solid);
        }
        void GiantShot(float t)
        {
            if(laser && impactAge>=-.04f)
            {
                float pull=Clamp01(impactAge/.7f);
                float force=impactAge<0 ? .01f : .42f*Exp(-5.4f*impactAge);
                V kick=new V(Sin(93*t),Cos(76*t),Sin(81*t))*force;
                Shot(hitBounds.center+V.up*blastSize*.42f+kick,blastSize*(4.9f+pull*.6f),0,32);
                return;
            }
            float k=Clamp01(t/StarTiming.Rise);
            float rumble=Sin(k*PI);
            if(laser)rumble=1.65f;
            V jitter=new V(Sin(t*49),Cos(t*57),0)*.45f*rumble;
            Shot(giantHome+bearScale*new V(0,15,-3)+jitter,bearScale*(66-10*k),-10+15*k,9-11*k);
            for(int i=0;i<dust.Length;i++)
            {
                float u=Clamp01((t-.031f*i)/3.15f);
                var dir=Quaternion.Euler(0,i*137,0)*V.forward;
                dust[i].position=giantHome+bearScale*(dir*(7+11*u)+V.up*(3+u*(5+i%7)));
                dust[i].localScale=V.one*(bearScale*(1.7f+i%4)*Sin(PI*u));
            }
        }
        void TickWorld(double now)
        {
            if(!world)return;
            if(sansStage) PositionSans(now);
            if(drops!=null)
            {
                float age=(float)(now-rainTime);
                if(age<StarTiming.Weather) Rain(age); else drops=null;
            }
            if(meteors!=null)
            {
                if(now-meteorsSince<StarTiming.Weather-MeteorWindup) TickMeteors(now); else StopMeteors();
            }
            if(giant)
            {
                float t=(float)(now-risenAt);
                float k=SmoothStep(0,1,t/StarTiming.Rise);
                giant.position=giantHome+V.up*bearScale*(.38f*Sin(t*1.8f)-42*(1-k));
            }
            if(laser) TickLaser(now);
            foreach(var burn in scorch)
                if(!burn.Done) burn.Update(now);
        }

        void Ignite(MeshRenderer[] parts,Bounds bounds,double when)
        {
            var fire=Instantiate(assets.fire,bounds.center,Quaternion.identity,world.transform);
            fire.transform.localScale=V.one*Clamp(bounds.size.y*.37f,.7f,3.5f);
            foreach(var ps in fire.GetComponentsInChildren<ParticleSystem>(true))
            {
                ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=ps.main;
                main.loop=true;
                main.scalingMode=ParticleSystemScalingMode.Hierarchy;
                ps.Play(false);
            }
            flames.Add(fire);
            for(int i=0;i<parts.Length;i++)
                scorch.Add(new Charred(parts[i],when,i==0?fire:null,false));
        }

        // Per-renderer overrides preserve the shared town palette and the player's custom colours.
        sealed class Charred
        {
            readonly Renderer renderer;
            readonly int submesh;
            readonly double start;
            readonly GameObject fire;
            readonly MaterialPropertyBlock prior=new MaterialPropertyBlock(), work=new MaterialPropertyBlock();
            readonly Color initial;
            public bool Done { get; private set; }
            public Charred(Renderer r,double time,GameObject fx,bool body)
            {
                renderer=r;submesh=body?0:-1;fire=fx;start=time;
                if(body){ r.GetPropertyBlock(prior,0);r.GetPropertyBlock(work,0); }
                else { r.GetPropertyBlock(prior);r.GetPropertyBlock(work); }
                initial=work.HasColor("_BaseColor")?work.GetColor("_BaseColor"):Color.white;
                if(body) Update(time+StarTiming.Burn);
            }
            void Apply(MaterialPropertyBlock block)
            {
                if(!renderer)return;
                if(submesh>=0)renderer.SetPropertyBlock(block,submesh);else renderer.SetPropertyBlock(block);
            }
            public void Update(double now)
            {
                float k=Clamp01((float)(now-start)/StarTiming.Burn);
                Color c=Color.Lerp(initial,Color.black,k);
                work.SetColor("_BaseColor",c); work.SetColor("_Color",c);
                work.SetColor("_EmissionColor",Color.black);
                work.SetFloat("_Smoothness",0);
                Apply(work);
                if(k<1)return;
                Done=true;
                if(fire)Object.Destroy(fire);
            }
            public void Restore()=>Apply(prior.isEmpty?null:prior);
        }
        void Blacken(Renderer body) => scorch.Add(new Charred(body,0,null,true));

        void ResetWorld()
        {
            sansStage=null;
            ReleaseMeteors();
            ReleaseLaser();
            for(int i=scorch.Count-1;i>=0;i--)scorch[i].Restore();
            scorch.Clear();
            foreach(var fire in flames)if(fire)Destroy(fire);
            flames.Clear();
            if(world)Destroy(world);
            if(solid)Destroy(solid);
            if(glow)Destroy(glow);
            if(lightning)Destroy(lightning);
            if(honey)Destroy(honey);
            if(taco)Destroy(taco);
            if(puff)Destroy(puff);
            if(discoBall)Destroy(discoBall);
            drops=null; giant=null; world=null; era=null; laser=null;
            honey=taco=puff=discoBall=null;
        }
    }
}
