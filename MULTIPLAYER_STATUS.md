# HaemulBibim 멀티플레이 환경 및 설계 정리

> 최종 점검 기준: 2026-12-28 (Unity `6000.7.1f1` / `C:\Github\HaemulBibim`)

---

## 1. 프로젝트 기본 환경 및 패키지

### 프로젝트 설정
- **Unity 버전**: `6000.7.1f1` (Unity 6.7.1 LTS)
- **렌더 파이프라인**: URP `17.7.0`
- **입력 시스템**: Input System `6.7.0`
- **빌드 씬 순서** (`ProjectSettings/EditorBuildSettings.asset`):
  1. `Assets/BoardGameRelayLobby/Scenes/MainMenu.unity` (활성화)
  2. `Assets/BoardGameRelayLobby/Scenes/Lobby.unity` (활성화)
  3. `Assets/BoardGameRelayLobby/Scenes/GameScene.unity` (활성화)

### 멀티플레이 관련 설치 패키지
| 구분 | 패키지 ID | 버전 | 역할 |
| --- | --- | --- | --- |
| 직접 의존성 | `com.unity.netcode.gameobjects` | `3.3.1` | NGO 3.x (동기화, RPC, NetworkList 등) |
| 직접 의존성 | `com.unity.services.multiplayer` | `2.5.1` | UGS 통합 멀티플레이 서비스 |
| 직접 의존성 | `com.unity.multiplayer.playmode` | `3.0.0` | 에디터 내 가상 플레이어(MPPM) 다중 테스트 |
| 간접 의존성 | `com.unity.transport` | `6.7.0` | Relay / UDP / WebSockets 전송 계층 |
| 간접 의존성 | `com.unity.netcode` | `7.2.0` | Unified Netcode 기반 패키지 |
| 간접 의존성 | `com.unity.services.core` | `1.19.1` | UGS 초기화 코어 |
| 간접 의존성 | `com.unity.services.authentication` | `3.9.1` | 익명 로그인 인증 |
| 간접 의존성 | `com.unity.services.qos` | `1.5.1` | Relay QoS 측정 |
| 간접 의존성 | `com.unity.services.wire` | `1.7.1` | 실시간 서비스 메시징 |
| 간접 의존성 | `com.unity.services.deployment` | `1.8.1` | 서비스 배포 도구 |

---

## 2. 멀티플레이 방식 (아키텍처)

### 핵심 구조: Host-Client (Listen Server) + Unity Relay
- **Dedicated Server 미사용**: 방을 만든 방장(Host) 단말이 **Server(심판) + Client(참가자)** 역할을 단일 프로세스에서 동시에 수행합니다.
- **Unity Relay 역할**: NAT/방화벽을 우회하고 방장의 공인 IP 노출을 막는 패킷 중계 통로 역할만 수행합니다. (6자리 Join Code 기반 연결)
- **Lobby 서비스 미사용**: 현재 구조는 별도 방 목록 API 없이 6자리 Join Code 직접 입력 방식으로 동작합니다.

### 역할 분담 원칙 (Host = Client 공통 로직)
- 호스트 본인도 참가자와 **동일한 `ServerRpc` 경로**로 입력을 요청합니다.
- NGO 3.x 통합 RPC 어트리뷰트 사용: `[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]`
  - 닉네임 등록: `RegisterPlayerNicknameRpc`
  - 준비 토글: `ToggleReadyRpc`
  - 주사위 굴림 샘플: `RequestRollDiceRpc`
- **클라이언트 → 서버**: 결과가 아니라 의도(Intent)만 전송합니다.
- **서버 전용 로직 (`if (IsServer)`)**: 턴 관리, 주사위/덱 셔플 등 난수 연산, 요청 유효성 검증(`RpcParams.Receive.SenderClientId`), 승패 판정을 담당합니다.
- **서버 → 클라이언트 동기화**:
  - 지속 상태: `NetworkVariable`, `NetworkList`
  - 일회성 연출: `ClientRpc`
  - 비공개 정보(개인 손패 등): 특정 `clientId` 대상 타겟 RPC

### 연결 라이프사이클
1. **초기화 및 익명 로그인 (공통)**:
   - `UnityServices.InitializeAsync()` → `AuthenticationService.Instance.SignInAnonymouslyAsync()`
   - 에디터 MPPM 테스트 시 프로세스별 고유 프로파일(`vp_<PID>`)을 자동 지정해 익명 계정 충돌을 방지합니다.
2. **방 생성 (Host)**:
   - 인원 선택(2~4명) → `RelayService.Instance.CreateAllocationAsync(maxPlayers - 1)` → 6자리 Join Code 발급
   - `UnityTransport.SetRelayServerData(...)` 바인딩 → `StartHost()` → `LobbyNetworkState` 스폰(`destroyWithScene: false`) → `Lobby` 씬 전환
3. **방 입장 (Client)**:
   - 6자리 Join Code 입력 → `RelayService.Instance.JoinAllocationAsync(joinCode)` → `UnityTransport.SetRelayServerData(...)` → `StartClient()`
   - 서버 `ConnectionApprovalCallback`에서 정원 초과 및 게임 시작 후 진입을 차단합니다.
4. **WebGL 대응**:
   - WebGL 빌드 시 자동으로 `UnityTransport.UseWebSockets = true`, 프로토콜 `"wss"`를 사용합니다. (일반 빌드는 `"dtls"`)

---

