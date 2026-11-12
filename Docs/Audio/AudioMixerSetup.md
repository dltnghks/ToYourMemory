# AudioMixer 구성

현재 상태: **Mixer 자산, AudioManager 사용자 볼륨, 오르골·영상 출력 연결, 오르골 플레이 중 SceneMusic 감쇠·복구까지 구현·검증 완료**.

`GameAudio` 믹서에서 사용자 전체·채널 음량을 적용한다. AudioSource에는 음원 자체 볼륨과 호출 배율, 페이드만 적용해 사용자 볼륨이 중복 적용되지 않도록 한다. 등록된 사운드별 볼륨과 재생 타이밍은 유지한다.

## 자산 위치

| 자산 | 경로 |
|---|---|
| AudioMixer | `Assets/05.Audio/Mixer/GameAudio.mixer` |
| 설정 ScriptableObject | `Assets/Resources/Audio/AudioMixerConfig.asset` |
| 설정 스크립트 | `Assets/01.Scripts/Audio/AudioMixerConfig.cs` |

AudioMixerConfig는 믹서와 그룹을 Unity 오브젝트 참조로 보관한다. AudioManager는 `Awake`에서 직렬화된 설정 참조를 확인하고, 없으면 `AudioMixerConfig.DefaultResourcePath`의 `Audio/AudioMixerConfig` 경로로 설정 자산을 불러온다. 출력 그룹은 이름 검색 대신 이 참조를 사용한다.

## 그룹 구조

믹서 하나에 그룹 8개를 구성한다.

```text
Master
├─ BGM
│  └─ SceneMusic
├─ SFX
│  ├─ UI
│  └─ Ambience
├─ Cinematic
└─ Voice
```

모든 그룹의 초기 볼륨은 `0 dB`이다. Snapshot은 `Default` 하나를 사용한다.

| 그룹 | 적용 대상 |
|---|---|
| Master | 전체 음량을 조절하는 최상위 그룹 |
| BGM | 오르골 음악의 직접 출력. 자식 SceneMusic까지 사용자 BGM 음량 적용 |
| SceneMusic | 타이틀·챕터 배경음. 오르골 플레이 중 배경음만 낮추는 연출용 그룹 |
| SFX | 월드 효과음과 AudioManager 풀 소스의 효과음 출력 |
| UI | 메뉴·알림 소리. 부모 SFX 음량을 따름 |
| Ambience | 환경음. 부모 SFX 음량과 환경음 배율을 따름 |
| Cinematic | 인트로 영상의 오디오 트랙 출력. 사용자 채널 배율 없이 Master 음량만 따름 |
| Voice | 향후 음성 및 기존 Voice 채널 API 대응. 사용 전까지 기본값 유지 |

## 노출 파라미터

각 파라미터는 해당 그룹의 볼륨을 제어한다. 이름은 AudioMixerConfig의 상수와 일치해야 한다.

| 그룹 | 파라미터 | 역할 |
|---|---|---|
| Master | `MasterVolumeDb` | 사용자 전체 음량 |
| BGM | `BgmVolumeDb` | 사용자 BGM 음량 |
| SFX | `SfxVolumeDb` | 사용자 효과음 음량 |
| UI | `UiVolumeDb` | UI 채널 배율. 기본 `0 dB` |
| Ambience | `AmbienceVolumeDb` | 환경음 채널 배율 |
| Voice | `VoiceVolumeDb` | 기존 Voice 채널 API 대응. 기본 `0 dB` |
| SceneMusic | `SceneMusicGainDb` | 배경음 연출용 감쇠. 기본 `0 dB` |

Cinematic은 별도 노출 파라미터 없이 Master 음량을 따른다. 사용자 BGM 음량과 SceneMusic 연출용 감쇠를 분리해, 연출 복구가 저장된 사용자 설정을 덮어쓰지 않게 한다.

## 1단계 검증 결과

- Unity에서 설정 스크립트 컴파일 성공, Console 오류 없음.
- 저장된 믹서의 그룹 8개와 부모·자식 관계 확인.
- 노출 파라미터 7개가 해당 그룹의 볼륨 GUID에 연결되고 `GetFloat`로 `0 dB` 조회됨.
- `Default`가 시작·대상 Snapshot이며, 모든 그룹은 `0 dB`와 기본 Attenuation만 사용.
- 설정 자산의 믹서·그룹 참조 9개 및 `Resources.Load<AudioMixerConfig>` 로드 확인.
- 믹서의 `All` 뷰에 그룹 8개 표시.

## 2단계 런타임 적용

