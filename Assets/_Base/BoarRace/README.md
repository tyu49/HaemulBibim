# 멧돼지 라이딩

사막 황야에서 멧돼지를 타고 달리며 채찍으로 서로를 때리는 2~4인 레이스. 라운드 룰렛의 여섯 번째 미니게임이다.

- 바로 해 보기: `Tools > HaemulBibim > 미니게임 테스트 > 멧돼지 라이딩`, 또는 `BoarRace.unity`에서 Play (봇이 함께 달린다)
- 조작: ← → 또는 A D로 피하고, Space로 채찍을 휘두른다. 가까운 상대나 야생 멧돼지를 자동으로 겨눈다.

## 규칙

| 항목 | 값 | 위치 |
|---|---|---|
| 코스 길이, 속도 | 900m, 14.5 → 18.5m/s (약 1분) | `BoarCourse` |
| 채찍 사거리 | 앞 8.5m, 뒤 3m, 옆 4.4m | `BoarRaceMatch` |
| 채찍 쉬는 시간 | 1.3초 | `BoarRider.CooldownTicks` |
| 맞거나 부딪히면 | 0.84초 비틀거리고 2초 동안 다시 맞지 않는다 | `BoarRider` |
| 때리면 | 0.56초 빨라진다 | `BoarRaceMatch.Whip` |
| 선인장 열매 | 1.1초 빨라진다. 각자 몫이 따로 있다 | `BoarRider.BoostTicks` |
| 야생 멧돼지 | 한 판에 여섯 번, 둘이면 한 마리씩, 셋 이상이면 좌우에서 두 마리씩. 모두의 평균 위치에서 약 40m 앞에 뛰어들어 80m를 달린다 | `BoarCourse.WildCalls`, `WildBoar` |
| 갈아타기 | 앞 12m, 옆 5m 안에서 채찍. 0.5초 날아가 올라타고 1초 빨라진다. 먼저 잡은 한 사람만 탄다 | `BoarHerd`, `BoarRider` |
| 뒤처지면 | 멀어진 만큼, 최대 5.5m/s까지 빨라진다 | `BoarRaceMatch.Pull` |
| 끝 | 1등이 들어오고 12초 뒤, 또는 전체 110초 | `BoarRaceMatch` |

골짜기 두 곳은 달리던 그대로 저절로 날아 건넌다. 순위는 들어온 순서, 못 들어온 사람은 멀리 간 순서다.

## 구조

- `BoarCourse`, `BoarRider`, `BoarRaceMatch`: Unity를 모르는 순수 C# 규칙. 1초에 50번 돈다.
- `BoarHerd`: 야생 멧돼지의 길과 주인. 나타나는 때와 주인은 방장이 정하고, 위치는 모두가 같은 식으로 계산한다.
- `BoardBoarRace`: 보드와 씬을 잇는 네트워크. 클라이언트는 누른 키만 보내고 위치, 부딪힘, 채찍, 순위는 방장이 정한다.
- `BoarRaceGame`: 내 멧돼지는 먼저 움직여 보여 주고, 방장의 상태가 오면 그 뒤의 입력만 다시 돌려 맞춘다.
- `BoarTrack`: 경주로의 거리와 좌우 위치를 씬 좌표로 바꾼다. 땅도 이 길을 따라 만든다.

## 다시 만들기

모델, 동작, 소리는 `Source~`의 스크립트를 Blender로 돌려 만든다. 외부 음원은 쓰지 않았고, 카운트다운과 환호는 `HorseRace/Audio`의 것을 함께 쓴다.
씬은 `BoarRaceBuilder.ImportAssets → DrawIcons → BuildScene`이 통째로 만든다. 손으로 고친 내용이 사라지므로 메뉴에는 두지 않았다.
