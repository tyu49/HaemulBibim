# 팔씨름

보드의 감옥 칸에서 시작하는 1대1 미니게임. 도착한 사람과 무작위 상대가 겨루고 나머지는 링 뒤에서 구경한다.

## 해 보기

`ArmWrestle.unity`를 열고 Play하면 봇과 겨룬다. 끝나면 스페이스로 다시 한다. `ArmWrestleGame`의 `Test As Spectator`를 켜면 구경하는 쪽이 된다.

- 좌클릭 연타: 기본 힘
- Shift를 누르고 있기: 타이밍 게이지. 속도는 뜰 때마다 무작위다. 떼거나 우클릭하면 사라지고, 우클릭한 뒤에는 Shift를 다시 눌러야 뜬다.
- 게이지가 떠 있을 때 우클릭: 47~53은 가장 센 힘, 30~70은 약간 센 힘, 나머지는 페널티로 내가 조금 밀린다.
- 구경하는 사람: B키로 이모트

## 규칙

- 3판 2선승. 팔이 완전히 넘어가면 한 판이 끝난다.
- 12초가 지나면 양쪽의 힘(페널티 포함)이 점점 커지고, 40초가 되면 앞선 쪽이 이긴다.
- 이긴 사람은 강남스타일(`VictoryRide`)을 추고 진 사람은 쓰러진다(`Collapse`).
- 돈은 `BoardArmWrestle`의 `Winner Reward`, `Loser Reward`에서 정한다. 지금은 0이다.

## 고치기

| 바꿀 것 | 위치 |
|---|---|
| 힘, 판정 구간, 바늘 속도, 시간 | `ArmWrestleMatch.cs`의 상수(판정 구간의 그림은 씬의 `Arc`) |
| 시작하는 칸 | `Test_BoardMap`의 `BoardArmWrestle` > `Tile Suffix` |
| 봇의 연타 속도 | `ArmWrestleGame`의 `Bot Clicks` |

온라인에서는 방장이 `ArmWrestleMatch`를 돌린다. 참가자는 클릭, 게이지를 띄운 것, 우클릭한 시각만 보내고 방장이 바늘 위치를 다시 계산한다.

관객석, 커튼, 후처리는 `ColorMemory`의 것을, 인트로와 승리 음악은 `HorseRace`의 것을, 입장 팝업과 일부 아이콘은 `HealthWalk`의 것을 함께 쓴다.

## 다시 만들기

`Source~/build_ring.py`, `build_audio.py`(Blender)가 모델과 소리를 만들고 `ArmWrestleBuilder`의 `ImportAssets()`와 `BuildScene()`이 씬을 만든다. 씬을 통째로 덮어쓰므로 손으로 고친 뒤에는 실행하지 않는다.
