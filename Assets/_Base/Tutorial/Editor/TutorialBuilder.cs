using System.IO;
using HaemulBibim.Board;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Control = HaemulBibim.Tutorial.TutorialAssets.Control;
using Guide = HaemulBibim.Tutorial.TutorialAssets.Guide;
using Page = HaemulBibim.Tutorial.TutorialAssets.Page;
using Picture = HaemulBibim.Tutorial.TutorialAssets.Picture;

namespace HaemulBibim.Tutorial.EditorTools
{
    /// <summary>튜토리얼의 문구와 그림 묶음을 만든다. 에셋을 손으로 고친 뒤에는 Build를 다시 실행하지 않는다(덮어쓴다).</summary>
    public static class TutorialBuilder
    {
        private const string Base = "Assets/_Base/", Art = Base + "Tutorial/Art/", AssetPath = Base + "Tutorial/Resources/TutorialAssets.asset";

        [MenuItem("Tools/HaemulBibim/튜토리얼/처음 온 사람으로 되돌리기")]
        private static void Forget() => MenuTutorial.Forget();

        public static void Build()
        {
            foreach (string file in Directory.GetFiles(Art, "*.png")) Import(file.Replace('\\', '/'));
            var assets = AssetDatabase.LoadAssetAtPath<TutorialAssets>(AssetPath);
            if (!assets)
            {
                assets = ScriptableObject.CreateInstance<TutorialAssets>();
                AssetDatabase.CreateAsset(assets, AssetPath);
            }
            assets.titleFont = Load<Font>(Base + "Font/CookieRun Black.otf");
            assets.bodyFont = Load<Font>(Base + "Font/CookieRun Bold.otf");
            assets.rounded = Load<Sprite>(Base + "BoardMap/UI/Rounded.png");
            assets.circle = Load<Sprite>(Base + "Items/UI/Circle.png");
            assets.question = Load<Sprite>(Art + "Question.png");
            assets.steveThink = Load<Sprite>(Art + "Steve_Think.png");
            assets.steveTalk = Load<Sprite>(Art + "Steve_Talk.png");
            assets.steveCheer = Load<Sprite>(Art + "Steve_Cheer.png");

            assets.askTitle = "이 게임이 처음이신가요?";
            assets.askLine = "자네, 설마 오일시티에\n처음 와 본 겐가?";
            assets.askYes = "처음이에요";
            assets.askNo = "알고 있어요";

            assets.pages = new[]
            {
                Page("오일시티", "나는 스티브라네. 여긴 주사위를 굴리며 인생을 살아가는 보드게임, 오일시티일세!", StevePose.Talk, Shot("Shot_Board")),
                Page("목표", "마지막 맵이 끝났을 때 총재산이 가장 많은 사람이 이긴다네. 빚은 빼고 세니 조심하게!", StevePose.Talk,
                    Icon(Base + "PlayerCorner/Art/Coin.png", "가진 돈"), Icon(Base + "Items/UI/Savings.png", "+ 맡긴 돈"), Icon(Base + "Items/UI/Loan.png", "- 갚을 빚")),
                Page("내 차례", "차례가 오면 주사위를 굴리게. 직업이 있다면 한 바퀴를 돌 때마다 월급날일세!", StevePose.Talk, Shot("Shot_Dice")),
                Page("보드의 칸", "어느 칸에 멈추느냐가 운명을 가르지! 건물에 들르면 특별한 일이 생긴다네.", StevePose.Talk,
                    Icon(Art + "Tile_Basic.png", "기본 칸\n쉬어 가기"), Icon(Art + "Tile_Event.png", "물음표 칸\n카드 뽑기"), Icon(Art + "Tile_Star.png", "별 칸\n깜짝 사건"), Icon(Art + "Tile_Special.png", "빨간 칸\n특수 건물")),
                Page("스탯", "카드와 아이템으로 스탯을 키우게. 스탯이 높아야 좋은 직업을 얻는 법이지!", StevePose.Think,
                    Icon(Base + "PlayerCorner/Art/StatHealth.png", "건강"), Icon(Base + "PlayerCorner/Art/StatStrength.png", "근력"), Icon(Base + "PlayerCorner/Art/StatIntelligence.png", "지능")),
                Page("직업", "한 바퀴를 돌면 스탯에 맞는 직업을 고를 수 있네. 그 뒤로 바퀴마다 월급이 들어오지!", StevePose.Talk, Shot("Shot_Career")),
                Page("미니게임", "4라운드마다 룰렛이 돌아 미니게임이 열린다네. 등수가 높으면 아이템을 더 넓게 고르지!", StevePose.Cheer, Shot("Shot_Roulette")),
                Page("마을 발전", "8라운드마다 마을이 발전한다네! 건물도 풍경도 새 시대로 싹 바뀌지.", StevePose.Cheer,
                    Shot("Shot_Era1"), Shot("Shot_Era2"), Shot("Shot_Era3"), Shot("Shot_Era4")),
                Page("준비 끝!", "이제 자네 차례일세! 잊어버리면 메인 메뉴 오른쪽 아래 ? 버튼으로 날 부르게.", StevePose.Cheer, Shot("Shot_Roll"))
            };

            assets.guides = new[]
            {
                Guide("팔씨름 대회", "마구 눌러서 상대의 팔을 넘기게!\n게이지 한가운데에서 우클릭하면 힘이 솟는다네.", Pick("Guide_Arm", Base + "ArmWrestle/UI/Entry.png"), ("좌클릭", "연타"), ("Shift", "게이지"), ("우클릭", "힘주기")),
                Guide("기억력 시험", "화면에 뜨는 색을 순서대로 외웠다가\n발판을 밟아 맞히게. 정확하고 빠르게!", Pick("Guide_Color", Base + "ColorMemory/UI/Entry.png"), ("Q W E", "윗줄 발판"), ("A S D", "아랫줄 발판")),
                Guide("폭탄 돌리기", "폭탄이 터지기 전에 남에게 넘기고 살아남게!\n달리면 금세 지치니 힘을 아껴 쓰게.", Pick("Guide_Bomb", "Assets/_Member/tyu/Textures/MiniGame/MiniGame_BombTag.jpg"), ("W A S D", "이동"), ("Shift", "달리기"), ("Space", "넘기기")),
                Guide("5초 감각", "마음속으로 5초를 세고 누르게.\n5초에서 가장 멀어진 사람부터 떨어진다네!", Pick("Guide_Five", "Assets/_Member/tyu/Textures/MiniGame/MiniGame_FiveTimer.jpg"), ("Space", "준비, 멈추기")),
                Guide("칼퇴근 대작전", "부장님 눈을 피해 버튼을 다섯 번 누르면 퇴근일세!\n누르는 소리에 부장님이 달려온다네.", Pick("Guide_Office", Base + "OfficeEscape/UI/Roulette.png"), ("W A S D", "이동"), ("Space", "버튼 누르기")),
                Guide("멧돼지 라이딩", "멧돼지를 몰아 제일 먼저 결승선을 넘게!\n가까운 상대는 채찍으로 때려 주면 된다네.", Pick("Guide_Boar", Base + "BoarRace/UI/Roulette.png"), ("← →", "피하기"), ("Space", "채찍")),
                Guide("경마장", "이길 것 같은 후보를 적어서 내게.\n맞히면 돈을 벌고, 틀리면 잃는다네!", Pick("Guide_Horse", Base + "ArmWrestle/UI/Entry.png"), ("키보드", "후보 적기")),
                Guide("몰래 춤추기", "선생님이 칠판을 볼 때 춤춰서 게이지를 채우게.\n돌아보면 얼른 앉아야 하네!", Pick("Guide_School", Base + "ArmWrestle/UI/Entry.png"), ("Space", "누르는 동안 춤추기")),
                Guide("폐병원 탈출", "퓨즈를 모두 찾아 불을 켜고 출구로 달아나게.\n한 명은 괴물일세. 뛰는 소리는 괴물에게 들린다네!", Pick("Guide_Hospital", Base + "Hospital/UI/Entry.png"), ("Shift", "달리기"), ("E", "숨기, 뒤지기"), ("F", "손전등"), ("좌클릭", "괴물: 덮치기")),
                Guide("건강걷기", "쫓아오는 무리를 피해 전망대까지 달리게!\n모퉁이에서는 화살표 방향을 누르면 된다네.", Pick("Guide_Walk", Base + "HealthWalk/UI/Entry.png"), ("← →", "줄 바꾸기"), ("↑", "뛰기"), ("↓", "미끄러지기"))
            };
            EditorUtility.SetDirty(assets);
            AssetDatabase.SaveAssets();
        }

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset) Debug.LogError($"튜토리얼 에셋이 없습니다: {path}");
            return asset;
        }

        private static Sprite Pick(string shot, string otherwise)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{Art}{shot}.png");
            return sprite ? sprite : Load<Sprite>(otherwise);
        }

        private static Page Page(string title, string line, StevePose pose, params Picture[] pictures) => new() { title = title, line = line, pose = pose, pictures = pictures };
        private static Picture Shot(string name) => new() { sprite = Pick(name, Base + "OfficeEscape/UI/Roulette.png") };
        private static Picture Icon(string path, string caption) => new() { sprite = Load<Sprite>(path), caption = caption };

        private static Guide Guide(string key, string line, Sprite picture, params (string key, string action)[] controls) => new()
        {
            key = key, title = key, line = line, picture = picture,
            controls = System.Array.ConvertAll(controls, control => new Control { key = control.key, action = control.action })
        };

        private static void Import(string path)
        {
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 2048;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }

        /// <summary>보드 칸 프리팹을 투명한 그림으로 찍는다.</summary>
        public static void RenderTiles()
        {
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.64f, 0.7f);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.5f;
            sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.fieldOfView = 25f;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            Tile(camera, "^Tile_[0-9]+$", "Tile_Basic");
            Tile(camera, "_Event", "Tile_Event");
            Tile(camera, "_Roulette", "Tile_Star");
            Tile(camera, "_Special_", "Tile_Special");
        }

        private static void Tile(Camera camera, string kind, string name)
        {
            // 맵에서 실제로 쓰는 재질 그대로 찍는다.
            BoardPathNode source = System.Array.Find(Load<GameObject>(Base + "BoardMap/Prefabs/Maps/BoardMap_Steam.prefab").GetComponentsInChildren<BoardPathNode>(true), node => System.Text.RegularExpressions.Regex.IsMatch(node.name, kind));
            GameObject tile = Object.Instantiate(source.gameObject);
            Bounds bounds = default;
            bool any = false;
            foreach (MeshRenderer part in tile.GetComponentsInChildren<MeshRenderer>())
            {
                if (any) bounds.Encapsulate(part.bounds);
                else bounds = part.bounds;
                any = true;
            }
            camera.transform.rotation = Quaternion.Euler(42f, 18f, 0f);
            camera.transform.position = bounds.center - camera.transform.forward * bounds.extents.magnitude * 3f;
            var target = new RenderTexture(768, 768, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(768, 768, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0f, 0f, 768f, 768f), 0, 0);
            File.WriteAllBytes($"{Art}{name}.png", image.EncodeToPNG());
            RenderTexture.active = null;
            camera.targetTexture = null;
            Object.DestroyImmediate(tile);
        }
    }
}
