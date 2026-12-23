# HCore - 패키지 카드

> 모듈: `HCore/` · 소스 17파일 · `package.json` 없음 (저장소 통째 사용)
> 구성 어셈블리 1개
> 코드 문서: **[Runtime README](Runtime/README.md)**

---

## 이 패키지가 담는 것

다른 모듈이 딛고 서는 엔진 기반 계층. 네 갈래이며 서로 거의 참조하지 않는다.

| 폴더 | 파일 | 담는 것 | 문서 |
|---|---|---|---|
| `Core` | 4 | **`SingletonBehaviour<T>`**, `PlayerPrefsHandler`, `TransformExtension`, `HServiceLocator` | [docs/SingletonBehaviour.md](docs/SingletonBehaviour.md) |
| `Scene` | 6 (+Demo 1) | 씬 카탈로그·키 매핑·비동기 로드·진행률·전환 이벤트 | [docs/Scene.md](docs/Scene.md) |
| `Time` | 3 | `CooldownTimer`, `DateChecker`, `TimeUtil` | Runtime README |
| `Web` | 3 | WebGL JS → C# 수신 배선 | Runtime README |

**이 모듈에서 가장 중요한 파일은 `SingletonBehaviour.cs` 다.** 저장소 전체에서 12종 이상이
이걸 상속하고, 그 계약 위반이 이 저장소의 반복 결함 원인이었다. 그래서 40행짜리 파일에
별도 문서를 뒀다.

---

## 구성 어셈블리

| asmdef | 범위 | 소스 | 참조 |
|---|---|---|---|
| `HCUP.HCore` | Runtime | 17 | `HCUP.HData`, `HCUP.HDiagnosis`, `HCUP.HInspector`, `UniTask`. 선택: `Unity.Addressables`, `Unity.ResourceManager` (패키지가 있을 때만 `HCUP_ADDRESSABLES` 정의) |

동반 Editor 어셈블리는 없다.

---

## 설치 · 요구 사항

