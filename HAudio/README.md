# HAudio - 패키지 카드

> 모듈: `HAudio/` · 소스 25파일 · `package.json` v1.0.0 (`com.hohong123.haudio`)
> 구성 어셈블리 2개
> 코드 문서: **[Runtime README](Runtime/README.md)**

---

## 이 패키지가 담는 것

**`int uid` (생성된 `AudioClips` enum 값) 하나로 오디오를 지목하는 재생 계층.** uid 를 카탈로그 엔트리의 로드 키로 번역하고 그
에셋을 누가 붙잡고 있는지 추적하는 일까지가 이 모듈의 범위이고, 실제 로드·캐시·해제는
`HResource` 의 `AssetProvider` 에 위임한다.

| 폴더 | 파일 | 담는 것 |
|---|---|---|
| `Runtime` (루트) | 3 | `AudioManager` + 진단용 partial + 스냅샷 DTO |
| `Runtime/Repository` | 2 | **uid → load key 번역** (참조 GUID 또는 Resources 경로). 이 모듈의 책임 경계 |
| `Runtime/Catalog` | 1 | 활성 카탈로그 집합과 uid 인덱스, 참조 카운트 |
| `Runtime/Core` | 2 | 카탈로그 SO + 생성 정책 SO |
| `Runtime/AddOn` | 6 | 3D 원샷 풀, 오브젝트 수명 결합 에이전트, 버튼·토글 클릭음 |
| `Runtime/Enum` | 1 | 분류 라벨 (로드 경로에 관여하지 않는다) |
| `Editor` | 9 | 카탈로그 편집·생성·미리듣기·진단 창, enum 생성기(`HCUP.HUtil.Editor` 의 `BaseEnumGeneratorPanel` 파생), 저작 설정 |
| `Samples~/Sound` | 1 | uid 입력 재생 샘플. 어느 asmdef 에도 속하지 않는다. 샘플 카탈로그 에셋은 옛 형식이라 다시 Search 해야 한다 |

> [!IMPORTANT]
> **클립을 지목하는 축은 `int uid` 하나다.** 카탈로그 엔트리는 uid · Resources 경로 · 클립 참조 (`AssetReferenceAudioClip`) 를 가지고 이름 문자열은 저장하지 않는다. Addressable 모드는 참조 GUID 로, Resources 모드는 경로로 로드한다. uid 는 파일 이름의 해시다. `AudioClips` enum 은 이 모듈에 없고, Enum Generator 가 사용처 어셈블리에 생성하며 (이름 = 참조 파일 이름) 원소 값이 곧 uid 다. 카탈로그와 무관한 주소 로드는 `IAudioClipRepository` 의 주소 진입점에 있다.

---

## 구성 어셈블리

| asmdef | 범위 | 소스 | 참조 |
|---|---|---|---|
| `HCUP.HAudio` | Runtime | 15 | `UniTask`, `Unity.Addressables`, `HCUP.HUtil`, `HCUP.HUI`, `HCUP.HCore`, `HCUP.HInspector`, `HCUP.HDiagnosis`, `HCUP.HCollection`, `HCUP.HResource` |
| `HCUP.HAudio.Editor` | Editor | 9 | `Unity.Addressables.Editor`, `Unity.Addressables`, `HCUP.HAudio`, `HCUP.HUtil`, `HCUP.HUtil.Editor`, `HCUP.HUI`, `HCUP.HData`, `HCUP.HDiagnosis`, `HCUP.HCore`, `HCUP.HInspector`, `HCUP.HInspector.Editor` |

---

## 설치 · 요구 사항

