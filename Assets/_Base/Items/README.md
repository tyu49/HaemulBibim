# 아이템, 백화점, 은행, 감옥

`Test_BoardMap`의 `BoardItems` 오브젝트 하나에 모두 붙어 있다. 판정은 방장이 하고, 참가자는 무엇을 쓸지만 보낸다. 가방과 통장은 주인에게만 보낸다.

## 고치기

| 바꿀 것 | 위치 |
|---|---|
| 아이템 이름, 설명, 가격, 되파는 비율 | `ItemCatalog.asset` |
| 가방 칸 수(1~3), 소매치기 20%, 감봉 25%, 복권 5~30, 스탯 +3, 도전장 +30/-20 | `BoardItems`의 `BoardItems` |
| 등수마다 고르는 개수(3, 2, 1, 1), 고르는 시간, 룰렛 미니게임 꼴찌 -15와 4인 3등 -5 | `BoardItems`의 `BoardItems` |
| 적금과 대출의 한도, 단위, 이자, 만기, 연체 | `BoardItems`의 `BoardBank` |
| 쉬는 차례 수, 남을 가둘 확률, 고르는 시간 | `BoardItems`의 `BoardJail` |

효과의 수치를 바꾸면 `ItemCatalog.asset`의 설명도 같이 고친다. 돈은 1이 1만이다.

## 규칙

- 아이템은 자기 차례에 주사위를 굴리기 전에 쓴다. 왼쪽 가방을 누르거나 숫자 1~3. `한 번 더`는 주사위가 멈춘 뒤 6초 안에 쓴다.
- 방패와 보험증은 갖고 있으면 저절로 쓰인다. 방패는 나에게 쓴 아이템을, 보험증은 돈을 잃는 일(소매치기, 도전장 벌금, 칸 이벤트)을 한 번 막는다. 물건값과 은행은 막지 않는다. 감옥 지목은 아무것도 막지 못한다.
- 감봉과 황금 돼지는 `BoardPlayerStatus.AddMoney`로 들어오는 다음 수입 한 번에 적용된다. 복권, 소매치기, 되팔기, 은행은 수입으로 치지 않는다.
- 도전장은 팔씨름 한 경기다. 열지 못하면 돌려받는다.
- 콜택시는 굴리는 대신 지금 맵의 특수 건물(`_Special_` 칸)로 가고, 그 건물의 이벤트가 열린다. 황금 주사위는 이번 굴림을 특수 주사위로 바꾼다.
- 적금과 대출은 하나씩만. 적금을 만기 전에 찾으면 이자가 없다. 대출은 만기에 저절로 갚고, 모자라면 남은 빚이 라운드마다 는다.

## 코드

- 칸은 이름 끝(`백화점`, `은행`, `감옥`)으로 찾는다. 새 건물은 `BoardFacility`를 상속한다.
- 돈을 주고 뺏을 때 아이템 효과를 받아야 하면 `BoardPlayerStatus.AddMoney`, 받지 않아야 하면 `Transfer`를 쓴다.
- 미니게임 순위는 `BoardMiniGames.RewardHandler`로 받는다(`BoardItems.Rewards.cs`).
- 턴 진행에 끼어드는 부분은 `BoardTurnManager.Items.cs`에 모았다. 콜택시는 `BoardTurnManager.Taxi.cs`(이동), `BoardTurnView.Taxi.cs`(연출), `UI/TaxiPanel.cs`(고르는 창), `Resources/BoardTaxi.prefab`이다.
- 백화점 진열대의 칸 수는 `ItemsUI.prefab`의 `ShopPanel.shelf`와 아이템 수가 같아야 한다.

## 다시 만들기

`Editor/ItemsBuilder.cs`의 `BuildAssets()`가 화면(`ItemsUI.prefab`)과 철창을, `ConnectBoard()`가 보드 씬 연결을 만든다. `BuildAssets()`는 프리팹을 덮어쓰므로 손으로 고친 뒤에는 실행하지 않는다. 그림은 `Source~/build_icons.py`, 철창은 `Source~/build_cage.py`(Blender)로 만든다.