저장소를 통째로 가져다 쓴다 - 이 모듈에는 `package.json` 이 없어 개별 UPM 설치 대상이 아니다
([루트 README 의 설치 절](../README.md#설치) 참조).

| 항목 | 비고 |
|---|---|
| Unity | 6000.3 에서 개발·검증 |
| UniTask | 씬 로드의 비동기 흐름 |
| Addressables | 선택. 2.0.0 이상이 설치돼 있으면 `HCUP_ADDRESSABLES` 가 정의되어 씬 카탈로그의 Addressable 항목을 주소로 로드한다. 없으면 Addressable 항목은 에러 로그 후 로드 실패 |
| Odin Inspector | 선택. 정의 시 `SingletonBehaviour` 의 base 가 `SerializedMonoBehaviour` 로 바뀐다 |

---

## 쓰기 전에 알아야 할 계약

`SingletonBehaviour<T>` 를 상속하면 지켜야 하는 것들이다. 어기면 조용히 깨진다.

1. **`Awake` 를 오버라이드하면 첫 줄에서 `base.Awake()` 를 부른다.** base 가 `instance` 할당과
   중복 인스턴스 파괴를 담당한다.
2. **`base.Awake()` 뒤에 `if (instance != this) return;` 가드를 둔다.** base 는 중복 인스턴스에
   `Destroy` 를 걸지만 그 프레임의 나머지 코드는 계속 실행된다. 가드가 없으면 죽어가는 인스턴스가
   이벤트를 구독하거나 정적 상태를 덮어쓴다.
3. **`OnDestroy` 는 `protected override` + 마지막에 `base.OnDestroy()`.** `private new void
   OnDestroy()` 로 숨기면 Unity 가 최파생 하나만 호출해 **base 정리가 영원히 실행되지 않는다.**

세 규약의 근거 라인과 실제 위반 사례는 [docs/SingletonBehaviour.md](docs/SingletonBehaviour.md) 에 있다.

---

## 주의할 점

1. **`Scene/Demo/` 가 런타임 asmdef 폴더 안에 있다.** `SceneTester.cs`(전역 네임스페이스)는 파일 전체가 `#if UNITY_EDITOR` 로 가드돼 빌드 컴파일에서 빠진다. 테스트 씬 3개(`Test1~3.unity`)와 `TestScenes.asset` 은 같은 폴더에 남아 있다.
2. **`CooldownTimer` / `DateChecker` / `TimeUtil` 의 네임스페이스는 `HCore.HTime` 이다.** 폴더명 `Time` 과 다르고, `HCore` 만 `using` 하면 보이지 않는다.

근거 라인은 [Runtime README](Runtime/README.md) 의 "정리 대상" 절에 있다.

---

## 히스토리

### 2026-12-23 :: 씬 어드레서블 주소 자동 동기화

- 이전: `SceneRef.addressKey` 는 직접 입력했다. 어드레서블 그룹에서 주소를 바꾸면 카탈로그 값을 따로 고쳐야 했다.
- 현재: `SceneRef.SyncFromAsset` 이 Addressable 항목의 주소를 씬 에셋이 속한 그룹 주소로 덮는다. `addressKey` 는 읽기 전용이다. 카탈로그 하단 `Sync Scene Refs` 버튼으로 모든 항목을 강제로 다시 맞춘다.
  - Addressable 인데 씬이 어떤 그룹에도 없으면 경고를 남기고 기존 값을 둔다. BuildSettings 항목은 건드리지 않는다.
  - `HCUP.HCore.asmdef` 가 `Unity.Addressables.Editor` 를 참조한다. 조회 코드는 `UNITY_EDITOR` · `HCUP_ADDRESSABLES` 가드 안에만 있다.

### 2026-12-23 :: 씬 카탈로그 열거형 키

- 이전: `SceneCatalogSO` 가 `int` 키 항목을 직접 저장하는 구체 클래스였고, 인스펙터에 씬 키가 정수로 보였다.
- 현재: `SceneCatalogSO` 는 조회 사전과 `int` 조회 API 만 가진 추상 베이스다. 항목은 `EnumSceneCatalogSO<TKey>` 가 프로젝트 열거형으로 저장하고, 프로젝트가 sealed 파생 클래스를 만들어 에셋을 만든다.
  - SceneLoader · 씬 매니저 · `ISceneControl` 의 API 는 바뀌지 않았다.
  - 기존 `int` 카탈로그 에셋은 파생 클래스 스크립트로 다시 연결해야 한다. 열거형도 정수로 저장되므로 항목 값은 그대로 읽힌다.

### 2026-12-23 :: SceneLoader 로드 경로 정리, 카탈로그 이름 색인

- 이전: `SceneLoader` 가 `SceneLocation` 구조체와 `SceneLoaderCore` 중첩 클래스로 경로를 감쌌고, 이름 API 는 키 API 와 따로 override / base 를 골랐다. 로딩씬 키가 없으면 경고 후 로딩씬 없이 진행했다. `SceneCatalogSO` 의 이름 사전은 `SceneRef` 를 따로 들었다.
- 현재: 모든 로드 · 언로드가 카탈로그의 `SceneRef` 를 받는 private 함수 하나로 간다. 이름 API 는 이름을 씬 키로 바꾼 뒤 키 API 를 탄다. 로딩씬 키가 없으면 요청이 실패한다.
  - 지운 공개 멤버 (호출처 0건): `SceneLoader.TryResolveSceneRef` · `TryResolveSceneKey` · `CatalogVersion` · `IsInitialized` · `BaseCatalog` · `OverrideCatalog`, `BaseSceneManager._TryGetActiveSceneKey`.
  - `SceneCatalogSO` 이름 사전은 씬 키만 가리키는 색인이다. 키가 겹치면 앞 항목을 쓰고, 밀린 항목은 이름으로도 찾지 않는다.

### 2026-12-22 :: 씬 키를 int 로, 전환 잠금 이름 변경

- 이전: `SceneKey` 열거형이 `Scene/SceneKey.cs` 에 고정 값으로 있었고, 씬 API 가 그 타입을 받았다. 전환 잠금은 `IsTransiting` 이었다.
- 현재: `SceneLoader` · `SceneCatalogSO` · `ISceneControl` · `BaseSceneManager` 의 키 타입이 `int` 다. 키 열거형은 프로젝트가 정의하고 `int` 로 바꿔 넘긴다. `SceneKey.cs` 는 패키지에서 뺐다.
  - 열거형도 정수로 직렬화됐으므로 기존 카탈로그 에셋의 값은 그대로 읽힌다.
  - 전환 잠금 이름: `IsTransiting` -> `IsChangingScene`, `_TryBeginTransit` / `_EndTransit` -> `_TryBeginSceneChange` / `_EndSceneChange`. 연출(트랜지션)과 헷갈리지 않게 했다.

### 2026-12-22 :: 씬 전환 트랜지션 제거, 카탈로그 밖 씬 이름 거부

- 이전: `Scene/Transition/` 에 라우터 · 간선 SO · 컨트롤러 · Cover/Reveal 단계 체계가 있었고, `BaseSceneManager` 가 라우터를 들고 로더 씬 경로까지 짰다. `SceneLoader` 의 이름 기반 API 는 카탈로그에 없는 씬 이름을 빌드 목록 씬으로 보고 로드했다.
- 현재: `Scene/Transition/` 과 `HCUP.HCore.Transition.DOTween` 어셈블리를 지웠다. 트랜지션은 씬 통제가 아니라 부가 기능이라 새 체계로 다시 만든다.
  - `BaseSceneManager` 는 로드 · 언로드 · 재로드 · `TransitSceneAsync`(Single / Additive) · `IsTransiting` 잠금 · 활성 씬 조회와 지정만 한다. 전환이 성공하면 `OnSceneTransited` 를 발행한다.
  - 파생 매니저가 자기 전환 경로(로더 씬 등)를 짤 수 있게 `_TryBeginTransit` / `_EndTransit` / `_CanStartTransitAsync` / `_TryGetActiveSceneKey` / `_ActivateScene` / `_RaiseSceneTransited` 를 protected 로 연다.
  - `SceneLoader` 의 이름 기반 로드 · 재로드 · 언로드는 카탈로그에 없는 이름이면 오류 로그 후 `false` 다. 카탈로그에 BuildSettings 로 등록된 씬은 그대로 빌드 목록에서 로드한다.

### 2026-10-03 :: 씬 카탈로그 어드레서블 항목 (선택 의존)

- 이전: `SceneRef` 는 빌드 목록 씬 이름만 가졌고, 씬은 항상 Build Profile 씬 목록에 있어야 했다.
- 현재: `SceneRef` 가 `SceneSourceType`(BuildSettings / Addressable) 과 `addressKey` 를 가진다. Addressable 항목은 빌드에서 빼고 원격(CDN) 으로 받을 수 있다.
  - asmdef 는 `Unity.Addressables` / `Unity.ResourceManager` 를 참조하지만, 어드레서블 코드는 `versionDefines` 의 `HCUP_ADDRESSABLES` 로 감싸 패키지가 없는 프로젝트에서도 컴파일된다 (참조 대상이 없으면 Unity 는 경고만 남긴다). 2026-08-07 의 "HCore 소비 어셈블리 전체로 Addressables 의존이 전파되지 않게 한다" 는 결정을 유지한다.
  - `SceneLoader.CanLoadSceneAsync` 가 전환 전 빌드 목록 포함 여부 / 어드레서블 주소 등록 여부를 확인한다.
  - 멈춘 원격 다운로드는 코드에서 끊지 않는다. Addressables 그룹의 Request Timeout(기본 0 = 없음) 으로 실패시킨다.
  - `SceneLoader.GetDownloadSizeAsync` / `DownloadSceneAsync` 로 원격 씬의 번들을 로드 전에 받아 둔다. 다운로드는 씬 로드 잠금을 쓰지 않는다. 원격 카탈로그 갱신은 앱 시작 흐름이 맡는다.

### 2026-08-07 :: asmdef 미사용 참조 제거와 감사 지적 해소

- 이전: `HCUP.HCore.asmdef` 가 코드 근거 없는 참조 4건(`Unity.Addressables`, `Unity.ResourceManager`, `UniTask.Addressables`, `HCUP.HUtil`)을 들고 있어, `HCore` 를 참조하는 모든 어셈블리에 Addressables 의존이 전파됐다. `SceneLoader.ReloadActiveSceneAsync` 는 in-flight 가드보다 먼저 `Time.timeScale = 1f` 를 대입해 거부된 요청도 배속을 초기화했다. `SceneCatalogSO` 는 `UnityEngine.Debug.LogError` 를 직접 써서 `HLogger.OnLogPublished` 를 타지 않았다. `Scene/Demo/SceneTester.cs` 는 가드 없이 런타임 asmdef 에 포함돼 플레이어 빌드에 실렸다.
- 현재: asmdef 참조는 `HCUP.HData` / `HCUP.HDiagnosis` / `HCUP.HInspector` / `UniTask` 넷이다. `ReloadActiveSceneAsync` 는 `isLoading` 검사를 `timeScale` 보정보다 앞에 둔다. `SceneCatalogSO` 의 진단 로그는 `HLogger.Error` 경유다. `SceneTester.cs` 는 파일 전체가 `#if UNITY_EDITOR` 가드 안에 있다.
