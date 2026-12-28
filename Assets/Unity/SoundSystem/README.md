# Sound System 사용 가이드

Unity 6000.7.0f1 기준입니다. 코드에서 사용할 때는 `using SoundSystem;`을 추가합니다.

## 1. 코드 없이 첫 소리 재생하기

1. wav, ogg, mp3 등의 오디오 파일을 프로젝트에 가져옵니다.
2. Project 창에서 우클릭하고 **Create → Sound System → Sound Data**를 선택합니다.
3. 생성한 에셋의 **Clips**에 오디오 파일을 넣습니다. 예를 들어 Size를 1로 설정하고 첫 슬롯에 드래그합니다. **Original**로 원본을, **Sound Data**로 현재 설정을 적용한 소리를 확인합니다.
4. 씬의 게임 오브젝트에 **Audio Emitter**를 추가합니다. **Reference Type → Sound Data**를 선택하고 **Sound**에 방금 만든 에셋을 연결합니다.
5. **+ Add Module → Lifecycle**에서 **When → Start**, **Action → Play**로 설정합니다.
6. 씬에 활성화된 Audio Listener가 하나 있는지 확인한 뒤 플레이합니다. 플레이 모드에서는 Emitter의 Play, Pause, Resume, Stop 버튼으로 직접 확인할 수 있습니다.

직접 참조에는 ID나 데이터베이스 등록이 필요 없습니다. Audio Manager는 첫 호출 때 자동 생성됩니다. 다른 Config를 사용하려면 씬의 루트 오브젝트에 직접 Audio Manager를 추가하고 Config를 연결하세요.

### 파형과 재생 위치

- 클립이 여러 개라면 파형 위 목록에서 비교할 클립을 선택합니다. 두 모드 모두 선택한 클립을 사용합니다.
- 파형이나 아래 진행 막대를 클릭하거나 드래그합니다. 재생 중에는 놓은 위치부터 이어지고, 정지 상태에서는 다음 재생의 시작점을 지정합니다.
- **Original**은 원본, **Sound Data**는 볼륨, 피치, 랜덤 배율, 반복, 지연, 페이드가 적용된 버전입니다. 서로 전환하면 동일한 클립 위치를 유지합니다. 표시 시간은 피치에 따라 달라집니다.
- 설정을 바꾼 뒤 같은 재생 버튼을 다시 누르면 처음부터 새 설정으로 재생합니다. 랜덤 배율은 매번 다시 선택합니다. 지연은 시작 지점에서 새로 재생할 때 적용합니다.
- **Pause / Resume**으로 일시정지와 재개를 전환합니다. **Stop**은 설정 적용본의 Fade Out을 따르며 한 번 더 누르면 즉시 정지합니다.
- 파형은 원본을 기준으로 표시합니다. 믹서, 공간 음향, 재생 제한과 Emitter 개별 설정은 플레이 모드에서 확인하세요. 압축 및 스트리밍 파일은 WAV, MP3, OGG, AIFF 원본을 임시로 디코딩하므로 임포트 후의 채널 구성이나 길이와 다를 수 있습니다.

## 2. 무엇을 어디서 설정하나요?

| 대상 | 설정할 내용 |
|---|---|
| Sound Data | 클립, 음량, 반복, 랜덤화, 공간 음향 등 에셋을 공유하는 모든 호출에 적용할 값 |
| Audio Emitter | 재생 시점, 추적 대상, 특정 오브젝트에만 적용할 값 |
| Sound Database | 문자열 ID와 Sound Data의 연결 |
| Audio Config | 풀 크기, 믹서, 볼륨 저장 설정 |
| Audio Bank | 캐릭터나 오브젝트별 애니메이션 이벤트 키 |

Sound Data와 Audio Emitter에서 **+ Add Module**을 누르면 각 대상에 맞는 모듈 목록이 열립니다. 체크박스로 사용 여부를 바꾸고 Reset으로 초기화하거나 X로 제거합니다. 설정 변경은 다음 재생부터 확인하세요.

