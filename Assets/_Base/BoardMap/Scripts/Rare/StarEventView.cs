using System;
using UnityEngine;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace HaemulBibim.Board
{
    // Runs after BoardFollowCamera. Never changes a pawn's gameplay position.
    [DefaultExecutionOrder(800)]
    public sealed partial class StarEventView : MonoBehaviour
    {
        static readonly string[] Dances = { "BadChallenge", "Breakdance", "Dolphin", "Headspin",
            "HipThrust", "KungFuCat", "SixSeven", "TakeTheL", "Twerk", "PlankGroove" };

        BoardTurnManager manager;
        BoardPlayerMotion[] pawns;
        BoardFollowCamera follow;
        BoardTurnHud hud;
        StarAssets assets;
        StarOverlay overlay;
        StarEvent kind;
        int ticket, slot;
        double start;
        bool revealed, started, exploded;
        string[] routine;
        readonly Animator[] dancers = new Animator[4];
        readonly float[] speeds = new float[4];
        readonly int[] beats = new int[4];
        GameObject transient;
        AudioSource eventSounds, danceTrack, followupTrack;
        internal bool DancePlaying => danceTrack;
        internal AudioClip RainMusic => drops != null && assets ? assets.tacoRain : null;
        Transform mirror;
        Light sun;
        Color sunColor;
        float sunPower;
        readonly System.Collections.Generic.List<Bounds> blockers = new System.Collections.Generic.List<Bounds>();
        Quaternion savedTurn;
        V savedPos;
        bool driving;

        internal void Bind(BoardTurnManager board, BoardPlayerMotion[] players, BoardFollowCamera rig, BoardTurnHud ui)
        {
            manager=board; pawns=players; follow=rig; hud=ui;
            manager.MapChangeStarted += OnMapChange;
        }
        void OnMapChange(int map,int id) => ClearMap();

        internal void Offer(int id,int player,bool mine)
        {
            if(overlay!=null) Close(ticket);
            if(player<0 || player>=pawns.Length) return;
            assets=Resources.Load<StarAssets>("StarEventAssets");
            if(!assets || !assets.fire || !assets.font || !assets.facets)
            {
                Debug.LogError("StarEventAssets references are incomplete.",this);
                return;
            }
            ticket=id;slot=player;
            overlay=new StarOverlay(assets.font,mine,()=>manager.PickStarRpc(id));
            hud.SetCinematic(true);
        }

        void PlayEventSound(AudioClip clip,float volume=1f)
        {
            if(!clip || !world) return;
            if(!eventSounds)
            {
                eventSounds=world.AddComponent<AudioSource>();
                eventSounds.playOnAwake=false;
            }
            eventSounds.PlayOneShot(clip,volume);
        }

        internal void Reveal(int id,StarEvent result,BoardEraMap map,double begin,int seed)
        {
            if(ticket!=id || overlay==null || revealed) return;
            revealed=true;
            start=begin;
            kind=result;
            overlay.Reveal(result);
            PrepareWorld(map);
            PlayEventSound(assets.cardFlip);
            if(kind==StarEvent.EmojiMeteor) meteorSeed=seed;
            blockers.Clear();
            foreach(string name in new[]{"Buildings","Landmarks","Props"})
            {
                var group=map.Group(name);
                if(!group) continue;
                foreach(var part in group.GetComponentsInChildren<MeshRenderer>())
                    if(part.bounds.size.y>1.25f) blockers.Add(part.bounds);
            }
            if(kind==StarEvent.Dance)
            {
                var rng=new System.Random(seed);
                routine=new string[6];
                int last=-1;
                for(int i=0;i<routine.Length;i++)
                {
                    int index=rng.Next(Dances.Length-(i==0?0:1));
                    if(last>=0 && index>=last) index++;
                    routine[i]=Dances[index];
                    last=index;
                }
            }
        }

        void LateUpdate()
        {
            if(manager && manager.IsSpawned) Sample(manager.NetworkManager.ServerTime.Time);
        }

        internal void Sample(double now)
        {
            TickWorld(now);
            if(overlay==null) return;
            float t=revealed ? (float)(now-start) : -100;
            overlay.Tick(t);
            if(t<0) return;
            var actor=pawns[slot];
            if(!actor || !actor.gameObject.activeInHierarchy) {Close(ticket);return;}
            if(!started)
            {
                started=true;
                transient=new GameObject("Star cut");
                if(kind==StarEvent.Taco) StartRain();
                if(kind==StarEvent.EmojiMeteor) StartMeteorShower();
                if(kind==StarEvent.Giant) { StartGiant(start); PlayEventSound(assets.bearArrival,.4f); }
                if(kind==StarEvent.Dance || kind==StarEvent.Voltage)
                {
                    for(int i=0;i<pawns.Length;i++) beats[i]=-1;
                }
            }
            if(kind==StarEvent.Sans) { SansIntro(t); return; }
            if(kind==StarEvent.EmojiMeteor) { MeteorShot(t); return; }
            if(kind==StarEvent.Taco) return;
            if(kind==StarEvent.Giant) { GiantShot(t); return; }
            float dance=t-StarTiming.Teaser;
            float until=StarTiming.Duration(kind)-t;
            overlay.Bars(Min(SmoothStep(0,1,t/.36f),SmoothStep(0,1,until/.4f)));
            V p=actor.transform.position;
            if(dance<0)
            {
                // Shoes, shoulder silhouette, eyes, whip out to a full body shot.
                if(t<.65f) Shot(p+V.up*.16f,.86f+t*.29f,-52+t*22,8);
                else if(t<1.26f) Shot(p+V.up*.59f,1.14f,68-t*16,-7);
                else if(t<2.10f) Shot(p+V.up*.92f,.69f+(t-1.26f)*.23f,-25+(t-1.26f)*32,4);
                else Shot(p+V.up*.63f,Lerp(.92f,2.85f,SmoothStep(0,1,(t-2.10f)/.7f)),0,5);
                return;
            }
            var track=kind==StarEvent.Dance ? assets.danceMusic : assets.voltageMusic;
            var second=kind==StarEvent.Dance ? (assets.danceFollowupAlt && UnityEngine.Random.value<.5f ? assets.danceFollowupAlt : assets.danceFollowup) : null;
            if(!track) { track=second; second=null; }
            if(track && !danceTrack && !exploded)
            {
                danceTrack=HaemulAudio.Channel(transient,!second,kind==StarEvent.Dance ? .48f : .42f);
                danceTrack.clip=track;
                if(second)
                {
                    followupTrack=HaemulAudio.Channel(transient,true,.48f);
                    followupTrack.clip=second;
                    double begin=AudioSettings.dspTime+.06;
                    danceTrack.PlayScheduled(begin);
                    followupTrack.PlayScheduled(begin+(double)track.samples/track.frequency);
                }
                else danceTrack.Play();
            }
            if(kind==StarEvent.Dance) Disco(dance,p);
            else Voltage(dance,p);
        }

        void Shot(V target,float distance,float yaw,float pitch,float blend=1,float roll=0)
        {
            if(!driving)
            {
                savedTurn=follow.transform.rotation;
                savedPos=follow.transform.position;
                driving=true;
            }
            Quaternion q=Quaternion.Euler(pitch,yaw,0);
            if (distance<16)
            {
                while (pitch<72 && Blocked(target,-(q*V.forward),distance))
                {
                    pitch+=10;
                    q=Quaternion.Euler(pitch,yaw,0);
                }
            }
            follow.transform.SetPositionAndRotation(V.Lerp(follow.transform.position,target-q*V.forward*distance,blend),
                Quaternion.Slerp(follow.transform.rotation,q*Quaternion.Euler(0,0,roll),blend));
        }

        bool Blocked(V target,V direction,float distance)
        {
            var ray=new Ray(target,direction);
            foreach (var box in blockers)
                if (box.IntersectRay(ray,out float t) && t>0 && t<distance+.35f) return true;
            return false;
        }

        void Play(int i,int beat,string name,float speed,float seconds)
        {
            var pawn=pawns[i];
            if(!pawn || !pawn.isActiveAndEnabled || pawn.IsJumping || beats[i]==beat) return;
            if(!dancers[i])
            {
                dancers[i]=pawn.GetComponent<Animator>();
                speeds[i]=dancers[i].speed;
            }
            var anim=dancers[i];
            anim.speed=speed;
            beats[i]=beat;
            float normalized=0;
            foreach(var clip in anim.runtimeAnimatorController.animationClips)
                if(clip.name==name) {normalized=Repeat(seconds*speed/clip.length,1);break;}
            anim.Play("Base Layer."+name,0,normalized);
        }

        void Disco(float t,V p)
        {
            if(!mirror)
            {
                sun=RenderSettings.sun;
                if(!sun)
                    foreach(var light in FindObjectsByType<Light>())
                        if(light.type==LightType.Directional) {sun=light;break;}
                if(sun){sunColor=sun.color;sunPower=sun.intensity;}
                MakeMirror();
            }
            if(sun)
            {
                sun.color=Color.HSVToRGB(Repeat(t*.28f,1),.86f,1);
                sun.intensity=sunPower*(1.25f+.24f*Sin(t*9));
            }
            int section=Min(5,(int)(t/5));
            V group=V.zero;
            int count=0;
            float spread=0;
            for(int i=0;i<pawns.Length;i++)
            {
                if(!pawns[i].gameObject.activeInHierarchy || (i!=slot && t<1.75f))continue;
                Play(i,section,routine[section],2.5f,t-section*5);
                group+=pawns[i].transform.position;
                count++;
            }
            group/=Max(1,count);
            foreach(var a in dancers) if(a) spread=Max(spread,V.Distance(group,a.transform.position));
            TickMirror(t);
            float k=Repeat(t,5);
            if(k<2.2f)
                Shot(p+V.up*.65f,3.2f+.23f*Sin(t*3),34*Sin(t*1.8f),10+7*Cos(t*2));
            else if(section%2==0 && k>3.55f)
                Shot(center+V.up*4,Max(28,extent*1.55f),14*Sin(t*.6f),46);
            else
                Shot(group+V.up*.8f,Max(4.1f,spread*2.2f+3),-15+6*k,spread>4?56:20);
        }

        void Voltage(float t,V p)
        {
            float after=t-StarTiming.Sigma;
            float boom=after-StarTiming.SixSeven;
            if(boom<0)
            {
                if(after<0) Play(slot,0,"SigmaFace",3,t);
                else Play(slot,1,"SixSeven",3,after);
                Electricity(p+V.up*.62f,t);
                Shot(p+V.up*(after<0?.79f:.64f),after<0?1.98f:3.38f+.24f*Sin(8*t),20*Sin(3*t),7);
            }
            else
            {
                if(!exploded)
                {
                    exploded=true;
                    EndDance();
                    PlayEventSound(assets.voltageBurst);
                    Blacken(pawns[slot].transform.Find("Player").GetComponent<Renderer>());
                    StopArcs();
                    Burst(p+V.up*.6f,1.55f,24);
                }
                float shake=.125f*Exp(-6*boom);
                Shot(p+V.up*.62f+shake*new V(Sin(89*t),Cos(61*t),0),3.9f-.7f*boom,0,11);
                AnimateBurst(boom);
            }
        }

        void EndDance()
        {
            if(danceTrack) danceTrack.Stop();
            if(followupTrack) followupTrack.Stop();
            danceTrack=followupTrack=null;
            for(int i=0;i<dancers.Length;i++)
            {
                var a=dancers[i];if(!a) continue;
                a.speed=speeds[i];
                if(a.isActiveAndEnabled && !pawns[i].IsJumping) a.Play("Base Layer.Idle",0,0);
                dancers[i]=null;
            }
        }
        internal void Close(int id)
        {
            if(ticket!=id || overlay==null) return;
            EndDance();
            if(sun) {sun.color=sunColor;sun.intensity=sunPower;sun=null;}
            if(driving && follow) follow.transform.SetPositionAndRotation(savedPos,savedTurn);
            driving=false;
            if(hud) hud.SetCinematic(false);
            if(transient) Destroy(transient);
            mirror=null;transient=null;
            ResetCutEffects();
            overlay.Dispose();overlay=null;
            started=revealed=exploded=false;
        }
        internal void ClearMap()
        {
            Close(ticket);
            ResetWorld();
        }
        void OnDestroy()
        {
            if(manager) manager.MapChangeStarted-=OnMapChange;
            ClearMap();
        }
    }
}
