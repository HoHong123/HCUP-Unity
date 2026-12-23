# Scene - 씬 전환 시스템

> 소속: `HCUP.HCore` (`Runtime/Scene/`, 7파일)
> 진입점: `SceneLoader` (정적), `BaseSceneManager` (컴포넌트 파사드)

---
---

## 요약

씬은 **정수 씬 키**로 부른다. 키 열거형은 프로젝트가 소유하고, 패키지는 `int` 만 다룬다.
씬 키와 실제 씬(빌드 목록 이름 또는 어드레서블 주소)의 연결은 **씬 카탈로그 에셋**이 가진다.
모든 로드 API 는 `UniTask<bool>` 을 돌려주고, `false` 는 "요청이 수행되지 않았다" 는 뜻이다.
원인(매핑 없음, 빌드 목록 누락, 중복 요청, 대상 부재)은 항상 로그로 남는다.

설계의 중심 규약은 네 가지다.

1. **입구는 두 개, 경로는 하나.** 씬 키는 `_ResolveSceneRef` 로 `SceneRef` 가 되고, 씬 이름은 `_TryResolveKeyByName` 으로 씬 키가 된 뒤 같은 길을 탄다. 이후 모든 로드는 `_LoadSceneAsync` 하나를 지난다.
2. **상태는 정적이다.** 카탈로그, 진행률, 로드 잠금이 `SceneLoader` 의 정적 필드다. 그래서 `SubsystemRegistration` 리셋 훅이 있다.
3. **동시 로드는 거부한다.** 정적 `LoadProgress` 와 Unity 의 씬 활성화가 겹치는 로드를 표현하지 못한다. 두 번째 요청은 `false` 다.
4. **정리 이벤트는 구독자 예외를 격리한다.** 구독자 하나가 던져도 나머지 정리가 끝까지 돈다.

---
---

## 파일 지도

| 파일 | 역할 |
|---|---|
| `SceneLoader.cs` | 정적 진입점. 키 · 이름 해석, 로드 · 언로드 · 재로드, 로드 가능 검사, 어드레서블 미리 받기, 진행률, 이벤트 |
| `BaseSceneManager.cs` | `SingletonBehaviour` 파사드. `Awake` 에서 `SceneLoader.Initialize`, `ISceneControl` 위임, 전환(`TransitSceneAsync`) 과 전환 잠금 |
| `ISceneControl.cs` | 씬 제어 계약. `UniTask<bool>` 반환 규약 |
| `SceneCatalogSO.cs` | 카탈로그 추상 베이스. `int` 조회 사전과 조회 API. SceneLoader · 씬 매니저가 참조하는 타입 |
| `EnumSceneCatalogSO.cs` | 카탈로그 제네릭 파생. 항목 키를 프로젝트 열거형(`TKey`)으로 저장한다. `Sync Scene Refs` 버튼 |
| `SceneRef.cs` | 씬 하나의 로드 정보(로드 경로, 씬 이름, 어드레서블 주소). 에디터에서 씬 에셋 · 어드레서블 그룹과 동기화 |
| `SceneSourceType.cs` | 로드 경로 열거형 (`BuildSettings` / `Addressable`) |

---
---

## 구조

```mermaid
flowchart TD
    subgraph Project["프로젝트"]
    K["씬 키 enum"]
    PC["MySceneCatalogSO : EnumSceneCatalogSO&lt;MySceneKey&gt;"]
    GM["게임 코드 / 파생 씬 매니저"]
    end
    subgraph HCore["HCUP.HCore Scene"]
    BSM["BaseSceneManager"]
    SL["SceneLoader (static)"]
    SC["SceneCatalogSO (abstract)"]
    EC["EnumSceneCatalogSO&lt;TKey&gt;"]
    SR["SceneRef"]
    end
    subgraph Unity
    SM["SceneManager"]
    AD["Addressables"]
    end

    K --> PC
    PC -->|상속| EC
    EC -->|상속| SC
    EC -->|"Entry { TKey Key, SceneRef Scene }"| SR
    GM -->|"(int) 키"| BSM
    BSM -->|"Awake: Initialize(releaseRef, devRef)"| SL
    SL -->|"TryResolveRef(int) / TryResolveKey(name)"| SC
    SL -->|BuildSettings| SM
    SL -->|Addressable| AD
```

