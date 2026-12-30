using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SoundSystem.Editor
{
    internal sealed class GameSoundWindow : EditorWindow
    {
        [SerializeField] List<GameSoundSlot> slots = new();
        [SerializeField] bool allScenes;
        string search = "", file = "", newId = "", message = "";
        AudioClip newClip;
        int filter;
        Vector2 scroll;
        bool adding, error;

        [MenuItem("Tools/HaemulBibim/사운드 관리")]
        static void Open() => GetWindow<GameSoundWindow>("사운드 관리");

        void OnEnable()
        {
            minSize = new Vector2(680, 360);
            saveChangesMessage = "변경한 사운드를 원래 씬과 에셋에 적용할까요?";
            if (slots.Count == 0) EditorApplication.delayCall += Scan;
        }

        void OnDisable()
        {
            EditorApplication.delayCall -= Scan;
            ClipPreview.Stop();
        }

        void Scan()
        {
            if (!this || EditorApplication.isPlayingOrWillChangePlaymode || slots.Any(s => s.Changed)) return;
            ClipPreview.Stop();
            var found = new List<GameSoundSlot>();
            int failed = 0;
            try
            {
                var files = GameSoundCatalog.Files(allScenes).ToArray();
                for (int i = 0; i < files.Length; i++)
                {
                    var path = files[i];
                    if (i % 10 == 0 || path.EndsWith(".unity"))
                        EditorUtility.DisplayProgressBar("사운드 검색", path, (float)i / files.Length);
                    try { found.AddRange(GameSoundCatalog.Read(path)); }
                    catch (Exception e) { failed++; Debug.LogError(path + "\n" + e); }
                }
                slots = found.OrderBy(s => s.component == "GameAudioSet" ? 0 : s.component == "StarAssets" ? 1 : 2).ToList();
                if (!slots.Any(s => s.file == file)) file = "";
                scroll = Vector2.zero;
                error = failed != 0;
                message = error ? $"{failed}개 파일을 읽지 못했습니다. 콘솔을 확인하세요." : "";
            }
            finally { EditorUtility.ClearProgressBar(); Repaint(); }
        }

        public override void SaveChanges()
        {
            ClipPreview.Stop();
            var groups = slots.Where(s => s.Changed).GroupBy(s => s.file).ToArray();
            var manual = new List<string>();
            int saved = 0;
            error = false;
            message = "";
            try
            {
                foreach (var group in groups)
                {
                    EditorUtility.DisplayProgressBar("사운드 적용", group.Key, (float)saved / groups.Length);
                    try
                    {
                        if (GameSoundCatalog.Save(group.Key, group.ToList())) manual.Add(Path.GetFileName(group.Key));
                        foreach (var slot in group) slot.original = slot.clip;
                        saved++;
                    }
                    catch (Exception e)
                    {
                        error = true;
                        message += Path.GetFileName(group.Key) + "  " + e.Message + "\n";
                        Debug.LogException(e);
                    }
                }
                message += $"{saved}개 파일에 적용했습니다.";
                if (manual.Count > 0) message += "  기존 수정 사항이 있는 씬은 직접 저장해 주세요.  " + string.Join(", ", manual);
                if (!error)
                {
                    base.SaveChanges();
                    foreach (var group in groups.Where(g => g.Any(s => s.component == "BGM")))
                    {
                        var current = GameSoundCatalog.Read(group.Key);
                        int index = slots.FindIndex(s => s.file == group.Key);
                        slots.RemoveAll(s => s.file == group.Key);
                        slots.InsertRange(index, current);
                    }
                }
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        public override void DiscardChanges()
        {
            foreach (var s in slots) s.clip = s.original;
            message = "";
            base.DiscardChanges();
        }

        static string Label(GameSoundSlot slot) => slot.field switch
        {
            "AudioSource.clip" => "오디오 소스",
            "sceneBgm" => "배경 음악 (반복)",
            "cardFlip" => "희귀 카드 공개",
            "danceMusic" => "댄스 타임 음악",
            "voltageMusic" => "댄스 타임 2 음악",
            "voltageBurst" => "댄스 타임 2 폭발",
            "bearLaser" => "곰 레이저 발사",
            "bearBlast" => "건물 폭발",
            "tacoRain" => "타코 비 시작",
            "uiClick" => "공통 UI 클릭",
            "mainMenuMusic" => "메인 메뉴 BGM",
            "lobbyMusic" => "대기방 BGM",
            "map1Music" => "보드 맵 1 BGM",
            "map2Music" => "보드 맵 2 BGM",
            "map3Music" => "보드 맵 3 BGM",
            "map4Music" => "보드 맵 4 BGM",
            "transitionWind" => "맵 전환 바람",
            "transaction" => "은행·백화점 거래",
            "jail" => "감옥 수감",
            "trainDoor" => "지하철 승하차",
            "badCard" => "불운 카드",
            "fired" => "해고",
            "shock" => "충격 이벤트",
            "courtEntrance" => "법정 입장",
            "armStrain" => "팔씨름 힘주기",
            "classroomMusic" => "수업 중 BGM",
            "teacherWatching" => "선생님 감시 BGM",
            "shotReaction" => "교실 피격 반응",
            "bombWarning" => "폭발 직전 경고",
            "randomDeath" => "폭탄 탈락 랜덤 음성",
            "dogBark" => "짖는 소리 (예비)",
            "goodCard" => "행운 카드",
            "coin" => "돈을 받을 때",
            "itemThrow" => "아이템 던지기",
            "itemHit" => "아이템에 맞음",
            "itemBlock" => "방패·보험으로 막음",
            "itemBoost" => "아이템 효과 적용",
            "reward" => "미니게임 보상 화면",
            "timerMusic" => "5초 감각 BGM",
            "memoryMusic" => "색깔 맞추기 BGM",
            "raceWaitMusic" => "경마 대기 BGM",
            "danceFollowupAlt" => "댄스 타임 1 두 번째 곡 (랜덤 후보)",
            var name when name.StartsWith("map") && name.Contains("Extra") => "보드 맵 " + name[3] + " BGM 추가 곡",
            "bombMusic" => "폭탄 돌리기 BGM",
            "danceFollowup" => "댄스 타임 1 두 번째 곡",
            "bearArrival" => "거대 곰 등장",
            "turnSound" when slot.component == "BoardTurnView" => "턴 시작",
            "diceSound" => "주사위 굴리기",
            "sumSound" => "주사위 합계",
            "hopSound" => "점프",
            "arriveSound" => "도착",
            "arrowSound" => "방향 화살표",
            "meteorImpact" => "메테오 충돌",
            "victoryMusic" => "승리 음악",
            "bombTickClip" => "폭탄 초침",
            "explosionClip" => "폭발",
            "slapSwingClip" => "뺨 때리기",
            "bombPassHitClip" => "폭탄 전달",
            "roundStartClip" => "라운드 시작",
            "countdownTickClip" => "카운트다운",
            "countdownGoClip" or "goSound" => "출발",
            "matchVictoryClip" => "경기 승리",
            "cheerSound" => "환호",
            _ => ObjectNames.NicifyVariableName(slot.field)
        };

        bool Visible(GameSoundSlot s)
        {
            if (file.Length > 0 && file != s.file) return false;
            if (filter == 1 && s.clip || filter == 2 && !s.clip || filter == 3 && !s.Changed) return false;
            if (search.Length == 0) return true;
            var text = $"{s.file} {s.objectPath} {s.component} {s.field} {Label(s)} {s.clip?.name}";
            return text.IndexOf(search.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;
        }

        void OnGUI()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox("사운드는 플레이 모드를 종료한 뒤 편집할 수 있습니다.", MessageType.Info);
                return;
            }
            int changed = slots.Count(s => s.Changed);
            hasUnsavedChanges = changed > 0;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                using (new EditorGUI.DisabledScope(hasUnsavedChanges))
                {
                    var scope = EditorGUILayout.Popup(allScenes ? 1 : 0, new[] { "빌드·열린 씬 + 에셋", "전체 씬 + 에셋" }, EditorStyles.toolbarPopup, GUILayout.Width(155));
                    if (GUILayout.Button("다시 검색", EditorStyles.toolbarButton) || scope != (allScenes ? 1 : 0))
                    {
                        allScenes = scope == 1;
                        EditorApplication.delayCall += Scan;
                    }
                }
                adding = GUILayout.Toggle(adding, "+ 새 사운드 ID", EditorStyles.toolbarButton);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("미리듣기 정지", EditorStyles.toolbarButton)) ClipPreview.Stop();
                using (new EditorGUI.DisabledScope(!hasUnsavedChanges))
                {
                    if (GUILayout.Button("변경 취소", EditorStyles.toolbarButton)) DiscardChanges();
                    if (GUILayout.Button($"적용 및 저장 ({changed})", EditorStyles.toolbarButton)) SaveChanges();
                }
            }
            if (adding) DrawNewSound();
            if (message.Length > 0) EditorGUILayout.HelpBox(message, error ? MessageType.Error : MessageType.Info);
            GUILayout.Space(6);
            using (new EditorGUILayout.HorizontalScope())
            {
                var paths = new[] { "" }.Concat(slots.Select(s => s.file).Distinct()).ToArray();
                int index = Mathf.Max(0, Array.IndexOf(paths, file));
                string[] names = paths.Select(p => p == "" ? "전체 파일" : Path.GetFileName(p)).ToArray();
                file = paths[EditorGUILayout.Popup(index, names, GUILayout.Width(215))];
                filter = GUILayout.Toolbar(filter, new[] { "전체", "빈 슬롯", "연결됨", "변경됨" }, GUILayout.Width(230));
                search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
            }
            var visible = slots.Where(Visible).ToList();
            EditorGUILayout.LabelField($"  {visible.Count} / {slots.Count} 슬롯     ·     빈 슬롯 {slots.Count(s => !s.clip)}     ·     이름, 오브젝트, 클립으로 검색     ·     AudioClip을 드래그해서 교체", EditorStyles.miniLabel);
            using (var view = new EditorGUILayout.ScrollViewScope(scroll))
            {
                scroll = view.scrollPosition;
                foreach (var group in visible.GroupBy(s => s.file))
                {
                    GUILayout.Space(5);
                    using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
                    {
                        GUILayout.Label(Path.GetFileName(group.Key), EditorStyles.boldLabel);
                        GUILayout.Label(new GUIContent(Path.GetDirectoryName(group.Key), group.Key), EditorStyles.miniLabel);
                        GUILayout.FlexibleSpace();
                        if (GUILayout.Button("파일 찾기", EditorStyles.toolbarButton))
                            EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(group.Key));
                    }
                    foreach (var slot in group) DrawSlot(slot, visible);
                }
                if (visible.Count == 0) EditorGUILayout.HelpBox("표시할 슬롯이 없습니다. 검색어나 필터를 확인하세요.", MessageType.Info);
            }
            if (visible.Any(s => s.component == "AudioSource"))
                EditorGUILayout.LabelField("  오디오 소스는 효과음 출력 전용일 수 있습니다. 비어 있어도 정상입니다.", EditorStyles.miniLabel);
        }

        void DrawSlot(GameSoundSlot slot, List<GameSoundSlot> visible)
        {
            using (new EditorGUILayout.HorizontalScope(GUILayout.Height(22)))
            {
                string hint = slot.objectPath + "\n" + slot.component + "." + slot.field;
                string name = slot.objectPath.Substring(slot.objectPath.LastIndexOf('/') + 1);
                GUILayout.Label(new GUIContent((slot.Changed ? "● " : "") + Label(slot), hint), slot.Changed ? EditorStyles.boldLabel : EditorStyles.label, GUILayout.Width(158));
                GUILayout.Label(new GUIContent(name + "  ·  " + slot.component, hint), EditorStyles.miniLabel, GUILayout.Width(Mathf.Min(300, position.width * .28f)));
                var next = (AudioClip)EditorGUILayout.ObjectField(slot.clip, typeof(AudioClip), false, GUILayout.MinWidth(126));
                if (next != slot.clip) { slot.clip = next; message = ""; hasUnsavedChanges = slots.Any(s => s.Changed); }
                using (new EditorGUI.DisabledScope(!slot.clip))
                    if (GUILayout.Button("듣기", GUILayout.Width(40))) ClipPreview.Play(slot.clip);
                using (new EditorGUI.DisabledScope(!slot.Changed || !slot.original || !slot.clip))
                {
                    if (GUILayout.Button(new GUIContent("일괄", "현재 목록에서 같은 원본 클립을 쓰는 슬롯을 함께 변경"), GUILayout.Width(40)))
                    {
                        var same = visible.Where(s => s.original == slot.original && !s.Changed).ToList();
                        if (EditorUtility.DisplayDialog("같은 소리 교체", $"현재 목록에서 {slot.original.name}을 쓰는 다른 {same.Count}개 슬롯도 {slot.clip.name}으로 교체할까요?", "교체", "취소"))
                            foreach (var s in same) s.clip = slot.clip;
                    }
                }
                using (new EditorGUI.DisabledScope(!slot.Changed))
                    if (GUILayout.Button("복원", GUILayout.Width(40))) slot.clip = slot.original;
            }
        }

        void DrawNewSound()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Label("새 ID는 사운드 데이터베이스에 바로 등록됩니다. 재생할 위치에서 SoundSystem.AudioManager.Play(\"ID\")를 호출하세요.", EditorStyles.wordWrappedMiniLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("ID", GUILayout.Width(25));
                    newId = EditorGUILayout.TextField(newId);
                    newClip = (AudioClip)EditorGUILayout.ObjectField(newClip, typeof(AudioClip), false);
                    using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(newId)))
                    {
                        if (GUILayout.Button("등록", GUILayout.Width(65)))
                        {
                            try
                            {
                                string path = GameSoundCatalog.AddSound(newId.Trim(), newClip);
                                slots.AddRange(GameSoundCatalog.Read(path));
                                file = path;
                                newId = search = message = "";
                                newClip = null;
                                adding = false;
                                filter = 0;
                            }
                            catch (Exception ex) { message = ex.Message; error = true; }
                        }
                    }
                }
            }
        }
    }
}
