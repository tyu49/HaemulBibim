# 폐병원 탈출

보드의 병원 칸에서 열리는 1인칭 호러 이벤트. 도착한 사람이 들어가기를 고르면 모두 `Hospital.unity`로 들어가고, **그중 무작위 한 명이 괴물**이 된다. 나머지는 퓨즈를 모아 전기를 켜고 두 출구 중 하나로 나간다.

## 규칙

| | 탈출하는 쪽 | 괴물 |
|---|---|---|
| 조작 | WASD, Shift 달리기, E 숨기, F 손전등 | WASD, 좌클릭 덮치기, E 사물함 뒤지기 |
| 빠르기 | 걷기 2.6, 달리기 4.7(4.5초) | 3.5(1대1이면 3.0), 덮치기 7.6, 문에서 느려짐 |
| 특징 | 목숨 2개(1대1이면 3개). 잃으면 뿌리치고 달아난다 | 달리는 소리와 퓨즈를 줍는 소리를 벽 너머로 본다 |
| 보상 | 탈출 +20만, 건강 +2 / 실패 -10만 | 모두 막으면 +20만, 일부 +10만, 0명 -10만 |

- 퓨즈는 탈출하는 사람 수 + 1개(2~4개), 제한 시간은 100초다.
- 처음 6초(1대1이면 9초)는 괴물이 움직이지 못한다. 잃는 돈은 가진 만큼까지다.
- 퓨즈를 모두 찾아 전기가 돌아오면 괴물은 전구가 과열되어 1.5초(1대1이면 6초) 동안 굳는다.
- 보상과 시간은 보드 씬의 `BoardHospital`에서, 빠르기와 목숨은 `HospitalRules.cs` 위쪽에서 바꾼다.

## 구조

- `HospitalPlan.txt`: 평면도와 물건 배치. 모델, 씬, 규칙이 모두 이 파일을 읽는다.
- `HospitalRules`: 순수 규칙. 온라인에서는 방장만 돌린다. `HospitalBot`은 혼자 테스트할 때 빈자리를 채운다.
- `BoardHospital`: 보드와 씬을 잇고 RPC와 보상을 맡는다. 클라이언트는 위치와 누른 단추만 보낸다.
- `HospitalGame`, `HospitalMonster`, `HospitalPatient`, `HospitalHud`: 화면과 소리.

`Hospital.unity`를 열고 Play를 누르거나 `Tools > HaemulBibim > 미니게임 테스트 > 폐병원 탈출`을 고르면 봇과 혼자 해 볼 수 있다. `HospitalGame`의 `Test Players`, `Test Monster`로 인원과 역할을 바꾼다.

## 다시 만들기

모델과 텍스처는 `Source~/build_hospital.py`, 소리와 아이콘은 `Source~/build_audio.py`를 Blender로 실행해 만든다. 씬은 `HospitalBuilder.ImportAssets`, `BuildScene`으로 만드는데, 손으로 고친 내용이 사라지므로 메뉴에 두지 않았다.
