# HCUP.HAudio

> 어셈블리: `HCUP.HAudio` (`Runtime/HCUP.HAudio.asmdef`, rootNamespace `HAudio`)
> 의존: `UniTask`, `Unity.Addressables`, `HCUP.HResource`, `HCUP.HCore`, `HCUP.HUtil`, `HCUP.HUI`, `HCUP.HInspector`, `HCUP.HDiagnosis`, `HCUP.HCollection`
> 동반 어셈블리: `HCUP.HAudio.Editor`(카탈로그 편집·생성·진단. 열거형 생성기 골조는 `HCUP.HUtil.Editor`)

---

## 요약

HAudio 는 **`int uid` (생성된 `AudioClips` enum 값) 하나로 오디오를 지목하는 재생 계층**이다. uid 가 카탈로그 엔트리를 거쳐 로드 키로
번역되는 과정과, 그 에셋의 수명을 누가 붙잡고 있는지를 추적하는 일은 전부 이 어셈블리 안에서
끝나고, **실제 로드·캐시·해제는 `HCUP.HResource` 의 `AssetProvider<string, AudioClip>` 에 위임**한다.

설계의 중심에 세 가지 규약이 있다.

1. **재생은 로드하지 않는다.** `Play*` 계열은 이미 메모리에 있는 클립만 재생한다. 없으면 조용히
   실패하고(에디터에서는 스택 트레이스 경고) 로드를 시작하지 않는다. 로드는 `Prewarm*` 의 몫이다.
2. **해제는 소유자(owner) 단위다.** `AudioClipRepository` 는 생성자에서 `AudioManager` 컴포넌트를 소유자로 한 번 받아 모든 점유를 그 이름으로 잡고, `AudioManager.OnDestroy` 에서 그 소유자의 점유를 한 번에 반납한다.
3. **식별자는 `int uid` 하나다.** 카탈로그는 이름 문자열을 저장하지 않고, 엔트리마다 클립 참조 (`AssetReferenceAudioClip`) 와 Resources 경로를 가진다. 카탈로그와 무관한 이름 (Addressables 주소) 로드는 `IAudioClipRepository` 의 주소 진입점에만 있다. `AudioMajorCategory` 는 에디터 전용 분류 라벨이라 빌드에 들어가지 않고 로드에 관여하지 않는다.

---

## 파일 지도

| 경로 | 역할 |
|---|---|
| `AudioManager.cs` | 런타임 진입점. prewarm/release/play/volume. `SingletonBehaviour<AudioManager>` |
| `AudioManager.Preview.cs` | 에디터 진단용 스냅샷 생성 + preview 추적 상태 (partial) |
| `AudioClipManagerSnapshot.cs` | 진단 창·Odin 인스펙터에 넘길 DTO |
| `Repository/IAudioClipRepository.cs` | 조회·로드·prewarm·release 계약 |
| `Repository/AudioClipRepository.cs` | **uid → load key 번역** (uid 캐시) + `AssetProvider` 위임 |
| `Catalog/AudioCatalogRegistry.cs` | 활성 카탈로그 집합과 **uid→Entry 인덱스**, 참조 카운트 |
| `Core/AudioCatalogSO.cs` | 데이터 원본. `Entry` 정의 (uid · path · 클립 참조) |
| `Core/AudioCatalogPolicySO.cs` | 폴더 → 카테고리 매핑 규칙 (에디터 생성기용) |
| `Enum/AudioMajorCategory.cs` | BGM / SFX / UI / Voice - 카탈로그 분류 라벨 |
| `AddOn/AudioSpatialPool.cs` | 3D 원샷 재생용 `AudioSource` 풀 |
| `AddOn/SfxView.cs` | 카탈로그 묶음 직렬화 컨테이너 + 에디터 이름 미리보기 (참조 파일 이름) |
| `AddOn/SfxAgent.cs` | 오브젝트 수명에 맞춘 prewarm/release + 재생 프록시 |
| `AddOn/BaseSfxAddon.cs` | 클릭 사운드 공통 필드 (`overrideClickUid`, 0 이면 오버라이드 없음) + 추상 `_HandleClick` |
| `AddOn/ButtonSfxAddon.cs` | `DelegateButton.OnPointUp` 배선. 오버라이드 uid 가 있으면 `PlayUI(uid)`, 없으면 `PlayClick()` |
| `AddOn/ToggleSfxAddon.cs` | `Toggle.onValueChanged` 배선 (on 일 때만) |

---

## 계층 구조

