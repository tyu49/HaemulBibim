using UnityEngine;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace HaemulBibim.Board
{
    public sealed partial class StarEventView
    {
        GameObject laser;
        Material halo, beamCore, heat;
        Mesh fireball, smoke;
        MeshRenderer[] hitParts;
        Bounds hitBounds;
        float blastSize, impactAge;
        double hitAt;
        V hitPoint;
        bool struck;
        readonly LineRenderer[,] beams = new LineRenderer[2,2];
        readonly LineRenderer[] flares = new LineRenderer[2];
        readonly Transform[] pupils = new Transform[2];
        readonly Light[] eyeLights = new Light[2];
        readonly Transform[] lobes = new Transform[14];
        readonly Transform[] fragments = new Transform[24];
        LineRenderer shockwave;
        Light impactLight;

        internal V PawnPosition(int seat,V fallback) =>
            (uint)seat < (uint)pawns.Length && pawns[seat] && pawns[seat].isActiveAndEnabled
                ? pawns[seat].transform.position : fallback;

        internal void FireAt(BoardEraMap map,int index,double when)
        {
            if(!giant || map!=era) return;
            var group=map.Group("Buildings");
            if(!group || (uint)index >= (uint)group.childCount) return;
            var target=group.GetChild(index);
            if(!BoardTurnManager.CanScorch(map,target)) return;
            hitParts=target.GetComponentsInChildren<MeshRenderer>(true);
            hitBounds=hitParts[0].bounds;
            foreach(var part in hitParts) hitBounds.Encapsulate(part.bounds);
            hitPoint=hitBounds.center+V.up*hitBounds.size.y*.31f;
            blastSize=Clamp(Max(hitBounds.extents.x,hitBounds.extents.z,hitBounds.size.y*.37f),1.5f,4.5f);
            if(!halo)
            {
                halo=new Material(lightning);
                halo.SetFloat("_Arc",2);
                beamCore=new Material(assets.facets);
                beamCore.SetFloat("_Arc",3);
                heat=new Material(assets.facets);
                heat.SetFloat("_Glow",3.6f);
                fireball=StarModels.Puff(0xff790e);
                smoke=StarModels.Puff(0x514047);
            }
            if(laser) Destroy(laser);
            laser=new GameObject("Giant | heat ray");
            PlayEventSound(assets.bearLaser);
            laser.transform.SetParent(world.transform,false);
            hitAt=when+StarTiming.Travel;
            struck=false;
            for(int i=0;i<2;i++)
            {
                pupils[i]=Prop("Eye flare",laser.transform,puff,heat);
                eyeLights[i]=Lamp(laser.transform,hitPoint,Color.red,10,22);
                beams[i,0]=Beam(laser.transform,hitPoint,hitPoint,1,Color.white);
                beams[i,0].sharedMaterial=beamCore;
                beams[i,1]=Beam(laser.transform,hitPoint,hitPoint,1,Color.red);
                beams[i,1].sharedMaterial=halo;
                flares[i]=Beam(laser.transform,hitPoint,hitPoint,1,Color.red);
                flares[i].sharedMaterial=halo;
            }
            follow.Shake(.28f);
            TickLaser(when);
        }

        void TickLaser(double now)
        {
            impactAge=(float)(now-hitAt);
            if(!struck && impactAge>=0)
            {
                struck=true;
                PlayEventSound(assets.bearBlast);
                Ignite(hitParts,hitBounds,hitAt);
                follow.Shake(.58f);
                CreateBlast();
            }
            if(impactAge>=2f)
            {
                Destroy(laser);
                laser=null;
                hitParts=null;
                return;
            }
            float flight=Clamp01(1+impactAge/StarTiming.Travel);
            float strength=(1-SmoothStep(0,1,(impactAge-.48f)/.38f))*(1+.065f*Sin(impactAge*45));
            for(int i=0;i<2;i++)
            {
                int sign=i*2-1;
                V eye=giant.TransformPoint(new V(sign*6.45f,23.25f+.14f*sign,-9.92f));
                pupils[i].position=eye;
                pupils[i].localScale=V.one*(1.16f*bearScale*strength);
                eyeLights[i].transform.position=eye-V.forward*bearScale;
                eyeLights[i].intensity=32*strength;
                V flare=V.right*(4f*bearScale*strength);
                flares[i].SetPosition(0,eye-flare-V.forward*bearScale);
                flares[i].SetPosition(1,eye+flare-V.forward*bearScale);
                flares[i].startWidth=flares[i].endWidth=bearScale*strength;
                V end=V.Lerp(eye,hitPoint,1-Pow(1-flight,2));
                for(int j=0;j<2;j++)
                {
                    var line=beams[i,j];
                    line.enabled=strength>.01f && flight>.01f;
                    if(!line.enabled)continue;
                    float width=(j==0 ? 1.27f : 5.6f)*strength;
                    line.startWidth=width*1.36f;
                    line.endWidth=width*.74f;
                    line.SetPosition(0,eye);
                    line.SetPosition(1,end);
                }
            }
            if(struck) UpdateBlast(impactAge);
        }

        void CreateBlast()
        {
            impactLight=Lamp(laser.transform,hitPoint,new Color(1,.34f,.055f),blastSize*6,60);
            shockwave=Beam(laser.transform,hitPoint,hitPoint,.12f,new Color(1,.64f,.14f));
            shockwave.loop=true;
            shockwave.positionCount=48;
            for(int i=0;i<lobes.Length;i++)
            {
                bool ash=i>=9;
                lobes[i]=Prop("Burst",laser.transform,ash?smoke:i%3==0?puff:fireball,ash?solid:heat);
            }
            for(int i=0;i<fragments.Length;i++)
                fragments[i]=Prop("Debris",laser.transform,i%3==0?smoke:fireball,i%3==0?solid:glow);
        }

        void UpdateBlast(float t)
        {
            impactLight.intensity=72*Exp(-5*t);
            float wave=Clamp01(t/.52f);
            shockwave.enabled=wave<1;
            if(shockwave.enabled)
            {
                shockwave.startWidth=shockwave.endWidth=.19f*blastSize*(1-wave);
                for(int i=0;i<shockwave.positionCount;i++)
                {
                    float a=i*PI*2/shockwave.positionCount;
                    shockwave.SetPosition(i,hitPoint+blastSize*(1-Pow(1-wave,3))*new V(2.6f*Cos(a),.18f,2.6f*Sin(a)));
                }
            }
            for(int i=0;i<lobes.Length;i++)
            {
                bool ash=i>=9;
                float u=Clamp01((t-(ash?.16f:0)-i%3*.032f)/(ash?1.52f:.58f+.06f*(i%4)));
                V axis=Quaternion.Euler(0,i*137.5f,0)*V.forward;
                lobes[i].position=hitPoint+blastSize*(axis*(.17f+u*1.28f)+V.up*(u*(ash?2.1f:1.15f)-.23f));
                float scale=Min(1,u*6)*Pow(1-u,.68f);
                lobes[i].localScale=V.one*(blastSize*scale*(.88f+.11f*(i%4)));
            }
            for(int i=0;i<fragments.Length;i++)
            {
                V velocity=Quaternion.Euler(0,i*137.5f,0)*V.forward*(2.4f+.65f*(i%5))+V.up*(2.3f+.47f*(i%7));
                V acceleration=V.down*6.4f;
                var piece=fragments[i];
                piece.position=hitPoint+blastSize*(velocity*t+acceleration*(t*t*.5f));
                piece.rotation=Quaternion.LookRotation(velocity+acceleration*t)*Quaternion.Euler(0,0,t*380);
                float fade=1-SmoothStep(0,1,(t-.54f)/.77f);
                piece.localScale=blastSize*fade*(i%3==0?new V(.12f,.08f,.16f):new V(.045f,.045f,.48f));
            }
        }

        void ReleaseLaser()
        {
            if(halo)Destroy(halo);
            if(beamCore)Destroy(beamCore);
            if(heat)Destroy(heat);
            if(smoke)Destroy(smoke);
            if(fireball)Destroy(fireball);
            hitParts=null;
            laser=null;
            halo=null;
        }
    }
}