## 3. Sound Data 설정

**Order**는 여러 클립의 선택 방식입니다. Random은 무작위로, Sequential은 등록 순서대로 재생합니다. Random에서 Avoid Repeat를 켜면 같은 슬롯이 연속으로 선택되는 것을 줄입니다. **Output**은 선택 사항이며 AudioMixerGroup을 연결할 수 있습니다. **Priority**는 숫자가 작을수록 우선순위가 높습니다. **Loop**는 한 번 선택한 클립을 반복합니다.

| 모듈 | 설정 예시 | 동작 |
|---|---|---|
| Randomization | Pitch 0.95~1.05, Volume 0.8~1 | 재생할 때마다 기본 피치와 음량에 범위 내 배율 적용 |
| Spatial Audio | Blend 1, Min Distance 1, Max Distance 30 | 3D 위치와 거리에 따라 출력 조정. Blend 0은 2D |
| Restrictions | Limit, Max Instances 3, Cooldown 0.1 | 동시 재생 수와 호출 간격 제한 |
| Fade | Fade In 0.2, Fade Out 0.5 | 재생 시작과 Emitter.Stop 시 음량 전환. 클립 끝에서 자동으로 줄어들지는 않음 |
| Delay | Seconds 0.3 | 요청 후 0.3초 뒤 재생 |

### 중복 재생 정책

| Mode | 이미 재생 중일 때 |
|---|---|
| Overlap | 풀에 여유가 있으면 추가 재생 |
| Restart | 같은 에셋의 기존 재생을 종료하고 다시 시작 |
| Ignore | 새 요청 무시 |
| Limit | Max Instances에 도달하면 Overflow의 Ignore 또는 Replace Oldest 적용 |

**Restrictions는 같은 Sound Data를 사용하는 모든 오브젝트에 적용됩니다.** 서로 다른 적이 같은 피격음을 공유하면 한 적의 쿨타임이 다른 적의 재생도 막을 수 있습니다. Cooldown은 초 단위이며 중복 정책보다 먼저 검사합니다.

## 4. Audio Emitter 모듈

| 모듈 | 사용법 |
|---|---|
| Playback Override | 이 오브젝트에서만 볼륨과 피치 배율 변경. Loop와 Spatial Blend는 해당 Override를 켜야 적용 |
| Follow | Target을 따라 이동. 비워 두면 Emitter 자신의 Transform 추적 |
| Lifecycle | Awake, Enable, Start, Disable 시 동작 선택 |
| Physics Trigger | Use 2D, When, Layers, Required Tag 설정. 태그를 비우면 태그 검사 생략 |
| UI Trigger | uGUI의 Click, Enter, Exit, Down, Up에 반응. EventSystem 필요 |
| Interval | Seconds의 두 값 사이에서 매번 다음 재생 간격 선택. 고정 간격은 두 값을 같게 설정 |
| Event Listener | Create → Sound System → Sound Event로 만든 에셋을 Channel에 연결. 해당 에셋의 Raise()를 호출하면 구독 중인 모든 활성 Emitter가 반응 |
| Playback Events | 실제 재생 시작과 종료 시 Started, Ended에 연결한 UnityEvent 실행 |

Lifecycle, Physics Trigger, UI Trigger, Event Listener는 여러 개 추가할 수 있습니다. Action은 Play, Stop, Pause, Resume, Restart 중 선택합니다. Once는 해당 모듈이 처음 반응한 뒤 추가 실행을 차단합니다. Cooldown은 해당 트리거에만 적용됩니다.

**Stop On Disable**은 기본으로 켜져 있습니다. Disable 이벤트에서 소리를 새로 재생하려면 해제하세요. Follow 대상이 파괴되면 추적 중인 재생도 종료됩니다.

## 5. 자주 쓰는 구성

### UI 버튼 클릭음

Button 오브젝트에 Audio Emitter를 추가하고 클릭음을 연결합니다. Button의 On Click()에 같은 오브젝트를 넣고 **AudioEmitter → Play()**를 선택합니다. 또는 UI Trigger에서 Click → Play를 설정합니다. 두 경로를 함께 연결하면 한 번 클릭할 때 두 번 호출됩니다.