```mermaid
flowchart TD
    subgraph 호출측
    A["게임 코드 / SfxAgent / *SfxAddon"]
    end
    subgraph HAudio
    B["AudioManager"]
    C["IAudioClipRepository<br/>AudioClipRepository"]
    D["AudioCatalogRegistry"]
    E["AudioCatalogSO"]
    F["AudioSpatialPool"]
    end
    subgraph HResource
    G["AssetProvider&lt;string, AudioClip&gt;"]
    H["MemoryAssetCache"]
    I["Resources / Addressable Loader"]
    end
    subgraph Unity
    J["AudioSource ×4"]
    K["AudioMixer"]
    end

    A -->|"uid"| B
    B -->|"prewarm / release / 조회"| C
    C -->|"uid → Entry"| D
    D -->|"등록·참조카운트"| E
    C -->|"load key"| G
    G --> H
    G --> I
    B -->|"AudioClip"| J
    B -->|"AudioClip"| F
    B -->|"dB"| K
```

**책임 경계가 갈리는 지점은 `AudioClipRepository` 하나다.** 위쪽(AudioManager)은 uid 만 알고,
아래쪽(AssetProvider)은 load key 만 안다. 그 사이의 번역이 리포지토리의 존재 이유다.

---

## 데이터 모델

`AudioCatalogSO` 가 유일한 데이터 원본이고, `Entry` 하나가 클립 하나를 서술한다.

```csharp
// Core/AudioCatalogSO.cs - Entry
[Serializable]
public sealed class Entry {
    [SerializeField] AudioMajorCategory major;           // 에디터 전용 (#if UNITY_EDITOR) 분류 라벨. 키가 아니다
    [SerializeField] int uid;                            // 런타임 신원. 파일 이름의 FNV 해시 = AudioClips enum 값
    [SerializeField] string path;                        // Resources 모드 전용 전체 로드 경로 (확장자 없음)
    [SerializeField] AssetReferenceAudioClip clipReference;  // Addressable 모드 로드 참조. 키는 GUID
}
```

**카탈로그는 이름 문자열을 저장하지 않는다.** 에디터에서 보이는 이름은 참조가 가리키는 파일 이름이다 (`Entry.EditorClipName`, 저장 안 함). `uid` 는 카탈로그 Search 가 그 파일 이름의 해시로 채운다. 클립 참조 타입은 `HResource.Provider.AssetReferenceAudioClip` 이다. `major` 는 에디터 전용이며 정렬·검색·폴더 추론에만 쓰인다.

### load key 로의 번역

uid 는 레지스트리에서 엔트리를 찾고, 모드에 따라 키가 정해진다. 분기는 이것 하나다.

```mermaid
flowchart TD
    U["uid 입력"] --> C{"loadKeyByUid 캐시"}
    C -->|히트| K["캐시된 키 (빈 키면 실패)"]
    C -->|미스| R{"registry 에 Entry 가 있나"}
    R -->|없음| X["실패 - false"]
    R -->|있음| M{"LoadMode"}
    M -->|Resources| RK["entry.Path 그대로"]
    M -->|Addressable| AK["clipReference.ToAssetKey() = GUID"]
    RK --> S["캐시에 저장 (실패면 오류 1회 + 빈 키 저장)"]
    AK --> S
```

**참조 검사는 uid 당 한 번이다.** `RuntimeKeyIsValid` 가 호출마다 GUID 를 파싱하므로, 첫 해석 때만 부르고 결과를 `loadKeyByUid` 에 둔다. 참조가 비었거나 GUID 가 잘못되면 그때 한 번 오류를 남기고 빈 키를 캐시한다 (`AudioClipRepository._ResolveReferenceLoadKey`). 카탈로그 프리웜 · 해제도 같은 캐시로 키를 얻어 uid 재생 경로와 점유 키가 같다.

**Addressables 그룹은 GUID 를 카탈로그에 넣어야 한다** (Include GUIDs in Catalog). 주소는 무엇이든 된다. 카탈로그 Search 가 GUID 미포함 그룹을 에러로 막는다.

**주소 진입점** (`TryGetByAddress` · `GetOrLoadByAddressAsync` · `PrewarmAddressAsync` · `ReleaseByAddress`) 은 카탈로그를 보지 않고 받은 문자열을 그대로 키로 쓴다. 같은 클립을 uid 와 주소로 각각 부르면 서로 다른 키로 점유된다.

### Resources 루트 (`resourcesRoot`)

