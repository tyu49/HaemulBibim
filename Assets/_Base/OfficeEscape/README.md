# 칼퇴근 대작전

부장님을 피해 버튼을 눌러 퇴근 게이지를 먼저 채우는 이벤트다. `OfficeEscape.unity`를 열고 Play하면 혼자서 사무실을 돌아다니며 버튼을 눌러 볼 수 있다.

- 조작: WASD로 이동, 버튼 앞에서 Space로 누르기
- 버튼을 누르면 부장님이 벌떡 일어선 뒤 그 버튼으로 돌진한다.
- 부장님 눈에 띄면 쫓아오고, 몸에 닿으면 덮친다. 잡힌 플레이어는 그 자리에 계속 쓰러져 있다. 다시 해 보려면 Play를 껐다 켠다.

퇴근 게이지, 네트워크 동기화, 보드게임과의 연결은 아직 없다. Build Settings에도 넣지 않았다.

## 부장님 (`Prefabs/Boss.prefab`)

플레이어 기본 캐릭터에 원형탈모 머리, 안경, 넥타이만 더한 흰색 캐릭터이고 뼈대도 같다. 그늘에서도 보이도록 재질(`Boss_Palette`)이 살짝 빛난다.

| `Boss.controller` 상태 | 내용 |
|---|---|
| `BossCrawl` | 네발로 기어가기. `CrawlRate`로 빠르기가 바뀐다 |
| `BossCrawlLook` | 엎드린 채 주변 살피기 |
| `BossCrawlAlert` | 버튼 소리에 벌떡 일어섰다 엎드리기 |
| `BossPounce` | 몸을 펴고 날아 덮친 뒤 두 손으로 내리치기 |
| `BossSpot` | 서서 삿대질하기. 아직 아무 데서도 부르지 않는다 |

`BossPatrol` 인스펙터에서 바꿀 수 있는 값:

| 값 | 기본값 | 뜻 |
|---|---|---|
| `Patrol Speed` | 6 | 평소 기어다니는 속도 |
| `Charge Speed` | 10 | 버튼으로 돌진하는 속도 |
| `Dash Distance` | 3 ~ 7.5 | 한 번에 기어가는 거리 |
| `Look Seconds` | 1.6 | 멈춰서 살피는 시간 |
| `Investigate Seconds` | 2.4 | 버튼에 도착해 살피는 시간 |
| `Sight Distance`, `Sight Angle` | 6, 64도 | 볼 수 있는 거리와 각도 |
| `Chase Speed` | 4.6 | 쫓아가는 속도 |
| `Lose Seconds` | 0.7 | 이 시간 동안 못 보면 놓친다 |
| `Notice Seconds` | 0.4 | 발견하고 쫓기 전에 일어서는 시간 |
| `Pounce Seconds` | 1.4 | 덮치고 다시 움직이기까지의 시간 |
| `Alert Seconds` | 0.6 | 돌진하기 전에 일어서는 시간. 플레이어가 도망칠 틈이다 |

각자의 화면에서만 돈다. 멀티로 바꿀 때는 서버에서만 돌리고 위치와 상태를 보낸다. 

머리의 `Gaze` 조명이 향한 쪽이 부장님이 보는 쪽이다. 벽, 칸막이, 가구에 가리면 보지 못한다. 쫓다가 플레이어가 가려지면 마지막으로 본 쪽으로 가다가 `Lose Seconds`가 지나면 멈춰서 둘러본 뒤 순찰로 돌아간다. 쫓는 동안에는 버튼 소리에 반응하지 않는다. 덮칠 때 화면이 흔들리는 정도는 카메라의 `OfficeCameraShake`에서 바꾼다.

## 플레이어 (`Prefabs/OfficePlayer.prefab`)

폭탄돌리기의 `BombTag.controller`를 그대로 참조한다. 그쪽 동작을 바꾸면 여기도 바뀐다. 저장된 꾸미기가 적용된다. `OfficePlayer`의 `Move Speed`(3.2)와 `Press Range`(0.7)로 조절한다. 잡히면 `KnockDown`이 불려 콜라이더를 끄고 쓰러지므로 다른 사람과 부장님이 걸리지 않고 지나간다. 파티클(`Splash`)은 플레이어가 고른 몸 색을 쓴다. 입력은 `OfficePlayerInput`이 따로 맡으므로, 남의 캐릭터는 이 컴포넌트를 끄고 `SetMove`와 `PressButton`을 부르면 된다.

## 사무실 (`Prefabs/Office.prefab`)

- 18 x 10.5 크기의 직사각형 방이고, 1.5 간격 12 x 7칸 미로다. 좌우가 대칭이고 막다른 길이 없다.
- 버튼 자리는 6곳이고 모두 세 방향으로 트여 있다. 부장님이 네 칸(거리 6) 넘게 떨어져 있을 때 누르면, 달려오는 길 말고 다른 길로 빠져 시야 밖으로 숨을 수 있는 배치를 골랐다. 이 계산은 위의 속도 기본값을 쓰므로, 속도를 크게 바꾸면 `build_office.py`의 `ALERT, CHARGE, RUNS`도 맞추고 다시 찾는다.
- `OfficePatrolMap`의 `Route`가 순찰 순서, `Look Stops`가 살필 자리다. 버튼이 눌리면 `ButtonPressed`가 불린다.
- 카메라 쪽 벽 `Room/Wall_Front`는 꺼 두었다.

## 다시 만들기

`Source~/build_boss.py`, `Source~/build_office.py`(Blender)가 모델과 배치표를 만들고, `OfficeEscapeBuilder.BuildAll()`이 프리팹을, `BuildScene()`이 `OfficeEscape.unity`를 만든다. 통째로 덮어쓰므로 손으로 고친 뒤에는 실행하지 않는다. `OFFICE_SEARCH=20000`을 주면 미로를 다시 찾는다(5분쯤 걸린다).