AudioManager의 일반 BGM 소스는 SceneMusic에, 환경음 소스는 Ambience에 연결한다. 효과음·UI·음성은 각각 SFX·UI·Voice로 출력한다. 풀 소스는 재생 요청마다 해당 채널의 출력 그룹을 다시 지정하므로 UI 재생에 쓰인 소스를 효과음으로 재사용해도 이전 그룹이 남지 않는다.

AudioSource의 볼륨은 `음원 자체 볼륨 × 호출 배율 × 페이드`이다. 사용자 전체·채널 음량은 AudioMixer 파라미터에만 적용하며, 페이드의 Gain 기록을 유지해 설정 변경이 진행 중인 페이드를 덮어쓰지 않게 한다.

기존 `SetVolume(AudioChannel, float)` API는 `0~1` 값을 보관하고, 믹서에 적용할 때 `20 × log10(volume)`으로 dB를 계산한다. `0`은 `-80 dB`, `0.5`는 약 `-6.02 dB`, `1`은 `0 dB`이며 하한은 `-80 dB`이다. 최초 파라미터 적용은 AudioManager의 `Start`에서 수행한다. `Start` 전에 전달된 값은 저장했다가 적용하므로 SettingsManager의 초기 적용 순서와 관계없이 반영된다.

SettingsManager는 Master·BGM·SFX에는 기존 설정값을 전달하고, UI에는 자체 배율 `1`, Ambience에는 저장된 환경음 배율만 전달한다. UI와 Ambience가 부모 SFX에서 효과음 음량을 받으므로 효과음 배율을 다시 곱하지 않는다.

설정창의 전체·BGM·효과음 슬라이더는 값이 바뀌는 즉시 `Working.Audio`를 Mixer에 미리 적용한다. 초기화도 기본 음량을 즉시 미리 적용한다. 편집 중에는 확정된 `Current`와 저장 데이터를 유지하고, 확인·Esc·뒤로가기·닫기·비활성화 시 기존 흐름대로 확정·저장한다. SettingsManager의 `Cancel()` API는 확정된 음량으로 복구한다. 미리 적용은 오디오에만 영향을 주며 그래픽 설정은 확정 시 적용한다.

설정 자산이 없거나 그룹 참조가 불완전하면 오류를 기록하고 AudioManager가 관리하는 소스를 무음으로 처리한다. 새 씬의 동적 AudioManager도 Resources 설정을 사용하므로 별도 Inspector 연결은 필요하지 않다.

## 2단계 검증 결과

- Unity 컴파일 성공, 검증 후 Console 오류 없음.
- Play 모드에서 NUnit 케이스 15개를 직접 실행해 통과: 초기 적용 지연, 6채널 파라미터, 볼륨 경계, Gain 유지, 풀 출력 전환, 기본 소스 연결.
- `AudioManagerMixerTests`는 UnitySetUp/UnityTearDown으로 Play 모드에 진입·종료한다. 이번 검증은 저장하지 않은 씬을 유지하기 위해 테스트 러너의 씬 준비 과정 대신 같은 케이스를 직접 실행했다.
- 실제 `Awake`/`Start`, `Play`/`PlayAt`/`PlayClip`/`PlayClipAt`, 풀 재사용·확장, 공간 재생 설정 확인.
- BGM·환경음의 페이드·정지, 페이드 도중 사용자 볼륨 변경, 채널 무음·복구 확인.
- SettingsManager 적용·취소·저장 후 Reload 확인. UI 파라미터는 `0 dB`, Ambience는 자체 배율만 전달됨.
- 검증 후 저장 설정 원문과 작업 중 설정값을 복구하고, 임시 오브젝트·런타임 백그라운드 설정을 정리했다.

## 3단계 오르골 출력 연결

MusicBoxPuzzlePopup은 `Awake`에서 직렬화된 AudioMixerConfig를 사용하고, 참조가 없으면 AudioManager와 같은 Resources 경로로 설정을 불러온다. 오르골의 직접 AudioSource를 BGM 그룹에 연결하므로 사용자 Master·BGM 음량이 적용된다. 일반 배경음은 자식 SceneMusic에 연결되어 있어 SceneMusic 감쇠를 적용해도 오르골의 출력에는 영향을 주지 않는다.

오르골 AudioSource의 자체 볼륨과 피치는 유지한다. 차트 음원 우선 선택, `PlayScheduled`·DSP 기준 리듬 시간, `ignoreListenerPause`, 팝업 종료 시 정지와 재시작 동작도 유지한다. 설정이나 BGM 그룹이 없거나 다른 믹서를 참조하면 오류를 기록하고 오르골 재생을 시작하지 않는다.

