using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HaemulBibim.TurnFlow
{
    /// <summary>
    /// Layer 3 (연출): 16칸 순환 보드와 플레이어 말(Pawn) 이동 애니메이션을 담당합니다.
    /// 이동 애니메이션이 끝나면 TurnNetworkManager.ReportMoveAnimationDoneRpc()를 호출해
    /// 호스트와 참가자 모두 동일한 흐름으로 서버에 연출 완료를 보고합니다.
    /// </summary>
    public sealed class TurnBoardVisualizer : MonoBehaviour
    {
        [Header("참조")]
        [SerializeField] private TurnNetworkManager _turnManager;
        [SerializeField] private Transform _tilesRoot;
        [SerializeField] private Transform _tokensRoot;

        [Header("보드 배치 설정")]
        [SerializeField] private float _tileSpacing = 1.65f;
        [SerializeField] private float _hopDurationPerTile = 0.22f;
        [SerializeField] private float _hopHeight = 0.65f;

        private readonly List<Transform> _tileTransforms = new List<Transform>();
        private readonly Dictionary<ulong, GameObject> _playerTokens = new Dictionary<ulong, GameObject>();
        private readonly Dictionary<ulong, int> _visualTileByClient = new Dictionary<ulong, int>();
        private Coroutine _activeMoveRoutine;

        private void Awake()
        {
            if (_turnManager == null)
            {
                _turnManager = FindFirstObjectByType<TurnNetworkManager>();
            }

            CollectOrCreateTiles();
        }

        private void OnEnable()
        {
            if (_turnManager != null)
            {
                _turnManager.StateChanged += HandleStateChanged;
                _turnManager.TurnActionResolved += HandleTurnActionResolved;
            }
        }

        private void OnDisable()
        {
            if (_turnManager != null)
            {
                _turnManager.StateChanged -= HandleStateChanged;
                _turnManager.TurnActionResolved -= HandleTurnActionResolved;
            }
        }

        private void Start()
        {
            SyncAllTokensInstant();
        }

        public void BuildBoardInEditorOrRuntime()
        {
            if (_tilesRoot == null)
            {
                var rootObj = new GameObject("BoardTiles");
                rootObj.transform.SetParent(transform, false);
                _tilesRoot = rootObj.transform;
            }

            if (_tokensRoot == null)
            {
                var tokenRootObj = new GameObject("PlayerTokens");
                tokenRootObj.transform.SetParent(transform, false);
                _tokensRoot = tokenRootObj.transform;
            }

            // 기존 타일 정리
            for (int i = _tilesRoot.childCount - 1; i >= 0; i--)
            {
                GameObject child = _tilesRoot.GetChild(i).gameObject;
                if (Application.isPlaying)
                {
                    Destroy(child);
                }
                else
                {
                    DestroyImmediate(child);
                }
            }

            _tileTransforms.Clear();

            var previewRules = new TurnRulesEngine(TurnConfig.CreateDefault());
            int count = previewRules.Config.BoardSize;

            // 중앙 바닥 장식판
            var centerPlate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            centerPlate.name = "BoardCenterDeck";
            centerPlate.transform.SetParent(_tilesRoot, false);
            centerPlate.transform.localPosition = new Vector3(0f, -0.18f, 0f);
            centerPlate.transform.localScale = new Vector3(_tileSpacing * 5.2f, 0.2f, _tileSpacing * 5.2f);
            ApplyMaterialColor(centerPlate, new Color(0.11f, 0.14f, 0.20f));

            for (int i = 0; i < count; i++)
            {
                Vector3 pos = ComputePerimeterTilePosition(i, count, _tileSpacing);
                var tileObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tileObj.name = $"Tile_{i:00}";
                tileObj.transform.SetParent(_tilesRoot, false);
                tileObj.transform.localPosition = pos;
                tileObj.transform.localScale = new Vector3(1.35f, 0.22f, 1.35f);

                TileEffectType effect = previewRules.GetTileEffect(i);
                ApplyMaterialColor(tileObj, GetTileColor(i, effect));

                _tileTransforms.Add(tileObj.transform);
            }
        }

        private void CollectOrCreateTiles()
        {
            _tileTransforms.Clear();

            if (_tilesRoot != null)
            {
                for (int i = 0; i < _tilesRoot.childCount; i++)
                {
                    Transform child = _tilesRoot.GetChild(i);
                    if (child.name.StartsWith("Tile_"))
                    {
                        _tileTransforms.Add(child);
                    }
                }
            }

            if (_tileTransforms.Count == 0)
            {
                BuildBoardInEditorOrRuntime();
            }

            if (_tokensRoot == null)
            {
                var tokenRootObj = new GameObject("PlayerTokens");
                tokenRootObj.transform.SetParent(transform, false);
                _tokensRoot = tokenRootObj.transform;
            }
        }

        private void HandleStateChanged()
        {
            if (_turnManager == null || !_turnManager.IsSpawned)
            {
                return;
            }

            EnsureTokensExist();

            // 이동 연출 중이 아닐 때만 즉시 위치 정렬
            if (_activeMoveRoutine == null && _turnManager.CurrentPhase.Value != TurnPhase.ResolvingMove)
            {
                SyncAllTokensInstant();
            }
        }

        private void HandleTurnActionResolved(
            ulong actorClientId,
            int diceValue,
            int fromTile,
            int toTile,
            int scoreDelta,
            TileEffectType effectType,
            string summary)
        {
            EnsureTokensExist();

            if (_activeMoveRoutine != null)
            {
                StopCoroutine(_activeMoveRoutine);
            }

            _activeMoveRoutine = StartCoroutine(AnimateTokenMoveRoutine(actorClientId, fromTile, toTile));
        }

        private IEnumerator AnimateTokenMoveRoutine(ulong actorClientId, int fromTile, int toTile)
        {
            int boardSize = _tileTransforms.Count;
            if (boardSize > 0)
            {
                if (!_playerTokens.TryGetValue(actorClientId, out GameObject token) || token == null)
                {
                    EnsureTokensExist();
                    if (!_playerTokens.TryGetValue(actorClientId, out token) || token == null)
                    {
                        int fallbackSlot = FindPlayerSlotIndex(actorClientId);
                        token = CreatePawnVisual(actorClientId, (byte)(fallbackSlot % 4));
                        _playerTokens[actorClientId] = token;
                    }
                }

                int slotIndex = FindPlayerSlotIndex(actorClientId);
                int steps = (toTile - fromTile + boardSize) % boardSize;
                if (steps == 0)
                {
                    steps = boardSize;
                }

                int current = fromTile;
                for (int s = 0; s < steps; s++)
                {
                    if (token == null)
                    {
                        break;
                    }

                    int next = (current + 1) % boardSize;
                    Vector3 startPos = GetTokenWorldPosition(current, slotIndex);
                    Vector3 endPos = GetTokenWorldPosition(next, slotIndex);

                    float elapsed = 0f;
                    while (elapsed < _hopDurationPerTile)
                    {
                        if (token == null)
                        {
                            break;
                        }

                        elapsed += Time.deltaTime;
                        float t = Mathf.Clamp01(elapsed / _hopDurationPerTile);
                        Vector3 pos = Vector3.Lerp(startPos, endPos, t);
                        pos.y += Mathf.Sin(t * Mathf.PI) * _hopHeight;
                        token.transform.position = pos;
                        yield return null;
                    }

                    if (token == null)
                    {
                        break;
                    }

                    token.transform.position = endPos;
                    current = next;
                }

                _visualTileByClient[actorClientId] = toTile;
            }

            _activeMoveRoutine = null;

            // 호스트와 참가자 모두 동일한 ServerRpc로 연출 완료 보고
            if (_turnManager != null && _turnManager.IsSpawned)
            {
                _turnManager.ReportMoveAnimationDoneRpc();
            }
        }

        private void EnsureTokensExist()
        {
            if (_turnManager == null || _turnManager.Players == null || _turnManager.Players.Count == 0)
            {
                return;
            }

            var aliveIds = new HashSet<ulong>();
            for (int i = 0; i < _turnManager.Players.Count; i++)
            {
                TurnPlayerNetState p = _turnManager.Players[i];
                aliveIds.Add(p.ClientId);

                if (!_playerTokens.ContainsKey(p.ClientId))
                {
                    GameObject pawn = CreatePawnVisual(p.ClientId, p.ColorIndex);
                    _playerTokens[p.ClientId] = pawn;
                    _visualTileByClient[p.ClientId] = p.TileIndex;
                    pawn.transform.position = GetTokenWorldPosition(p.TileIndex, i);
                }
            }

            var toRemove = new List<ulong>();
            foreach (var kv in _playerTokens)
            {
                if (!aliveIds.Contains(kv.Key))
                {
                    if (kv.Value != null)
                    {
                        Destroy(kv.Value);
                    }
                    toRemove.Add(kv.Key);
                }
            }

            for (int i = 0; i < toRemove.Count; i++)
            {
                _playerTokens.Remove(toRemove[i]);
                _visualTileByClient.Remove(toRemove[i]);
            }
        }

        private void SyncAllTokensInstant()
        {
            if (_turnManager == null || !_turnManager.IsSpawned || _turnManager.Players == null)
            {
                return;
            }

            EnsureTokensExist();

            for (int i = 0; i < _turnManager.Players.Count; i++)
            {
                TurnPlayerNetState p = _turnManager.Players[i];
                if (_playerTokens.TryGetValue(p.ClientId, out GameObject pawn) && pawn != null)
                {
                    pawn.transform.position = GetTokenWorldPosition(p.TileIndex, i);
                    _visualTileByClient[p.ClientId] = p.TileIndex;

                    bool isActive = _turnManager.ActivePlayerClientId.Value == p.ClientId
                                    && _turnManager.CurrentPhase.Value != TurnPhase.WaitingToStart
                                    && _turnManager.CurrentPhase.Value != TurnPhase.GameOver;
                    float scale = isActive ? 1.18f : 0.95f;
                    pawn.transform.localScale = new Vector3(0.48f * scale, 0.65f * scale, 0.48f * scale);
                }
            }
        }

        private GameObject CreatePawnVisual(ulong clientId, byte colorIndex)
        {
            var pawn = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            pawn.name = $"Pawn_Client_{clientId}";
            pawn.transform.SetParent(_tokensRoot, false);
            pawn.transform.localScale = new Vector3(0.48f, 0.65f, 0.48f);
            ApplyMaterialColor(pawn, GetPlayerColor(colorIndex));
            return pawn;
        }

        private int FindPlayerSlotIndex(ulong clientId)
        {
            if (_turnManager == null || _turnManager.Players == null)
            {
                return 0;
            }

            for (int i = 0; i < _turnManager.Players.Count; i++)
            {
                if (_turnManager.Players[i].ClientId == clientId)
                {
                    return i;
                }
            }
            return 0;
        }

        private Vector3 GetTokenWorldPosition(int tileIndex, int slotIndex)
        {
            if (_tileTransforms.Count == 0)
            {
                return Vector3.up * 0.6f;
            }

            int safeIndex = ((tileIndex % _tileTransforms.Count) + _tileTransforms.Count) % _tileTransforms.Count;
            Vector3 tilePos = _tileTransforms[safeIndex].position;

            // 같은 칸에 여러 말이 겹치지 않도록 4분면 오프셋 적용
            Vector3[] offsets =
            {
                new Vector3(-0.28f, 0.65f,  0.28f),
                new Vector3( 0.28f, 0.65f,  0.28f),
                new Vector3(-0.28f, 0.65f, -0.28f),
                new Vector3( 0.28f, 0.65f, -0.28f)
            };

            return tilePos + offsets[slotIndex % offsets.Length];
        }

        public static Vector3 ComputePerimeterTilePosition(int index, int total, float spacing)
        {
            // 16칸 기준 5x5 외곽 사각형 루프 (시계 방향)
            if (total == 16)
            {
                const float half = 2f;
                int side = index / 4;
                int offset = index % 4;
                float x = 0f;
                float z = 0f;

                switch (side)
                {
                    case 0: // 하단: 좌 -> 우
                        x = -half + offset;
                        z = -half;
                        break;
                    case 1: // 우측: 하 -> 상
                        x = half;
                        z = -half + offset;
                        break;
                    case 2: // 상단: 우 -> 좌
                        x = half - offset;
                        z = half;
                        break;
                    default: // 좌측: 상 -> 하
                        x = -half;
                        z = half - offset;
                        break;
                }

                return new Vector3(x * spacing, 0f, z * spacing);
            }

            float angle = (index / (float)total) * Mathf.PI * 2f;
            float radius = spacing * 2.4f;
            return new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
        }

        public static Color GetPlayerColor(byte colorIndex)
        {
            switch (colorIndex % 4)
            {
                case 0: return new Color(0.95f, 0.34f, 0.34f); // 레드
                case 1: return new Color(0.24f, 0.66f, 0.98f); // 블루
                case 2: return new Color(0.26f, 0.85f, 0.52f); // 그린
                default: return new Color(0.98f, 0.78f, 0.22f); // 옐로우
            }
        }

        private static Color GetTileColor(int index, TileEffectType effect)
        {
            if (index == 0)
            {
                return new Color(0.16f, 0.72f, 0.66f); // 시작 칸 (민트)
            }

            switch (effect)
            {
                case TileEffectType.BonusCoin: return new Color(0.93f, 0.74f, 0.22f); // 보너스 (골드)
                case TileEffectType.Trap: return new Color(0.84f, 0.31f, 0.31f);      // 함정 (레드)
                case TileEffectType.Boost: return new Color(0.25f, 0.62f, 0.94f);     // 부스트 (스카이)
                case TileEffectType.MiniGameHook: return new Color(0.62f, 0.39f, 0.90f); // 이벤트/미니게임 (퍼플)
                default: return new Color(0.32f, 0.37f, 0.46f);                       // 일반 (슬레이트)
            }
        }

        private static void ApplyMaterialColor(GameObject target, Color color)
        {
            var renderer = target.GetComponent<Renderer>();
            if (renderer == null)
            {
                return;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                            ?? Shader.Find("Standard")
                            ?? Shader.Find("Sprites/Default");

            if (shader == null)
            {
                return;
            }

            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }
            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", color);
            }
            renderer.sharedMaterial = mat;
        }
    }
}
