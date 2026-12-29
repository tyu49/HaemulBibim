# KHG 허들 달리기

`KHG_HurdleRun.unity`를 열고 Play. 트랙·카메라·UI는 플레이 시작 시 생성됩니다.

- Space 또는 시작 버튼: 달리기 도입 연출과 3초 카운트다운 후 시작.
- Space: 점프. 아래 타이밍 바의 주황 표시가 초록 중앙에 오면 입력.
- PERFECT ±75ms / GOOD ±180ms / MISS. 너무 이른 입력은 점수 -20.
- 12개 허들, 100BPM, 총 약 30초. 물리 충돌 대신 시간으로 판정합니다.
- Esc: 일시정지/재개. 창 포커스를 잃으면 자동 일시정지.
- R 또는 다시 달리기 버튼: 재시작.

`Latte_Lover/BombTag/BoardPlayer_Tag.fbx`와 달리기 클립만 별도 Resources로 복사했습니다. 원본 폴더, 보드, 이동 코드는 수정하지 않습니다. 배경 음악은 포함하지 않습니다.

`KHGHurdleRun.Finished(int score, double accuracy)` 이벤트로 나중에 게임 흐름과 연결할 수 있습니다. 현재는 단독 로컬 테스트용이며 근력 증감·보드 복귀·네트워크 대전은 연결하지 않았습니다.
