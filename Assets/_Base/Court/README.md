# 법원

보드의 법원 칸 이벤트. 도착한 사람이 한 명을 고소하면 둘이 몰래 변호사비를 정하고, 더 비싼 변호사를 쓴 쪽이 90% 확률로 이긴다.

## 해 보기

`Court.unity`를 열고 Play하면 봇과 재판한다. 끝나면 스페이스로 다시 한다. `CourtGame`의 `Test Outcome`으로 결과를 고를 수 있다.

| Test Outcome | 결과 |
|---|---|
| `Random` | 실제 확률대로 |
| `HigherFeeWins` | 비싼 쪽이 이긴다 |
| `Overturned` | 판결이 뒤집힌다(영역전개) |
| `Draw` | 금액이 같다 |

역전 연출만 바로 보려면 메뉴 `Tools > HaemulBibim > 법원 10% 역전 보기`를 누른다. 인트로와 고용을 건너뛰고 판결부터 재생한다. 어느 씬을 열어 두었든 되고, 보드의 실제 확률은 바뀌지 않는다.

## 규칙

- 도착한 사람이 고소할 상대를 고른다. 고르지 않거나 15초가 지나면 그냥 지나간다.
- 두 사람은 30초 안에 변호사비를 정한다. 가진 돈까지만 쓸 수 있고, 둘 다 정할 때까지 상대 금액은 보이지 않는다. 시간이 지나면 맞춰 둔 금액으로 정해진다.
- 돈은 팀원의 소송 카드(`Event_Special_Lawsuit`)와 같다. 이긴 사람은 자기 비용을 돌려받고 상대 비용의 20%를 더 받는다. 진 사람은 낸 비용을 잃는다. 같은 금액이면 둘 다 돌려받는다.
- 판사는 언제나 비싼 쪽의 승리로 판결한다. 10%는 진 쪽이 법봉을 빼앗아 영역을 펼치고 샌즈를 던져 판결을 뒤집는다.
- 변호사는 1만, 10만, 30만, 60만에서 겉모습이 바뀐다. 승패는 금액으로만 정한다.

## 고치기

| 바꿀 것 | 위치 |
|---|---|
| 뒤집힐 확률, 제한 시간 | `Test_BoardMap`의 `BoardCourt`. 혼자 테스트할 때는 `CourtGame` |
| 이긴 사람이 더 받는 비율, 입장 창의 설명 | `Event_Court_Lawsuit.asset`의 `Amount`, `Description`(팀원 카드의 복제본) |
| 돈 계산, 변호사 등급의 금액 | `CourtRules.cs` |
| 변호사의 겉모습 | `CourtLawyer.cs` |
| 판결까지의 연출 / 영역전개 연출 | `CourtGame.cs` / `CourtGame.Domain.cs` |

온라인에서는 방장의 `BoardCourt`가 난수, 승패, 돈을 정한다. 참가자는 고소할 상대와 변호사비만 보낸다.

샌즈, 시그마 얼굴, 승리 음악은 `HorseRace`의 것을, 입장 팝업의 틀과 일부 아이콘은 `HealthWalk`와 아이템의 것을 함께 쓴다.

## 보드에 연결하기

1. `Test_BoardMap`을 연다.
2. `CourtBuilder.ConnectBoard()`를 실행한다. `BoardCourt`와 입장 팝업을 씬에 넣고 `Court`를 Build Settings에 더한다.
3. 씬을 저장한다.

법원 칸에 안내만 띄우던 `TyuBoardEventLandingBridge`보다 먼저 처리하므로 그쪽 코드는 고치지 않아도 된다.

## 다시 만들기

`Source~/build_court.py`, `build_audio.py`(Blender)가 모델과 소리를 만들고 `CourtBuilder`의 `ImportAssets()`, `BuildScene()`, `BuildEntry()`가 씬과 팝업을 만든다. 통째로 덮어쓰므로 손으로 고친 뒤에는 실행하지 않는다.
