# 칼퇴근 대작전

부장님을 피해 버튼을 눌러 퇴근 게이지를 먼저 채우는 2~4인 미니게임이다. `OfficeEscape.unity`를 열고 Play하면 봇 셋과 해 볼 수 있다. 결과가 나온 뒤 Space를 누르면 다시 한다.

- 조작: WASD로 이동, 버튼 앞에서 Space로 누르기
- 버튼을 5번 누르면 게이지가 차고 문으로 뛰어나가 퇴근한다. 한 번 눌린 버튼은 6초 동안 모두에게 꺼진다.
- 버튼을 누르면 부장님이 벌떡 일어선 뒤 그 버튼으로 돌진한다.
- 부장님 눈에 띄면 쫓아오고, 몸에 닿으면 덮친다. 잡힌 플레이어는 그 자리에 계속 쓰러져 있다.
- 한 명만 남거나 90초가 지나면 끝난다.
- 순위: 먼저 퇴근한 사람, 시간이 끝났을 때 게이지가 많은 사람(같으면 먼저 채운 사람), 나중에 잡힌 사람 순이다.

버튼 횟수, 꺼지는 시간, 제한 시간은 `OfficeEscapeMatch` 위쪽의 상수다.

부장님 값은 봇끼리 여러 판을 돌려 맞췄다. 4명이면 20~30초, 2명이면 5~15초쯤 걸리고 쫓기면 절반쯤 잡힌다. 게이지를 다 채운 사람이 나오는 판과 마지막까지 살아남아 이기는 판이 섞인다. `Chase Speed`를 4.2, `Lose Seconds`를 1.6으로 올리면 거의 매번 한 명만 남아서 끝난다.

## 코드 구조

| 스크립트 | 맡은 일 |
|---|---|
| `OfficeEscapeMatch` | 게이지, 퇴근, 붙잡힘, 순위 규칙. 온라인에서는 방장만 돌린다 |
| `OfficeEscapeGame` | 인트로, 입력, 소리, 결과 화면. 씬을 바로 실행하면 `OfficeBot`과 한다 |
| `OfficeEscapeHud` | 위쪽 게이지 카드와 아래쪽 남은 시간 |
| `BoardOfficeEscape` | `Test_BoardMap`에 있는 다리. 룰렛이 `IBoardMiniGame.Play`로 부르면 씬을 열고, 끝나면 등수를 돌려준다 |

각자의 컴퓨터는 자기 캐릭터의 위치(1초에 20번)와 손이 닿은 버튼만 보낸다. 부장님, 게이지, 붙잡힘, 순위는 방장이 정하고 모두에게 알린다. 방장이 보기에 버튼에서 멀리 있거나 버튼이 꺼져 있으면 눌러도 인정하지 않는다.

## 부장님 (`Prefabs/Boss.prefab`)

플레이어 기본 캐릭터에 원형탈모 머리, 안경, 넥타이만 더한 흰색 캐릭터이고 뼈대도 같다. 그늘에서도 보이도록 재질(`Boss_Palette`)이 살짝 빛난다.

| `Boss.controller` 상태 | 내용 |
|---|---|
| `BossCrawl` | 네발로 기어가기. `CrawlRate`로 빠르기가 바뀐다 |
| `BossCrawlLook` | 엎드린 채 주변 살피기 |
| `BossCrawlAlert` | 버튼 소리에 벌떡 일어섰다 엎드리기 |
| `BossPounce` | 몸을 펴고 날아 덮친 뒤 두 손으로 내리치기 |
| `BossSpot` | 서서 삿대질하기. 결과 화면에서 1등 옆에 서서 한다 |

`BossPatrol` 인스펙터에서 바꿀 수 있는 값:

