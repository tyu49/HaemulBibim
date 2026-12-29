using UnityEngine;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace HaemulBibim.Board
{
    internal sealed partial class StarModels
    {
        // A flattened, bottom-tapered loop with a real opening in front of each eye.
        void Spectacle(int side)
        {
            const uint frame = 0x422821;
            V Rim(int i, float scale, float depth)
            {
                float angle = (i + .5f) * PI / 12;
                float x = Cos(angle), y = Sin(angle);
                float dx = Sign(x) * Pow(Abs(x), .45f) * (.44f + .055f*y);
                float dy = Sign(y) * Pow(Abs(y), .45f) * .33f;
                float px = side * .46f + dx * scale;
                return new V(px, .18f + dy * scale, -.95f + .25f * px*px + depth);
            }
            for(int i=0;i<24;i++)
            {
                int j=(i+1)%24;
                Quad(Rim(i,1,0), Rim(j,1,0), Rim(j,.77f,0), Rim(i,.77f,0), C(frame));
                Quad(Rim(i,1,0), Rim(j,1,0), Rim(j,1,.10f), Rim(i,1,.10f), C(0x774323));
                Quad(Rim(i,.77f,0), Rim(j,.77f,0), Rim(j,.77f,.10f), Rim(i,.77f,.10f), C(frame));
            }
        }

        public static Mesh EmojiMeteor()
        {
            var m = new StarModels();
            m.Oval(V.zero,new V(1,1,.84f),0xffc530,24);
            foreach(int side in new[]{-1,1})
            {
                m.Oval(new V(side*.46f,.20f,-.70f),new V(.235f,.245f,.115f),0xffedac);
                m.Oval(new V(side*.43f,.19f,-.81f),new V(.124f,.17f,.055f),0x553a24);
                m.Oval(new V(side*.43f-.035f,.25f,-.86f),V.one*.035f,0xfffbe2,8);
                m.Oval(new V(side*.44f,.58f,-.50f),new V(.22f,.064f,.09f),0x503121,12,-side*12);
                m.Spectacle(side);
                m.Oval(new V(side*.90f,.36f,-.34f),new V(.066f,.068f,.39f),0x422821,12);
                for(int i=0;i<3;i++)
                    m.Oval(new V(side*(.52f+.078f*i),-.23f-.045f*(i%2),-.69f+.05f*i),V.one*.033f,0xb9722a,8);
            }
            m.Oval(new V(0,.38f,-.91f),new V(.19f,.06f,.07f),0x422821,12);
            m.Oval(new V(0,-.45f,-.755f),new V(.31f,.10f,.055f),0x502b1c);
            m.Quad(new V(-.14f,-.42f,-.85f),new V(.14f,-.42f,-.85f),
                new V(.115f,-.59f,-.81f),new V(-.115f,-.59f,-.81f),C(0xfff5d8));
            return m.Done("Spectacled meteor");
        }

        void Spike(V baseCenter,V tip,float radius,uint baseColor,uint tipColor)
        {
            V axis=(tip-baseCenter).normalized;
            V tangent=V.Cross(axis,Abs(axis.y)>.9f?V.right:V.up).normalized*radius;
            V binormal=V.Cross(axis,tangent);
            V Rim(int i)=>baseCenter+tangent*Cos(i*PI/3)+binormal*Sin(i*PI/3);
            for(int i=0;i<6;i++)
            {
                V a=Rim(i), b=Rim(i+1), c=V.Lerp(b,tip,.47f), d=V.Lerp(a,tip,.47f);
                Quad(a,b,c,d,C(baseColor)); Quad(d,c,tip,tip,C(tipColor));
            }
        }

        public static Mesh CometTail()
        {
            var m=new StarModels();
            m.Spike(V.zero,V.up*4.4f,.78f,0xffe174,0xff7835);
            m.Spike(new V(-.47f,0,.12f),new V(-.67f,2.9f,.17f),.36f,0xffae42,0xff5533);
            m.Spike(new V(.46f,0,-.14f),new V(.62f,2.35f,-.22f),.34f,0xffb648,0xff6433);
            return m.Done("Comet flame");
        }

    }
}