`AudioManager` 에 `resourcesRoot` 직렬화 필드가 있다 (`AudioManager.cs:68`, 공개 속성 `ResourcesRoot` 는 `:100`). `[HShowIf(nameof(loadMode), AssetLoadMode.Resources)]` 라 Load Mode 가 Resources 일 때만 인스펙터에 보인다.

**아직 위 번역에 쓰이지 않는다.** 엔트리 `path` 는 Resources 기준 전체 로드 경로라, 지금 루트를 붙이면 두 번 붙는다.

---

## 흐름 1 - 초기화

```mermaid
sequenceDiagram
    participant U as Unity
    participant AM as AudioManager
    participant REG as AudioCatalogRegistry
    participant REPO as AudioClipRepository
    participant F as AssetProviderFactory

    U->>AM: Awake
    AM->>AM: base.Awake - 중복 인스턴스면 여기서 종료
    AM->>AM: _BuildRepository
    Note over AM: Mixer·AudioSource·spatialPool null 검사 후 로그
    AM->>REG: new AudioCatalogRegistry
    AM->>REPO: new AudioClipRepository(loadMode, registry, this)
    Note over REPO: owner = AudioManager 컴포넌트. 이후 모든 점유가 이 소유자로 잡힌다
    REPO->>F: CreateResources / CreateAddressable - provider 주입이 없을 때만
    F-->>REPO: IAssetSource
    U->>AM: Start
    AM->>AM: _CheckPlayerPrefs - 볼륨 + 기본 클릭 uid 복원
```

`_BuildRepository` 의 null 검사는 `Assert` 가 아니라 `HLogger.Error` 다. Assert 는 릴리즈
빌드에서 통째로 제거되므로, 인스펙터 배선 누락은 릴리즈에서도 드러나야 한다는 판단이다
(`AudioManager.cs:203`).

---

## 흐름 2 - Prewarm → Play

이 시스템을 이해하는 핵심이다. **두 흐름은 완전히 분리되어 있고, 서로를 기다리지 않는다.**

```mermaid
sequenceDiagram
    participant C as 호출자
    participant AM as AudioManager
    participant REPO as AudioClipRepository
    participant REG as AudioCatalogRegistry
    participant AP as AssetProvider
    participant SRC as AudioSource

    rect rgb(240, 248, 255)
    Note over C,AP: ① Prewarm - 비동기, 로드를 실제로 수행한다
    C->>AM: await PrewarmCatalog(catalog)
    AM->>AM: _TrackPrewarmAsync - 진행 중 건수 +1
    AM->>REPO: PrewarmCatalogAsync(catalog)
    REPO->>REG: RegisterCatalog(catalog)
    REG->>REG: Entry 를 uid 로 인덱싱, refCount = 1
    loop catalog.Entries
        REPO->>REPO: _GetOrCacheLoadKey(entry) - uid 캐시 (참조 GUID / path)
        REPO->>AP: GetAsync(owner, loadKey, LoadMode, fetchMode)
    end
    AP-->>REPO: AudioClip - 캐시 등록 + owner 점유
    end

    rect rgb(255, 250, 240)
    Note over C,SRC: ② Play - 동기, 조회만 한다
    C->>AM: Play(uid)
    AM->>REPO: TryGet(uid, out clip)
    REPO->>REPO: loadKeyByUid 캐시 (미스면 REG.TryGetEntry 후 저장)
    REPO->>AP: TryGet(loadKey)
    alt 캐시 히트
        AP-->>AM: clip
        AM->>SRC: sfxAudio.PlayOneShot(clip)
    else 미스
        AM-->>C: 무음 - 에디터에서만 StackTraceError
    end
    end
```

`Play` 계열이 로드를 트리거하지 않는 것은 **의도된 제약**이다. 재생 시점의 프레임 스파이크와
"소리가 한 박자 늦게 나는" 문제를 구조적으로 없애는 대신, 호출자에게 prewarm 책임을 지운다.

```csharp
// AudioManager.TryGetLoadedClip(int) - 조회 실패는 조용하다. 에디터에서만 시끄럽다.
protected bool TryGetLoadedClip(int uid, out AudioClip clip) {
    clip = null;
    if (clipRepository == null) { HLogger.Error("[AudioManager] clipRepository is null."); return false; }
    if (clipRepository.TryGet(uid, out clip) && clip) return true;
#if UNITY_EDITOR
    HDebug.StackTraceError($"[AudioManager] Clip not loaded yet. Prewarm required. uid={uid}", 10);
#endif
    clip = null;
    return false;
}
```

---

## 흐름 3 - 참조 카운트와 해제

