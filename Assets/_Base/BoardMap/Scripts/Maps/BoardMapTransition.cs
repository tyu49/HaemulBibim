using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 맵 전환 컷신. 섬이 바다로 가라앉고, 평평한 빈 섬이 떠올라 산과 호수가 생기고, 그 위로 건물이 비처럼 떨어져 붙는다.
    /// 게임을 시작할 때는 가라앉는 부분 없이 빈 바다에서 시작한다.
    /// 화면만 담당하며 언제 바꿀지는 서버(BoardTurnManager)가 정한다.
    /// </summary>
    public sealed class BoardMapTransition : MonoBehaviour
    {
        private sealed class Piece
        {
            public Transform transform;
            public Vector3 position, scale;
            public Quaternion rotation, lean;
            public float start, fall, height, squash;
            public int dust;
            public bool rises, landed;
        }

        [Header("씬 연결")]
        [SerializeField] private BoardFollowCamera followCamera;
        [SerializeField] private MeshRenderer island;
        [Tooltip("밤 맵에서 색과 밝기를 바꾸는 햇빛")]
        [SerializeField] private Light sun;
        [Tooltip("밤 맵에서 색을 바꾸는 바다")]
        [SerializeField] private MeshRenderer sea;
        [Tooltip("땅과 바다의 경계에 뜨는 먼지. 컷신 동안만 세게 뿜고 원래 값으로 돌려놓는다.")]
        [SerializeField] private ParticleSystem shoreDust;
        [Tooltip("건물이 떨어질 때와 말이 튀어나올 때 뿜는 먼지. 바다 먼지와 같은 모양을 쓴다.")]
        [SerializeField] private ParticleSystem landingDust;

        [Header("화면")]
        [SerializeField] private RectTransform topBar;
        [SerializeField] private RectTransform bottomBar;
        [SerializeField] private RectTransform titleRoot;
        [SerializeField] private Text titleText;
        [SerializeField] private Image titleLine;

        [Header("시간(초)")]
        [SerializeField] private float pullBackSeconds = 1.3f;
        [SerializeField] private float sinkSeconds = 3.6f;
        [SerializeField] private float emptySeaSeconds = 0.7f;
        [SerializeField] private float riseSeconds = 3f;
        [Tooltip("평지에서 산과 호수가 다 생기는 데 걸리는 시간.")]
        [SerializeField] private float growSeconds = 3.6f;
        [SerializeField] private float rainSeconds = 6f;
        [SerializeField] private float titleSeconds = 1.5f;
        [SerializeField] private float zoomSeconds = 3.6f;

        [Header("느낌")]
        [Tooltip("가장 높은 건물까지 물에 잠기는 깊이.")]
        [SerializeField] private float sinkDepth = 64f;
        [SerializeField] private float shoreDustRate = 190f;
        [SerializeField] private float rumble = 0.34f;

        [Header("소리")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioSource rumbleSource;
        [SerializeField] private AudioClip knockSound, landmarkSound, titleSound, popSound;

        private Vector3 islandHome;
        private Quaternion islandTurn;
        private float dustRate, nextKnock, bars;
        private bool barsWanted;

        // 씬에 설정된 낮 조명. 밤 맵이 끝나면 이 값으로 돌아간다.
        private Color dayColor, daySky, daySide, dayGround;
        private float dayIntensity, night;
        private Material daySea, daySkybox, duskSky;
        private BoardEraMood mood;

        private static readonly Color DayHaze = new Color(0.65f, 0.72f, 0.68f);
        private static readonly Vector3 WideCenter = new Vector3(0f, 2f, -4f);
        private const float WideDistance = 104f, WidePitch = 34f, RiseDepth = 34f;

        private void Awake()
        {
            islandHome = island.transform.position;
            islandTurn = island.transform.rotation;
            dustRate = shoreDust.emission.rateOverTime.constant;
            titleRoot.gameObject.SetActive(false);
            SetBars(0f);
            ReadDaylight();
        }

        private void Update()
        {
            float wanted = barsWanted ? 1f : 0f;
            if (Mathf.Approximately(bars, wanted)) return;

            bars = Mathf.MoveTowards(bars, wanted, Time.deltaTime * 2.2f);
            SetBars(Mathf.SmoothStep(0f, 1f, bars));
        }

        /// <summary>섬의 색과 조명을 이 맵에 맞게 바로 바꾼다.</summary>
        public void SetIsland(BoardEraMap map)
        {
            island.sharedMaterial = map.IslandMaterial;
            mood = map.GetComponent<BoardEraMood>();
            SetNight(mood != null ? 1f : 0f);
        }

        private void ReadDaylight()
        {
            dayColor = sun.color;
            dayIntensity = sun.intensity;
            daySea = sea.sharedMaterial;
            daySkybox = RenderSettings.skybox;
            var directions = new[] { Vector3.up, Vector3.forward, Vector3.down };
            var colors = new Color[3];
            RenderSettings.ambientProbe.Evaluate(directions, colors);
            daySky = colors[0].gamma;
            daySide = colors[1].gamma;
            dayGround = colors[2].gamma;
        }

        /// <summary>0은 씬에 설정된 낮, 1은 이 맵의 밤.</summary>
        private void SetNight(float amount)
        {
            if (mood == null || amount <= 0f)
            {
                if (night > 0f)
                {
                    sun.color = dayColor;
                    sun.intensity = dayIntensity;
                    sea.sharedMaterial = daySea;
                    RenderSettings.ambientMode = AmbientMode.Skybox;
                    RenderSettings.skybox = daySkybox;
                }

                night = 0f;
                return;
            }

            night = amount;
            sun.color = Color.Lerp(dayColor, mood.SunColor, amount);
            sun.intensity = Mathf.Lerp(dayIntensity, mood.SunIntensity, amount);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(daySky, mood.SkyColor, amount);
            RenderSettings.ambientEquatorColor = Color.Lerp(daySide, mood.SideColor, amount);
            RenderSettings.ambientGroundColor = Color.Lerp(dayGround, mood.GroundColor, amount);
            if (amount >= 1f) sea.sharedMaterial = mood.SeaMaterial;
            else sea.material.Lerp(daySea, mood.SeaMaterial, amount);
            SetSky(amount);
        }

        /// <summary>낮 하늘의 옅은 안개색에서 밤하늘로 물들고, 수평선에서 달이 커진다.</summary>
        private void SetSky(float amount)
        {
            if (duskSky == null) duskSky = new Material(mood.SkyMaterial);
            foreach (string part in new[] { "_Top", "_Middle", "_Horizon" })
                duskSky.SetColor(part, Color.Lerp(DayHaze, mood.SkyMaterial.GetColor(part), amount));
            duskSky.SetColor("_SunColor", Color.Lerp(Color.black, mood.SkyMaterial.GetColor("_SunColor"), amount));
            duskSky.SetFloat("_SunSize", mood.SkyMaterial.GetFloat("_SunSize") * Mathf.Clamp01(amount * 2f - 1f));
            RenderSettings.skybox = duskSky;
        }

        private void OnDestroy()
        {
            if (duskSky != null) Destroy(duskSky);
        }

        /// <summary>섬을 물속에 숨겨 빈 바다만 보이게 한다. 게임 시작 전 상태다.</summary>
        public void Submerge()
        {
            island.transform.SetPositionAndRotation(islandHome + Vector3.down * RiseDepth, islandTurn);
            SetShoreDust(0f);
            shoreDust.Clear();
        }

        /// <summary>연출 없이 섬을 제자리에 놓는다.</summary>
        public void Surface()
        {
            island.transform.SetPositionAndRotation(islandHome, islandTurn);
            SetShoreDust(dustRate);
        }

        // ---------- 1. 가라앉기 ----------

        public IEnumerator Leave(BoardEraMap map, List<Transform> pawns)
        {
            barsWanted = true;
            Vector3 fromCenter = followCamera.Center;
            float fromDistance = followCamera.Distance, fromPitch = followCamera.Pitch;
            for (float t = 0f; t < 1f;)
            {
                t += Time.deltaTime / pullBackSeconds;
                float k = Mathf.SmoothStep(0f, 1f, t);
                followCamera.Drive(Vector3.Lerp(fromCenter, WideCenter, k), Mathf.Lerp(fromDistance, WideDistance, k), Mathf.Lerp(fromPitch, WidePitch, k));
                foreach (Transform pawn in pawns) pawn.localScale = Vector3.one * Mathf.Clamp01(1f - t * 2.5f);
                yield return null;
            }

            SetShoreDust(shoreDustRate);
            StartRumble();
            Vector3 home = map.transform.position;
            for (float t = 0f; t < 1f;)
            {
                t += Time.deltaTime / sinkSeconds;
                float k = Mathf.Clamp01(t);

                // 처음에 덜컹 내려앉고, 잠깐 버티다가 점점 빠르게 잠긴다.
                float depth = 1.6f * EaseOut(Mathf.Clamp01(k / 0.14f)) + (sinkDepth - 1.6f) * Mathf.Pow(Mathf.Clamp01((k - 0.2f) / 0.8f), 2.1f);
                MoveIsland(map.transform, home, -depth, k * 2.2f);
                followCamera.Shake(rumble * (k < 0.14f ? 1.5f : 1f - 0.5f * k));
                SetRumble(1f - 0.6f * k);
                followCamera.Drive(WideCenter, WideDistance - 8f * k, WidePitch);
                yield return null;
            }

            SetShoreDust(0f);
            map.gameObject.SetActive(false);
            map.transform.SetPositionAndRotation(home, Quaternion.identity);
            SetRumble(0f);
            yield return new WaitForSeconds(emptySeaSeconds);
        }

        // ---------- 2. 떠오르기와 건물 비 ----------

        public IEnumerator Arrive(BoardEraMap map)
        {
            barsWanted = true;
            BoardEraMood nextMood = map.GetComponent<BoardEraMood>();
            if (nextMood == null) SetNight(0f);
            mood = nextMood;
            island.sharedMaterial = map.IslandMaterial;
            Vector3 home = map.transform.position;
            List<Piece> pieces = CollectPieces(map);
            foreach (Piece piece in pieces) piece.transform.gameObject.SetActive(false);
            var growth = new BoardTerrainGrowth(map);
            MoveIsland(map.transform, home, -RiseDepth, 0f);
            map.gameObject.SetActive(true);
            if (mood != null) mood.SetPower(0f);   // 정전된 도시로 떠올라 마지막에 불이 켜진다

            Vector3 fromCenter = followCamera.Center;
            float fromDistance = followCamera.Distance, fromPitch = followCamera.Pitch;
            SetShoreDust(shoreDustRate);
            StartRumble();
            for (float t = 0f; t < 1f;)
            {
                t += Time.deltaTime / riseSeconds;
                float k = Mathf.Clamp01(t);
                MoveIsland(map.transform, home, -RiseDepth * (1f - EaseOutBack(k, 0.75f)), (1f - k) * 1.5f);
                followCamera.Shake(rumble * (1f - k * k));
                SetRumble(1f - k);
                if (mood != null) SetNight(k);
                float pan = Mathf.SmoothStep(0f, 1f, k);
                followCamera.Drive(Vector3.Lerp(fromCenter, WideCenter, pan), Mathf.Lerp(fromDistance, WideDistance - 14f, pan), Mathf.Lerp(fromPitch, WidePitch, pan));
                yield return null;
            }

            MoveIsland(map.transform, home, 0f, 0f);
            SetShoreDust(dustRate);
            yield return Grow(growth);
            SetRumble(0f);
            rumbleSource.Stop();

            yield return Rain(pieces);
            if (mood != null) StartCoroutine(PowerOn(mood));
            yield return ShowTitle(map);

            Vector3 start = map.Graph[map.Graph.StartIndex].StandPoint.position + Vector3.up * 0.8f;
            fromCenter = followCamera.Center;
            fromDistance = followCamera.Distance;
            for (float t = 0f; t < 1f;)
            {
                t += Time.deltaTime / zoomSeconds;
                float k = Mathf.SmoothStep(0f, 1f, t);
                followCamera.Drive(Vector3.Lerp(fromCenter, start, k), Mathf.Lerp(fromDistance, 10f, k), Mathf.Lerp(WidePitch, 46f, k));
                yield return null;
            }
        }

        /// <summary>깜빡, 깜빡 하다가 도시 전체의 네온이 한꺼번에 켜진다.</summary>
        private IEnumerator PowerOn(BoardEraMood city)
        {
            const float seconds = 1.2f;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float power = t < 0.08f ? 0.7f : t < 0.2f ? 0.05f : t < 0.28f ? 0.9f : t < 0.42f ? 0.1f
                    : 1f + 1.3f * Mathf.Exp(-5f * (t - 0.42f));
                city.SetPower(power);
                if (t >= 0.42f && t - Time.deltaTime < 0.42f) followCamera.Shake(0.35f);
                yield return null;
            }

            city.SetPower(1f);
        }

        /// <summary>평지에서 산이 솟고 호수가 패여 물이 차오른다.</summary>
        private IEnumerator Grow(BoardTerrainGrowth growth)
        {
            float nextPuff = 0f;
            for (float t = 0f; t < 1f;)
            {
                t += Time.deltaTime / growSeconds;
                float k = Mathf.Clamp01(t);
                growth.SetProgress(k);
                float strength = Mathf.Sin(Mathf.PI * Mathf.Clamp01(k * 1.05f));
                followCamera.Shake(rumble * 0.45f * strength);
                SetRumble(0.8f * strength);
                if (Time.time >= nextPuff && k > 0.1f && k < 0.85f && growth.Peaks.Count > 0)
                {
                    nextPuff = Time.time + 0.09f;
                    Vector3 peak = growth.Peaks[Random.Range(0, growth.Peaks.Count)];
                    Puff(new Vector3(peak.x, 3f, peak.z), 7, 2.4f, 7f);
                }

                yield return null;
            }

            growth.Finish();
        }

        /// <summary>
        /// 맵의 조각마다 떨어질 시각을 정한다. 길은 땅에서 솟고, 칸은 길 순서대로, 건물과 소품은 뒤섞여,
        /// 특수 건물은 마지막에 하나씩 크게 떨어진다.
        /// </summary>
        private List<Piece> CollectPieces(BoardEraMap map)
        {
            var pieces = new List<Piece>();
            foreach (Transform item in map.Group("Terrain"))
                if (!item.name.StartsWith("Terrain")) AddRising(pieces, item, Random.Range(0f, 0.25f));
            foreach (Transform item in Children(map, "Roads")) AddRising(pieces, item, Random.Range(0f, 0.5f));

            List<Transform> tiles = Children(map, "BoardTiles");
            for (int i = 0; i < tiles.Count; i++)
                AddFalling(pieces, tiles[i], 0.5f + rainSeconds * 0.5f * i / tiles.Count, 16f, 0.5f, 0, 0f);
            foreach (Transform item in Children(map, "PathArrows"))
                AddFalling(pieces, item, rainSeconds * Random.Range(0.5f, 0.7f), 10f, 0.3f, 0, 0f);
            foreach (Transform item in Children(map, "Props"))
                AddFalling(pieces, item, rainSeconds * Random.Range(0.08f, 0.82f), Random.Range(24f, 34f), 0.42f, 0, 7f);
            foreach (Transform item in Children(map, "Buildings"))
                AddFalling(pieces, item, rainSeconds * Random.Range(0.12f, 0.8f), Random.Range(32f, 46f), 0.45f, 6, 5f);

            List<Transform> landmarks = Children(map, "Landmarks");
            foreach (Transform hologram in landmarks.FindAll(IsHologram))
                AddFalling(pieces, hologram, rainSeconds * 0.96f, 9f, 0.6f, 0, 0f);
            landmarks.RemoveAll(IsHologram);
            for (int i = 0; i < landmarks.Count; i++)
                AddFalling(pieces, landmarks[i], rainSeconds * (0.56f + 0.34f * i / Mathf.Max(1, landmarks.Count)), 50f, 0.55f, 14, 3f);

            if (map.Group("Train") != null) AddFalling(pieces, map.Group("Train"), rainSeconds * 0.85f, 40f, 0f, 0, 0f);
            foreach (Transform lane in Children(map, "Traffic")) AddFalling(pieces, lane, rainSeconds * 0.9f, 40f, 0f, 0, 0f);
            return pieces;
        }

        private static bool IsHologram(Transform item) => item.name.StartsWith("Holo_");

        private static List<Transform> Children(BoardEraMap map, string groupName)
        {
            var list = new List<Transform>();
            Transform root = map.Group(groupName);
            if (root == null) return list;
            foreach (Transform child in root)
                if (child.gameObject.activeSelf) list.Add(child);
            return list;
        }

        private static void AddRising(List<Piece> pieces, Transform item, float start) =>
            pieces.Add(new Piece { transform = item, position = item.localPosition, scale = item.localScale, rotation = item.localRotation, start = start, fall = 0.7f, height = -3.5f, rises = true });

        private static void AddFalling(List<Piece> pieces, Transform item, float start, float height, float squash, int dust, float lean) =>
            pieces.Add(new Piece
            {
                transform = item, position = item.localPosition, scale = item.localScale, rotation = item.localRotation,
                lean = Quaternion.Euler(Random.Range(-lean, lean), 0f, Random.Range(-lean, lean)),
                start = start, fall = 0.34f + height * 0.006f, height = height, squash = squash, dust = dust
            });

        private IEnumerator Rain(List<Piece> pieces)
        {
            const float settle = 1.1f;
            float time = 0f;
            var waiting = new List<Piece>(pieces);
            while (waiting.Count > 0)
            {
                time += Time.deltaTime;
                for (int i = waiting.Count - 1; i >= 0; i--)
                {
                    Piece piece = waiting[i];
                    float age = time - piece.start;
                    if (age < 0f) continue;
                    if (!piece.transform.gameObject.activeSelf) piece.transform.gameObject.SetActive(true);

                    if (age >= piece.fall + (piece.rises ? 0f : settle))
                    {
                        if (!piece.landed) Land(piece);
                        piece.transform.localPosition = piece.position;
                        piece.transform.localRotation = piece.rotation;
                        piece.transform.localScale = piece.scale;
                        waiting.RemoveAt(i);
                    }
                    else if (piece.rises)
                    {
                        piece.transform.localPosition = piece.position + Vector3.up * (piece.height * (1f - EaseOutBack(age / piece.fall, 1.4f)));
                    }
                    else if (age < piece.fall)
                    {
                        float k = age / piece.fall;
                        piece.transform.localPosition = piece.position + Vector3.up * (piece.height * (1f - k * k));
                        piece.transform.localRotation = piece.lean * piece.rotation;
                        Stretch(piece, 1f + 0.35f * k * piece.squash);
                    }
                    else
                    {
                        if (!piece.landed) Land(piece);

                        // 젤리처럼 납작해졌다가 출렁이며 자리 잡는다.
                        float settled = age - piece.fall;
                        float wave = Mathf.Exp(-4.2f * settled) * Mathf.Cos(settled * 17f);
                        piece.transform.localPosition = piece.position;
                        piece.transform.localRotation = Quaternion.SlerpUnclamped(Quaternion.identity, piece.lean, wave) * piece.rotation;
                        Stretch(piece, 1f - piece.squash * wave * (1f - Mathf.Clamp01((settled - 0.8f) / 0.3f)));
                    }
                }

                followCamera.Drive(WideCenter, Mathf.Lerp(WideDistance - 14f, WideDistance - 24f, time / rainSeconds), WidePitch);
                yield return null;
            }
        }

        private static void Stretch(Piece piece, float height)
        {
            float width = 1f / Mathf.Sqrt(height);
            piece.transform.localScale = Vector3.Scale(piece.scale, new Vector3(width, height, width));
        }

        private void Land(Piece piece)
        {
            piece.landed = true;
            if (piece.rises) return;

            if (piece.dust > 0)
            {
                bool big = piece.dust > 10;
                Puff(piece.transform.parent.TransformPoint(piece.position), piece.dust, big ? 2.6f : 1.5f, big ? 9f : 5f);
            }

            if (piece.dust > 10)
            {
                followCamera.Shake(0.3f);
                Play(landmarkSound, 0.55f, Random.Range(0.8f, 0.95f));
            }
            else if (Time.time >= nextKnock)
            {
                nextKnock = Time.time + 0.055f;
                followCamera.Shake(0.05f);
                Play(knockSound, Random.Range(0.25f, 0.5f), Random.Range(0.75f, 1.35f));
            }
        }

        private IEnumerator ShowTitle(BoardEraMap map)
        {
            titleText.text = map.Title;
            titleLine.color = map.TitleColor;
            titleRoot.gameObject.SetActive(true);
            Play(titleSound, 0.9f, 1f);
            for (float age = 0f; age < titleSeconds; age += Time.deltaTime)
            {
                float enter = EaseOutBack(Mathf.Clamp01(age / 0.35f), 2f);
                float exit = Mathf.Clamp01((age - titleSeconds + 0.18f) / 0.18f);
                titleRoot.localScale = new Vector3(Mathf.Max(0.001f, enter), Mathf.Max(0.001f, enter * (1f - exit)), 1f);
                yield return null;
            }

            titleRoot.gameObject.SetActive(false);
        }

        // ---------- 3. 말 등장 ----------

        /// <summary>시작 칸에서 한 명씩 커지며 튀어나와 자기 자리에 선다.</summary>
        public IEnumerator PopOut(List<Transform> pawns, List<Vector3> seats, Vector3 start)
        {
            barsWanted = false;
            int count = Mathf.Min(pawns.Count, seats.Count);
            for (int i = 0; i < count; i++)
            {
                Puff(start, 22, 0.55f, 3.6f);
                followCamera.Shake(0.1f);
                Play(popSound, 0.9f, 1f + 0.12f * i);
                pawns[i].rotation = Quaternion.Euler(0f, 180f, 0f);
                for (float t = 0f; t < 1f;)
                {
                    t = Mathf.Min(1f, t + Time.deltaTime / 0.5f);
                    pawns[i].position = Vector3.Lerp(start, seats[i], t) + Vector3.up * (2.2f * 4f * t * (1f - t));
                    pawns[i].localScale = Vector3.one * Mathf.Max(0.001f, EaseOutBack(t, 2.6f));
                    yield return null;
                }

                Puff(seats[i], 8, 0.3f, 1.8f);
            }

            foreach (Transform pawn in pawns) pawn.localScale = Vector3.one;
            yield return new WaitForSeconds(0.35f);
        }

        // ---------- 공용 ----------

        private void MoveIsland(Transform map, Vector3 home, float height, float tilt)
        {
            // 섬과 맵이 한 덩어리로 기우뚱거린다.
            Quaternion lean = Quaternion.Euler(Mathf.Sin(Time.time * 2.3f) * tilt, 0f, Mathf.Cos(Time.time * 1.9f) * tilt);
            map.SetPositionAndRotation(home + Vector3.up * height, lean);
            island.transform.SetPositionAndRotation(map.position + lean * (islandHome - home), lean * islandTurn);
        }

        /// <summary>바닥을 따라 동그랗게 퍼지는 먼지.</summary>
        private void Puff(Vector3 point, int count, float size, float speed)
        {
            float turn = Random.Range(0f, 360f);
            for (int i = 0; i < count; i++)
            {
                Vector3 outward = Quaternion.Euler(0f, turn + 360f * i / count + Random.Range(-14f, 14f), 0f) * Vector3.forward;
                var puff = new ParticleSystem.EmitParams
                {
                    position = point + outward * size * 0.6f + Vector3.up * size * 0.25f,
                    velocity = (outward + Vector3.up * Random.Range(0.15f, 0.5f)) * speed * Random.Range(0.6f, 1f),
                    startSize = size * Random.Range(0.6f, 1.2f),
                    startLifetime = Random.Range(0.55f, 0.95f)
                };
                landingDust.Emit(puff, 1);
            }
        }

        private void SetShoreDust(float rate)
        {
            ParticleSystem.EmissionModule emission = shoreDust.emission;
            emission.rateOverTime = rate;
        }

        private void StartRumble()
        {
            if (rumbleSource.clip == null) return;
            rumbleSource.volume = 0f;
            rumbleSource.Play();
        }

        private void SetRumble(float volume) => rumbleSource.volume = volume * 0.8f;

        private void SetBars(float shown)
        {
            float height = topBar.rect.height;
            topBar.anchoredPosition = new Vector2(0f, height * (1f - shown));
            bottomBar.anchoredPosition = new Vector2(0f, -height * (1f - shown));
        }

        private void Play(AudioClip clip, float volume, float pitch)
        {
            if (clip == null) return;
            audioSource.pitch = pitch;
            audioSource.PlayOneShot(clip, volume);
        }

        private static float EaseOut(float t) => 1f - Mathf.Pow(1f - t, 3f);

        private static float EaseOutBack(float t, float overshoot)
        {
            t = Mathf.Clamp01(t) - 1f;
            return 1f + (overshoot + 1f) * t * t * t + overshoot * t * t;
        }
    }
}
