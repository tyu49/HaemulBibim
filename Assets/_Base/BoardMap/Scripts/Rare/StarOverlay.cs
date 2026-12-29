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
        Text dialogue;
        readonly StarCardFace card;
        readonly Button button;
        readonly Font font;
        readonly float appeared;
        bool revealing;
        StarEvent kind;
        bool flipped;
        public StarOverlay(Font type, bool mine, Action pick)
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
            var rect = Element(veil.transform,"Mystery card",284,400);
            card = rect.gameObject.AddComponent<StarCardFace>();
            button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = card;
            button.transition = Selectable.Transition.None;
            button.interactable = mine;
            button.onClick.AddListener(() => {
                if (!button.interactable) return;
                button.interactable = false;
                pick();
            });
            if (mine && EventSystem.current) button.Select();
            Tick(-10);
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
        public void Reveal(StarEvent result)
        {
            revealing = true;
            kind = result;
            button.interactable = false;
        }
        public void Tick(float t)
        {
            if (t >= 0) { if(veil.activeSelf) veil.SetActive(false); return; }
            float age = Time.unscaledTime - appeared;
            float flip = revealing ? SmoothStep(0,1,(t+StarTiming.Reveal)/.70f) : 0;
            float scale = revealing ? 1+.09f*Sin(PI*flip) : SmoothStep(.8f,1,age/.25f);
            card.rectTransform.anchoredPosition = Vector2.up * (revealing ? 0 : Sin(age*2)*4);
            card.rectTransform.localScale = scale * new Vector3(Max(.003f,Abs(Cos(flip*PI))),1,1);
            if (!flipped && flip>=.5f)
            {
                flipped = true;
                card.Turn(kind);
            }
        }
        public void Say(string line,float age)
        {
            if (!dialogue)
            {
                var plate = Panel(root.transform,"Dialogue",new Color(.045f,.055f,.11f,.96f),.035f,.19f);
                dialogue = Label(plate,"",39,0);
            }
            int letters = Clamp(FloorToInt(age*21),0,line.Length);
            dialogue.text = line.Substring(0,letters);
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