해제는 **두 겹의 참조 카운트**를 통과해야 실제로 일어난다. 카탈로그 단위(레지스트리)와
에셋 단위(HResource 캐시의 owner 점유)다.

```mermaid
flowchart TD
    A["ReleaseCatalog(catalog)"] --> B["AudioClipRepository.ReleaseCatalog"]
    B --> C["AudioCatalogRegistry.ReleaseCatalog"]
    C --> D{"catalog refCount"}
    D -->|"1 초과 - 감소만"| E["아무것도 해제하지 않는다"]
    D -->|"1 → 0"| F["catalogRefTable 에서 제거"]
    F --> G["Entry 별 EntrySlot.Release"]
    G --> H{"EntrySlot refCount 가 0 인가"}
    H -->|"아니오 - 다른 카탈로그가 같은 uid 를 공유"| I["인덱스 유지"]
    H -->|예| J["removedEntries 에 수집"]
    J --> K["각 Entry → uid 캐시의 load key (프리웜과 같은 키)"]
    K --> L["AssetProvider.Release(owner, loadKey)"]
    L --> M["HResource owner 점유 감소 → 0 이면 실제 언로드"]
```

**같은 uid 를 두 카탈로그가 공유하는 경우**를 `EntrySlot` 이 처리한다. 카탈로그 A 를 내려도
카탈로그 B 가 그 uid 를 붙잡고 있으면 인덱스도 에셋도 살아남는다. 공유하는 두 엔트리는 uid · path · 참조 GUID 가 같아야 한다 (`_AssertEquivalentEntry`).

```csharp
// Catalog/AudioCatalogRegistry.cs:22-39
sealed class EntrySlot {
    public AudioCatalogSO.Entry Entry { get; private set; }
    public int RefCount { get; private set; }
    public EntrySlot(AudioCatalogSO.Entry entry) { Entry = entry; RefCount = 1; }
    public void Retain() { RefCount++; }
    public int Release() { if (RefCount > 0) RefCount--; return RefCount; }
}
```

### 매니저 수명 종료

```mermaid
sequenceDiagram
    participant U as Unity
    participant AM as AudioManager
    participant REPO as AudioClipRepository
    participant AP as AssetProvider
    participant LM as AssetLeashManager

    U->>AM: OnDestroy
    AM->>AM: isDestroyed = true - 이후 prewarm 요청은 경고 후 무시
    alt 진행 중 prewarm 없음
        AM->>REPO: ReleaseAll() + Dispose()
    else 진행 중 prewarm 있음
        AM->>AM: _DisposeRepositoryAfterPrewarmAsync - 최대 600 프레임 대기
        AM->>REPO: ReleaseAll() + Dispose()
    end
    REPO->>AP: ReleaseOwner(owner)
    AP->>LM: Reclaim(owner)
    LM->>LM: 이 매니저가 점유한 전 key 반납
    Note over AP: 마지막 점유였던 key 는 OnAssetRemoved → 로더 핸들 해제로 이어진다
    Note over LM: 지문 폐기와 NotifyReleased 는 AssetLeashManager 안에서 일어난다
    REPO->>AP: Dispose() - 저장소가 만든 기본 provider 일 때만
    AM->>AM: base.OnDestroy - static instance 해제
```

카탈로그를 몇 개 붙잡고 있었든 **`OnDestroy` 한 번으로 전부 정리된다.** 개별 `ReleaseCatalog` 호출을 빠뜨려도 매니저 파괴 시점에 누수가 남지 않는 이유다. 폐기를 prewarm 완료 뒤로 미루는 이유는, 곧바로 폐기하면 await 중인 prewarm 이 뒤늦게 캐시에 등록돼 로더 핸들이 남기 때문이다 (`AudioManager.cs:139-155`). 600 프레임 안에 끝나지 않으면 경고를 남기고 그대로 폐기한다.

---

## 흐름 4 - SfxAgent 의 수명 결합

`SfxAgent` 는 "이 오브젝트가 살아 있는 동안만 이 카탈로그들이 메모리에 있으면 된다" 를 표현한다.

```mermaid
sequenceDiagram
    participant U as Unity
    participant AG as SfxAgent
    participant AM as AudioManager

    U->>AG: Start
    AG->>AM: PrewarmSfxView(preloadCatalogs)
    Note over AG: prewarmTask 에 UniTask 를 보관한다
    U->>AG: OnDestroy
    AG->>AG: await prewarmTask
    Note over AG: ⚠ 완료를 기다리지 않고 해제하면<br/>등록이 뒤늦게 도착해 refCount 가 영구 잔류한다
    AG->>AM: ReleaseSfxView(preloadCatalogs)
```

