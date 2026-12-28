# HaemulBibim 프로젝트 진행사항 정리

> 기준일: 2026-12-28 | Unity `6000.7.1f1` | 경로: `C:\Github\HaemulBibim`

---

## 1. 현재 전체 흐름

```
MainMenu.unity  ──(Relay 6자리 코드 / 최대 4인)──▶  tyu/Scene/Lobby.unity  ──(방장 게임 시작)──▶  GameScene.unity (TurnFlow 16칸 턴 진행)
```

### Build Settings (`ProjectSettings/EditorBuildSettings.asset`)
| 순서 | 씬 경로 | 활성화 | 비고 |
| --- | --- | --- | --- |
| 0 | `Assets/BoardGameRelayLobby/Scenes/MainMenu.unity` | ON | UGS 익명 로그인, 닉네임, 방 만들기(최대 4인 고정), 코드 참가 |
| 1 | `Assets/_Member/tyu/Scene/Lobby.unity` | ON | Night Stop 3D 로비 씬 (실사용 로비) |
| 2 | `Assets/BoardGameRelayLobby/Scenes/Lobby.unity` | OFF | 기존 패키지 로비 씬 (충돌 방지용 비활성화) |
| 3 | `Assets/BoardGameRelayLobby/Scenes/GameScene.unity` | ON | TurnFlow 턴 진행 씬 적용됨 (기존 씬은 `GameScene.unity.bak` 백업) |
| 4 | `Assets/BoardGameTurnFlow/Scenes/TurnFlowScene.unity` | ON | 단독 로컬 테스트용 턴 진행 씬 |

---

## 2. 핵심 환경 및 패키지 상태

- **Unity**: `6000.7.1f1` (URP `17.7.0`, Input System `6.7.0`)
- **직접 설치된 멀티플레이 패키지**:
  - `com.unity.netcode.gameobjects`: `3.3.1`
  - `com.unity.services.multiplayer`: `2.5.1`
  - `com.unity.multiplayer.playmode`: `3.0.0` (MPPM)
- **네트워크 프리팹 등록** (`BoardGameNetworkPrefabs.asset`, `DefaultNetworkPrefabs.asset` / 총 4개, 오류 0):
  1. `BoardGamePlayer.prefab`
  2. `LobbyNetworkState.prefab`
  3. `BoardGameSampleController.prefab`
  4. `TurnNetworkManager.prefab`

---

## 3. 완료된 작업 내역

### A. Relay 로비 및 세션 기반 구축 (`Assets/BoardGameRelayLobby/`)
- `BoardGameRelayLobby_Unity6` 임포트 및 `MainMenu` / `Lobby` / `GameScene` · 프리팹 · `NetworkManager` (`UnityTransport` = `RelayUnityTransport`) 구성 완료
- `BoardGamePackageSetupWindow.cs`에 `BuildAllAssetsAndScenes(bool showCompletionDialog = true)` 오버로드 추가
- **로비 이탈 정책 수정**:
  - `LobbyNetworkState.cs`: 서버 전용 `RemovePlayerByClientId(ulong clientId)` 추가
  - `RelaySessionManager.cs`: 로비 상태(`!SessionNotice.GameStarted`)에서 참가자(Client) 이탈 시 세션을 유지하고 해당 플레이어만 목록에서 제거 (게임 시작 후 이탈 및 방장 이탈 시에는 세션 종료)
- **방 생성 인원 고정 (최대 4명)**:
  - `MainMenuUIController.cs`: 2~4인 사전 선택 제거, `DefaultMaxPlayers = 4` 고정 (2명 이상 준비 완료 시 시작)
  - `MainMenu.unity`: `Max2Btn`, `Max3Btn`, `Max4Btn` 비활성화 및 안내 문구 갱신

