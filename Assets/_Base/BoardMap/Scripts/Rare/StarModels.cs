using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace HaemulBibim.Board
{
    // One vertex-coloured mesh per prop. Dimensions are local to the prop.
    internal sealed partial class StarModels
    {
        readonly List<V> vertices = new List<V>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<int> faces = new List<int>();
        static Color32 C(uint c) => new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
        void Quad(V a,V b,V c,V d,Color32 color)
        {
            int n=vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            for(int j=0;j<4;j++) colors.Add(color);
            faces.Add(n);faces.Add(n+1);faces.Add(n+2);
            faces.Add(n);faces.Add(n+2);faces.Add(n+3);
        }
        Mesh Done(string name)
        {
            var mesh=new Mesh { name=name };
            mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetTriangles(faces,0);
            mesh.RecalculateBounds();
            return mesh;
        }
        static V Globe(float a,float b) => new V(Cos(a)*Cos(b),Sin(b),Sin(a)*Cos(b));
        void Oval(V center,V radii,uint color,int n=16,float tilt=0)
        {
            var turn=Quaternion.Euler(0,0,tilt);
            V At(float i,float j) => center+turn*V.Scale(radii,Globe(2*PI*i/n,PI*(2*j/n-.5f)));
            for(int i=0;i<n;i++)
            for(int j=0;j<n/2;j++) Quad(At(i,j),At(i+1,j),At(i+1,j+1),At(i,j+1),C(color));
        }
        public static Mesh Bear()
        {
            var m=new StarModels();
            const uint honey=0xffbd50, ink=0x28120f;
            m.Oval(new V(0,10,0),new V(8.6f,10,6.8f),honey,28);
            m.Oval(new V(0,10,-5.1f),new V(6.3f,6.8f,2),0xffe9ae,24);
            foreach(int s in new[]{-1,1})
            {
                m.Oval(new V(4.1f*s,3,-1),new V(4,3.5f,5),honey,20);
                m.Oval(new V(9*s,11,0),new V(2.4f,5,2.7f),honey,18,s*49);
                m.Oval(new V(12*s,32,1),new V(3.9f,4,3.5f),honey,20);
                m.Oval(new V(12*s,32,-.6f),new V(2.8f,3,2.2f),0xf29748,16);
            }
            m.Oval(new V(0,24,0),new V(14,11.4f,10.5f),honey,36);
            foreach(int s in new[]{-1,1})
            {
                m.Oval(new V(6.45f*s,23.25f+.14f*s,-9.28f),new V(1.28f,.91f,.59f),ink,20);
                m.Oval(new V(8*s,21,-8.1f),new V(2,.72f,.5f),0xff914f,16);
            }
            m.Oval(new V(-.65f,22.25f,-10.44f),new V(2.12f,1.29f,.82f),ink,20);
            m.Oval(new V(-.6f,20.67f,-10.14f),new V(.26f,1.35f,.31f),ink);
            m.Oval(new V(.28f,19.55f,-9.64f),new V(5.53f,.36f,.47f),ink,24,2);
            m.Oval(new V(5.46f,20.06f,-8.94f),new V(1.33f,.36f,.61f),ink,16,23);
            return m.Done("Honey giant");
        }
        public static Mesh Taco()
        {
            var m=new StarModels();
            for(int s=-1;s<=1;s+=2)
            {
                V Rim(float t,float r) => new V(.59f*Cos(t)*r,.5f*Sin(t)*r-.16f,s*(.12f+.17f*Sin(t)*r));
                for(int i=0;i<12;i++)
                {
                    float a=PI*i/12,b=PI*(i+1)/12;
                    m.Quad(Rim(a,0),Rim(a,.9f),Rim(b,.9f),Rim(b,0),C(i%2==0?0xffbd36u:0xffc848u));
                    m.Quad(Rim(a,.9f),Rim(a,1),Rim(b,1),Rim(b,.9f),C(0xffe06d));
                }
            }
            m.Oval(new V(0,.05f,0),new V(.55f,.28f,.18f),0x9d4125,10);
            for(int i=0;i<7;i++)
            {
                float x=(i-3)*.144f,y=.28f-x*x*1.26f;
                m.Oval(new V(x,y,0),new V(.145f,.158f,.2f),i%2==0?0x64c138u:0x9dda3au,6);
                if(i%2==1)m.Oval(new V(x,y+.12f,-.083f),V.one*.096f,0xf4442a,6);
            }
            return m.Done("Crunch");
        }
        public static Mesh Disco()
        {
            var m=new StarModels();
            var random=new System.Random(40);
            m.Oval(V.zero,V.one*.98f,0x2f3457,28);
            for(int i=0;i<24;i++)
            for(int j=-6;j<6;j++)
            {
                V At(float x,float y) => Globe((i+x)*PI/12,(j+y)*PI/12);
                Color tint=Color.HSVToRGB((i*.07f+j*.06f+1)%1,.3f,.62f+.38f*(float)random.NextDouble());
                m.Quad(At(.03f,.03f),At(.97f,.03f),At(.97f,.97f),At(.03f,.97f),random.Next(5)==0 ? Color.white : tint);
            }
            return m.Done("Mirror facets");
        }
        public static Mesh Puff(uint tint=0xffdfb2)
        {
            var m=new StarModels(); m.Oval(V.zero,V.one,tint,8); return m.Done("Dust");
        }
    }
}
