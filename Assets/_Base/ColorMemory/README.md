# 색깔 맞추기 무대

잠깐 켜지는 색을 순서대로 외워 맞히는 미니게임의 맵이다. Play하면 화면 색이 예시 순서로 바뀐다(`ColorMemoryScreen`의 `Preview`). 게임 진행 코드, 보드 연결, Build Settings 등록은 아직 없다.

## 구성

| 오브젝트 | 쓰임 |
|---|---|
| `Screen` | 외울 색을 보여 주는 검은 화면. `ColorMemoryScreen`의 `Show(번호)`로 화면 전체가 한 색이 되고 `Clear()`로 꺼진다. 번호는 발판 순서로 0~5다 |
| `Stations/Station_1`~`Station_4` | 한 사람 자리(`Prefabs/Station.prefab`) |
| `Station/PlayerSpot` | 플레이어가 서는 곳 |
| `Station/Pad_*` | 색 발판 6개. 윗줄 왼쪽부터 빨강, 노랑, 초록, 아랫줄 왼쪽부터 파랑, 보라, 하양 |
| `Station/Answer_1`~`Answer_8` | 입력한 색을 표시할 작은 전구. 지금은 꺼져 있다 |

색은 재질로 바꾼다. `Models/Color_<색>.mat`은 평소 발판, `Color_<색>_Lit.mat`은 켜진 화면과 전구, `Screen_Off.mat`은 꺼진 화면, `Color_Off.mat`은 꺼진 전구다. 전구와 발판은 하나씩 따로 있어 각각 재질을 바꾸거나 움직일 수 있다. 바닥과 자리에는 콜라이더가 있다.

## 다시 만들기

`Source~/build_stage.py`(Blender)가 모델을 내보내고 `ColorMemoryBuilder`의 `ImportAssets()`와 `BuildScene()`이 씬을 만든다. 씬을 통째로 덮어쓰므로 손으로 고친 뒤에는 실행하지 않는다.