| 값 | 기본값 | 뜻 |
|---|---|---|
| `Patrol Speed` | 6 | 평소 기어다니는 속도 |
| `Charge Speed` | 10 | 버튼으로 돌진하는 속도 |
| `Dash Distance` | 3 ~ 7.5 | 한 번에 기어가는 거리 |
| `Look Seconds` | 1.1 | 멈춰서 살피는 시간 |
| `Investigate Seconds` | 0.6 | 버튼에 도착했거나 사람을 놓쳤을 때 살피는 시간 |
| `Sight Distance`, `Sight Angle` | 5.4, 80도 | 볼 수 있는 거리와 각도 |
| `Hear Distance` | 1.8 | 이 안에 있으면 등 뒤에 있어도 알아챈다 |
| `Chase Speed` | 3.8 | 쫓아가는 속도 |
| `Lose Seconds` | 1.2 | 벽에 가려도 이 시간 동안은 따라서 쫓는다 |
| `Hunt Count`, `Hunt Distance` | 1, 5 | 놓치거나 버튼에 도착한 뒤 도망친 쪽을 뒤지는 횟수와 거리 |
| `Notice Seconds` | 0.6 | 발견하고 쫓기 전에 일어서는 시간 |
| `Pounce Seconds` | 1.4 | 덮치고 다시 움직이기까지의 시간 |
| `Alert Seconds` | 0.5 | 돌진하기 전에 일어서는 시간. 플레이어가 도망칠 틈이다 |

온라인에서는 방장의 부장님만 스스로 움직이고, 나머지 화면에서는 `BecomePuppet`과 `Follow`로 받은 위치와 동작을 보여 준다.

머리의 `Gaze` 조명이 향한 쪽이 부장님이 보는 쪽이다. 벽, 칸막이, 가구에 가리면 보지 못한다. 쫓다가 플레이어가 가려져도 `Lose Seconds` 동안은 모퉁이를 돌아 계속 따라간다. 그래도 못 찾으면 도망친 쪽을 `Hunt Count`번 더 뒤진 뒤 순찰로 돌아간다. 버튼이 눌리면 그 자리로 돌진한 다음 버튼 근처에 있던 사람을 같은 방식으로 뒤쫓는다. 눈앞에 보이는 사람을 쫓는 동안에만 버튼 소리에 반응하지 않고, 덮치는 중에 눌린 버튼은 일어난 뒤에 간다. 덮칠 때 화면이 흔들리는 정도는 `OfficeEscapeGame.LateUpdate`에서 바꾼다.

## 플레이어 (`Prefabs/OfficePlayer.prefab`)

폭탄돌리기의 `BombTag.controller`를 그대로 참조한다. 그쪽 동작을 바꾸면 여기도 바뀐다. 저장된 꾸미기가 적용된다. `OfficePlayer`의 `Move Speed`(3.2)와 `Press Range`(0.7)로 조절한다. 잡히면 `KnockDown`이 불려 콜라이더를 끄고 쓰러지므로 다른 사람과 부장님이 걸리지 않고 지나간다. 파티클(`Splash`)은 플레이어가 고른 몸 색을 쓴다. 입력은 게임이 시작될 때 내 캐릭터에만 붙는 `OfficePlayerInput`이 맡고, 남의 캐릭터는 `Follow`로 받은 위치를 따라간다. 플레이어끼리는 부딪히지 않는다.

## 사무실 (`Prefabs/Office.prefab`)

- 18 x 10.5 크기의 직사각형 방이고, 1.5 간격 12 x 7칸 미로다. 좌우가 대칭이고 막다른 길이 없다.
- 버튼 자리는 6곳이고 모두 세 방향으로 트여 있다. 부장님이 네 칸(거리 6) 넘게 떨어져 있을 때 누르면, 달려오는 길 말고 다른 길로 빠져 시야 밖으로 숨을 수 있는 배치를 골랐다. 이 계산은 위의 속도 기본값을 쓰므로, 속도를 크게 바꾸면 `build_office.py`의 `ALERT, CHARGE, RUNS`도 맞추고 다시 찾는다.
- `OfficePatrolMap`의 `Route`가 순찰 순서, `Look Stops`가 살필 자리다. 버튼이 눌리면 `ButtonPressed`가 불린다.
- 카메라 쪽 벽 `Room/Wall_Front`는 꺼 두었다.

## 다시 만들기

`Source~/build_boss.py`, `Source~/build_office.py`(Blender)가 모델과 배치표를 만들고, `OfficeEscapeBuilder.BuildAll()`이 프리팹을, `BuildScene()`이 `OfficeEscape.unity`를 만든다. 화면 표시와 인트로는 `OfficeEscapeScreenBuilder`에, 아이콘은 `Source~/build_icons.py`에 있다. `OfficeEscapeScreenBuilder.ConnectBoard()`는 열려 있는 `Test_BoardMap`에 다리를 더한다. 통째로 덮어쓰므로 손으로 고친 뒤에는 실행하지 않는다. `OFFICE_SEARCH=20000`을 주면 미로를 다시 찾는다(5분쯤 걸린다).
