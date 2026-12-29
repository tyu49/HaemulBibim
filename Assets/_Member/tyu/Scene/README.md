# 최종 결산 사이버 돔 콘서트 씬 (`FinalResultCyber.unity`) 서버 연동 규칙

이 문서는 `Assets/_Member/tyu/Scene/FinalResultCyber.unity`를 **Additive 씬**으로 로드해 멀티플레이 서버(NGO)와 연동할 때 반드시 지켜야 하는 배치·권한·동기화 규칙을 정리합니다.

---

## 1. Additive 씬 로드 및 원거리 격리 규칙

- **단일 루트 구조**: 무대, 스탠드, 관중(`CyberDomeCrowdRenderer`), 조명, 파이로테크닉스, 포메이션 슬롯이 모두 `CyberDomeArena` 루트 아래에 배치되어 있습니다.
  - 기존 보드맵과 겹치지 않게 원거리 오프셋(예: `(0, 0, 500)`)으로 옮길 때는 **`CyberDomeArena` 루트 트랜스폼만 이동**하면 관중 프러스텀 컬링(`localToWorldMatrix` 자동 동기화)과 무대 스포트라이트까지 함께 이동합니다.
- **카메라 & AudioListener 충돌 방지**:
  - `FinalResultCyber.unity` 안에는 `Main Camera`와 `AudioListener`가 포함되어 있습니다. Additive 로드 시 기존 보드맵의 `Main Camera` 및 `AudioListener`를 비활성화한 뒤 결산 씬 카메라를 활성화하세요.
- **빌드 세팅 등록**:
  - 런타임 `SceneManager.LoadSceneAsync("FinalResultCyber", LoadSceneMode.Additive)` 또는 `NetworkManager.SceneManager`로 로드하기 전에 `ProjectSettings/EditorBuildSettings.asset`에 `Assets/_Member/tyu/Scene/FinalResultCyber.unity`가 활성화(`enabled: 1`)되어 있어야 합니다.

---

## 2. 승리자 / 패배자 배치 및 슬롯 매핑 규칙 (`CyberConcertStageLayout`)

`StageFormationSlots` 오브젝트의 `CyberConcertStageLayout` 컴포넌트가 참가 인원수(`2 ~ 4명`)에 맞춰 무대 포메이션을 자동 정렬합니다.

1. **인원수 적용**:
   ```csharp
   stageLayout.ApplyFormation(totalPlayerCount); // 2 ~ 4명
   ```
2. **위치 규칙**:
   - **승리자(1등)**: 스테이지 안쪽 **맨 위 2단 상단 중앙**(`Slot_Winner`, 로컬 `(0, 2.34, 11.7)`)에 단독 배치됩니다.
   - **패배자(2~4등, `N - 1`명)**: 스테이지 **아래 1단 메인 스테이지**(`y = 1.54, z = 8.3`)에 인원수에 맞춰 일정 간격(`loserSpacing = 2.6m`)으로 **가운데 정렬**됩니다.
     - **2명 (패배자 1명)**: `x = 0`
     - **3명 (패배자 2명)**: `x = -1.3, +1.3`
     - **4명 (패배자 3명)**: `x = -2.6, 0, +2.6`
3. **순위별 슬롯 매핑 순서 (중요)**:
   - `CyberConcertCutsceneController`는 `loserSlots` 배열의 **뒤쪽 인덱스 → 앞쪽 인덱스(꼴등 → ... → 2등)** 순서로 스포트라이트를 켜며 공개합니다.
   - 따라서 서버에서 순위별 캐릭터 외형(`PlayerLookView.Apply`)을 적용할 때 아래 매핑을 반드시 지켜야 꼴등부터 순서대로 공개됩니다.
     - `Slot_Winner` ← **1등 (승리자)**
     - `Slot_Loser_1` ← **2등**
     - `Slot_Loser_2` ← **3등** (3인 이상일 때 활성)
     - `Slot_Loser_3` ← **4등 / 꼴등** (4인일 때 활성)
4. **커스터마이징 타이밍**:
   - 컷씬이 시작되면 즉시 암전과 함께 모든 슬롯의 `Renderer`를 끄고, 스포트라이트 순서에 맞춰 켭니다.
   - 씬 로드 직후(컷씬 시작 전 또는 첫 프레임)에 각 슬롯의 `BoardPlayer`에 `PlayerLook`을 적용하면 흰색 기본 모델 노출 없이 커스터마이징된 외형으로 등장합니다.

---

