# 공통 UI 프리팹 참조 관리

공통 UI는 경로 문자열 대신 `UIPrefabCatalog`에 연결된 프리팹 참조로 생성합니다.
프리팹의 폴더 위치는 바꿀 필요가 없습니다.

## 설정

- 기본 카탈로그: `Assets/08.ScriptableObjects/UI/UIPrefabCatalog.asset`
- Inspector의 **Prefabs** 목록에 공통 UI 프리팹 에셋을 연결합니다.
- 해당 프리팹의 루트에는 요청할 컴포넌트가 있어야 합니다.
- 같은 컴포넌트 타입으로 조회할 수 있는 프리팹은 하나만 등록합니다.
- 기본 카탈로그는 **Player Settings > Preloaded Assets**에 등록되어 있습니다.
  이 등록으로 빌드에 포함되고, 자동 생성된 UIManager에서도 경로 없이 찾을 수 있습니다.
- UIManager의 **Prefab Catalog**를 직접 지정할 수도 있습니다.
  에디터에서는 Preloaded Assets에 등록된 카탈로그를 직접 가져옵니다.
  빌드에서는 Unity가 사전 로드한 카탈로그를 찾습니다.
  자동 연결에는 에디터의 등록 카탈로그 또는 빌드의 로드된 카탈로그가 정확히 하나여야 합니다.

현재 카탈로그에는 인벤토리, 앨범, 진행도, 설정, 종료 확인, 아이템 획득 팝업과
인게임 메뉴, 로딩 오버레이, Presenter Host, 상호작용 메시지, 말풍선/고정 대화 UI가 연결되어 있습니다.

## 사용

```csharp
InventoryPopup popup = GameServices.UI.OpenPopup<InventoryPopup>();
popup.SetInventory(GameServices.Inventory);

UISettingPopup settings = GameServices.UI.OpenPopup<UISettingPopup>();

// 인스턴스를 확보하되 표시하지 않을 때
ItemAcquiredPopup acquired = GameServices.UI.GetPopup<ItemAcquiredPopup>();

// 팝업 스택을 사용하지 않는 오버레이를 생성할 때
InteractionMessageView message = GameServices.UI.CreateOverlay<InteractionMessageView>();
```

`OpenPopup<T>()`와 `GetPopup<T>()`는 기존 프리팹 기준 캐시를 사용합니다.
같은 프리팹이면 서로 다른 기능에서 요청해도 하나의 팝업 인스턴스를 재사용합니다.
`CreateOverlay<T>()`는 요청마다 새 인스턴스를 생성하므로 호출자가 자신의 인스턴스를 보관합니다.

## 개별 UI

- 퍼즐/튜토리얼처럼 콘텐츠에 직접 연결된 프리팹은 기존 참조를 유지합니다.
- 개별 프리팹을 사용할 때는 `OpenPopup(prefab)`와 `GetPopup(prefab)`를 사용합니다.
- 씬에 배치된 UI와 프리팹 내부 버튼/텍스트는 해당 컴포넌트에서 참조합니다.
- 버튼, 이미지, 하위 슬롯, 생성된 인스턴스를 전역 카탈로그에 등록하지 않습니다.
- Presenter Host 내부의 Presenter 프리팹 참조와 팝업 내부의 하위 프리팹 참조는 기존 연결을 사용합니다.

## 새 공통 UI 추가

1. 프리팹의 루트 컴포넌트를 준비합니다. 팝업은 UIPopupBase를 상속합니다.
2. 기본 카탈로그의 Prefabs 목록에 프리팹 에셋을 추가합니다.
3. 기능 코드에서 `GameServices.UI.OpenPopup<MyPopup>()`으로 요청합니다.
4. 같은 타입의 다른 프리팹이 필요하면 개별 참조 API를 사용합니다.

UI 경로 문자열을 받던 `UIManager.OpenPopup<T>(string)` API는 제거되었습니다.
일반 에셋 로딩을 위한 ResourceManager의 경로 기반 API는 유지합니다.
