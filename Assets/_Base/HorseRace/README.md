# 경마장 미니게임

`HorseRace.unity`를 열고 Play하면 혼자서도 끝까지 해 볼 수 있다. 내 자리 하나와 봇이 채워지고, 결과가 나온 뒤 Space로 다시 시작한다.

흐름: 입장 컷신("베팅하세요!") → 답 적기 → 답 공개 → 화면으로 줌인 → 경주 → 관람석으로 돌아와 결과 발표

## 후보

`1번마`, `2번마`, `3번마`와 숨은 후보 `부캉이`, `버스`, `비행기`, `샌즈`가 있다. 베팅 창에는 "베팅할 후보 입력"만 보이고 후보 이름은 알려 주지 않는다. 띄어쓰기는 무시한다. 후보 이름과 별칭은 `Scripts/HorseRaceBet.cs`에서 고친다.

## 보드게임과의 연결

`Test_BoardMap`의 `BoardHorseRace` 오브젝트가 담당한다. 이름이 `경마장`으로 끝나는 빨간 칸에 멈추면 시작한다.

1. 밟은 사람에게 입장 팝업이 뜬다. 15초 안에 고르지 않으면 지나간다.
2. 들어가면 모두 `HorseRace` 씬으로 간다(씬 추가 로드). 보드 씬은 살아 있고 보이는 것만 꺼진다.
3. 모두 답을 내거나 60초가 지나면 경주한다. 못 낸 사람은 기권이고 못 맞힌 것으로 친다.
4. 방장의 결과로 돈을 주고받고, 보드로 돌아와 다음 차례로 넘어간다. 우승자가 없으면 돈은 그대로다.

바꾸기 쉬운 값은 `BoardHorseRace` 인스펙터에 있다.

- `Everyone Bets`: 켜면 모두 베팅, 끄면 밟은 사람만 베팅하고 나머지는 구경
- `Correct Reward`, `Wrong Penalty`: 맞혔을 때 받는 돈과 못 맞혔을 때 잃는 돈(1이 1만). 모자라면 가진 만큼만 잃는다.

입장 팝업은 `Prefabs/HorseRaceEntry.prefab`, 컷신의 장면과 조각은 `HorseRace.unity`의 `HorseRaceCanvas/Intro`에서 고친다.

다른 미니게임도 `BoardTurnManager.LandingHandlers`에 같은 방식으로 연결할 수 있다. 칸을 맡으면 `true`를 돌려주고, 끝나면 `finish`를 부른다.

### 모두 같은 경주를 보는 방법

영상을 보내지 않고, 방장이 정한 시드로 각자 같은 경주를 돌린다. 경주 중에는 `RaceClock`이 한 프레임을 1/60초로 고정한다. 경주 코드를 고칠 때는 아래를 지켜야 결과가 갈라지지 않는다.

- 승부에 영향을 주는 난수는 `UnityEngine.Random` 대신 `RaceClock.Range`, `RaceClock.Value`
- 시각은 `Time.time`이나 실제 시간 대신 `RaceClock.Now`, `RaceClock.RealNow`
- 카메라 위치, 화면 비율, 키 입력, 래그돌의 위치로 승부를 정하지 않는다.

그래도 다르게 끝난 컴퓨터가 있으면 결과 화면과 돈은 방장의 결과를 따른다.

## 구성

- `Scripts/Race`, `Scripts/CoreSystem`, `Scripts/GGMLib`: GGM_Horse의 코드. DOTween은 PrimeTween으로 바꿨다.
- `Scripts/HorseRace*.cs`: 입장 컷신, 관람석, 베팅, 줌인, 결과
- `Scripts/Board`: 보드와의 연결, 입장 팝업
- 관람석은 30번 레이어를 쓴다. 경주 카메라에는 찍히지 않는다.
- 에디터에서 F10을 누르면 다음 경주가 샌즈전이 된다. 배포판에는 들어가지 않는다.
