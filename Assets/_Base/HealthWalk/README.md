# 건강걷기

보드의 전망대 칸에서 시작하는 2~4인 달리기 미니게임. 해변 입구에서 쏟아져 나온 선생님들을 피해 전망대까지 달린다.

## 해 보기

- `HealthWalk.unity`를 열고 Play하면 봇 셋과 함께 바로 시작한다. 끝나면 스페이스로 다시 한다.
- 방향키나 WASD: ←→ 줄 바꾸기와 모퉁이 돌기, ↑(스페이스) 뛰어넘기, ↓ 미끄러지기

## 규칙

- 약 627m, 한 번도 안 넘어지면 63초쯤 걸린다. 모퉁이 6곳은 화살표가 뜰 때 그 방향을 눌러야 한다.
- 부딪히면 0.7초 동안 느려진다. 무리가 바로 뒤(8m 안)면 조금 빨라져 여유를 되찾는다.
- 따라잡히면 그 자리에서 끝난다. 물을 마시면 0.9초 동안 빨라진다.
- 순위는 먼저 도착한 순서, 그다음은 잡힐 때까지 간 거리다.
- 순위별 돈은 `BoardHealthWalk`의 `Rank Rewards`에서 정한다. 지금은 모두 0이다.

## 구조

| 파일 | 하는 일 |
|---|---|
| `HealthWalkCourse`, `HealthWalkRunner` | 코스와 달리기 규칙. Unity를 모르는 순수 C#이고, 시드와 입력이 같으면 결과가 같다 |
| `HealthWalkGame` | 한 판의 진행. 입력, 카메라, 화면, 결과 |
| `HealthWalkHorde` | 선생님 무리. 위치는 시간만으로 정해져 모두에게 같다 |
| `BoardHealthWalk` | 보드 연결과 네트워크. 클라이언트는 누른 키와 시각만 보내고, 방장이 같은 입력을 다시 돌려 순위를 정한다 |
| `BoardCurtain` | 미니게임을 하는 동안 보드를 숨긴다 |

## 고치기

- 난이도: `HealthWalkCourse`의 `FirstGap`, `LastGap`, `StartSpeed`, `EndSpeed`, `Spacing`
- 선생님 수와 폼: `HealthWalk.unity`의 `Horde`에서 `Counts`(네발, 나루토, 거인, 마라톤, 건강 순서)
- 모델, 동작, 소리: `Source~`의 `build_*.py`를 Blender로 실행한다. 내보낸 뒤 `HealthWalkBuilder.ImportAssets()`를 부른다.
- `HealthWalkBuilder.BuildScene()`은 씬을 통째로 다시 만들므로 손으로 고친 내용이 사라진다.