### 캐릭터 발소리

1. Sound Data에 발소리 클립 여러 개를 넣고 Random과 Avoid Repeat를 선택합니다. Loop는 끕니다.
2. Animator가 붙은 오브젝트에 Audio Bank를 추가합니다.
3. Entries에 Key를 Footstep으로 지정하고 Sound에 발소리 에셋을 연결합니다.
4. Animation 창에서 발이 닿는 프레임에 Animation Event를 추가합니다. Function은 PlaySound, String은 Footstep입니다.

Audio Bank의 Key는 해당 컴포넌트 안에서만 사용하는 이름입니다. 전역 ID와 일치할 필요는 없습니다. 중복 키는 첫 번째 유효한 항목만 재생합니다.

### 움직이는 엔진음

Sound Data에서 Loop를 켜고 Spatial Audio의 Blend를 1로 설정합니다. Emitter에 Lifecycle의 Enable → Play와 Follow를 추가합니다. Stop On Disable을 켜 두면 비활성화 시 종료됩니다.

### 구역에 들어갈 때 효과음

구역에 Is Trigger를 켠 Collider와 Audio Emitter를 추가합니다. Physics Trigger에서 Trigger Enter → Play를 선택하고 Required Tag를 Player로 지정합니다. 2D에서는 Use 2D를 켜고 Collider2D를 사용합니다. 양쪽의 레이어 충돌 설정과 Rigidbody 또는 Rigidbody2D 조건을 확인하세요.

### 배경음과 구역 전환

- 기본 BGM은 Music Controller의 Music에 Loop를 켠 Sound Data를 연결합니다. Play On Start를 켜고 Crossfade에 전환 시간(초)을 입력합니다.
- 구역 오브젝트에 Audio Zone과 Is Trigger 콜라이더를 추가합니다. Sound, Listeners, Required Tag, Priority, Crossfade를 지정합니다. 기본 감지 태그는 Player입니다.
- 구역이 겹치면 Priority가 큰 구역이 우선합니다. 값이 같으면 나중에 들어간 구역이 우선합니다. 퇴장하면 남아 있는 구역 또는 기본 BGM으로 돌아갑니다.
- 크로스페이드 중에는 이전 곡과 새 곡을 동시에 재생할 수 있도록 풀에 여유가 필요합니다.

## 6. ID로 호출하기

1. Sound Data의 Id를 예를 들어 Player.Jump로 설정합니다.
2. **Assets/SoundSystem/Resources/SoundSystem/SoundDatabase.asset**을 선택합니다. 기본 에셋이 없으면 **Tools → Sound System → Create or select defaults**를 실행합니다.
3. **Auto Collect**로 Assets 아래의 Sound Data를 수집하거나 Sounds 목록에 직접 추가합니다. 자동 수집은 기존 항목을 제거하지 않습니다.
4. 빈 ID, 중복 ID, 누락된 클립 경고를 해결합니다. ID는 대소문자를 구분합니다.
5. Audio Emitter의 Reference Type을 Sound ID로 바꾸고 **Find**에서 선택합니다. ID를 변경하면 기존 문자열 참조도 수정하세요.

선택 사항인 **Generate SoundID.cs**는 Assets/SoundSystem/Generated에 C# 상수를 생성합니다. 각 구간은 영문 또는 밑줄로 시작하며 영문, 숫자, 밑줄만 사용합니다. Player와 Player.Jump처럼 같은 이름을 상수와 그룹에 동시에 사용하지 마세요. ID 변경 후 다시 생성하세요.

## 7. 코드와 UnityEvent

아래 예시는 MonoBehaviour의 메서드 안에서 사용합니다. emitter는 AudioEmitter, soundData는 SoundData 참조입니다. 각 줄은 독립적인 호출 예시입니다.

