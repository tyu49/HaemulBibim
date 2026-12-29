using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using static UnityEngine.Mathf;

namespace HaemulBibim.Board
{
    internal sealed class StarOverlay
    {
        readonly GameObject root, veil;
        readonly RectTransform upper, lower;
        readonly Text heading, timer;
        readonly StarCardFace[] cards = new StarCardFace[3];
        readonly Button[] buttons = new Button[3];
        readonly Font font;
        readonly float appeared;
        int choice = -1;
        StarEvent kind;
        bool flipped;
        static readonly string[] Names = { "타코 비", "댄스 타임", "거대 곰의 습격", "댄스 타임 2" };

        public StarOverlay(Font type, bool mine, Action<int> pick)
        {
            appeared = Time.unscaledTime;
            font = type;
            root = new GameObject("Star event",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 31000;
            var scale = root.GetComponent<CanvasScaler>();
            scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution = new Vector2(1600,900);
            scale.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            upper = Panel(root.transform,"Top",Color.black, .9f,1);
            lower = Panel(root.transform,"Bottom",Color.black,0,.1f);
            Bars(0);
            veil = Panel(root.transform,"Card selection",new Color(.018f,.027f,.107f,.82f),0,1).gameObject;
            heading = Label(veil.transform, mine ? "카드 한 장을 골라 주세요" : "플레이어가 카드를 고르고 있어요", 54,305);
            timer = Label(veil.transform,"",32,-310);
            for(int i=0;i<3;i++)
            {
                var rect = Element(veil.transform,"Card "+(i+1),284,400);
                cards[i] = rect.gameObject.AddComponent<StarCardFace>();
                var b = buttons[i] = rect.gameObject.AddComponent<Button>();
                b.targetGraphic = cards[i];
                b.transition = Selectable.Transition.None;
                b.interactable = mine;
                int index = i;
                b.onClick.AddListener(() => {
                    if(choice >= 0) return;
                    foreach(var other in buttons) other.interactable = false;
                    pick(index);
                });
            }
            if(mine && EventSystem.current) buttons[1].Select();
            Tick(20,-10);
        }
        static RectTransform Element(Transform parent,string name,float width,float height)
        {
            var rect = new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer)).GetComponent<RectTransform>();
            rect.SetParent(parent,false);
            rect.sizeDelta = new Vector2(width,height);
            return rect;
        }
        static RectTransform Panel(Transform parent,string name,Color color,float bottom,float top)
        {
            var rect=Element(parent,name,0,0);
            rect.anchorMin = new Vector2(0,bottom);
            rect.anchorMax = new Vector2(1,top);
            rect.gameObject.AddComponent<Image>().color=color;
            return rect;
        }
        Text Label(Transform parent,string message,int size,float y)
        {
            var rect=Element(parent,"Label",1150,90);
            rect.anchoredPosition=Vector2.up*y;
            var label=rect.gameObject.AddComponent<Text>();
            label.font=font;
            label.fontSize=size;
            label.alignment=TextAnchor.MiddleCenter;
            label.color=new Color(1,.955f,.78f);
            label.text=message;
            label.raycastTarget=false;
            return label;
        }
        public void Reveal(int card,StarEvent result)
        {
            choice = card;
            kind = result;
            foreach (var b in buttons) b.interactable=false;
            timer.text="";
            heading.text="희귀 이벤트";
        }
        public void Tick(float remaining,float t)
        {
            if (t>=0) { if(veil.activeSelf) veil.SetActive(false); return; }
            float age = Time.unscaledTime-appeared;
            float flip = SmoothStep(0,1,(t+StarTiming.Reveal)/.62f);
            if(choice<0) timer.text = CeilToInt(Max(0,remaining))+"초";
            for (int i=0;i<3;i++)
            {
                var r=cards[i].rectTransform;
                bool chosen=choice==i;
                bool focus=buttons[i].interactable && EventSystem.current && EventSystem.current.currentSelectedGameObject==r.gameObject;
                float enter = choice>=0 ? 1 : SmoothStep(0,1,(age-i*.08f)/.35f);
                float slide = choice<0 ? 0 : flip;
                r.anchoredPosition=new Vector2((i-1)*350*(chosen?1-slide:1),-22*Abs(i-1)+
                    (focus?24:0) + Sin(age*2+i)*5-(1-enter)*170-(chosen ? 0:slide*75));
                r.localEulerAngles=Vector3.forward*((1-i)*5*(1-slide));
                r.localScale=Vector3.one * Max(.001f, enter * (chosen ? 1+.16f*slide : 1-slide));
                if(chosen)
                {
                    r.localScale=Vector3.Scale(r.localScale,new Vector3(Abs(Cos(flip*PI)),1,1));
                    if(!flipped && flip>=.5f)
                    {
                        flipped=true;
                        cards[i].Turn(kind);
                        Label(r,Names[(int)kind],34,-111);
                    }
                }
            }
        }
        public void Bars(float t)
        {
            upper.pivot = new Vector2(.5f,1); lower.pivot = new Vector2(.5f,0);
            upper.offsetMin=upper.offsetMax=lower.offsetMin=lower.offsetMax=Vector2.zero;
            upper.localScale=lower.localScale=new Vector3(1,Clamp01(t),1);
        }
        public void Dispose() { if(root) { root.SetActive(false); UnityEngine.Object.Destroy(root); } }
    }
}
