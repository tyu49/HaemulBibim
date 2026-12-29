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
                StarEvent.Taco => 0xbd5025, StarEvent.Dance => 0x962b87,
                StarEvent.Giant => 0x9a3148, StarEvent.Voltage => 0x14599c, _ => 0x283492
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
            var center = front.HasValue ? Vector2.up*33 : Vector2.zero;
            Badge(center,108,0x172065,32,.79f);
            Badge(center,89,gold);Badge(center,84,0x14174b);Badge(center,75,tone);
            for(int i=0;i<8;i++) Badge(center+Dir(22.5f+45*i)*80,3,cream,8);
            Badge(center-Vector2.up*5,63,0xaf642d,10,.51f);
            Badge(center,63,gold,10,.51f); Badge(center+Vector2.up*3,48,cream,10,.51f);
            Badge(Vector2.up*143,16,gold,8,.32f);
            if(!front.HasValue) Badge(Vector2.down*143,16,gold,8,.32f);
        }
    }
}
