using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class StarCardFace : MaskableGraphic
    {
        StarEvent? front;
        internal void Turn(StarEvent kind) { front = kind; SetVerticesDirty(); }

        static Color32 Ink(uint n) => new Color32((byte)(n >> 16), (byte)(n >> 8), (byte)n, 255);
        static Vector2 Dir(float degrees) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            void Fan(Vector2 center, uint hex, Vector2[] ring)
            {
                int k = vh.currentVertCount;
                vh.AddVert(center, Ink(hex), Vector2.one*.5f);
                foreach (var point in ring) vh.AddVert(point, Ink(hex), Vector2.one*.5f);
                for (int i = 0; i < ring.Length; ++i)
                    vh.AddTriangle(k, k + 1 + (i+1)%ring.Length, k+1+i);
            }
            void Panel(float inset, uint hex, float down=0)
            {
                var p = new Vector2[32];
                for (int i=0;i<32;i++)
                {
                    int corner = i/8;
                    p[i] = new Vector2(corner==0 || corner==3 ? 118 : -118, (corner<2 ? 176 : -176)-down)
                         + Dir(90*corner + (i%8)*90f/7) * (24-inset);
                }
                Fan(Vector2.down*down,hex,p);
            }
            void Badge(Vector2 c, float size, uint hex, int n=48, float inner=1)
            {
                var pts = new Vector2[n];
                for (int i=0;i<n;i++) pts[i] = c+Dir(90+360f*i/n)*size*(i%2==0 ? 1 : inner);
                Fan(c,hex,pts);
            }
            const uint gold=0xffcf60, cream=0xfff4b9;
            uint tone = front switch
            {
                StarEvent.Sans => 0x28787e, StarEvent.Taco => 0xbd5025, StarEvent.Dance => 0x962b87,
                StarEvent.Giant => 0x9a3148, StarEvent.Voltage => 0x14599c, StarEvent.EmojiMeteor => 0x753e89, _ => 0x283492
            };
            Panel(0,0x080e37,10); Panel(0,gold); Panel(5,0x101751); Panel(13,0xe9af51); Panel(15,tone);
            for (int s=-1;s<=1;s+=2)
            for (int h=-1;h<=1;h+=2)
            {
                Badge(new Vector2(s*103,h*160),10,cream,8,.34f);
                Badge(new Vector2(s*101,h*111),4,gold,4);
                Badge(new Vector2(s*74,h*132),5,gold,4);
                Badge(new Vector2(s*66,h*107),9,0xffdf79,8,.25f);
            }
            var center = Vector2.zero;
            Badge(center,108,0x172065,32,.79f);
            Badge(center,89,gold);Badge(center,84,0x14174b);Badge(center,75,tone);
            for(int i=0;i<8;i++) Badge(center+Dir(22.5f+45*i)*80,3,cream,8);
            void Stroke(Vector2 a,Vector2 b,float width,uint color)
            {
                var normal=Vector2.Perpendicular((b-a).normalized)*width*.5f;
                Fan((a+b)*.5f,color,new[]{a-normal,b-normal,b+normal,a+normal});
            }
            Vector2 P(float x,float y)=>new Vector2(x,y);
            void Poly(uint color,params Vector2[] points)
            {
                var middle=Vector2.zero;
                foreach(var point in points)middle+=point;
                Fan(middle/points.Length,color,points);
            }
            switch(front)
            {
                case StarEvent.EmojiMeteor:
                    Poly(0xff763a,P(-39,13),P(16,52),P(12,34),P(51,54),P(28,-12));
                    Badge(P(-5,-5),37,0xffcc36);
                    foreach(int side in new[]{-1,1})
                    {
                        var lens=P(-5+side*16,1);
                        Badge(lens,15,0x342135,8);
                        Badge(lens,10,0xffe98b,8);
                        Badge(lens,5,0x342135);
                    }
                    Stroke(P(-8,7),P(0,7),6,0x342135);
                    Stroke(P(-38,12),P(28,12),5,0x342135);
                    Stroke(P(-15,-20),P(6,-20),5,0x342135);
                    Poly(cream,P(-10,-19),P(1,-19),P(1,-28),P(-10,-28));
                    break;
                case StarEvent.Sans:
                    var a=P(-29,-25); var b=P(29,25);
                    Stroke(a,b,19,cream);
                    foreach(var point in new[]{a,b})
                    {
                        Badge(point+P(-6,8),13,cream);
                        Badge(point+P(7,-7),13,cream);
                    }
                    break;
                case StarEvent.Dance:
                    Stroke(P(0,56),P(0,32),5,cream);
                    Badge(P(0,-5),42,0x484681);
                    for(int row=-3;row<=3;row++)
                    for(int col=-3;col<=3;col++)
                    {
                        if(row*row+col*col>10)continue;
                        var pos=P(col*11,row*11-5);
                        uint tile=new uint[]{0xb9faff,0xdfa8ff,0x8cb6ff,0xffecbc}[((row+4)*3+col+4)%4];
                        Poly(tile,pos+P(-4,-4),pos+P(5,-4),pos+P(5,5),pos+P(-4,5));
                    }
                    Badge(P(39,33),14,cream,8,.26f);
                    break;
                case StarEvent.Giant:
                    foreach(int side in new[]{-1,1})Badge(P(side*34,27),17,gold);
                    Badge(center,43,gold);
                    foreach(int side in new[]{-1,1})Badge(P(side*17,6),4,0x332032);
                    Badge(P(0,-8),7,0x332032);
                    Stroke(P(0,-10),P(0,-19),3,0x332032);
                    Stroke(P(-13,-19),P(14,-17),3,0x332032);
                    break;
                case StarEvent.Taco:
                    for(int i=-3;i<=3;i++)
                    {
                        float y=23-i*i*2.8f;
                        Badge(P(i*12,y),14,0x88d76b,10);
                        if(i%2!=0) Badge(P(i*12+3,y+4),8,0xff6554);
                    }
                    var shell=new Vector2[22];
                    for(int i=0;i<shell.Length;i++)
                    {
                        float angle=i*Mathf.PI/(shell.Length-1);
                        shell[i]=P(Mathf.Cos(angle)*52,-26+Mathf.Sin(angle)*54);
                    }
                    Poly(gold,shell);
                    foreach(var point in new[]{P(-23,-13),P(-11,3),P(10,-8),P(26,-15)}) Badge(point,3,0xc67736,6);
                    break;
                case StarEvent.Voltage:
                    Poly(cream,P(13,56),P(-34,-6),P(6,1));
                    Poly(cream,P(-34,-6),P(23,8),P(6,1));
                    Poly(cream,P(-6,-3),P(35,9),P(-16,-55));
                    break;
                default:
                    var hook=new[]{P(-25,23),P(-20,36),P(-7,44),P(11,44),P(25,35),P(28,22),P(22,10),P(4,-2),P(0,-12)};
                    for(int i=0;i<hook.Length;i++)
                    {
                        Badge(hook[i],7,cream,16);
                        if(i>0)Stroke(hook[i-1],hook[i],14,cream);
                    }
                    Badge(P(0,-36),8,gold,16);
                    break;
            }
            Badge(Vector2.up*143,16,gold,8,.32f);
            Badge(Vector2.down*143,16,gold,8,.32f);
        }
    }
}
