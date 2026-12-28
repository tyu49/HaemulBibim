# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## 프로젝트

마리오 파티 같은 보드게임. 2~4인 온라인 멀티플레이이며, 돌아가며 주사위를 굴려 이동하고 도착한 칸의 이벤트를 처리한다. 5명 안팎이 함께 만드는 게임잼 프로젝트다.

- Unity `6000.7.1f1`, URP 17.7, Input System 6.7 전용(구 `Input` API 사용 불가), Cinemachine 6.7
- Netcode for GameObjects 3.3.1 + Unity Relay(`com.unity.services.multiplayer`)
- 문서, 주석, 커밋, UI 문구는 한국어로 쓴다.

## 실행과 검증

자동화된 테스트는 아직 없다. 코드를 고치면 아래 순서로 확인한다.

1. 에디터를 새로고침하고 Console 오류가 0개인지 확인한다. Unity MCP가 연결되어 있으면 `refresh_unity` 후 `read_console`을 쓴다.
2. 턴 로직만 볼 때는 `Assets/BoardGameTurnFlow/Scenes/TurnFlowScene.unity`에서 Play → `로컬 Host 시작` → `현재 인원으로 게임 시작`. 로비와 Relay 없이 `127.0.0.1:7777`로 동작한다.
3. 전체 흐름은 `MainMenu.unity`에서 시작한다. Unity Dashboard에서 Authentication과 Relay가 켜져 있어야 한다.
4. 여러 명 테스트는 `Window > Multiplayer > Multiplayer Play Mode`의 가상 플레이어로 한다.

에디터가 프로젝트를 열고 있으면 같은 폴더로 batchmode를 실행할 수 없다. 열린 에디터를 사용한다.

## 구조

빌드 씬 순서: `MainMenu` → `Lobby` → `GameScene` (`Assets/BoardGameRelayLobby/Scenes/`), 그리고 단독 테스트용 `TurnFlowScene`.

### 네트워크: 방장이 서버인 Listen Server

방장이 서버와 참가자를 겸하고, Relay는 6자리 Join Code로 연결만 중계한다.

- `RelaySessionManager`: 로그인, 방 생성/참가, 접속 승인, 이탈 처리, 메인 메뉴 복귀
- `LobbyNetworkState`: 닉네임과 준비 상태. Lobby에서 GameScene까지 유지된다.
- `SessionNotice`: 씬 사이에서 유지되는 로컬 세션 정보(정적 클래스)
- 이탈 정책: 로비에서 참가자가 나가면 방은 유지된다. 게임 시작 후 누구든 나가거나 방장이 나가면 전원 `MainMenu`로 돌아간다.

### 턴 진행: 3계층 (`Assets/BoardGameTurnFlow/Scripts/`)

1. `Core/TurnRulesEngine`: 순수 C# 규칙. Unity와 NGO를 참조하지 않는다.
2. `Network/TurnNetworkManager`: 서버가 돌리는 `TurnPhase` 상태 머신. 제한 시간이 지나면 자동으로 굴리고, 모든 클라이언트의 이동 연출 완료 보고를 기다린 뒤 다음 단계로 간다.
3. `Presentation/`: 상태를 구독해 화면만 갱신한다.

새 게임 규칙도 이 구조를 따른다.

- 클라이언트는 결과가 아니라 의도만 보낸다. 방장도 같은 RPC 경로를 쓴다: `[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]`
- 난수, 판정, 턴 전환은 서버에서만 하고, 요청자는 `RpcParams.Receive.SenderClientId`로 검증한다.
- 지속 상태는 `NetworkVariable`/`NetworkList`, 일회성 연출은 `[Rpc(SendTo.ClientsAndHost)]`로 보낸다.
- 미니게임은 서버 전용 이벤트 `TurnNetworkManager.OnRoundCompletedServer`에 연결할 예정이다. 현재는 이벤트만 있고, 턴 진행은 미니게임을 기다리지 않고 타이머로 넘어간다.

### 아직 연결되지 않은 부분

아래는 각자의 테스트 씬에서만 동작하며 네트워크 턴 진행과 이어져 있지 않다.

