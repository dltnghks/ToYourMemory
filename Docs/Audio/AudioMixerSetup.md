# AudioMixer 구성

현재 상태: **1단계 자산 생성·참조 검증 완료. 런타임 라우팅/볼륨 이전은 다음 단계에서 적용**.

`GameAudio` 믹서와 그룹 참조를 준비한다. 현재 AudioManager의 `Master × 채널` 볼륨 계산은 그대로 유지하며, 등록된 사운드별 볼륨과 재생 타이밍은 변경하지 않는다.

## 자산 위치

| 자산 | 경로 |
|---|---|
| AudioMixer | `Assets/05.Audio/Mixer/GameAudio.mixer` |
| 설정 ScriptableObject | `Assets/Resources/Audio/AudioMixerConfig.asset` |
| 설정 스크립트 | `Assets/01.Scripts/Audio/AudioMixerConfig.cs` |

AudioMixerConfig는 믹서와 그룹을 Unity 오브젝트 참조로 보관한다. 런타임에서는 `AudioMixerConfig.DefaultResourcePath`의 `Audio/AudioMixerConfig` 경로로 설정 자산을 불러올 수 있다. 그룹 이름 검색 대신 이 참조를 사용할 예정이다.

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

| 그룹 | 적용 예정 대상 |
|---|---|
| Master | 전체 음량을 조절하는 최상위 그룹 |
| BGM | 오르골 음악을 직접 출력하고, 자식 SceneMusic까지 사용자 BGM 음량 적용 |
| SceneMusic | 타이틀·챕터 배경음. 오르골 플레이 중 배경음만 낮추는 연출용 그룹 |
| SFX | 월드 효과음과 AudioManager 풀 소스의 효과음 출력 |
| UI | 메뉴·알림 소리. 부모 SFX 음량을 따름 |
| Ambience | 환경음. 부모 SFX 음량과 환경음 배율을 따름 |
| Cinematic | 인트로 영상 소리. 사용자 채널 배율 없이 Master 음량만 따름 |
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

## 다음 단계

AudioSource에는 `음원 자체 볼륨 × 호출 배율 × 페이드`를 적용하고, 사용자 전체·채널 음량은 AudioMixer에서 적용하도록 책임을 나눈다. 초기 믹서 파라미터 적용은 `Start` 이후에 수행한다.

SettingsManager의 UI·환경음 계산도 함께 이전한다. UI에 효과음 배율을 다시 넣으면 부모 SFX와 중복 적용되므로, UI 자체 배율은 기본값을 유지한다. Ambience에는 환경음 배율만 적용하고 효과음 배율은 부모 SFX에서 받는다.

이후 풀 소스의 출력 그룹 재설정, 오르골의 BGM 출력, 영상의 Cinematic 출력, SceneMusic 감쇠와 복구를 차례로 연결하고 검증한다.
