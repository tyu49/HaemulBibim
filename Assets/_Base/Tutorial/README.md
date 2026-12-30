# 튜토리얼

메인 메뉴의 스티브 튜토리얼과, 한 판에서 처음 하는 미니게임 앞에 뜨는 안내 창. 씬에 놓은 오브젝트는 없다.

## 메인 메뉴

- `MainMenu`가 열리면 `MenuTutorial`이 저절로 생겨 오른쪽 아래에 ? 버튼을 만든다.
- 이 컴퓨터에서 처음이면 "이 게임이 처음이신가요?"를 묻는다. 닫으면 PlayerPrefs(`HaemulBibim.TutorialSeen`)에 남아 다시 묻지 않는다.
- 다시 처음처럼 보려면 `Tools > HaemulBibim > 튜토리얼 > 처음 온 사람으로 되돌리기`를 누른다.

## 미니게임 안내

- 서버가 `yield return BoardMiniGames.GuideOnce("이름")`을 부르면 모두에게 창이 뜬다. 모두 준비하거나 20초가 지나면 서버가 닫고, 그다음에 미니게임 씬을 연다.
- 한 판에 이름마다 한 번만 뜬다. 보드 씬을 새로 열면 다시 처음이다.
- 새 미니게임은 `TutorialAssets`의 `guides`에 한 줄 더한다. 룰렛에 나오는 것은 `BoardMiniGames`의 이름과 `key`가 같으면 저절로 뜨고, 칸에서 시작하는 것은 씬을 열기 전에 `GuideOnce`를 부른다.

## 고치기

문구와 그림은 `Resources/TutorialAssets.asset`에서 고친다. `Art/Shot_*`, `Art/Guide_*`는 게임 화면을 찍은 것이다. 스티브 그림은 `Source~/build_steve.py`(Blender)로 만든다. `TutorialBuilder.Build()`는 에셋을 덮어쓴다.
