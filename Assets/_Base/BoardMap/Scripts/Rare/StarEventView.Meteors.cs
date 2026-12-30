using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace HaemulBibim.Board
{
    public sealed partial class StarEventView
    {
        const int MeteorLanes = 48;
        const float MeteorPeriod = 2.75f;
        const float MeteorWindup = .66f;
        struct MeteorPath
        {
            public int cycle;
            public V impact, entry;
            public V spinAxis;
            public Quaternion rotation;
            public float radius, spinRate, yaw, flight;
            public bool hit, heavy;
        }

        MeteorPath[] meteors;
        int meteorSeed;
        double meteorsSince, nextImpactSound;
        float meteorKick;
        Mesh meteorFace, meteorTail;
        StarMeteorImpact meteorBurst;
        ParticleSystem[] dustBursts;
        AudioSource impactAudio;
        Matrix4x4[] fallingFaces, fallingTails;

        void StartMeteorShower()
        {
            StopMeteors();
            meteorsSince=start+MeteorWindup;
            nextImpactSound=meteorsSince;
            meteorKick=0;
            meteorFace=StarModels.EmojiMeteor();
            meteorTail=StarModels.CometTail();
            if(assets.meteorBurst) meteorBurst=new StarMeteorImpact(world.transform,assets.meteorBurst);
            glow.enableInstancing=true;
            meteors=new MeteorPath[MeteorLanes];
            dustBursts=new ParticleSystem[MeteorLanes];
            for(int i=0;i<meteors.Length;i++) meteors[i].cycle=-1;
            fallingFaces=new Matrix4x4[MeteorLanes];
            fallingTails=new Matrix4x4[MeteorLanes];
            if(assets.meteorImpact)
            {
                impactAudio=world.AddComponent<AudioSource>();
                impactAudio.playOnAwake=false;
                impactAudio.spatialBlend=0;
            }
        }

        void MeteorShot(float t)
        {
            float blend=SmoothStep(0,1,t/1.05f)*SmoothStep(0,1,(StarTiming.MeteorIntro-t)/.85f);
            overlay.Bars(blend);
            float rumble=.13f*SmoothStep(0,1,t/.6f)+meteorKick;
            V jitter=new V(Sin(63*t),Cos(74*t),Sin(53*t))*rumble;
            float distance=extent*1.64f;
            var camera=follow.GetComponent<Camera>();
            // Preserve city coverage on narrow viewports as well as the usual 16:9.
            distance*=Max(1,1.55f/camera.aspect);
            V aim=center+V.up*extent*.1f+jitter;
            Shot(aim,distance,-12+4*t/StarTiming.MeteorIntro,46,blend,
                (Sin(t*70)*.42f+Sin(t*39)*.25f)*rumble);
        }

        MeteorPath MeteorRoute(int lane,int cycle,int activeTile)
        {
            var random=new System.Random(unchecked(meteorSeed + cycle*15485863 + lane*104729));
            float Range(float low,float high)=>Lerp(low,high,(float)random.NextDouble());
            var graph=era.Graph;
            // Interleave close passes with island-wide strikes, locking the landing point at launch.
            bool lead=lane==0 && cycle==0;
            bool heavy=lane%12==0;
            bool nearby=lane%4==0;
            int tile=nearby ? Clamp(activeTile+random.Next(-2,3),0,graph.Count-1) : random.Next(graph.Count);
            if(lead)
            {
                V foreground=center+V.back*extent*.34f;
                float best=float.PositiveInfinity;
                for(int i=0;i<graph.Count;i++)
                {
                    float range=(graph[i].StandPoint.position-foreground).sqrMagnitude;
                    if(range>=best) continue;
                    best=range;
                    tile=i;
                }
            }
            var node=graph[tile];
            V impact=node.StandPoint.position;
            if(node.Next.Count>0)
            {
                var next=node.Next[random.Next(node.Next.Count)];
                if(next) impact=V.Lerp(impact,next.StandPoint.position,Range(.04f,.95f));
            }
            return new MeteorPath {
                cycle=cycle, impact=impact-V.up*.15f, heavy=heavy,
                entry=lead ? new V(-26,36,-20) : new V(Range(-16,-7),Range(19,30),Range(-5,5)),
                radius=lead ? 2.85f : heavy ? Range(1.3f,1.75f) : Range(.58f,1.04f),
                yaw=Range(0,360), flight=lead ? 1.14f : Range(1.19f,1.56f),
                rotation=Quaternion.Euler(Range(-32,68),Range(-60,60),Range(-38,38)),
                spinAxis=new V(Range(-1,1),Range(-1,1),Range(.35f,1)).normalized,
                spinRate=Range(220,520)*(random.Next(2)==0 ? -1 : 1)
            };
        }

        void MeteorImpact(int lane,MeteorPath path,double now)
        {
            meteorBurst?.Emit(path.impact,-path.entry,path.radius,path.heavy,
                unchecked(meteorSeed+path.cycle*15485863+lane*31337));
            if(assets.meteorDust)
            {
                var dust=dustBursts[lane];
                if(!dust)
                {
                    dust=dustBursts[lane]=Instantiate(assets.meteorDust,world.transform);
                    var main=dust.main;
                    main.scalingMode=ParticleSystemScalingMode.Hierarchy;
                    main.maxParticles=36;
                    main.startLifetime=new ParticleSystem.MinMaxCurve(.65f,1.15f);
                    main.simulationSpace=ParticleSystemSimulationSpace.Local;
                    var emission=dust.emission;
                    emission.enabled=false;
                }
                dust.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
                dust.transform.SetPositionAndRotation(path.impact,Quaternion.Euler(0,path.yaw,0));
                float size=path.radius*(path.heavy ? 7.5f : 4f);
                dust.transform.localScale=new V(size,size*.43f,size);
                dust.Play(false);
                dust.Emit(path.heavy ? 32 : 17);
            }
            if(!path.heavy) return;
            bool opening=started && kind==StarEvent.EmojiMeteor;
            bool nearby=(follow.Center-path.impact).sqrMagnitude<18*18;
            if(opening) meteorKick=Max(meteorKick,path.radius*1.35f);
            if(!opening && nearby && !driving) follow.Shake(.18f);
            if(impactAudio && (opening || nearby) && now>=nextImpactSound)
            {
                nextImpactSound=now+.65f;
                impactAudio.pitch=Lerp(.78f,.96f,path.yaw/360);
                impactAudio.PlayOneShot(assets.meteorImpact,opening ? .46f : .22f);
            }
        }

        void TickMeteors(double now)
        {
            int activeTile=0;
            foreach(var player in manager.Players)
                if(player.ClientId==manager.ActiveClientId.Value) {activeTile=player.Tile;break;}
            int falls=0;
            meteorKick=MoveTowards(meteorKick,0,Time.unscaledDeltaTime*4.4f);
            float elapsed=(float)(now-meteorsSince);
            for(int i=0;i<MeteorLanes;i++)
            {
                float time=elapsed-i*(MeteorPeriod/MeteorLanes);
                if(time<0) break;
                int cycle=FloorToInt(time/MeteorPeriod);
                if(meteors[i].cycle!=cycle) meteors[i]=MeteorRoute(i,cycle,activeTile);
                var path=meteors[i];
                float age=time-cycle*MeteorPeriod;
                // Leave the last strikes enough time to land and fade before the shower is removed.
                if(elapsed-age>StarTiming.Weather-MeteorWindup-3f) continue;
                float sinceHit=age-path.flight;
                if(sinceHit<0)
                {
                    float u=age/path.flight;
                    V point=path.impact+V.up*path.radius+path.entry*(1-u*(.37f+.63f*u));
                    var facing=Quaternion.AngleAxis(age*path.spinRate,path.spinAxis)*path.rotation;
                    fallingFaces[falls]=Matrix4x4.TRS(point,facing,V.one*path.radius);
                    var trailing=Quaternion.FromToRotation(V.up,path.entry.normalized);
                    fallingTails[falls++]=Matrix4x4.TRS(point+path.entry.normalized*(path.radius*.48f),trailing,
                        new V(.94f,1.18f+.24f*u+.14f*Sin(19*age+i),.94f)*path.radius);
                    continue;
                }
                if(!path.hit)
                {
                    meteors[i].hit=true;
                    // Late frames must not replay older strikes and sounds together.
                    if(sinceHit<.20f) MeteorImpact(i,path,now);
                }
            }
            DrawMeteors(meteorTail,glow,fallingTails,falls);
            DrawMeteors(meteorFace,solid,fallingFaces,falls);
        }

        static void DrawMeteors(Mesh mesh,Material material,Matrix4x4[] instances,int count)
        {
            if(count==0) return;
            var rp=new RenderParams(material){shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false};
            if(SystemInfo.supportsInstancing) Graphics.RenderMeshInstanced(rp,mesh,0,instances,count);
            else for(int i=0;i<count;i++) Graphics.RenderMesh(rp,mesh,0,instances[i]);
        }

        // The rest of the star world stays, so only the shower's own objects are removed.
        void StopMeteors()
        {
            if(dustBursts!=null) foreach(var dust in dustBursts) if(dust) Destroy(dust.gameObject);
            if(impactAudio) Destroy(impactAudio);
            ReleaseMeteors();
        }

        void ReleaseMeteors()
        {
            if(meteorFace) Destroy(meteorFace);
            if(meteorTail) Destroy(meteorTail);
            meteorBurst?.Dispose();
            meteorBurst=null;
            meteorFace=meteorTail=null;
            meteors=null;
            impactAudio=null;
            dustBursts=null;
            fallingFaces=fallingTails=null;
        }
    }
}
