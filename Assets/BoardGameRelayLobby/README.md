# Unity Relay 멀티플레이 보드게임 로비 패키지 (Unity 6.7.1 LTS)

문서에 확정된 사양에 따라 제작된 **Host-Client(Listen Server) + Unity Relay 6자리 Join Code + 로비 UI + 이탈 시 전원 메인 메뉴 복귀** 스타터 패키지입니다.

## 1. 사전 필수 패키지 설치 (Unity 6.7.1 LTS)
Package Manager (`Window > Package Manager > Unity Registry`)에서 아래 패키지를 설치하세요.
1. `com.unity.netcode.gameobjects` (Netcode for GameObjects 3.x — Unity Transport 자동 포함)
2. `com.unity.services.multiplayer` (Multiplayer Services — UGS Core, Authentication, Relay 포함)
3. *(로컬 테스트 추천)* `com.unity.multiplayer.playmode` (Multiplayer Play Mode / MPPM)

## 2. Unity Cloud 서비스 연결
1. `Edit > Project Settings > Services`에서 Unity Cloud 프로젝트를 연결합니다.
2. Unity Dashboard에서 **Authentication** 과 **Relay** 를 활성화합니다. (Lobby 서비스 미사용)

## 3. 1클릭 씬 · UI · 프리팹 · Build Settings 자동 구성
패키지를 임포트하면 초기 세팅 창이 자동으로 열립니다. (또는 상단 메뉴 `Tools > BoardGame Lobby > Setup Window (초기 세팅)`)
- **[1클릭 씬 · UI · NetworkManager · Build Settings 자동 구성]** 버튼을 누르면 현재 Unity 6.7.1 프로젝트의 패키지 GUID에 맞춰 다음 항목이 완벽히 생성/연결됩니다.
  - `MainMenu.unity`: UGS 익명 로그인, 닉네임, 인원 선택(2~4인), 방 만들기(Host), 6자리 코드 입력(Client), 이탈 사유 알림 모달, `NetworkManager + UnityTransport(Relay)`
  - `Lobby.unity`: 6자리 코드 표시 및 복사, 참가자 4슬롯 실시간 동기화, 준비 완료/취소(Host=Client 공통 ServerRpc), 방장 전용 게임 시작 및 1인 테스트 토글, 방 나가기
  - `GameScene.unity`: 서버 권한 턴/주사위 테스트(ServerRpc 검증 + 서버 난수 생성) 및 게임 중단 테스트
  - `Prefabs/`: `BoardGamePlayer.prefab`, `LobbyNetworkState.prefab`, `BoardGameSampleController.prefab`, `BoardGameNetworkPrefabs.asset`
  - `EditorBuildSettings`: `MainMenu -> Lobby -> GameScene` 자동 등록

## 4. 구현된 핵심 정책 체크리스트
- **호스트 = 클라이언트 공통 로직**: 닉네임 등록(`RegisterPlayerNicknameRpc`), 준비 토글(`ToggleReadyRpc`), 주사위 굴림(`RequestRollDiceRpc`) 모두 NGO 3.x `[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]`을 동일하게 사용합니다.
- **방장/참가자 이탈 시 전원 메인 메뉴 복귀**: 1명이라도 이탈하면 서버가 종료 알림 RPC(`NotifySessionAbortedRpc`)를 전파한 뒤 `NetworkManager.Shutdown()` 후 일반 `SceneManager.LoadScene("MainMenu")`로 깨끗하게 복귀합니다.
- **MPPM 멀티 윈도우 테스트 지원**: 에디터 실행 시 프로세스별 고유 UGS 프로파일(`vp_<PID>`)을 자동 지정해 가상 플레이어 간 익명 계정 충돌을 방지합니다.
- **WebGL 지원**: WebGL 빌드 시 자동으로 `UnityTransport.UseWebSockets = true` 및 `"wss"` 연결을 사용합니다.
