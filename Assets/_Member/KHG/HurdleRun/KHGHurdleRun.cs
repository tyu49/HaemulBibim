using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace KHG.HurdleRun
{
    [DisallowMultipleComponent]
    public sealed class KHGHurdleRun : MonoBehaviour
    {
        [SerializeField, Range(4, 30)] int hurdleCount = 12;
        [SerializeField, Range(60, 160)] float beatsPerMinute = 100;
        [SerializeField, Range(4, 12)] float speed = 7;
        public event Action<int, double> Finished;
        public int FinalScore => timing == null ? 0 : timing.Score;

        enum Phase { Ready, Intro, Countdown, Running, Results }
        Phase phase;
        KHGHurdleTiming timing;
        double phaseStarted, runStarted, pausedAt;
        bool paused;
        Camera view;
        Transform runner, model;
        Animator animator;
        Transform[] hurdles;
        readonly List<Transform> scenery = new();
        readonly List<float> sceneryX = new();
        readonly List<Material> materials = new();
        readonly List<Transform> stripes = new();
        Font font;
        double jumpAt = -100, feedbackAt = -100;
        float stumble;
        string feedback = "";
        HurdleGrade feedbackGrade;
        readonly Color ink = new Color32(29, 55, 61, 255);
        readonly Color cream = new Color32(255, 248, 228, 255);
        readonly Color teal = new Color32(31, 130, 126, 255);
        readonly Color orange = new Color32(244, 130, 66, 255);
        const float RunnerX = -4;
        const double JumpSeconds = .76;
        const double CrossingDelay = .3;
        double Now => Time.unscaledTimeAsDouble;
        double RunTime => (paused ? pausedAt : Now) - runStarted;

        void Start()
        {
            timing = new KHGHurdleTiming(hurdleCount, beatsPerMinute);
            BuildWorld();
            if (!enabled) return;
            phaseStarted = Now;
            PositionHurdles(0);
        }

        public void RestartRun()
        {
            timing = new KHGHurdleTiming(hurdleCount, beatsPerMinute);
            paused = false;
            phase = Phase.Intro;
            phaseStarted = Now;
            jumpAt = feedbackAt = -100;
            feedback = "";
            stumble = 0;
            runner.localPosition = new Vector3(RunnerX, 0, 0);
            for (int i = 0; i < hurdles.Length; i++) hurdles[i].localRotation = Quaternion.identity;
            PositionHurdles(0);
        }

        void Update()
        {
            if (timing == null) return;
            var keyboard = Keyboard.current;
            bool space = keyboard != null && keyboard.spaceKey.wasPressedThisFrame;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && phase == Phase.Running) TogglePause();
            if (paused) return;
            double age = Now - phaseStarted;
            if (phase == Phase.Ready && space) RestartRun();
            else if (phase == Phase.Intro && age >= 2.2) { phase = Phase.Countdown; phaseStarted = Now; }
            else if (phase == Phase.Countdown && age >= 3)
            { phase = Phase.Running; runStarted = Now; phaseStarted = Now; }
            else if (phase == Phase.Results && keyboard != null && keyboard.rKey.wasPressedThisFrame) RestartRun();
            if (phase == Phase.Running)
            {
                double time = RunTime;
                if (timing.Advance(time) > 0) Feedback(HurdleGrade.Miss);
                if (space && time - jumpAt >= JumpSeconds)
                {
                    jumpAt = time;
                    var grade = timing.Press(time);
                    if (grade != HurdleGrade.None) Feedback(grade);
                }
                PositionHurdles(time);
                float jump = (float)((time - jumpAt) / JumpSeconds);
                float height = jump >= 0 && jump < 1 ? Mathf.Sin(jump * Mathf.PI) * 1.75f : 0;
                runner.localPosition = new Vector3(RunnerX, height, 0);
                stumble = Mathf.MoveTowards(stumble, 0, Time.unscaledDeltaTime * 4);
                model.localRotation = Quaternion.Euler(stumble * 13, 90, -stumble * 12);
                foreach (var stripe in stripes)
                    stripe.localPosition = new Vector3(-18 + Mathf.Repeat(stripe.GetSiblingIndex() * 3 - (float)time * speed, 66), .018f, stripe.localPosition.z);
                for (int i = 0; i < scenery.Count; i++)
                {
                    var p = scenery[i].localPosition;
                    p.x = -22 + Mathf.Repeat(sceneryX[i] + 22 - (float)time * speed, 100);
                    scenery[i].localPosition = p;
                }
                if (time >= timing.EndTime)
                {
                    phase = Phase.Results;
                    phaseStarted = Now;
                    runner.localPosition = new Vector3(RunnerX, 0, 0);
                    Finished?.Invoke(timing.Score, timing.Accuracy);
                }
            }
            if (animator) animator.speed = paused || phase == Phase.Results || phase == Phase.Ready ? 0 : 1.12f;
            FitCamera();
        }

        void TogglePause()
        {
            if (!paused) { pausedAt = Now; paused = true; if (animator) animator.speed = 0; }
            else { runStarted += Now - pausedAt; phaseStarted += Now - pausedAt; paused = false; }
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && phase == Phase.Running && !paused) TogglePause();
        }

        void Feedback(HurdleGrade grade)
        {
            feedbackGrade = grade;
            feedback = grade == HurdleGrade.Perfect ? "PERFECT" : grade == HurdleGrade.Good ? "GOOD" : "MISS";
            feedbackAt = Now;
            if (grade == HurdleGrade.Miss) stumble = 1;
        }

        void PositionHurdles(double time)
        {
            for (int i = 0; i < hurdles.Length; i++)
            {
                float x = RunnerX + (float)(timing.Target(i) + CrossingDelay - time) * speed;
                hurdles[i].localPosition = new Vector3(x, 0, 0);
                hurdles[i].gameObject.SetActive(x > -20 && x < 52);
                if (timing.Grade(i) == HurdleGrade.Miss && time >= timing.Target(i) + CrossingDelay)
                    hurdles[i].localRotation = Quaternion.Euler(0, 0, -68);
            }
        }

        void FitCamera()
        {
            Vector3 position = new Vector3(0, 5.3f, -14.5f);
            Vector3 aim = new Vector3(1.2f, 1.0f, 0);
            if (phase == Phase.Intro)
            {
                float t = Mathf.SmoothStep(0, 1, (float)((Now - phaseStarted) / 2.2));
                position = Vector3.Lerp(new Vector3(-10, 2.1f, -6), position, t);
                aim = Vector3.Lerp(new Vector3(RunnerX, 1.1f, 0), aim, t);
            }
            view.transform.position = position;
            view.transform.LookAt(aim);
        }

        Material Material(string name, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) shader = Shader.Find("Standard");
            var mat = new Material(shader) { name = name, color = color };
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", .18f);
            materials.Add(mat);
            return mat;
        }

        Transform Shape(string name, PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            var collider = go.GetComponent<Collider>();
            if (collider) Destroy(collider);
            return go.transform;
        }

        void BuildWorld()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.75f, .85f, .88f);
            RenderSettings.ambientEquatorColor = new Color(.54f, .66f, .62f);
            RenderSettings.ambientGroundColor = new Color(.25f, .32f, .29f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color32(186, 220, 218, 255);
            RenderSettings.fogStartDistance = 45;
            RenderSettings.fogEndDistance = 115;
            var cameraObject = new GameObject("Hurdle Camera", typeof(Camera), typeof(AudioListener));
            cameraObject.transform.SetParent(transform, false);
            view = cameraObject.GetComponent<Camera>();
            view.tag = "MainCamera";
            view.backgroundColor = RenderSettings.fogColor;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.fieldOfView = 45;
            view.farClipPlane = 140;
            var sun = new GameObject("Afternoon Sun", typeof(Light));
            sun.transform.SetParent(transform, false);
            sun.transform.rotation = Quaternion.Euler(45, -35, 0);
            var light = sun.GetComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.6f; light.color = new Color(1, .91f, .77f); light.shadows = LightShadows.Soft;
            var grass = Material("Sage grass", new Color32(139, 177, 139, 255));
            var track = Material("Terracotta track", new Color32(194, 106, 79, 255));
            var white = Material("Warm chalk", cream);
            var green = Material("Trackside teal", teal);
            var bark = Material("Tree bark", new Color32(114, 90, 68, 255));
            var leaf = Material("Tree leaves", new Color32(80, 139, 115, 255));
            var orangeMat = Material("Hurdle orange", orange);
            Shape("Grass", PrimitiveType.Cube, transform, new Vector3(10, -.36f, 2), new Vector3(180, .5f, 100), grass);
            Shape("Running track", PrimitiveType.Cube, transform, new Vector3(10, -.12f, 0), new Vector3(170, .22f, 7), track);
            for (int lane = 0; lane < 5; lane++)
                Shape("Lane line", PrimitiveType.Cube, transform, new Vector3(10, .012f, -3.3f + lane * 1.65f), new Vector3(170, .02f, .05f), white);
            var stripeRoot = new GameObject("Moving lane ticks").transform;
            stripeRoot.SetParent(transform, false);
            for (int i = 0; i < 22; i++)
                stripes.Add(Shape("Distance tick", PrimitiveType.Cube, stripeRoot, new Vector3(i * 3 - 18, .018f, -2.5f), new Vector3(.75f, .025f, .10f), white));
            Shape("Track border", PrimitiveType.Cube, transform, new Vector3(10, .12f, 3.8f), new Vector3(170, .24f, .2f), white);
            for (int i = 0; i < 22; i++)
            {
                var root = new GameObject("Trackside tree").transform;
                root.SetParent(transform, false);
                float x = i * 4.7f - 20;
                root.localPosition = new Vector3(x, 0, 7 + (i % 3) * 3);
                Shape("Trunk", PrimitiveType.Cylinder, root, new Vector3(0, 1.0f, 0), new Vector3(.3f, 1, .3f), bark);
                Shape("Crown", PrimitiveType.Sphere, root, new Vector3(0, 2.5f, 0), new Vector3(2.1f, 2.6f, 2.1f), leaf);
                scenery.Add(root); sceneryX.Add(x);
            }
            for (int i = 0; i < 9; i++)
            {
                float x = i * 10 - 22;
                var flag = new GameObject("Trackside banner").transform;
                flag.SetParent(transform, false); flag.localPosition = new Vector3(x, 0, 4.3f);
                Shape("Flagpole", PrimitiveType.Cylinder, flag, new Vector3(0, 1.7f, 0), new Vector3(.06f, 1.7f, .06f), white);
                Shape("Pennant", PrimitiveType.Cube, flag, new Vector3(.45f, 2.9f, 0), new Vector3(.9f, .65f, .04f), i % 2 == 0 ? green : orangeMat);
                scenery.Add(flag); sceneryX.Add(x);
            }
            runner = new GameObject("Runner").transform;
            runner.SetParent(transform, false); runner.localPosition = new Vector3(RunnerX, 0, 0);
            var character = Resources.Load<GameObject>("KHGHurdle/BoardPlayer");
            if (!character) { Debug.LogError("KHG Hurdle: Latte_Lover character resource is missing.", this); enabled = false; return; }
            model = Instantiate(character, runner).transform;
            model.name = "Latte_Lover Runner";
            model.localRotation = Quaternion.Euler(0, 90, 0);
            var renderers = model.GetComponentsInChildren<Renderer>();
            var bounds = new Bounds(); bool hasBounds = false;
            foreach (var renderer in renderers) { if (!hasBounds) {bounds=renderer.bounds;hasBounds=true;} else bounds.Encapsulate(renderer.bounds); }
            if (hasBounds && bounds.size.y > .01f)
            {
                model.localScale *= 1.85f / bounds.size.y;
                bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                model.localPosition += new Vector3(RunnerX - bounds.center.x, -bounds.min.y, -bounds.center.z);
            }
            var body = Material("Runner coral", new Color32(243, 104, 85, 255));
            var eyes = Material("Runner eyes", new Color32(35, 46, 54, 255));
            foreach (var renderer in renderers)
            {
                var slots = new Material[renderer.sharedMaterials.Length];
                for(int i=0;i<slots.Length;i++)slots[i] = i == 1 || renderer.name.ToLowerInvariant().Contains("eye") ? eyes : body;
                renderer.sharedMaterials=slots;
            }
            animator = model.GetComponent<Animator>();
            if (!animator) animator = model.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("KHGHurdle/HurdleRun");
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            hurdles = new Transform[timing.Count];
            for (int i = 0; i < hurdles.Length; i++)
            {
                var hurdle = new GameObject("Hurdle " + (i + 1)).transform;
                hurdle.SetParent(transform, false); hurdles[i] = hurdle;
                for(int side=-1;side<=1;side+=2)
                {
                    Shape("Foot", PrimitiveType.Cube, hurdle, new Vector3(.2f, .05f, side * .87f), new Vector3(.8f,.1f,.12f), green);
                    Shape("Post", PrimitiveType.Cube, hurdle, new Vector3(0,.52f,side*.87f), new Vector3(.12f,1.04f,.12f), white);
                }
                for(int segment=0;segment<8;segment++)
                    Shape("Striped crossbar",PrimitiveType.Cube,hurdle,new Vector3(0,1.03f,-.8f+segment*.23f),new Vector3(.16f,.2f,.23f),segment%2==0?white:orangeMat);
            }
            Shape("Takeoff marker",PrimitiveType.Cube,transform,new Vector3(RunnerX+2.1f,.026f,0),new Vector3(.08f,.025f,1.55f),orangeMat);
            FitCamera();
        }

        void OnGUI()
        {
            if (timing == null || !enabled) return;
            if (!font) font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Arial" }, 28);
            float s = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 1280*s)/2, (Screen.height-720*s)/2), Quaternion.identity, Vector3.one*s);
            Panel(new Rect(30,24,300,74),cream);
            Label(new Rect(48,35,260,22),"STRENGTH  /  RUNNING",13,teal);
            Label(new Rect(48,56,260,34),"리듬 허들 달리기",26,ink);
            Panel(new Rect(941,24,309,74),cream);
            Label(new Rect(960,36,260,45),$"{timing.Score:0000}   ·   {Math.Min(timing.Next,timing.Count)} / {timing.Count}",25,ink,TextAnchor.MiddleRight);
            if (phase == Phase.Ready)
            {
                Panel(new Rect(345,180,590,347),cream);
                Label(new Rect(375,205,530,27),"READY TO RUN",17,teal,TextAnchor.MiddleCenter);
                Label(new Rect(375,247,530,57),"타이밍 맞춰, 허들 넘기!",34,ink,TextAnchor.MiddleCenter);
                Label(new Rect(395,319,490,74),"달리기는 자동으로 진행됩니다.\n아래 타이밍 바의 표시가 중앙에 오면 Space!",19,ink,TextAnchor.MiddleCenter);
                if (Button(new Rect(445,416,390,63),"SPACE  ·  달리기 시작",true)) RestartRun();
            }
            else if (phase == Phase.Intro)
                Label(new Rect(340,490,600,70),"준비, 달려볼까요?",32,cream,TextAnchor.MiddleCenter);
            else if (phase == Phase.Countdown)
                Label(new Rect(440,210,400,180),Math.Max(1,3-(int)(Now-phaseStarted)).ToString(),110,cream,TextAnchor.MiddleCenter);
            else if (phase == Phase.Running)
            {
                if (timing.Combo > 1) Label(new Rect(40,119,280,53),$"{timing.Combo} COMBO",29,cream);
                if (Now-feedbackAt < .7)
                    Label(new Rect(355,170,570,77),feedback,47,feedbackGrade==HurdleGrade.Miss?orange:cream,TextAnchor.MiddleCenter);
                Panel(new Rect(299,579,682,112),cream);
                TimingBar();
                Label(new Rect(320,646,640,30),"SPACE  점프                         ESC  일시정지",17,ink,TextAnchor.MiddleCenter);
            }
            else if (phase == Phase.Results)
            {
                Panel(new Rect(350,149,580,418),cream);
                Label(new Rect(380,171,520,30),"RUN COMPLETE",16,teal,TextAnchor.MiddleCenter);
                Label(new Rect(380,212,520,72),$"{timing.Score}점",49,ink,TextAnchor.MiddleCenter);
                Label(new Rect(390,295,500,90),$"PERFECT  {timing.Perfects}     GOOD  {timing.Goods}     MISS  {timing.Misses}\n최고 콤보  {timing.BestCombo}     정확도  {timing.Accuracy:F1}%",21,ink,TextAnchor.MiddleCenter);
                if (timing.StrayPresses>0) Label(new Rect(390,389,500,30),$"타이밍 밖 입력  {timing.StrayPresses}회",16,ink,TextAnchor.MiddleCenter);
                if(Button(new Rect(450,457,380,62),"R  ·  다시 달리기",true))RestartRun();
            }
            if (paused)
            {
                GUI.color=new Color(0,0,0,.45f);GUI.DrawTexture(new Rect(0,0,1280,720),Texture2D.whiteTexture);GUI.color=Color.white;
                Panel(new Rect(415,245,450,230),cream);
                Label(new Rect(440,273,400,58),"잠깐 쉬는 중",31,ink,TextAnchor.MiddleCenter);
                if(Button(new Rect(460,362,360,65),"ESC  ·  계속 달리기",true))TogglePause();
            }
            GUI.matrix=old;
        }

        void TimingBar()
        {
            const float left=353,width=574,center=640;
            Fill(new Rect(left,615,width,9),new Color32(216,221,205,255));
            Fill(new Rect(center-36,605,72,28),new Color32(165,210,180,255));
            Fill(new Rect(center-15,602,30,34),teal);
            if(timing.Next<timing.Count)
            {
                float delta=(float)(timing.Target(timing.Next)-RunTime);
                float x=center+Mathf.Clamp(delta/1.1f,-1,1)*(width*.5f);
                Fill(new Rect(x-5,597,10,44),orange);
            }
            Label(new Rect(335,582,610,20),"표시가 초록 영역 중앙에 오면 점프",13,ink,TextAnchor.MiddleCenter);
        }

        void Fill(Rect rect,Color color){var old=GUI.color;GUI.color=color;GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=old;}
        void Panel(Rect rect,Color color)
        {
            Fill(new Rect(rect.x+3,rect.y+5,rect.width,rect.height),new Color(ink.r,ink.g,ink.b,.22f));
            Fill(rect,color);
            Fill(new Rect(rect.x,rect.y,rect.width,4),teal);
        }
        void Label(Rect rect,string text,int size,Color color,TextAnchor anchor=TextAnchor.MiddleLeft)
        {
            var style=new GUIStyle(GUI.skin.label){font=font,fontSize=size,alignment=anchor,wordWrap=true};
            style.normal.textColor=color;GUI.Label(rect,text,style);
        }
        bool Button(Rect rect,string text,bool primary)
        {
            Fill(rect,primary?teal:cream);
            var style=new GUIStyle(GUI.skin.button){font=font,fontSize=22,alignment=TextAnchor.MiddleCenter};
            style.normal.background=style.hover.background=style.active.background=null;
            style.normal.textColor=style.hover.textColor=style.active.textColor=primary?cream:ink;
            return GUI.Button(rect,text,style);
        }

        void OnDestroy()
        {
            foreach(var material in materials)if(material)Destroy(material);
            if(font)Destroy(font);
        }
    }
}