## 3단계 검증 결과

- Unity 컴파일 성공.
- Play 모드에서 실제 오르골 프리팹을 사용한 임시 런타임 검증 18개 항목 통과.
- Resources 설정 로드, 동적으로 생성된 AudioSource의 BGM 직접 연결, 차트 음원 우선 선택과 재생 플래그 확인.
- `Time.timeScale = 0`에서도 예약 재생 시작·샘플 진행과 DSP 기준 리듬 시간 확인.
- Master `0.5` → 약 `-6.02 dB`, BGM `0.25` → 약 `-12.04 dB`, BGM `0` → `-80 dB` 적용 확인. 무음 중에도 리듬 재생 상태 유지.
- 사용자 볼륨 변경 후 Source Gain·피치 유지, SFX 볼륨 변경과 SceneMusic 감쇠에 대한 출력 경로 분리 확인.
- 팝업 종료 시 AudioSource·리듬 재생 정지, 재개방 시 DSP 예약과 BGM 연결 유지 확인.
- 검증 후 사용자 볼륨·SceneMusic 감쇠·시간 배율·리스너 일시정지·런타임 백그라운드 설정을 복구하고 임시 오브젝트를 정리했다.

## 4단계 인트로 영상 출력 연결

SceneFlowManager는 인트로 영상의 소리를 `Direct` 대신 `AudioSource` 출력 모드로 재생한다. 영상 클립의 오디오 트랙 수를 확인해 Unity가 제어할 수 있는 범위에서 트랙별 2D AudioSource를 생성하고 Cinematic 그룹에 연결한다. 트랙의 소리는 VideoPlayer가 전달하며, AudioSource를 별도로 재생하지 않는다.

출력 경로는 `VideoPlayer → AudioSource → Cinematic → Master`이다. 영상은 사용자 Master 음량을 따르고 BGM·SFX·SceneMusic 감쇠의 영향을 받지 않는다. AudioSource의 Gain은 `1`이며 사용자 볼륨을 중복 적용하지 않는다. 직렬화된 AudioMixerConfig 참조가 없으면 기존 Resources 설정을 사용한다. 설정이나 Cinematic 그룹이 잘못되면 오류를 기록하고 영상의 오디오 출력 모드를 `None`으로 설정해 무음으로 진행한다.

영상 준비와 재생 시작은 각각 `introVideoPrepareTimeout`의 제한 시간 안에서 대기한다. 기본값은 15초이며 게임 시간 배율의 영향을 받지 않는다. `Play()` 직후 재생 상태가 아직 false여도 종료로 판단하지 않고 시작을 기다린다. 정상 종료는 `loopPointReached`와 재생 상태로 확인하며 영상 준비·재생 오류나 시간 초과 시 루틴을 끝내고 기존 다음 챕터 진입 흐름을 이어간다.

정상 종료·오류·루틴 해제 시 `finally`에서 VideoPlayer를 정지하고 트랙 소스와 임시 카메라를 정리한다. 매니저 비활성화 시에도 같은 정리를 수행한다. 실제 게임 카메라는 유지하고, 영상 재생을 위해 만든 임시 카메라만 제거한다.

## 4단계 검증 결과

- Unity 컴파일 성공, 실제 영상 클립을 사용한 Play 모드 런타임 검증 27개 항목 통과.
- Core 프리팹의 `CH01_ANI_Intro_v01.mp4`는 약 56.29초, 오디오 트랙 1개. Resources 설정과 트랙의 Cinematic 연결 확인.
- `Time.timeScale = 0`에서 영상 준비·재생, 영상 시간·프레임 진행, 실제 오디오의 리스너 출력 확인.
- Master `0.5` → 약 `-6.02 dB`, Master `0` → `-80 dB` 확인. 무음 시 실제 출력 RMS는 `0`, 영상 재생은 계속됨.
- Master 복구 후 BGM·SFX를 모두 무음으로 해도 영상 소리는 출력됨. Source Gain은 `1` 유지.
- 영상 끝부분으로 이동한 뒤 실제 종료 이벤트와 루틴 완료, 영상·트랙 소스·임시 카메라 정리 확인.
- 재생 오류 주입, 준비 중단 후 시간 초과, 준비 완료 후 즉시 시작, 매니저 비활성화와 잘못된 Mixer 설정 처리 확인. 재생 시작 시간 초과 분기는 구현했으며 이번 실행에서는 준비 완료 후 즉시 시작 경로를 검증했다.
- 새 게임 초기화·전체 씬 전환 대신 인트로 루틴을 독립적으로 실행해 기존 진행 데이터 초기화를 피했다. 검증 후 사용자 볼륨·기존 소스의 mute·카메라 활성 상태·시간 배율·리스너·런타임 백그라운드 설정을 복구하고 임시 오브젝트를 정리했다.