```csharp
emitter.Play();
AudioHandle handle = emitter.PlayWithHandle();
AudioManager.Play("Player.Jump", transform.position);
AudioManager.Play(SoundID.Player.Jump); // ID 상수를 생성한 경우
soundData.Play();
soundData.Play(transform.position);
soundData.PlayAttached(transform);
```

위치를 생략한 직접 호출과 ID 호출은 월드 원점에서 시작합니다. Audio Emitter는 기본적으로 해당 오브젝트의 재생 시작 위치를 사용합니다. 이동 중에도 따라가야 한다면 Follow 또는 PlayAttached를 선택하세요.

```csharp
if (handle.IsValid)
{
    handle.SetVolume(0.6f);
    handle.SetPitch(1.1f);
    handle.FadeOut(0.5f);
}
```

- IsValid는 아직 제어할 수 있는 재생인지 나타냅니다. IsPlaying과 IsPaused로 재생 상태를 구분합니다. 재생 제한이나 풀 부족으로 거절되면 유효하지 않은 핸들이 반환됩니다.
- AudioHandle의 Pause, Resume, Stop은 한 번의 재생만 제어합니다. Stop은 즉시 정지합니다.
- AudioEmitter의 Pause, Resume, Stop, FadeOut, SetVolume, SetPitch는 해당 Emitter에서 시작한 유효한 재생 전체에 적용합니다. Stop은 Sound Data의 Fade Out을 따릅니다. FadeIn은 새 재생을 시작합니다.
- UnityEvent에는 AudioEmitter.Play(), SoundData.PlaySound(), 씬에 배치한 AudioManager.PlaySound(string)을 연결할 수 있습니다.

## 8. 믹서와 풀 설정

기본 설정은 **Assets/SoundSystem/Resources/SoundSystem/AudioConfig.asset**입니다. 초기 음원은 8개, 최대 32개입니다. Steal Lower Priority가 켜져 있으면 풀이 가득 찼을 때 새 요청보다 우선순위가 낮은 음원을 교체할 수 있습니다.

1. Audio Mixer에 필요한 그룹을 만들고 각 그룹의 볼륨을 노출합니다.
2. Sound Data의 Output에 출력 그룹을 연결하고 Audio Config의 Mixer에 해당 믹서를 연결합니다.
3. 노출한 파라미터 이름을 Audio Config의 Volume Parameters와 Mixer Volume 컴포넌트의 Parameter에 동일하게 입력합니다.
4. Slider 범위를 0~1로 지정하고 On Value Changed에 **MixerVolume.SetVolume**을 동적 float로 연결합니다. Save Volumes를 켜면 PlayerPrefs에 저장한 값을 다음 실행 시 복원합니다.

## 9. 소리가 나지 않을 때

| 증상 | 먼저 확인할 항목 |
|---|---|
| Preview는 되지만 게임에서 들리지 않음 | 활성 Audio Listener, Game 뷰 음소거, Mixer 음량, 3D 거리, 재생 이벤트 연결 |
| ID 호출만 실패 | 기본 Audio Config의 Database 참조, ID 대소문자와 중복, Auto Collect 여부 |
| 연속 호출 일부가 누락됨 | Restrictions, 트리거 Once와 Cooldown, 최대 풀 크기 |
| 비활성화 직후 소리가 끊김 | Stop On Disable, Follow 대상의 파괴 여부 |
| 버튼 소리가 두 번 재생됨 | On Click과 UI Trigger 중복 연결 |
| 에디터 미리 듣기와 게임 소리가 다름 | Original과 Sound Data 모드를 확인하고 공간 음향과 믹서 효과는 플레이 모드에서 확인 |

## 10. 다른 프로젝트에 적용하기

SoundSystem 폴더를 Assets 아래에 복사하거나 로컬 UPM 패키지로 설치합니다. 같은 프로젝트에 두 방식을 동시에 사용하지 마세요. 기본 Resources 에셋이 포함된 경우 동일한 경로에 중복 생성하지 마세요. 프로젝트별 오디오 클립과 믹서 등 폴더 외부 참조도 함께 옮겨야 합니다.