- 열거형이 쓰이는 곳은 프로젝트 코드와 카탈로그 인스펙터뿐이다. HCore 의 조회 · 로드는 전부 `int` 다.
- Unity 는 열린 제네릭 타입을 필드로 받지 못하고 제네릭 클래스로 에셋을 만들지 못한다. 그래서 SceneLoader 가 쥐는 비제네릭 베이스(`SceneCatalogSO`)와, 프로젝트가 닫는 제네릭 파생(`EnumSceneCatalogSO<TKey>`)으로 나눈다.

---
---

## 카탈로그

### 저장과 조회

항목은 `Entry { TKey Key; SceneRef Scene; }` 의 목록(`entries`)으로 저장된다. 열거형은 정수로 직렬화되므로 에셋에는 키의 **정수 값**이 남는다. 목록 순서(인덱스)는 어디에도 쓰이지 않는다.

```yaml
entries:
- Key: 3            # 열거형 정수 값. 인스펙터에는 열거형 이름으로 보인다
  Scene:
    sourceType: 1   # Addressable
    sceneName: Battle
    addressKey: Battle
- Key: 9001
  Scene:
    sceneName: Tutorial
```

첫 조회 때 `_EnsureBuilt` 가 파생 클래스의 `EnumerateEntries` 로 `(int, SceneRef)` 쌍을 받아 사전 두 개를 만든다. 열거형 키는 이때 `Convert.ToInt32` 로 정수가 된다.

| 사전 | 키 → 값 | 쓰는 곳 |
|---|---|---|
| `scenes` | 씬 키 → `SceneRef` | 키 조회 (`TryResolveRef`). `SceneRef` 를 가진 유일한 사전 |
| `keysByName` | 씬 이름 → 씬 키 | 이름 조회 (`TryResolveKey`). 키를 얻은 뒤 `scenes` 에서 `SceneRef` 를 찾는다 |

- 사전은 해시 표라 키 값이 띄엄띄엄해도(0~5 다음 9001) 빈칸 없이 같은 비용으로 찾는다.
- 열거형에는 있지만 카탈로그에 항목이 없는 키는 사전에도 없다. 그 키로 요청하면 "not mapped" 에러 후 `false` 다.
- 사전은 에디터 `OnValidate` 에서만 비워진다. 런타임 중에 `entries` 를 바꿔도 반영되지 않는다.

### 항목 검사

편집 실수는 사전을 만들 때 에러 로그로 남긴다. 조용히 빼면 SceneLoader 가 "매핑 없음" 으로 오진하기 때문이다.

| 상황 | 처리 |
|---|---|
| `SceneRef` 가 비어 있음 | 에러 후 제외 |
| 씬 이름이 비어 있음 | 에러 후 제외. Addressable 항목도 씬 에셋이 필요하다 (언로드 · 활성 씬 역조회가 씬 이름을 쓴다) |
| Addressable 인데 주소가 비어 있음 | 에러 후 제외 |
| 씬 키 중복 | 에러 후 **앞 항목**을 쓴다. 밀린 항목은 이름 색인에도 넣지 않는다 |
| 같은 씬을 두 키가 가리킴 | 에러. 이름 역조회는 앞의 키를 쓴다 |

### base / override

```mermaid
flowchart TD
    Q["_ResolveSceneRef(key)"] --> B{"base 카탈로그 없음?"}
    B -->|예| X["에러, null"]
    B -->|아니오| O{"override 가 key 를 가짐?"}
    O -->|예| R1["override 의 SceneRef"]
    O -->|아니오| C{"base 가 key 를 가짐?"}
    C -->|예| R2["base 의 SceneRef"]
    C -->|아니오| X2["'not mapped' 에러, null"]
```

- 이름 → 키 해석(`_TryResolveKeyByName`)도 같은 순서(override → base)를 따른다. 그다음 위 키 경로를 탄다.
- `BaseSceneManager` 는 `UNITY_EDITOR || DEBUG` 에서만 `useDevRef` 토글과 `devRef` 를 노출하고, 켜져 있으면 `devRef` 를 override 로 넘긴다. 릴리스 빌드에서는 override 가 항상 없다.

### 에디터 동기화

