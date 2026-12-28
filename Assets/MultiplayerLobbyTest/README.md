# Unity 6.7 LTS (6000.7.1f1) Multiplayer Lobby Test Package

Unity 6.7 LTS (`6000.7.1f1`) 환경에 맞춰 최적화된 멀티플레이어 로비 UI 및 씬 테스트 패키지입니다.

## Unity 6.7.1 맞춤 반영 사항
- **Netcode for GameObjects 2.x (NGO 2.x) 최신 RPC API 적용**: 구형 `[ServerRpc]` 대신 통합 `[Rpc(SendTo.Server)]` + `RpcParams` 사용
- **Fast Enter Play Mode 완벽 대응**: Unity 6.7 기본 설정(Domain Reload 비활성화)에서 static 참조가 꼬이지 않도록 `SubsystemRegistration` 초기화 적용
- **New Input System 기본 지원**: `InputSystemUIInputModule` 자동 구성 및 `Keyboard.current` 입력 처리 (`Legacy Input` 폴백 포함)
- **URP 호환 색상 처리**: `MaterialPropertyBlock`으로 `_BaseColor`와 `_Color`를 동시에 적용하여 URP/Built-in 모두에서 플레이어 색상 정상 표시
- **NetworkTransform 자동 부착**: NGO 2.x 설치 시 `PlayerPrefab`에 `NetworkTransform`을 함께 부착해 위치 동기화 즉시 확인
- **Multiplayer Play Mode 지원**: Setup Wizard에서 `com.unity.multiplayer.playmode` 원클릭 설치 지원 (빌드 없이 에디터 내에서 2인 이상 동시 테스트 가능)

## 빠른 시작 방법
1. 유니티 6.7.1 프로젝트에서 `Assets > Import Package > Custom Package...` 메뉴로 `MultiplayerLobbyTest_Unity6.7.1.unitypackage`를 임포트합니다.
2. 상단 메뉴에서 **`Tools > Multiplayer Lobby Test > 1. Setup Wizard (Unity 6.7 LTS 설정 마법사)`**를 엽니다.
3. 실제 멀티플레이어 테스트를 위해 마법사에서 아래 패키지를 설치합니다:
   - **`Netcode for GameObjects (NGO 2.x) 자동 설치`**
   - *(권장)* **`Multiplayer Play Mode 자동 설치`** (빌드 없이 에디터에서 바로 2인 테스트)
4. **`로비 UI 씬 + 게임 씬 + 프리팹 일괄 생성`** 버튼을 클릭합니다.
5. `Window > Multiplayer > Multiplayer Play Mode`에서 **Player 2**를 활성화한 뒤 **Play**를 눌러 Host/Client 로비 접속과 `GameScene` 전환을 테스트합니다.
