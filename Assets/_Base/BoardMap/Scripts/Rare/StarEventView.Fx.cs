using UnityEngine;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace HaemulBibim.Board
{
    public sealed partial class StarEventView
    {
        Light[] spots;
        LineRenderer[] rays, arcs;
        Transform[] sparks;
        Light flash, voltage;
        V epicenter;
        float radius;

        Light Lamp(Transform parent,V p,Color color,float range,float power)
        {
            var lamp=new GameObject("Glow").AddComponent<Light>();
            lamp.transform.SetParent(parent,false);
            lamp.transform.position=p;
            lamp.range=range;lamp.intensity=power;lamp.color=color;
            return lamp;
        }
        LineRenderer Beam(Transform parent,V a,V b,float width,Color color)
        {
            var line=new GameObject("Ray").AddComponent<LineRenderer>();
            line.transform.SetParent(parent,false);
            line.sharedMaterial=glow;
            line.useWorldSpace=true;
            line.startWidth=line.endWidth=width;
            line.startColor=line.endColor=color;
            line.positionCount=2;
            line.SetPosition(0,a);line.SetPosition(1,b);
            line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows=false;
            return line;
        }
        void MakeMirror()
        {
            if(!discoBall)discoBall=StarModels.Disco();
            mirror=Prop("Disco",transient.transform,discoBall,glow);
            mirror.position=center+V.up*12;
            rays=new LineRenderer[14];
            spots=new Light[4];
            for(int i=0;i<rays.Length;i++)
            {
                var r=rays[i]=Beam(transient.transform,mirror.position,center,.05f,Color.white);
                r.endWidth=.26f;
            }
            for(int i=0;i<4;i++)spots[i]=Lamp(transient.transform,center,Color.white,extent*.84f,10);
        }
        void TickMirror(float t)
        {
            mirror.localScale=V.one*SmoothStep(0,4.4f,t/.6f);
            mirror.rotation=Quaternion.Euler(12,t*110,8);
            for(int i=0;i<rays.Length;i++)
            {
                V d=Quaternion.Euler(0,t*58+360f*i/rays.Length,0)*V.forward;
                var r=rays[i];
                r.SetPosition(1,center+d*extent*(.65f+.24f*Sin(t*2+i)));
                r.startColor=r.endColor=Color.HSVToRGB(Repeat(t*.38f+i*.21f,1),.82f,1);
            }
            for(int i=0;i<4;i++)
            {
                spots[i].color=Color.HSVToRGB(Repeat(i*.25f+t*.34f,1),1,1);
                spots[i].transform.position=center+V.up*4+Quaternion.Euler(0,t*37+i*90,0)*V.forward*extent*.45f;
            }
        }

        void Electricity(V p,float t)
        {
            if(arcs==null)
            {
                arcs=new LineRenderer[32];
                for(int i=0;i<arcs.Length;i++)
                {
                    var line=arcs[i]=Beam(transient.transform,p,p,i%2==0?.023f:.24f,
                        i%2==0 ? new Color(.13f,.27f,.98f):new Color(.14f,.47f,1));
                    if(i%2==1)line.sharedMaterial=lightning;
                    line.endWidth*=.28f;
                    line.positionCount=13;
                    line.numCornerVertices=2;
                }
                voltage=Lamp(transient.transform,p,Color.cyan,3,1);
            }
            voltage.intensity=1.25f+.55f*Sin(t*16);
            voltage.transform.position=p+new V(.45f,.23f,-.42f);
            var random=new System.Random(FloorToInt(t*16));
            for(int i=0;i<16;i++)
            {
                float a=i*PI/4+t*.6f;
                V axis=new V(Cos(a),Sin(a),0),aside=new V(-axis.y,axis.x,0);
                bool branch=i>=8;
                V origin=branch?arcs[(i-8)*2].GetPosition(6):p+axis*.23f;
                V dir=branch?(axis+aside)*.36f:axis*(.54f+(float)random.NextDouble()*.64f);
                for(int j=0;j<13;j++)
                {
                    float k=j/12f;
                    float d=((float)random.NextDouble()-.5f)*.24f*Sin(k*PI);
                    V pos=origin+dir*k+aside*d;
                    arcs[i*2].SetPosition(j,pos);
                    arcs[i*2+1].SetPosition(j,pos-V.forward*.019f);
                }
            }
        }
        void StopArcs()
        {
            if(arcs!=null)foreach(var line in arcs)line.enabled=false;
            if(voltage)voltage.enabled=false;
        }
        void Burst(V p,float size,int count)
        {
            epicenter=p;
            radius=size;
            sparks=new Transform[count];
            for(int i=0;i<count;i++)sparks[i]=Prop("Pop",transient.transform,puff,i%2==0?glow:solid);
            flash=Lamp(transient.transform,p,new Color(1,.48f,.13f),5,28);
        }
        void AnimateBurst(float t)
        {
            flash.intensity=28*Exp(-12*t);
            for(int i=0;i<sparks.Length;i++)
            {
                V dir=Quaternion.Euler(i*79,i*131,0)*V.forward;
                sparks[i].position=epicenter+radius*(dir*(1-Exp(-4*t))+V.up*(t*.75f-t*t));
                sparks[i].localScale=V.one*(radius*(.28f+i%5*.065f)*Max(0,1-1.65f*t));
            }
        }
        void ResetCutEffects()
        {
            sparks=null; arcs=null; voltage=null; flash=null; dust=null; rays=null; spots=null;
        }
    }
}