`SceneRef` 는 에디터에서 씬 에셋 참조를 들고 있고, `SyncFromAsset()` 이 런타임 값을 다시 굽는다. 빌드에는 문자열(씬 이름 · 주소)만 남는다.

| 값 | 출처 | 비고 |
|---|---|---|
| `sceneName` | 씬 에셋 이름 | 모든 항목 |
| `addressKey` | 씬 에셋이 속한 어드레서블 그룹의 주소 (`FindAssetEntry(guid, true)`, 폴더째 등록도 찾음) | `Addressable` 항목만. 인스펙터에서 읽기 전용 |

- Addressable 로 설정했는데 씬이 어떤 그룹에도 없으면 경고를 남기고 기존 주소를 둔다. `BuildSettings` 항목의 주소는 건드리지 않는다.
- 동기화 시점은 카탈로그 `OnValidate` (인스펙터에서 값을 고칠 때)와 카탈로그 하단 **`Sync Scene Refs`** 버튼이다. 어드레서블 그룹에서 주소만 바꾸면 `OnValidate` 가 돌지 않으므로 버튼으로 맞춘다. 버튼은 바뀐 항목이 있으면 에셋을 dirty 로 표시한다(Undo 가능, 저장은 사용자).
- 주소 조회 코드는 `UNITY_EDITOR` · `HCUP_ADDRESSABLES` 가드 안에 있다. `HCUP.HCore.asmdef` 의 `Unity.Addressables.Editor` 참조는 플레이어 DLL 에 남지 않는다.

---
---

## 흐름

### 초기화

```mermaid
sequenceDiagram
    participant U as Unity
    participant M as BaseSceneManager
    participant L as SceneLoader

    Note over L: SubsystemRegistration: _ResetStatics (카탈로그 · 이벤트 · 진행률 · 잠금 초기화)
    U->>M: Awake
    M->>M: base.Awake(), 중복 인스턴스면 반환
    M->>L: Initialize(releaseRef, useDevRef ? devRef : null)
    L->>L: baseRef 가 null 이면 예외 (HLogger.Throw)
    L->>L: 다른 base 로 재초기화면 경고 후 교체
```

- 재초기화를 허용한다. 씬 재로드로 매니저가 바뀌면 새 카탈로그로 갈아끼운다.
- `_ResetStatics` 는 Domain Reload 를 끈 환경(Enter Play Mode Options)에서 이전 플레이의 구독자와 `isLoading = true` 고착을 지운다.

### 로드

```mermaid
sequenceDiagram
    participant C as 호출자
    participant L as SceneLoader
    participant S as SceneManager / Addressables

    C->>L: LoadSceneAsync(key, mode, onProgress, onComplete, loadingKey)
    L->>L: _ResolveSceneRef(key), 실패면 false
    L->>L: loadingKey 도 같은 규칙, 실패면 false
    L->>L: _LoadSceneAsync: 로드 중이면 에러 후 false, 아니면 잠금
    opt loadingKey 지정 (Single 에서만, Additive 면 경고 후 무시)
        L->>S: _LoadAsync(로딩 씬, Single)
    end
    L->>S: _LoadAsync(대상) : BuildSettings 는 씬 이름, Addressable 은 주소로 로드
    loop 끝날 때까지 (_ReportProgressAsync)
        L->>C: onProgress (값이 바뀔 때만), 10초 멈추면 경고
    end
    L->>C: onProgress(1), onComplete()
    L->>L: finally: LoadProgress = 0, 잠금 해제
    L->>C: OnSceneLoaded (_InvokeSafely)
```

- 이름 API 는 이름을 씬 키로 바꾼 뒤 위 경로를 탄다. 카탈로그에 없는 이름은 에러다. 빌드 목록으로 우회하지 않는다.
- 빌드 목록 경로는 `allowSceneActivation = false` 로 0.9 까지 받은 뒤 `finally` 에서 활성화한다. `onProgress` 가 던져도 씬 활성화가 멈추지 않는다.
- `SceneManager.LoadSceneAsync` 가 `null` 을 주면(빌드 목록에 없는 씬) 에러 후 `false` 다.
- 어드레서블 경로는 `activateOnLoad: false` 로 받은 뒤 활성화하고, 로드된 씬 이름이 카탈로그의 씬 이름과 같은지 확인한다.
- 진행률 루프 `_ReportProgressAsync` 는 빌드 목록 로드, 어드레서블 로드, 미리 받기가 함께 쓴다. `LoadProgress` 기록은 잠금을 가진 `_LoadSceneAsync` 만 한다(잠금 없이 도는 미리 받기가 값을 덮어쓰지 않게).