```csharp
// AddOn/SfxAgent.cs:74-80
private async UniTaskVoid _ReleaseViewsAfterPrewarm() {
    // prewarm 이 in-flight 인 채로 release 가 먼저 실행되면 등록이 뒤늦게 도착해
    // registry refCount 가 영구 잔류한다 - 완료를 기다린 뒤 해제한다.
    await prewarmTask;
    if (!AudioManager.HasInstance) return;
    AudioManager.Instance.ReleaseSfxView(preloadCatalogs);
}
```

이 주석이 가리키는 것은 **fire-and-forget prewarm 과 동기 release 의 경쟁**이다. 짧게 살다
사라지는 오브젝트(팝업, 이펙트)에서 실제로 발생하던 누수라, 같은 패턴을 다른 곳에서 쓸 때도
같은 방어가 필요하다.

---

## 재생 채널

재생 API 는 `int uid` 만 받는다 (`StopBGM` / `PlayClick` 제외). 게임 코드는 생성된 `AudioPlay.PlayUI(AudioClips.X)` 로 부른다.

| API | 출력 | 비고 |
|---|---|---|
| `Play(uid)` | `sfxAudio.PlayOneShot` | 2D 효과음 |
| `PlayUI(uid)` | `uiAudio.PlayOneShot` | UI 효과음 |
| `PlayVoice(uid)` | `voiceAudio` 교체 재생 | 재생 중인 대사를 멈추고 새 대사 |
| `PlayClick()` | `PlayUI(기본 클릭 uid)` | `SetGlobalClickUid` 로 지정하고 0 이면 무동작 |
| `Play3D(uid, Transform)` | `AudioSpatialPool.PlayAt` | 부모를 바꾸지 않고 매 프레임 타깃 위치를 따라간다. 타깃이 파괴되면 마지막 위치에서 끝까지 재생 |
| `Play3D(uid, Vector3)` | `AudioSpatialPool.PlayAt` | 월드 좌표 고정 |
| `PlayBGM(uid, ignoreSameClip)` | `bgmAudio.clip` 교체 후 `Play` | 같은 클립 재생 중이면 기본 무시 |
| `StopBGM(fadeOut)` | 볼륨 램프 후 `Stop` | `Time.unscaledDeltaTime` 기준 |

`AudioSpatialPool` 은 `ComponentPool<AudioSource>` 위에 얹은 원샷 풀이다. 반납 시점을 타이머가 아니라 **`isPlaying` 감시**로 잡기 때문에, 외부에서 `Stop` 하거나 씬이 바뀌어도 소스가 새지 않는다. 풀이 파괴되면 취소 토큰이 감시를 끊고, 외부에서 파괴된 소스는 `_Release` 가 반납 대신 장부에서만 지운다.

```csharp
// AddOn/AudioSpatialPool.cs:161-170
try {
    // 종료 감시 : isPlaying 기준, 강제 Stop/씬 전환에도 안전
    await UniTask.WaitUntil(() => !audio || !audio.isPlaying, PlayerLoopTiming.Update, token);
}
catch (OperationCanceledException) {
    // 풀 파괴로 취소. 장부 정리는 finally 가 맡는다.
}
finally {
    _Release(audio);
}
```

---

## 볼륨

볼륨은 **믹서에 쓰고, PlayerPrefs 에서 읽는다.** 두 저장소가 분리되어 있다.

```mermaid
flowchart LR
    S["SetSfxVolume(v, save)"] --> D["_ToDecibel - log10(v)*20, 하한 -80dB"]
    D --> M["audioMix.SetFloat('SFXVolume', db)"]
    S -->|"save == true 일 때만"| P["PlayerPrefs 'Audio.SFX' = Clamp01(v)"]
    G["GetSfxVolume01()"] --> P2["PlayerPrefs 에서 읽는다"]
    P2 -.->|"⚠ 믹서 실측값이 아니다"| G
```

노출 파라미터 이름(`MasterVolume` / `SFXVolume` / `UIVolume` / `BGMVolume`)은 상수로 고정되어
있으므로, **AudioMixer 애셋에 같은 이름으로 파라미터를 Expose 해 두어야 한다**
(`AudioManager.cs:38-41`).

---

## 식별자 체계

