# HaemulBibim Turn Flow 패키지 (`Assets/BoardGameTurnFlow/`)

Unity `6000.7.1f1` (Unity 6.7.1 LTS) / NGO `3.3.1` / URP `17.7.0` / Input System `6.7.0` 기준의
**서버 권한(Server-Authoritative) 3계층 턴 진행 테스트 패키지**입니다.

## 빠른 시작 (1분 세팅)
1. 이 `.unitypackage`를 프로젝트(`C:\Github\HaemulBibim`)에 Import 합니다.
2. 상단 메뉴 **`Tools > HaemulBibim > Turn Flow Setup Window`**를 엽니다.
3. **`1. TurnFlowScene 및 프리팹 빌드 (권장)`** 버튼을 클릭합니다.
   - `TurnNetworkManager.prefab` 생성 및 `DefaultNetworkPrefabs.asset` / `BoardGameNetworkPrefabs.asset` 자동 등록
   - `Assets/BoardGameTurnFlow/Scenes/TurnFlowScene.unity` 생성 및 Build Settings 자동 등록
4. 테스트 방법 선택:
   - **단독 빠른 테스트 (로비·Relay 불필요)**: `TurnFlowScene.unity`를 열고 Play(또는 MPPM 2~4창) → `로컬 Host 시작` / `로컬 Client 접속` → `현재 인원으로 게임 시작`
   - **기존 MainMenu → Lobby → GameScene 연동**: Setup Window의 **`3. 기존 GameScene.unity에 턴 진행 씬 적용`** 클릭 (기존 `GameScene.unity`는 `.bak`으로 자동 백업됩니다)

## 3계층 구조 (`MULTIPLAYER_STATUS.md` 설계 준수)
1. **Layer 1 — 순수 규칙 엔진 (`Scripts/Core/`)**: `TurnRulesEngine`, `TurnGameTypes`
   - Unity/NGO 비의존 순수 C# 로직 (16칸 보드 효과, 주사위·완주 보너스, 라운드·승패 판정)
2. **Layer 2 — 네트워크 매니저 (`Scripts/Network/`)**: `TurnNetworkManager`, `TurnPlayerNetState`, `StandaloneNetworkFallback`
   - `[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]` 기반 Host=Client 공통 경로
   - `TurnPhase` 서버 FSM + `ServerTime` 기준 자동 타임아웃 + 애니메이션 완료 보고 Barrier
   - 기존 `LobbyNetworkState` 닉네임 자동 인식 (안전 리플렉션)
   - 라운드 종료 시 `OnRoundCompletedServer` 훅 제공 (추후 Additive Scene 미니게임 연동용)
3. **Layer 3 — UI 및 연출 (`Scripts/Presentation/`)**: `TurnBoardVisualizer`, `TurnSceneUIController`, `TurnKoreanFontHelper`
   - URP Lit 호환 16칸 3D 보드 및 말 점프 이동 연출, 한글 OS 폰트 자동 적용 HUD