### 언로드 · 재로드 · 로드 가능 검사 · 미리 받기

| API | 동작 |
|---|---|
| `UnloadSceneAsync(key / name)` | 씬 이름으로 `SceneManager.UnloadSceneAsync`. 로드돼 있지 않거나 마지막 남은 씬이면 에러 후 `false`. 성공하면 `OnSceneUnloaded`. 로드 잠금을 보지 않는다 |
| `ReloadActiveSceneAsync(loadingKey / name)` | 로드 중이면 거부. 활성 씬 이름을 씬 키로 바꾸고 `Time.timeScale = 1` 후 Single 로드 |
| `CanLoadSceneAsync(key)` | BuildSettings 는 `Application.CanStreamedLevelBeLoaded`, Addressable 은 주소의 위치 등록 여부 |
| `GetDownloadSizeAsync(key)` | 받아야 할 바이트 수. 빌드 목록 씬 · 캐시된 번들은 0, 실패는 `null` |
| `DownloadSceneAsync(key)` | 번들을 받아 캐시에 둔다. 씬은 로드하지 않고, 로드 잠금도 쓰지 않는다 |
| `TryResolveSceneName(key)` | 씬 키의 씬 이름 |

### 이벤트

- `OnSceneLoaded` 는 대상 씬 로드가 성공했을 때만, `OnSceneUnloaded` 는 언로드가 성공했을 때만 발행한다. 로딩 씬 자체의 로드에는 발행하지 않는다.
- `_InvokeSafely` 가 구독자마다 따로 호출하고, 던진 예외는 에러로 남긴 뒤 다음 구독자로 넘어간다. `onProgress` · `onComplete` 콜백은 이 보호를 받지 않는다.

### 씬 매니저 전환

`BaseSceneManager.TransitSceneAsync(to, mode)` 는 "출발 씬을 내리고 목적 씬으로 간다" 를 한 번에 한다.

1. `_TryBeginSceneChange` 로 전환 잠금(`IsChangingScene`)을 건다. 이미 전환 중이면 거부.
2. `_CanStartTransitAsync`: 로드 중이면 거부, `CanLoadSceneAsync(to)` 가 실패하면 거부.
3. Single 은 `SceneLoader.LoadSceneAsync(to)`. Additive 는 목적 씬을 Additive 로 올리고 활성 씬으로 지정한 뒤 출발 씬을 이름으로 내린다.
4. 성공하면 `OnSceneTransited(to)` 를 발행하고, `finally` 에서 잠금을 푼다.

- 파생 매니저는 `TransitSceneAsync(int)` 를 재정의해 로더 씬을 끼우는 등의 경로를 만들 수 있다. 잠금 · 사전 검사 · 활성 씬 지정은 protected 부품(`_TryBeginSceneChange`, `_EndSceneChange`, `_CanStartTransitAsync`, `_ActivateScene`, `_RaiseSceneTransited`)으로 제공한다.

---
---

## 사용 예

```csharp
// 1) 프로젝트가 씬 키 열거형과 카탈로그 클래스를 정의한다
public enum MySceneKey : int { Title, Lobby, Game, Loading, Tutorial = 9001 }

[CreateAssetMenu(menuName = "MyGame/Scene Catalog")]
public sealed class MySceneCatalogSO : EnumSceneCatalogSO<MySceneKey> { }

// 2) 카탈로그 에셋을 만들고 항목(키 + 씬 에셋 + 로드 경로)을 채운 뒤,
//    부트스트랩 씬의 BaseSceneManager.releaseRef 에 연결한다. Awake 에서 Initialize 가 끝난다.

// 3) 전환. 열거형을 int 로 넘긴다
bool ok = await BaseSceneManager.Instance.TransitSceneAsync((int)MySceneKey.Lobby);
if (!ok) { /* 원인은 로그: 잠금 · 매핑 없음 · 빌드 목록 누락 · 주소 미등록 */ }

// 4) 로딩 씬을 끼운 Single 로드
await SceneLoader.LoadSceneAsync((int)MySceneKey.Game, LoadSceneMode.Single,
    onProgress: p => progressBar.value = p, loadingKey: (int)MySceneKey.Loading);

// 5) 정리 훅
SceneLoader.OnSceneUnloaded += _ReleaseSceneAssets;
```