키는 **`int uid` 하나**다. `AudioManager` 의 재생 API, `AudioClipRepository._TryBuildLoadKey(int)`, `AudioCatalogRegistry` 의 uid 인덱스가 이 축이다. 조회는 `loadKeyByUid` 캐시에 히트하면 문자열을 만지지 않는다. uid 는 `Entry.Uid` 필드에서 오고, 0 이면 레지스트리가 오류를 남기고 등록하지 않는다. `AudioClips` enum 은 이 모듈에 없다. Enum Generator 가 사용처 어셈블리에 생성하고 (멤버 이름 = 참조 파일 이름, 값 = 그 이름의 해시), 생성된 `AudioPlay.Play(AudioClips)` 는 `AudioManager.Instance.Play((int)id)` 로 이어진다.

```mermaid
flowchart LR
    subgraph 저작["카탈로그 저작 - 에디터"]
    F["AudioClip 에셋"] --> G["AudioCatalogGeneratorPanel"]
    G -->|"파일 이름 해시"| T["uid"]
    G -->|"GUID"| A["clipReference"]
    G -->|"폴더 추론"| M["AudioMajorCategory"]
    G -->|"Resources 경로"| P2["path"]
    end
    subgraph 런타임
    T --> R["AudioClipRepository"]
    A -->|"Addressable"| R
    P2 -->|"Resources"| R
    R --> L["load key"]
    M -.->|"관여하지 않는다"| L
    end
```

`AudioMajorCategory` 는 남아 있지만 **로드 경로에 들어가지 않는다.** 카탈로그 창의 정렬·검색,
생성기의 폴더 추론, 드롭다운 라벨(`AudioClipDropdownSource`), 레지스트리의 등가성 검사에 쓰인다.

## 에디터 도구 (`HCUP.HAudio.Editor`)