| 위치 | 내용 |
|---|---|
| `_Member/KHG` | 칸과 이벤트. `BoardManager.TryLand` → `BoardEventManager`, 데이터는 `05.SO`의 ScriptableObject |
| `_Member/tyu` | `Player`, 지갑, 직업, 스탯. 대부분 뼈대만 있음 |
| `_Member/WSH` | 로컬 `GameManager`. 턴 전환과 Cinemachine 카메라 |
| `_Member/Latte_Lover` | 보드 섬, 건물, 도로, 이펙트 등 아트와 툴 |
| `_Base/BoardPlayer` | 말 모델과 점프 연출(`BoardPlayerMotion.JumpTo`) |
| `_Base/LobbyPreview` | 새 로비 화면 `NightStopLobby`. 실제 이름은 `LobbyPreview.SetPlayers`로 넣도록 준비됨 |

`GameScene`의 보드와 말은 `TurnBoardVisualizer`가 만드는 기본 도형이다. 칸 종류도 `TileEffectType`(턴 진행)과 `BoardTileType`(KHG) 두 가지가 따로 있다.

`Assets/MultiplayerLobbyTest/`는 이전 로비 실험이다. 새 코드에서 참조하지 않는다.

## 주의할 점

- **씬 재생성 메뉴**: `Tools > BoardGame Lobby`의 1클릭 생성은 `MainMenu`, `Lobby`, `GameScene`을, `Tools > HaemulBibim`의 Turn Flow 빌드는 `TurnFlowScene`을 다시 만든다. 손으로 고친 내용이 사라질 수 있으니 요청 없이 실행하지 않는다.
- **Domain Reload가 꺼져 있다**: Play를 다시 눌러도 static 값이 남는다. static 상태는 `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]`에서 초기화한다.
- **한글과 FixedString**: 한글은 글자당 UTF-8 3바이트다. `FixedString32Bytes`에는 29바이트(한글 9자)까지만 들어가는데 닉네임은 12자까지 허용한다. `TruncateUtf8Safe`도 이름과 달리 바이트가 아니라 글자 수로 자른다.
- **미완성 플레이어 코드**: `Player`의 지갑, 직업, 스탯은 초기화되지 않고, `Wallet`의 증감 메서드는 비어 있으며, `JobHolder.SetMyJob`은 예외를 던진다. `IStatOwner.DecreaseStat`은 `Mathf.Min(0, …)`이라 결과가 항상 0 이하가 된다.
- **샘플 컨트롤러**: `RelaySessionManager`는 `GameScene` 로드 후 예전 `BoardGameSampleController`도 함께 스폰한다. 실제 턴 진행은 `TurnNetworkManager`가 맡는다.
- **Blender 원본**: `Source~` 폴더의 `.blend`는 Unity가 임포트하지 않는다. 게임에는 내보낸 FBX가 쓰인다.

## 협업

- 팀원별 브랜치(`LHS`, `KHG`, `TYU`, `WSH`, `IYW`)에서 작업하고 `main`으로 합친다.
- 개인 작업은 `Assets/_Member/<이름>/`, 공용 에셋은 `Assets/_Base/`에 둔다. 다른 팀원의 폴더는 요청받았을 때만 고친다.
- 에셋을 추가, 이동, 삭제할 때는 `.meta` 파일도 함께 다룬다.
- 씬은 병합 충돌이 나기 쉽다. 필요한 오브젝트만 바꾸고, 에디터에 저장하지 않은 변경이 있는지 먼저 확인한다.

## 더 읽을 문서

`MULTIPLAYER_STATUS.md`에 네트워크 설계가 자세히 있다. 단, 턴 진행 패키지가 들어오기 전에 쓰여 `GameScene`과 빌드 씬 설명은 이 문서와 코드가 최신이다. `Assets/BoardGameRelayLobby/README.md`의 "1명이라도 이탈하면 전원 복귀"도 로비에서는 더 이상 맞지 않는다. 턴 진행은 `Assets/BoardGameTurnFlow/README_TURN_FLOW.md`를 본다.
