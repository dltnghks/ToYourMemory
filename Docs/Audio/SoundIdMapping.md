# SoundId 매핑

기준일: 2026-10-04

원본: [사운드 설정 시트](https://docs.google.com/spreadsheets/d/1vXnChZOlHw14eB8HyQ4HiqyuFz_62ie9xX9Lq-sR_2c/edit?gid=470657715#gid=470657715)의 오프닝 `I1:O6`, 챕터1 `Q1:W29`.

오프닝과 챕터1의 공통 UI 음원을 합친 29종을 `SoundId`와 `SoundDefinition`에 등록했다. 이 문서는 ID와 클립 매핑을 기록한다. 현재 게임 이벤트 연결 범위와 반복음의 시작·종료 조건은 [GameSoundEventMapping.md](GameSoundEventMapping.md), Mixer 구성은 [AudioMixerSetup.md](AudioMixerSetup.md)에 기록한다.

## 등록 구조

- ID 선언: `Assets/01.Scripts/Utils/Define.cs`의 `SoundId`.
- 정의 자산: `Assets/Resources/Audio/Sound_{SoundId 이름}.asset`.
- BGM 파일: `Assets/05.Audio/BGM/`.
- SFX와 UI 파일: `Assets/05.Audio/SFX/`.
- 기존 ID `0`부터 `10`까지의 숫자는 유지하고 신규 ID `11`부터 `33`까지 추가한다. Unity 직렬화된 기존 참조를 보존하기 위한 규칙이다.
- 채널은 파일명 접두사보다 재생 용도를 기준으로 지정한다. `TITLE_SFX_BGM_01`은 `Bgm`, UI 음원은 `Ui`다.

## BGM: 3종

| 시트 음원 키 | SoundId | 숫자 | 채널 | 실제 파일 |
| --- | --- | ---: | --- | --- |
| `TITLE_SFX_BGM_01` | `TitleBgm` | 1 | `Bgm` | `TITLE_BGM_01.wav` |
| `CH01_BGM_Room` | `Chapter01Bgm` | 2 | `Bgm` | `CH01_BGM_Room.wav` |
| `CH01_BGM_MusicBox` | `Chapter01MusicBox` | 11 | `Bgm` | `CH01_BGM_MusicBox.wav` |

타이틀은 시트 키와 실제 파일명이 다르므로 위의 매핑을 사용한다. 오르골 음원을 등록하더라도 기존 `RhythmChart`의 곡 참조와 `PlayScheduled` 기반 음악·판정 동기화 경로는 유지한다.

## SFX: 17종

| 시트 음원 키 | SoundId | 숫자 | 채널 | 실제 파일 |
| --- | --- | ---: | --- | --- |
| `CH01_SFX_Walk` | `PlayerFootstep` | 7 | `Sfx` | `CH01_SFX_Walk_01.wav`, `CH01_SFX_Walk_02.wav` |
| `CH01_SFX_Slide` | `ObjectSlide` | 12 | `Sfx` | `CH01_SFX_Slide.wav` |
| `CH01_SFX_Drop` | `PlayerLand` | 8 | `Sfx` | `CH01_SFX_Drop.wav` |
| `CH01_SFX_DoorOpen` | `DoorOpen` | 13 | `Sfx` | `CH01_SFX_DoorOpen.wav` |
| `CH01_SFX_DoorClose` | `DoorClose` | 14 | `Sfx` | `CH01_SFX_DoorClose.wav` |
| `CH01_SFX_Curtain` | `CurtainMove` | 15 | `Sfx` | `CH01_SFX_Curtain.wav` |
| `CH01_SFX_Item_Get` | `ItemAcquired` | 16 | `Sfx` | `CH01_SFX_Item_Get.wav` |
| `CH01_SFX_Cleaning` | `DustClean` | 17 | `Sfx` | `CH01_SFX_Cleaning.wav` |
| `CH01_SFX_Password` | `PasswordChange` | 18 | `Sfx` | `CH01_SFX_Password.wav` |
| `CH01_SFX_BoxOpen` | `BoxOpen` | 19 | `Sfx` | `CH01_SFX_BoxOpen.wav` |
| `CH01_SFX_Item_Place` | `ItemPlaced` | 20 | `Sfx` | `CH01_SFX_Item_Place.wav` |
| `CH01_SFX_Glass_Clean` | `GlassClean` | 21 | `Sfx` | `CH01_SFX_Glass_Clean.wav` |
| `CH01_SFX_Wrong` | `MusicBoxMiss` | 22 | `Sfx` | `CH01_SFX_Wrong.wav` |
| `CH01_SFX_Spring_Drop` | `MusicBoxSpringDrop` | 23 | `Sfx` | `CH01_SFX_Spring_Drop.wav` |
| `CH01_SFX_Scissor` | `FabricCut` | 24 | `Sfx` | `CH01_SFX_Scissor_01.wav`, `CH01_SFX_Scissor_02.wav` |
| `CH01_SFX_Tool` | `ToolUse` | 25 | `Sfx` | `CH01_SFX_Tool.wav` |
| `CH01_SFX_Fail` | `PuzzleFail` | 26 | `Sfx` | `CH01_SFX_Fail.wav` |

걷기와 가위는 같은 ID의 `clips` 배열에 두 파일을 등록한다. 기존 `SoundDefinition.GetClip()`이 호출할 때마다 후보 중 하나를 무작위로 선택한다.

## UI: 9종

| 시트 음원 키 | SoundId | 숫자 | 채널 | 실제 파일 |
| --- | --- | ---: | --- | --- |
| `TITLE_SFX_UiButton_ScrollDown` | `UiSliderDecrease` | 27 | `Ui` | `TITLE_SFX_UiButton_ScrollDown.wav` |
| `TITLE_SFX_UiButton_ScrollUp` | `UiSliderIncrease` | 28 | `Ui` | `TITLE_SFX_UiButton_ScrollUp.wav` |
| `CH01_SFX_Object_Click` | `UiObjectClick` | 29 | `Ui` | `CH01_SFX_Object_Click.wav` |
| `TITLE_SFX_UiButton_Hover` | `UiSelect` | 4 | `Ui` | `TITLE_SFX_UiButton_Hover.wav` |
| `TITLE_SFX_UiButton_Click` | `UiConfirm` | 5 | `Ui` | `TITLE_SFX_UiButton_Click.wav` |
| `CH01_SFX_Text_Skip` | `UiDialogueAdvance` | 30 | `Ui` | `CH01_SFX_Text_Skip.wav` |
| `CH01_SFX_Hint_Check` | `UiHintCheck` | 31 | `Ui` | `CH01_SFX_Hint_Check.wav` |
| `CH01_SFX_Paper_Close` | `UiPaperClose` | 32 | `Ui` | `CH01_SFX_Paper_Close.wav` |
| `CH01_SFX_Paper_Open` | `UiPaperOpen` | 33 | `Ui` | `CH01_SFX_Paper_Open.wav` |

호버, 클릭, 슬라이더 감소·증가는 오프닝과 챕터1에서 같은 ID와 정의 자산을 공유한다. 기존 `UiCancel = 6`도 클릭 파일을 사용하지만, 기존 볼륨·피치 설정과 호출부는 유지한다. `UiCancel`은 시트의 독립 음원 29종에 추가로 세지 않는다.

## 기존 참조 및 기본값

| 항목 | 처리 |
| --- | --- |
| `Chapter01Bgm = 2` | 비어 있던 클립을 `CH01_BGM_Room.wav`에 연결한다. 기존 볼륨·피치·공간음 설정은 유지한다. |
| `PlayerFootstep = 7` | 걷기 클립을 시트의 두 후보로 교체한다. 기존 볼륨·피치·공간음 설정은 유지한다. |
| `PlayerLand = 8` | 착지 클립을 `CH01_SFX_Drop.wav`로 교체한다. 기존 볼륨·피치·공간음 설정은 유지한다. |
| `Chapter01Ambience = 3` | 시트에 대응 음원이 없어 빈 정의를 유지한다. |
| `PlayerRespawn = 9` | 기존 `SFX_Respawn.ogg` 연결을 유지한다. |
| `ObjectMove = 10` | 기존 `Moving-Platform-2.ogg` 연결을 유지한다. 박스 이동용 `ObjectSlide`와 구분한다. |
| 신규 정의 23개 | 볼륨 `1`, 피치 `(1, 1)`, 공간음 비율 `0`으로 등록한다. 게임 동작 연결과 플레이 검증 단계에서 음량 및 2D/3D 설정을 조정한다. |

등록 자체는 새 게임 동작에서 재생을 시작하지 않는다. 기존 호출부가 사용하는 `Chapter01Bgm`, `PlayerFootstep`, `PlayerLand`는 새 클립 매핑을 사용한다.

## 게임 이벤트 연결

호출부는 파일 경로 대신 `SoundId`를 사용한다. 예를 들어 종이 패널 열림 이벤트를 연결할 때는 기존 재생 API를 사용할 수 있다.

```csharp
GameServices.Audio.Play(SoundId.UiPaperOpen);
```

챕터 배경음은 `PlayBgm(SoundId.Chapter01Bgm)`으로 재생한다. 오르골 퍼즐 음악은 리듬 판정에 필요한 기존 DSP 예약 재생을 유지한다.

현재 적용된 26종의 발생 주체·재생 시점·반복음 종료 조건과 실제 동작이 없어 연결하지 않은 3종은 [GameSoundEventMapping.md](GameSoundEventMapping.md)를 참고한다. 박스 이동·커튼·청소의 지속 동작은 시작과 종료를 함께 연결했다.