| 창 | 메뉴 | 용도 |
|---|---|---|
| `SoundToolsWindow` | HCUP/Audio/Sound Catalog Editor · Generator · Sound Clip Enum Generator | 아래 3개 패널을 탭으로 묶은 호스트 창 |
| ├ `AudioCatalogEditorPanel` | (Sound Catalogs 탭) | 기존 카탈로그 Entry 표시. 직접 편집은 클립 참조 뿐이고 path 는 버튼으로 역산, 이름은 참조 파일 이름, major 는 읽기 전용, uid 는 미노출. **생성은 못 한다** |
| ├ `AudioCatalogGeneratorPanel` | (Catalog Generator 탭) | Catalog 칸 (비면 새로 만듦, 넣으면 고침) + Source Folders + Extra Clips 로 Search. uid = 파일 이름의 해시, 참조 = 클립 GUID, path = Resources 경로. Addressables 그룹의 GUID 포함 여부를 검사한다 |
| └ `AudioClipEnumPanel` | (Enum Generator 탭) | 고른 카탈로그로 AudioClips enum (카탈로그마다 #region, 덧붙이기) + 정적 재생 클래스 `AudioPlay` 생성 (`AudioPlay.PlayUI(AudioClips.X)`). 출력 위치 · 네임스페이스는 기존 `AudioClips.g.cs` 에서 읽는다 |
| `AudioClipDiagnosticsWindow` | HCUP/Audio/Sound Data Diagnostics | **Play Mode 전용.** uid 별 로드 여부 실시간 확인 (이름은 참조 파일 이름) |
| `EditorAudioPreview` | (내부) | `UnityEditor.AudioUtil` 리플렉션 래퍼 - 에디터 미리듣기 |
| `AudioClipEnumGenerator` | (내부) | 오디오 규칙만 맡는다. 카탈로그에서 `(참조 파일 이름, 이름 해시, 경로와 guid, 카탈로그 이름 region)` 원본을 수집하고 `AudioPlay.g.cs` 본문을 만든다. 검증·충돌 판정·enum 본문·BOM 저장은 `HCUP.HUtil.Editor` 의 `EnumGeneratorCore` |
| `AudioClipDropdownSource` | (내부) | `[HDropdown(AudioCatalogSO.DROPDOWN_SOURCE_ID)]` 항목 공급자. 라벨은 생성된 `AudioClips` 이름 (`{첫 '_' 앞}/{이름}`), 값은 uid |

진단 창은 `AudioManager.CreateSnapshot()`(`AudioManager.Preview.cs`)이 만든
`AudioClipManagerSnapshot` 을 표시한다. uid 를 올리는 경로는 `PrewarmToken(uid)` 와 카탈로그 단위
API(`_TrackPreviewCatalog` 가 Entry uid 를 전부 등록) 두 갈래다. 재생 API 는 아무것도
남기지 않으므로 프리웜하지 않은 `PlayClick()` uid 는 목록에 나타나지 않는다. 로드 여부는 재생과 같은 `TryGet(uid)` 로 본다.

---

## 사용 예

```csharp
// 1) 씬 진입 시 - 카탈로그 단위 preload
await AudioManager.Instance.PrewarmCatalog(uiCatalog);

// 2) 재생 - 조회만 한다. prewarm 이 끝나 있어야 한다
AudioPlay.PlayUI(AudioClips.Click);              // 생성 코드. AudioManager.Instance.PlayUI((int)id)
AudioPlay.Play3D(AudioClips.Explosion, transform);
AudioPlay.PlayBGM(AudioClips.Dungeon);

// 3) 씬 이탈 시 - 카탈로그 반납 (생략해도 매니저 파괴 시 회수된다)
AudioManager.Instance.ReleaseCatalog(uiCatalog);
```

오브젝트 수명에 묶고 싶으면 `SfxAgent` 를 붙이고 `SfxView` 에 카탈로그를 넣는 편이 낫다 -
`Start`/`OnDestroy` 배선과 in-flight 경쟁 방어가 이미 되어 있다.

---

## 주의할 점

읽으면서 확인한 사실들이다. 대부분은 설계 의도지만, 몇 개는 정리 대상이다.

### 계약

1. **`Play*` 는 로드하지 않는다.** prewarm 없이 호출하면 무음이고, 릴리즈 빌드에서는 로그조차
   남지 않는다 (`AudioManager._TryGetLoadedClip` 의 진단이 `#if UNITY_EDITOR`).
2. **uid 재생은 카탈로그 등록이 필수다.** 미등록 uid 는 레지스트리 조회에 실패해 `false` 로 끝난다 (`AudioClipRepository._TryBuildLoadKey(int)`).
   Resources 모드는 엔트리 `path` 가 비면, Addressable 모드는 클립 참조가 비거나 GUID 가 잘못되면 오류를 한 번 남기고 그 uid 를 빈 키로 캐시한다.
3. **`Release(uid)` 는 캐시나 레지스트리에 키가 있어야 동작한다.** 카탈로그를 내리면 그 uid 의 캐시도 지워지므로 이후 `Release(uid)` 는 `false` 다.
4. **`GetXVolume01()` 은 믹서가 아니라 PlayerPrefs 를 읽는다** (`AudioManager._GetLocalMixerVolume01`).
   `SetXVolume(v, save: false)` 로 바꾸면 게터와 실제 믹서 상태가 어긋난다. 시작 시
   `_CheckPlayerPrefs` 가 prefs 값으로 믹서를 맞추므로 초기 상태는 일치한다.

### 정리 대상

5. **`bgmAltAudio` 는 직렬화만 되고 이 패키지 코드는 그 필드를 읽지 않는다** (`AudioManager.cs:91`). private 필드라 외부에서도 쓸 수 없다. 크로스페이드용으로 예약된 슬롯으로 보이나(추론) 그 경로가 없다.
6. **`PrewarmToken(int)` · `ReleaseToken(int)` 는 이름만 옛 표기다.** 생성 코드 `AudioPlay` 가 이 이름을 부르므로 유지한다.
7. **`resourcesRoot` 는 직렬화·표시만 되고 load key 번역에 쓰이지 않는다** (`AudioManager.cs:68`). 위 "Resources 루트" 절 참조.

### 진단이 릴리즈에서 사라지는 지점

8. `AudioCatalogRegistry` 는 `UnityEngine.Assertions.Assert` 를 광범위하게 쓴다.
   Assert 는 릴리즈에서 제거되므로, 그 뒤의 런타임 가드
   (`if (!catalog) return 0;`, uid 0 오류 로그)가 실제 방어선이다. 같은 uid 의 동등성 검사 (`_AssertEquivalentEntry`) 는 Assert 라 릴리즈에서 빠진다.

### 저작

9. **파일 이름을 바꾸면 uid 가 달라진다.** 참조는 GUID 를 따라가므로 에디터 이름은 새 이름이 되지만 저장된 uid 는 옛 이름의 해시다. Search 는 그런 엔트리를 제거 확인 창에 uid 로 보이고, Enum Generate 는 다시 Search 하라는 에러를 낸다.
10. **카탈로그 창의 Update(참조에서 path 역산)는 uid 를 다시 채우지 않는다** (`AudioCatalogSO.EditorUpdatePathsFromClips`). uid 를 맞추려면 카탈로그를 생성기로 다시 Search 한다.
11. **enum 생성 출력 폴더가 HCUP 패키지 안이면 생성이 실패한다** (`EnumGeneratorCore.TryValidateOutput`, `HCUP.HUtil.Editor`). 생성물은 프로젝트별 산출물이라 게임 코드 폴더에 둔다.

---

## 확장 지점

| 하고 싶은 것 | 손댈 곳 |
|---|---|
| 로더 교체 (테스트 목킹 포함) | `AudioClipRepository` 생성자의 `assetProvider` 파라미터 - 기본값 대신 주입 |
| 새 재생 채널 (예: Voice) | `AudioManager` 에 `AudioSource` 추가 + 믹서 노출 파라미터 상수 추가 |
| 카탈로그 자동 생성 규칙 변경 | `AudioCatalogPolicySO` 의 `FolderMidMapping` + 생성기의 `_InferMajor` |
| 3D 재생 기본값 (감쇠·거리) | `AudioSpatialPool` 의 `[HTitle("3D Audio Settings")]` 필드군 |
| 클릭음 정책 | `BaseSfxAddon` 상속 후 `_HandleClick` 오버라이드 |
| 열거형 생성 공통 규칙 (출력 검증 · 충돌 · 본문) | `HCUP.HUtil.Editor` 의 `EnumGeneratorCore` 와 `BaseEnumGeneratorPanel` 훅 |

---

## 히스토리

### 2026-12-10 :: token 제거, 클립 참조 (AssetReference) 로 로드

- 이전: 엔트리는 `token` (파일 이름) 과 에디터 전용 `editorClip` 을 가졌다. Addressable 키는 token (주소 = 파일 이름 강제), Resources 키는 `{path}/{token}` 이었다. `AudioManager` 와 저장소에 string token 재생 · 프리웜 · 해제 API 와 레지스트리 token 인덱스가 있었다.
- 현재: 엔트리는 uid · path (Resources 전체 경로) · `AssetReferenceAudioClip` 을 가진다. Addressable 키는 참조 GUID, Resources 키는 path 다. token API 와 token 인덱스는 없고, 카탈로그와 무관한 주소 진입점만 저장소에 남았다. 에디터 이름은 참조 파일 이름이다.
- 기존 카탈로그 에셋은 Catalog Generator 에서 다시 Search 해야 참조와 path 가 채워진다.

### 2026-10-03 :: 열거형 생성기 슈퍼클래스 파생 전환, `resourcesRoot` 추가

- 이전: enum 생성의 화면 골조 · 검증 · 충돌 판정 · 본문 · 파일 쓰기가 전부 `HCUP.HAudio.Editor` 안에 있었다.
- 현재: 그 공통부는 `HCUP.HUtil.Editor` 의 `EnumGeneratorCore` · `BaseEnumGeneratorPanel` · `BaseEnumGeneratorSettingsSO` 로 옮겨졌고, 오디오 파생은 수집과 PlayExtensions 만 맡는다. 출력 폴더 HCUP 밖 검사가 추가됐다.
- 현재: `AudioManager.resourcesRoot` 가 추가돼 `AudioManager.cs` 의 인용 라인이 이동했다 (`:203`, `:409-426`, `:139-155`, `:91`).

### 2026-09-07 :: 상위 `HAudio/README.md` 갱신

- 이전: 상위 폴더 README 가 `Runtime/New` / `Runtime/Legacy` 구조를 서술해 낡아 있었고, 이 문서의 "정리 대상" 에 항목으로 올라 있었다.
- 현재: 상위 README 의 IMPORTANT 블록이 현행 구조를 서술하도록 갱신돼 항목을 닫았다.

### 2026-08-05 :: `*.Uid.cs` 제거로 바뀐 동작

- 이전: uid 축 코드가 `*.Uid.cs` 파일들로 분리돼 있었다 (개수는 이 저장소에 삭제 이력이 없어 상류에서 확인). 생성기는 `{uid}_{이름}.wav` 형식 파일만 발굴했다 (`_TryParseUid` 가 실패하면 스킵). `AudioCatalogPolicySO` 에 `UidRange` / `TryGetUidRange` / `OnValidate` 가 있었다.
- 현재: `*.Uid.cs` 파일은 없고 uid 축은 본 파일들 안에 남아 있다. 생성기는 루트 아래 모든 `AudioClip` 을 발굴한다. token 규칙(파일명에서 확장자 제거)은 그대로라 기존 파일의 token 값은 변하지 않는다. 정책 SO 의 uid 범위 API 는 제거됐고, 기존 정책 에셋의 `uidRanges` YAML 블록은 읽히지 않고 남는다 - 에셋을 한 번 저장하면 정리된다.
