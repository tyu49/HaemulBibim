# 경마장 미니게임

`HorseRace.unity`를 열고 Play하면 혼자서도 끝까지 해 볼 수 있다. 내 자리 하나와 봇이 채워지고, 결과가 나온 뒤 Space로 다시 시작한다.

흐름: 답 적기 → 답 공개 → 화면으로 줌인 → 경주 → 관람석으로 돌아와 결과 발표

## 후보

`1번마`, `2번마`, `3번마`와 숨은 후보 `부캉이`, `버스`, `비행기`, `샌즈`가 있다. 베팅 창에는 "베팅할 후보 입력"만 보이고 후보 이름은 알려 주지 않는다. 띄어쓰기는 무시한다. 후보 이름과 별칭은 `Scripts/HorseRaceBet.cs`에서 고친다.

## 보드게임에 연결하기

`HorseRaceGame`에서 `Fill Test Players`와 `Restart With Space`를 끄고 아래 셋만 쓴다.

```csharp
game.BeginBetting(players);              // List<HorseRacePlayer>, 순서가 자리 번호. 내 자리만 IsLocal = true
game.SubmitBet(seat, bet);               // 다른 사람의 답을 넣는다. 모두 내면 경주가 시작된다
game.Finished += result => { ... };      // result.Winner, result.Players, result.IsCorrect(player)
```

경주는 난수와 프레임 시간으로 진행된다. 온라인에서 각자 실행하면 결과가 달라지므로, 방장의 결과를 다른 클라이언트에 맞추는 작업이 따로 필요하다.

## 구성

- `Scripts/Race`, `Scripts/CoreSystem`, `Scripts/GGMLib`: GGM_Horse의 코드. DOTween은 PrimeTween으로 바꿨다.
- `Scripts/HorseRace*.cs`: 관람석, 베팅, 줌인, 결과
- 관람석은 30번 레이어를 쓴다. 경주 카메라에는 찍히지 않는다.
- 에디터에서 F10을 누르면 다음 경주가 샌즈전이 된다. 배포판에는 들어가지 않는다.