---
---

## 주의할 점

### 계약

1. **키 · 이름 API 모두 `Initialize` 이후에만 쓸 수 있다.** base 카탈로그가 없으면 에러 후 `false` 다.
2. **`Initialize(null)` 은 예외를 던진다.** `BaseSceneManager.releaseRef` 를 비워 두면 `Awake` 에서 터진다.
3. **동시 로드는 거부된다.** `LoadSceneAsync` · `ReloadActiveSceneAsync` 는 로드 중이면 `false` 다. `UnloadSceneAsync` 와 `DownloadSceneAsync` 는 잠금을 보지 않는다.
4. **`loadingKey` 는 Single 에서만 동작한다.** 로딩 씬을 내리는 시점은 이 시스템이 정하지 않는다. 목적 씬 초기화를 끝낸 쪽이 내린다.
5. **`ReloadActiveSceneAsync` 는 `loadingKey` 해석 전에 `Time.timeScale` 을 1 로 바꾼다.** 로딩 키가 카탈로그에 없어 `false` 가 나도 배속은 이미 초기화돼 있다.
6. **이름 경로는 키 우선순위를 따른다.** override 가 같은 키에 다른 씬을 두면, base 쪽 씬 이름으로 요청해도 override 씬이 로드된다.
7. **열거형 값은 int 범위여야 하고, 값을 바꾸면 안 된다.** 에셋에는 정수 값이 남으므로 열거형 값을 바꾸거나 끼워 넣으면 기존 항목이 다른 키를 가리킨다.
8. **카탈로그 베이스는 에셋으로 만들 수 없다.** 프로젝트는 `EnumSceneCatalogSO<TKey>` 를 상속한 sealed 클래스를 만들어야 한다.

### 정리 대상

9. `_UnloadSceneAsync` 의 진행률 루프는 공용 루프 `_ReportProgressAsync` 를 쓰지 않고 매 프레임 보고한다. 멈춤 경고도 없다.
10. `SceneCatalogSO.TryResolve(int, out string)` 와 `SceneLoader.SetOverrideCatalog` 는 호출처가 0건이다.
11. `CanLoadSceneAsync` 는 "이미 로드된 씬" 을 거르지 않는다. 이미 로드된 씬으로 전환을 요청하면 로드 단계까지 간다.
12. `BaseSceneManager` 는 `devRef` 누락을 `Assert` 로 잡는다. 같은 성격의 검사를 `SceneLoader` 는 `HLogger` 로 처리한다.
13. `Runtime/Scene/Demo/` 폴더는 비어 있고 `Demo.meta` 만 추적된다.

---
---

## 확장 지점

| 하고 싶은 것 | 손댈 곳 |
|---|---|
| 프로젝트 씬 목록 정의 | 씬 키 열거형 + `EnumSceneCatalogSO<TKey>` 를 상속한 sealed 클래스(`CreateAssetMenu`) + 그 에셋 |
| 씬을 원격 콘텐츠로 | 카탈로그 항목을 `Addressable` 로 바꾸고 씬을 어드레서블 그룹에 넣는다. 주소는 자동으로 채워진다. 빌드 목록에서는 뺀다 |
| 개발용 씬 세트 분기 | `BaseSceneManager.useDevRef` + `devRef` (에디터 · DEBUG 전용) |
| 로드 전후 자원 정리 | `SceneLoader.OnSceneLoaded` / `OnSceneUnloaded` 구독 |
| 로딩 화면 연출 | `onProgress` 콜백 또는 `SceneLoader.LoadProgress` 폴링 |
| 전환 경로 바꾸기 (로더 씬 등) | `BaseSceneManager` 상속 후 `TransitSceneAsync(int)` 재정의, protected 전환 부품 사용 |
| 미리 받기 | `GetDownloadSizeAsync` 로 크기 확인 후 `DownloadSceneAsync` |

변경 이력은 [HCore README](../README.md) 의 히스토리 절에 있다.
