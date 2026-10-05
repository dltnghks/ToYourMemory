# 대화 캐릭터 초상화

대사의 SpeakerId와 Emotion으로 캐릭터 설정을 조회합니다.
DialogueManager가 표시 이름과 Sprite를 Presenter에 전달하며, DialoguePortraitView가 기존 SpeakerImage를 갱신합니다.
고정 대화창과 말풍선 모두 같은 규칙을 사용합니다.

## 에셋 연결

- 캐릭터 설정/카탈로그: Assets/08.ScriptableObjects/Core/Dialogue/Characters
- 대화 DB: Assets/Resources/Data/Dialogue/DialogueDatabase.asset
- 대화 DB의 Character Catalog에 카탈로그를 연결합니다.
- UI 프리팹 카탈로그는 대화창 프리팹만 관리하며, 초상화 데이터는 이 캐릭터 카탈로그에서 관리합니다.

현재 연결:
- lolo / 로로: normal, confused, sad
- sebastian / 세바스찬: normal, confused

SpeakerId와 Emotion은 앞뒤 공백과 대소문자를 무시합니다.
감정이 비어 있으면 normal을 사용합니다.
매핑된 Sprite가 없으면 캐릭터의 Default Portrait를 사용합니다.
기본 이미지도 없거나 화자가 미등록이면 초상화를 숨기고 이전 Sprite를 제거합니다.
미등록 화자의 이름은 기존 SpeakerId로 표시합니다.
기존 confused 물음표와 angry 느낌표 표시는 유지합니다.

## 새 캐릭터 추가

1. Create > ToYourMemory > Dialogue > Character로 설정 에셋을 만듭니다.
2. 고유 Speaker Id, Display Name, Default Portrait를 입력합니다.
3. Emotion Portraits 목록에 감정 키와 Sprite 참조를 연결합니다.
4. 기존 DialogueCharacterCatalog의 Characters 목록에 에셋을 등록합니다.
5. 시트에서 동일한 SpeakerId와 Emotion을 사용합니다.

코드에 캐릭터 enum이나 파일 경로를 추가할 필요가 없습니다.
동일 화자 ID 또는 감정 키의 중복은 설정 오류입니다.
캐릭터/카탈로그의 Context Menu에서 Validate Character / Validate Catalog로 검사할 수 있습니다.

시트 재임포트 시 DialogueDatabase.ReplaceData는 Character Catalog 참조를 유지합니다.
Sprite는 Single Sprite로 준비하고 실제 이미지 에셋을 직접 연결합니다.