## 5단계 오르골 플레이 중 배경음 감쇠

MusicBoxPuzzlePopup은 리듬 음원을 예약 재생할 때 AudioManager의 `DuckSceneMusic`으로 감쇠를 요청한다. 기본 감쇠는 `-12 dB`로 배경음의 출력 진폭이 약 25%가 되며, 진입·복구는 각각 `0.25초` 동안 전환한다. 팝업의 `sceneMusicAttenuationDb`와 `sceneMusicFadeSeconds`를 Inspector에서 조절할 수 있다.

감쇠는 SceneMusic의 `SceneMusicGainDb`에만 적용된다. 오르골은 부모 BGM에 직접 연결되어 이 감쇠의 영향을 받지 않는다. Master·BGM 사용자 파라미터와 음원 자체 Gain·피치·DSP 리듬 시간은 유지된다. 플레이 중 사용자가 Master·BGM 값을 바꾸면 변경된 설정을 따르고, 배경음 복구가 그 설정을 덮어쓰지 않는다.

`DuckSceneMusic`은 해제 가능한 `IDisposable` 요청을 반환한다. 요청이 겹치면 가장 큰 감쇠 하나를 적용하고, 마지막 요청이 해제되면 감쇠 전 SceneMusic 값으로 복구한다. 복구 중 다시 요청해도 처음의 기준 값을 유지해 닫기·재시작을 반복할 때 음량이 계속 낮아지지 않는다. 다른 연출이 이미 SceneMusic을 낮춰 둔 경우 그 값에 감쇠를 더하고 해제 시 원래 값으로 돌아간다.

팝업은 `StopPlayback`에서 요청을 해제하므로 닫기·실패·성공 연출 진입·퍼즐 재초기화 때 음악 정지와 복구가 함께 처리된다. 직접 비활성화하거나 파괴할 때도 재생을 정지하고 요청을 해제한다. 페이드는 AudioManager가 `Time.unscaledDeltaTime`으로 진행하므로 팝업이 비활성화되거나 게임 시간 배율이 0이어도 복구가 완료된다. AudioManager 비활성화 시에는 진행 중인 감쇠 요청을 모두 정리하고 기준 값으로 즉시 복구한다.

## 5단계 검증 결과

- Unity 컴파일 성공.
- Play 모드에서 `AudioManagerMixerTests`의 기존 15개와 신규 7개, 총 NUnit 케이스 22개 직접 실행 통과. 전체 Unity 테스트 러너의 씬 전환 과정은 사용하지 않았다.
- 초기 Start 이전 요청, 중복 요청의 우선순위·중복 해제, 기존 SceneMusic 값 복구, 사용자 볼륨 독립성, 매니저 비활성화와 감쇠 경계값 확인.
- 실제 오르골 프리팹을 사용한 임시 런타임 검증 23개 항목 통과. `Time.timeScale = 0`에서 진입·복구 페이드, 예약 음원의 실제 재생·샘플 진행과 DSP 시간 확인.
- 일정한 테스트 음원으로 리스너 출력을 측정해 SceneMusic 진폭이 원래의 약 `0.252`배로 감소하고 BGM 직접 출력은 약 `1.006`배로 유지됨을 확인. Master `0.5`·BGM `0.25` 설정 후 BGM 직접 출력은 약 `0.125`배.
- 닫기, 복구 중 재시작, 비활성화, 파괴, 실패, 차트가 없어 재생을 시작하지 못하는 경우에 감쇠 요청 누수나 기준 값 변화가 없음.
- 검증 후 사용자 볼륨·SceneMusic 값·기존 소스 mute·시간 배율·리스너·런타임 백그라운드 설정을 복구하고 임시 오브젝트를 정리했다.

## 다음 단계

게임 이벤트의 단발음·반복음 연결은 [GameSoundEventMapping.md](GameSoundEventMapping.md)에 정리했다. 실제 타이틀·인트로·챕터·오르골 플레이 동선에서 청음하고, 음원 자체 Gain과 오르골 감쇠·페이드 수치를 조정한다.

음원별 시작·종료 구간과 Sound Editor 사용 방법은 [SoundPlaybackRanges.md](SoundPlaybackRanges.md)에 정리했다.