## 3. 춤 애니메이션 & 1등 전용 선택 UI 규칙 (`CyberConcertCutsceneController`)

1. **패배자 공통 루프 춤**:
   - 꼴등부터 2등까지는 아래 1단에서 **모두 동일한 반복 춤**(`loserCommonDance`, 기본 `SixSeven`)을 춥니다.
   - 사용하는 모든 춤 상태는 `Assets/_Base/BoardPlayer/BoardPlayer.controller`의 상태를 그대로 사용합니다.
2. **1등 본인 화면 전용 춤 선택 UI (`CyberConcertEmoteSelectorUI`)**:
   - **컷씬 시작 전**에 서버가 판정한 1등의 `ClientId`를 아래 메서드로 전달해야 합니다.
     ```csharp
     cutsceneController.ConfigureWinnerAuthority(winnerClientId);
     ```
   - `NetworkManager.LocalClientId == winnerClientId`인 **1등 본인 화면에서만** 우측 중앙 `EmotePanel` 스타일의 춤 선택 UI가 열리며, 마우스 클릭으로 춤을 선택합니다. 패배자 화면에는 표시되지 않습니다.
3. **1등 춤 네트워크 동기화 훅**:
   - 1등 클라이언트에서 춤을 선택하면 `LocalWinnerDancePicked` 이벤트가 발생합니다.
   - 서버 브릿지(`NetworkBehaviour`)에서 아래 흐름으로 연결하세요:
     1. 1등 로컬: `cutsceneController.LocalWinnerDancePicked += (index, stateName) => RequestWinnerDanceServerRpc(index, stateName);`
     2. 서버: 권한 검증(요청자가 실제 1등인지 확인) 후 `BroadcastWinnerDanceClientRpc(index, stateName)` 전송
     3. 모든 클라이언트: `cutsceneController.ApplySyncedWinnerDance(stateName, index);` 호출 → 전원 화면에서 1등 캐릭터의 춤이 실시간으로 동기화됩니다.

---

## 4. 우측 하단 `나가기` / `다시하기` 버튼 연동 규칙 (`CyberConcertActionMenuUI`)

1등 발표 및 돔 전체 점등이 완료되면 **모든 플레이어 화면(1등 + 패배자 전원)**의 오른쪽 아래에 버튼이 표시됩니다.
- 위쪽 버튼: **`나가기`** (빨간색 바탕, 흰색 둥근 테두리, 검은 테두리 흰 글씨)
- 아래쪽 버튼: **`다시하기`** (연두색 바탕, 흰색 둥근 테두리, 검은 테두리 흰 글씨 + 왼쪽 아래 연두색 `찬성 인원수 / 인원수`)

1. **`나가기` 동작 (이미 구현됨)**:
   - 클릭 시 `RelaySessionManager.Instance.LeaveRoomLocally("결산 화면에서 나갔습니다.")`를 호출합니다.
   - 호스트/클라이언트 누구든 누르면 `RelaySessionManager`가 연결을 끊고 **전원을 `MainMenu` 씬으로 복귀**시킵니다. (오프라인 단독 테스트 시에는 `NetworkManager.Shutdown()` 후 `MainMenu` 로드)
2. **`다시하기` 투표 동기화 훅**:
   - 로컬 플레이어가 `다시하기`를 누를 때마다 `LocalRematchVoteToggled(bool agreed)` 이벤트가 발행됩니다.
   - 서버 브릿지에서 아래 흐름으로 연결하세요:
     1. 각 클라이언트: `cutsceneController.LocalRematchVoteToggled += agreed => SubmitRematchVoteServerRpc(agreed);`
     2. 서버: `HashSet<ulong>`으로 찬성한 `ClientId`를 집계한 뒤 `BroadcastRematchVoteClientRpc(agreedCount, totalCount)` 전송
     3. 모든 클라이언트: `cutsceneController.SetRematchVoteState(agreedCount, totalCount);` 호출 → 버튼 왼쪽 아래 `찬성 인원수 / 인원수` 갱신
     4. 전원 찬성(`agreedCount >= totalCount`): `AllPlayersAgreedRematch` 이벤트가 발생하므로 서버에서 로비 복귀 또는 새 게임 시작 씬 전환을 실행합니다.

---

## 5. 조작 방식

- **마우스 전용 조작**: 키보드 입력(단축키)은 모두 비활성화되어 있으며, 1등의 춤 선택과 우측 하단 `나가기` / `다시하기` 버튼 모두 마우스 클릭으로만 조작합니다.
