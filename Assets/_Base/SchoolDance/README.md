# 선생님 몰래 춤추기 (학교 미니게임)

`SchoolDance.unity`를 열고 Play하면 봇 셋과 함께 혼자 해 볼 수 있다. 결과가 나온 뒤 Space로 다시 시작한다.

## 규칙

- 평소에는 의자에 앉아 있다. Space를 누르고 있으면 책상 위로 올라가 카메라를 보며 춤추고, 떼면 다시 앉는다. 춤은 `SchoolDanceGame`의 `Dances` 가운데 하나가 무작위로 나온다.
- 게이지는 계속 줄고 춤추면 찬다. 내 게이지는 나만 본다. 다 닳으면 부풀어 터진다.
- 선생님은 돌아보기 전에 분필을 멈춘다. 멈칫하고 다시 쓸 때도 있다. 돌아봤을 때 춤추고 있으면 책상 위에서 얼어붙고 리볼버에 맞는다. 쏘는 동안에는 시간과 게이지가 멈춘다.
- 30초를 버티거나 마지막까지 남으면 이긴다. 순위는 오래 버틴 순서다.
- 같은 초에 여럿이 떨어지면 다시 하지 않고, 떨어질 때 게이지가 많이 남은 사람이 앞선다. 둘 다 게이지가 다 닳았다면 조금이라도 늦게 떨어진 쪽이 앞선다.
- 끝까지 버틴 사람이 여럿이면 그 사람들만 더 어려운 판을 다시 한다. 재경기를 여섯 번 해도 모두 버티면 같은 등수다.

난이도는 `Scripts/SchoolDanceRules.cs`의 `DanceDifficulty.Of`에서, 춤 속도는 자리마다 있는 `SchoolDanceSeat`의 `Dance Speed`에서, 한 판의 길이는 `SchoolDanceGame`의 `Round Seconds`에서 바꾼다.

## 보드게임과의 연결

`Test_BoardMap`의 `BoardSchoolDance`가 맡는다. 이름이 `학교`로 끝나는 칸에 멈추면 밟은 사람에게 입장 팝업이 뜨고, 들어가면 탈락하지 않은 모두가 참가한다. 15초 안에 고르지 않으면 지나간다.

- `Rank Rewards`: 1등부터 받는 돈(1이 1만). 지금은 모두 0이라 순위만 보여 준다.
- 선생님의 행동, 게이지, 적발, 순위, 춤 고르기는 방장이 정한다. 참가자는 춤 키를 누르고 있는지만 보내고, 게이지는 주인에게만 간다. 통신이 느린 사람은 왕복 시간만큼(최대 0.25초) 봐 준다.

## 구성

| 파일 | 하는 일 |
|---|---|
| `SchoolDanceRules` | 한 판의 규칙. Unity를 모르는 순수 C# |
| `SchoolDanceMatch` | 첫 판부터 재경기, 순위까지의 진행 |
| `SchoolDanceGame` | 받은 대로 보여 주는 화면, 카메라, 소리, 혼자 할 때의 봇 |
| `SchoolDanceTeacher`, `SchoolDanceSeat`, `SchoolDanceHud` | 선생님, 책상 한 자리, 화면의 게이지와 아이콘 안내 |
| `BoardSchoolDance`, `SchoolDanceEntryPanel` | 보드 연결과 입장 팝업 |

화면의 조작 안내와 게이지에는 글자를 쓰지 않는다. 그림은 `Icons/`에 있고 `SchoolDanceBuilder.Icons()`가 그린다.

인트로는 경마장의 `HorseRaceIntro`를 그대로 쓴다. 컷은 `Intro` 오브젝트의 `Shots`에서 고친다.

## 다시 만들기

`Source~/build_teacher.py`, `build_classroom.py`, `build_audio.py`(Blender)가 모델, 동작, 소리를 만들고 `SchoolDanceBuilder`의 `ImportAssets()`와 `BuildScene()`이 씬을 만든다. 씬을 통째로 덮어쓰므로 손으로 고친 뒤에는 실행하지 않는다. 음악과 총소리 등은 모두 합성한 것이다. 인트로와 결과의 효과음은 경마장 것을 쓴다.
