# 색깔 맞추기

화면에 하나씩 뜨는 색을 순서대로 외웠다가 자기 자리의 발판을 밟아 맞히는 2~4인 미니게임. 라운드 룰렛에 `기억력 시험`으로 나온다. 가장 정확하고 빠른 사람이 이긴다.

## 해 보기

`ColorMemory.unity`를 열고 Play하면 봇과 한다. 끝나면 스페이스로 다시 한다.

- Q W E / A S D: 빨강 노랑 초록 / 파랑 보라 하양 발판. 마우스로 발판을 눌러도 된다.
- 남의 자리는 몇 개를 넣었는지만 회색 전구로 보이고, 무슨 색인지는 정답을 공개할 때 드러난다.

## 규칙

- 인트로가 모두 끝나면 방장이 3, 2, 1을 세고 함께 시작한다.
- 3라운드. 외울 색은 4개, 6개, 8개로 늘고 점점 빨리 지나간다. 모두 같은 순서를 외운다.
- 입력 제한 시간은 4초 + 색 하나에 1.1초. 한 번 밟은 색은 고칠 수 없다.
- 자리까지 맞힌 색의 합이 많은 순서로 등수를 정하고, 같으면 입력에 걸린 시간의 합이 짧은 사람이 앞선다.
- 순위는 `BoardMiniGames`가 보상 쪽에 넘긴다.

## 고치기

| 바꿀 것 | 위치 |
|---|---|
| 시작 전에 세는 숫자와 빠르기 | `ColorMemoryMatch.cs`의 `CountFrom`, `CountStep` |
| 색의 수, 보여 주는 속도, 제한 시간 | `ColorMemoryMatch.cs`의 상수(자리의 전구가 8개라 색은 8개까지) |
| 봇의 정확도와 속도, 인원 | `ColorMemory.unity`의 `Game` |

온라인에서는 방장이 `ColorMemoryMatch`를 돌린다. 참가자는 밟은 색과 시각만 보내고 순서, 판정, 순위는 방장이 정한다.

인트로 소리는 `Game` 아래 `IntroSound`가 튼다. 이것이 없으면 인트로가 조용하다.

인트로와 승리 음악은 `HorseRace`, 입장 창과 아이콘은 `HealthWalk`, 눈 아이콘은 `PlayerCorner`, 꽃가루 재질은 `ArmWrestle`의 것을 함께 쓴다.

## 맵

색은 재질로 바꾼다. `Models/Color_<색>.mat`은 평소 발판, `Color_<색>_Lit.mat`은 켜진 화면과 전구와 발판, `Color_Hidden.mat`은 남이 입력한 칸, `Screen_Off.mat`과 `Color_Off.mat`은 꺼진 화면과 전구다. 번호는 0~5가 빨강, 노랑, 초록, 파랑, 보라, 하양이다. 한 사람 자리는 `Prefabs/Station.prefab`이다.

## 다시 만들기

`Source~/build_stage.py`와 `build_audio.py`(Blender)가 모델과 소리를 만든다. `ColorMemoryBuilder`의 `ImportAssets()`와 `BuildScene()`이 맵을, `ColorMemoryGameBuilder`의 `AddGame()`이 그 위에 게임을 얹는다. `BuildScene()`은 씬과 자리 프리팹을 통째로, `AddGame()`은 `Game`, `Hud`, `Intro`와 자리의 캐릭터를 덮어쓰므로 손으로 고친 뒤에는 실행하지 않는다.