## 3. 이탈 처리 정책 (현재 적용된 동작)

| 상황 | 현재 동작 |
| --- | --- |
| **로비에서 참가자(Client) 이탈** | `_approvedClients` 및 `LobbyNetworkState.Players`에서 해당 플레이어만 제거. **세션과 Join Code는 유지**되며 빈 슬롯에 새 참가자 입장 가능 |
| **로비에서 방장(Host) 이탈** | Listen Server 특성상 서버가 내려가므로 세션 종료 및 남은 참가자 메인 메뉴 복귀 |
| **게임 시작 후(`GameScene`) 이탈** | `AbortSessionAsHost(...)`로 종료 알림 RPC(`NotifySessionAbortedRpc`) 전파 → `NetworkManager.Shutdown()` → 전원 `MainMenu` 복귀 |

---

## 4. 현재 씬 · 프리팹 · 코드 구성 상태

### 생성 및 검증 완료 (`Assets/BoardGameRelayLobby/`)
- **씬**:
  - `MainMenu.unity`: `NetworkManager` (`ClientServer`, `PlayerPrefab` 연결), `UnityTransport` (`Protocol = RelayUnityTransport`), `RelaySessionManager`, UGS 로그인/인원 선택(2~4인)/방 생성/Join Code 참가/이탈 알림 모달 UI
  - `Lobby.unity`: 6자리 코드 표시·복사, 4슬롯 실시간 동기화, 준비 완료/취소, 방장 전용 게임 시작 및 1인 테스트 토글, 방 나가기
  - `GameScene.unity`: 서버 권한 턴/주사위 테스트 템플릿
- **프리팹 및 목록** (`BoardGameNetworkPrefabs.asset` / `DefaultNetworkPrefabs.asset` 등록 완료, 오류 0):
  - `BoardGamePlayer.prefab`
  - `LobbyNetworkState.prefab`
  - `BoardGameSampleController.prefab`

### 이번 세션에서 수정한 파일
1. `Assets/BoardGameRelayLobby/Scripts/Network/LobbyNetworkState.cs`
   - 서버 전용 `RemovePlayerByClientId(ulong clientId)` 추가
2. `Assets/BoardGameRelayLobby/Scripts/Network/RelaySessionManager.cs`
   - `HandleClientDisconnected`에서 `!SessionNotice.GameStarted`일 때 세션을 종료하지 않고 이탈한 참가자만 제거하도록 수정
3. `Assets/BoardGameRelayLobby/Editor/BoardGamePackageSetupWindow.cs`
   - `BuildAllAssetsAndScenes(bool showCompletionDialog = true)` 오버로드 추가 (완료 팝업 비차단 실행 지원)
   - 로비 안내 문구 수정 후 `MainMenu`, `Lobby`, `GameScene` 재생성

### 컴파일 상태
- `compilationFailed: false` (**에러 0개**)

---

## 5. 게임 매니저 권장 구조

서버에서 진행하는 게임 매니저는 역할을 3계층으로 분리하는 것을 권장합니다.

1. **순수 규칙 엔진 (일반 C# 클래스)**
   - Unity/NGO에 의존하지 않는 턴 순서, 이동 규칙, 승패 판정 로직
   - 네트워크 없이도 로직 단위 테스트 가능
2. **네트워크 게임 매니저 (`NetworkBehaviour`)**
   - `NetworkVariable` / `NetworkList`로 핵심 상태 동기화
   - `[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]`로 모든 플레이어(호스트 포함)의 요청 수신
   - 서버에서 `SenderClientId` 권한 검증 → 규칙 엔진 호출 → 결과 전파 (`BoardGameSampleController.cs` 구조 참고)
3. **UI / 연출 (`MonoBehaviour`)**
   - 상태 변경을 구독해 화면/애니메이션/사운드만 갱신하고 입력은 `ServerRpc`로 전달

---

## 6. 미완료 항목 및 주의사항

1. **Unity Cloud / Dashboard 활성화 확인 (필수)**
   - `ProjectSettings/ProjectSettings.asset`에 `cloudProjectId`와 `organizationId`(`tyu_k149`)는 들어 있으나 `cloudEnabled: 0` 상태입니다.
   - `Edit > Project Settings > Services` 연결 및 Unity Dashboard에서 **`Authentication`**, **`Relay`** 활성화가 되어야 실제 Join Code 발급/입장이 동작합니다.
2. **남은 컴파일 경고**
   - `Assets/BoardGameRelayLobby/` 내 정적 멤버를 가진 클래스들에서 Unity 6.7 정적 정리 분석기 경고(`UAL0010`, `UAL0013`)가 발생합니다. (동작에는 영향 없으나 추후 정리 가능)
   - 기존 `Assets/MultiplayerLobbyTest/` 폴더가 아직 남아 있으며, `NGOLobbyBackend.cs(46)`에 `CS0108` 경고가 있습니다.
3. **본 게임 코드 미연동**
   - `Assets/_Member/tyu/Scripts/Player/` 및 `Assets/KHG/01.Script/Tile/` 등 실제 게임 스크립트와 네트워크 계층은 아직 연결되지 않았습니다.
4. **추후 확정 필요 항목**
   - 턴 진행 방식: 순차 1인 턴 vs 동시 선택 후 공개
   - 접속 UI 확장 여부: Join Code 직접 입력 유지 vs `Session`/Lobby 방 목록 브라우징 추가
   - 빌드 타겟에 WebGL 포함 여부