저장소를 통째로 가져다 쓴다 - 개별 UPM 설치는 현재 동작하지 않는다
([루트 README 의 설치 절](../README.md#설치) 참조).

| 항목 | 비고 |
|---|---|
| Unity | 최소 2021.3 (`package.json` 의 `unity` 필드) |
| UniTask | prewarm 의 비동기 흐름 |
| Addressables | 카탈로그 엔트리가 `AssetReferenceAudioClip` 을 가진다. Resources 모드만 쓸 때도 패키지는 필요하다. 클립 그룹은 "Include GUIDs in Catalog" 가 켜져 있어야 한다 |
| AudioMixer 배선 | 노출 파라미터 이름이 상수로 고정 - `MasterVolume`/`SFXVolume`/`UIVolume`/`BGMVolume` 을 믹서 에셋에 같은 이름으로 Expose 해야 한다 |

`Samples~/Sound` 에 uid 입력 재생 샘플이 있다.

---

## 쓰기 전에 알아야 할 계약

1. **`Play*` 는 로드하지 않는다.** 이미 메모리에 있는 클립만 재생하고, 없으면 무음으로 끝난다
   (에디터에서만 경고가 뜬다). 로드는 `Prewarm*` 의 몫이다 - 재생 시점의 프레임 스파이크를
   구조적으로 없애는 대신 호출자에게 prewarm 책임을 지운다.
2. **해제는 소유자 단위다.** `AudioClipRepository` 는 `AudioManager` 컴포넌트 자신을 소유자로 받아 모든 점유를 그 이름으로 잡고, `OnDestroy` 에서 진행 중인 prewarm 을 기다린 뒤 `ReleaseAll` + `Dispose` 로 전부 반납한다. 개별 `ReleaseCatalog` 를 빠뜨려도 누수는 남지 않는다.
3. **uid 재생은 카탈로그 등록이 필수다.** 미등록 uid 는 키를 알 수 없어 실패한다. 엔트리의 참조 (Addressable) 나 path (Resources) 가 비면 오류를 한 번 남기고 그 uid 를 건너뛴다.
   Addressables 주소는 파일 이름과 같지 않아도 된다.

---

## 어디부터 볼까

1. `Runtime/AudioManager.cs` - 런타임 진입점
2. `Runtime/Repository/AudioClipRepository.cs` - **책임 경계.** 위쪽은 uid 만, 아래쪽은 load key 만 안다
3. `Runtime/Catalog/AudioCatalogRegistry.cs` - uid 인덱스와 참조 카운트
4. `Samples~/Sound`

---

## 주의할 점

1. **`GetXVolume01()` 은 믹서가 아니라 PlayerPrefs 를 읽는다.** `SetXVolume(v, save: false)` 로
   바꾸면 게터와 실제 믹서 상태가 어긋난다.
2. **`bgmAltAudio` 는 직렬화만 되고 이 패키지 코드는 그 필드를 읽지 않는다.** private 필드라 외부에서도 쓸 수 없다. 크로스페이드용으로 예약된 슬롯으로 보이나 그 경로가 없다 (추론).
3. **`PrewarmToken(int)` · `ReleaseToken(int)` 는 이름만 옛 표기다.** 생성 코드 `AudioPlay` 가 이 이름을 부르므로 유지한다.
4. **`AudioManager.resourcesRoot` 는 아직 load key 에 쓰이지 않는다.** Load Mode 가 Resources 일 때만 인스펙터에 보이는 루트 폴더 값이다. 엔트리 `path` 가 Resources 기준 전체 경로라 지금 붙이면 루트가 두 번 붙는다.

근거 라인은 [Runtime README](Runtime/README.md) 의 "주의할 점" 절에 있다.

---

## 히스토리

### 2026-12-10 :: token 제거, 클립 참조 (AssetReference) 로 로드

- 이전: 엔트리가 `token` (파일 이름) 과 에디터 전용 `editorClip` 을 가졌다. Addressable 키는 token 이라 주소가 파일 이름과 같아야 했다. string token 재생 · 프리웜 · 해제 API 가 있었다.
- 현재: 엔트리는 uid · path · `AssetReferenceAudioClip` 을 가진다. Addressable 키는 참조 GUID, Resources 키는 path (전체 경로) 다. string token API 와 레지스트리 token 인덱스를 지웠다. 이름은 참조 파일 이름을 그때그때 읽는다.
- 기존 카탈로그 에셋은 Catalog Generator 에서 다시 Search 해야 참조 · path 가 채워진다. 생성된 `AudioClips` 값은 바뀌지 않는다 (이름 해시 그대로).

### 2026-12-04 :: `AudioAuthoringSettings` 제거, 생성 파일이 정본

- 이전: 출력 폴더 · 네임스페이스 · 열거형 이름 · 대상 카탈로그 목록을 `AudioAuthoringSettingsSO` 에셋이 가졌다.
- 현재: Enum Generator 탭은 프로젝트의 `AudioClips.g.cs` 에서 출력 폴더와 네임스페이스를 읽고, 파일이 없을 때만 입력받는다. 대상 카탈로그는 창에서 그때그때 고른다.
- 현재: 열거형 이름은 `AudioClips` 로 고정이고, 인스펙터 클립 드롭다운은 이 이름으로 열거형을 찾는다.
- 현재: `AudioClipEnumPanel` 은 `BaseEnumGeneratorPanel` 을 상속하지 않고 `EnumGeneratorCore` 만 쓴다.

### 2026-10-03 :: Enum Generator 를 열거형 생성기 슈퍼클래스 파생으로 전환, `resourcesRoot` 추가

- 이전: `AudioClipEnumPanel` 이 패널 골조 전부를, `AudioClipEnumGenerator` 가 검증·충돌 판정·enum 본문·파일 쓰기를, `AudioAuthoringSettingsSO` 가 필드 4개를 직접 가졌다.
- 현재: 골조와 공통 규칙은 `HCUP.HUtil.Editor` 의 `BaseEnumGeneratorPanel<TCatalog, TSettings>` · `EnumGeneratorCore` · `BaseEnumGeneratorSettingsSO<TCatalog>` 로 올라갔고, 이 모듈에는 오디오 규칙(원소 수집, 정적 재생 클래스 `AudioPlay` 본문)만 남는다.
- 현재: 설정 필드 이름이 같아 기존 `AudioAuthoringSettings` 에셋이 그대로 읽힌다. 출력 폴더가 HCUP 안이면 생성을 거부한다. 다시 생성하면 머리 주석 2줄(생성기 이름, 옛 대시 문자)만 바뀐다.
- 현재: `AudioManager` 에 `resourcesRoot` 가 추가됐다. load key 연결은 아직이다.

### 2026-08-05 :: `*.Uid.cs` 파일 제거

- 이전: uid 축 코드가 `*.Uid.cs` partial 파일들로 분리돼 있었다 (개수는 이 저장소에 삭제 이력이 없어 상류에서 확인).
- 현재: 그 파일들은 없다. `AudioManager` 의 `int` 오버로드와 `AudioCatalogRegistry` 의 uid 인덱스는 본 파일 안에 남아 있다.

### 2026-08-04 :: `Runtime/New` · `Runtime/Legacy` 이분 구조와 구 `SoundManager` 제거

- 이전: 폴더가 `Runtime/New` 와 `Runtime/Legacy` 로 나뉘어 있었고 구 `SoundManager` 가 partial 로 보존돼 있었다.
- 현재: 두 폴더와 `SoundManager` 가 모두 없고 `AudioManager` 단일 경로다.