### B. 턴 진행 시스템 적용 및 버그 수정 (`Assets/BoardGameTurnFlow/`)
- `HaemulBibim_TurnFlow_Unity6` 복사 및 원본 컴파일 오류 수정 (`TurnFlowSetupWindow.cs`, `TurnSceneUIController.cs`, `TurnSceneAutoSetupTriggerEditor.cs`의 줄바꿈/이스케이프 오류)
- `TurnFlowScene.unity` 및 `TurnNetworkManager.prefab` 빌드 완료
- `TurnFlowSetupWindow.ApplyToExistingGameScene(bool showDialogs = true)` 추가 후 `GameScene.unity`를 턴 진행 씬으로 교체 (기존 씬 `GameScene.unity.bak` 백업)
- **참가자 이동 애니메이션 스킵 버그 수정**:
  - `TurnNetworkManager.cs`: `SyncPlayersFromRulesServer()`의 `Players.Clear()` + `Add()` 방식을 `ClientId` 기준 제자리 갱신으로 변경
  - `TurnBoardVisualizer.cs`: `Players.Count == 0` 시 기존 말 삭제 방지, `ClientRpc` 선도착 시 재조회/폴백 생성, 루프 내 `token == null` 가드 추가

### C. 커스텀 3D 로비 씬 연동 (`Assets/_Member/tyu/Scene/Lobby.unity`)
- `Build Settings`에서 `Assets/_Member/tyu/Scene/Lobby.unity` 활성화, 기존 로비 씬 비활성화
- `Lobby title`을 `방 코드 : ######` 형식으로 표시 (작은따옴표 없음) + `코드 복사` 버튼 추가
- 기존 하단 테스트 UI(`Preview controls`) 비활성화
- 하단 `Lobby Action Bar` 추가 및 연결:
  - 역할(`방장` / `참가자`), 인원(`X / 4`), 시작 조건 안내, `1인 테스트 허용 (방장)` 토글, `방 나가기`, `준비 완료/취소`, `게임 시작 (방장)`
- `Assets/_Base/LobbyPreview/LobbySceneNetworkBinder.cs` 신규 작성 (닉네임 실시간 반영, `[방장]` / ` ✓` 준비 표시)
- `Assets/_Base/LobbyPreview/LobbyPreview.cs` 수정:
  - 빈 슬롯(캐릭터·바닥 링·네임플레이트) 숨김 (`hideEmptySeats = true`)
  - 접속 인원에 맞춰 가운데 기준 대칭 확장 배치 (`slotSpacing = 1.45`, `centerOffset = (0, 0, -0.25)`)

---

## 4. 현재 미완료 · 확인 필요 사항

1. **커스텀 로비 통합 실접속 테스트**
   - `MainMenu` → `tyu/Scene/Lobby.unity` → `GameScene(TurnFlow)` 전체 흐름을 MPPM(2~4인)으로 실제 Play 테스트 및 UI 배치/폰트 크기 시각 점검 필요
2. **이전 콘솔 런타임 에러 재현 여부 확인**
   - `RelaySessionManager.CreateRelayRoomAsync`에서 `LobbyNetworkState` 스폰 시 `NetworkManagerOwner is not listening` 에러가 1회 기록된 이력이 있음 (재현 시 원인 분석 필요)
   - `StreetLampFlicker.cs` 종료 시 `MissingReferenceException` (1건)
3. **본 게임 로직 미연동**
   - `Assets/_Member/tyu/Scripts/Player/` 및 `Assets/KHG/01.Script/Tile/` 스크립트는 아직 멀티플레이/턴 계층과 연결되지 않음
   - `BoardGamePlayerController.cs`는 현재 `LocalInstance`만 저장하는 빈 기준점 (미니게임 등에서 직접 이동 조작이 필요할 경우 별도 입력/동기화 설계 필요)
4. **에디터/프로젝트 설정 정리**
   - `ProjectSettings.asset`의 `cloudEnabled`가 `0`으로 기록된 점 확인 (Dashboard `Authentication` / `Relay` 유지 여부)
   - MPPM 비포커스 창 끊김 방지를 위한 `Run In Background` 설정 확인
5. **남은 경고 및 구버전 폴더 정리(선택)**
   - `Assets/BoardGameRelayLobby/` 내 Unity 6.7 정적 정리 경고(`UAL0010`, `UAL0013`)
   - 미사용 `Assets/MultiplayerLobbyTest/` 폴더 (`NGOLobbyBackend.cs(46)` `CS0108` 경고 포함)

---

## 5. 관련 문서
- [MULTIPLAYER_STATUS.md](MULTIPLAYER_STATUS.md) — 초기 멀티플레이 아키텍처 및 패키지 상세 정리
