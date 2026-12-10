# HCUP.HUtil.Editor

> 어셈블리: `HCUP.HUtil.Editor` (`Editor/HCUP.HUtil.Editor.asmdef`, rootNamespace `HUtil.Editor`, `includePlatforms: ["Editor"]`)
> 의존: `HCUP.HUtil`, `HCUP.HDiagnosis`, `HCUP.HInspector.Editor`, `Unity.Addressables.Editor` (Addressables 도구만. `HCUP_ADDRESSABLES` 조건부)
> 동반 어셈블리: `HCUP.HUtil`(런타임), `HCUP.HUtil.Odin.Editor`(`ODIN_INSPECTOR` 조건부)
> 사용처: `HCUP.HAudio.Editor`, `HCUP.HUnityLocalization.Editor` (열거형 생성기 파생)

---

## 요약

에디터 전용 도구 다섯 갈래를 담는다.

1. **Address Composer** - Addressables 엔트리 주소 · 레이블을 그룹별 규칙으로 맞추는 창. 미리보기에서 충돌을 막고 Apply 한다.
2. **열거형 생성기 슈퍼클래스** - 카탈로그 SO 목록에서 C# 열거형 파일을 생성하는 패널 골조와 공통 규칙. 파생은 원소 수집과 부가 파일만 구현한다.
3. **`EditorAssetFinder`** - 프로젝트에 1개만 두는 설정 에셋 찾기. 열거형 생성기 설정과 Composer 설정이 같이 쓴다.
4. **`StableHash`** - 실행 환경과 무관하게 같은 값을 내는 문자열 해시 (FNV-1a 32). 에디터 어셈블리에 있어 런타임 코드에서 부를 수 없다.
5. **AddressKeys 생성기** - Addressables 그룹의 주소 · 레이블을 `const string` 클래스 파일로 생성한다. Address Composer 창 버튼 또는 메뉴로 실행한다.

**Addressables 도구는 `HCUP_ADDRESSABLES` 안에서만 존재한다.** 심볼은 asmdef 의 `versionDefines` (`com.unity.addressables` 2.0.0 이상) 가 정의한다. Addressables 가 없는 프로젝트에서도 나머지 도구는 컴파일된다.

| 파일 | 행수 | 진입 |
|---|---|---|
| `Inspector/Addressables/AddressComposerWindow.cs` | 1394 | 메뉴 `HCUP/Addressables/Address Composer` |
| `Inspector/Addressables/AddressComposerSettingsSO.cs` | 108 | 그룹 규칙 목록 (프로젝트 설정 에셋) |
| `Inspector/Addressables/AddressComposerGroupRule.cs` | 219 | 그룹 하나의 규칙 (Skip, File Name Only, 구분 문자, Prefix Label, 엔트리별 레이블 추가 · 제거, 제외 엔트리) |
| `Inspector/Addressables/AddressComposerLabelException.cs` | 61 | 엔트리 GUID + 끈 레이블 |
| `Inspector/Addressables/AddressComposerNaming.cs` | 162 | 주소 계산, 접두 검사, 구분 문자 검증 (순수 함수) |
| `Inspector/Addressables/AddressComposerPlanner.cs` | 363 | 미리보기 계획 생성, 규칙 예시 한 줄 (읽기 전용) |
| `Inspector/Addressables/AddressComposerRowSelection.cs` | 180 | Preview 행 선택 규칙 (클릭 · Shift · Ctrl · 방향키 · 전체 · 해제) |
| `Inspector/Addressables/AddressComposerLabelPopup.cs` | 115 | Labels 칸 드롭다운 (레이블 체크 목록) |
| `Inspector/Addressables/AddressKeyGenerator.cs` | 622 | 메뉴 `HCUP/Addressables/Generate AddressKeys`. 그룹 정보 -> `{클래스 이름}.g.cs`, 변경 보고 |
| `Inspector/Addressables/AddressKeyNaming.cs` | 179 | 주소 -> 멤버 이름, 식별자 변환, 리터럴 이스케이프 (순수 함수) |
| `Inspector/Addressables/AddressComposerApplier.cs` | 124 | 계획 반영 |
| `Inspector/Addressables/AddressComposerPlan.cs` 외 6개 | 34~111 | 계획 데이터 (`EntryRow`, `Collision`, `LabelState`, `IssueType`, `ApplyResult`), 그룹 정렬 `GroupSortType` |
| `Util/EditorAssetFinder.cs` | 56 | `FindFirst<T>(logTag)` |
| `EnumGenerator/BaseEnumGeneratorPanel.cs` | 338 | 열거형 생성 패널 골조 (`[Serializable]` 추상 클래스). 호스트 `EditorWindow` 가 `Draw(owner)` 를 부른다 |
| `EnumGenerator/BaseEnumGeneratorSettingsSO.cs` | 115 | 대상 SO 목록 + 출력 폴더 · 네임스페이스 · 열거형 이름 (추상 SO) |
| `EnumGenerator/EnumGeneratorCore.cs` | 195 | 출력 검증, 원소 병합(충돌 판정), 식별자 변환, 열거형 본문, UTF-8 BOM 저장 |
| `EnumGenerator/EnumGeneratorMember.cs` | 54 | 원소 원본 `(RawName, long Value, Source)` |
| `EnumGenerator/EnumGeneratorFile.cs` | 39 | 생성 파일 `(FileStem, Content)` |
| `Hash/StableHash.cs` | 62 | `Fnv1a32(string)` |

---

## AddressKeys 생성기

### 사용법

1. Address Composer 창의 **AddressKeys** 섹션 (설정 에셋 아래) 에서 **Output Folder** (프로젝트 폴더, HCUP 패키지 밖), **Namespace** (비우면 네임스페이스 없는 최상위 클래스), **Class Name** (기본 `AddressKeys`) 을 정한다. 값은 설정 에셋 (`AddressComposerSettingsSO`) 에 저장된다.
2. **Generate AddressKeys** 버튼 또는 메뉴 `HCUP/Addressables/Generate AddressKeys` 를 누른다. 자동 실행은 없다.
3. `{Output Folder}/{Class Name}.g.cs` 가 생긴다. 내용이 기존 파일과 같으면 쓰지 않는다.

### 생성 규칙

| 항목 | 규칙 |
|---|---|
| 입력 | Addressables 설정의 그룹 · 엔트리 · 레이블 (읽기만). 프로젝트 폴더나 코드는 읽지 않는다 |
| 제외 | 읽기 전용 그룹, `Localization-*` 그룹, 서브 에셋 엔트리 |
| 폴더 엔트리 | 하위 파일마다 멤버 하나 (파생 주소 사용) |
| 클래스 | 그룹 하나 = 내부 static class 하나 (그룹 이름의 Pascal). 레이블은 내부 `Label` 클래스 |
| 멤버 이름 | 그룹 공통 폴더 마디를 뺀 주소 마디를 Pascal 로 잇는다. 마지막 마디의 짧은 확장자는 뗀다. 숫자로 시작하면 앞에 `_` |
| 이름 겹침 | 겹친 항목 전체에 `_` + GUID 접두를 붙이고 경고로 보고한다 (실행마다 이름이 바뀌지 않는다) |
| 정렬 | 클래스 · 멤버 모두 이름 순 (재생성 diff 최소화) |
| 변경 보고 | 이전 생성 파일의 `guid=` 주석과 GUID 로 비교: 신규 / 삭제 / 주소 변경 / 이름 변경 / 이동 / 레이블 추가 · 삭제. 코드 사용처는 검색하지 않는다 |

멤버 요약 주석 (`/// <summary> 경로 | 타입 | guid=... </summary>`) 은 다음 생성의 변경 비교에 쓰이므로 지우지 않는다.

---

## Address Composer

### 사용법

1. 메뉴 `HCUP/Addressables/Address Composer` 를 연다. 처음이면 **Create Settings Asset...** 으로 설정 에셋을 만든다 (프로젝트당 1개).
2. **1. Groups** 에서 그룹 이름을 클릭한다. 규칙이 만들어지고(엔트리에 지금 붙은 레이블이 체크된 상태) Apply 대상에 들어간다. 체크를 풀면 대상에서 빠진다. 목록은 접고 정렬(Order / Name / Checked / HasRule)할 수 있다. 읽기 전용 그룹은 클릭해도 규칙이 생기지 않는다.
3. **2. Rule** (고정 높이, 제목에 그룹 이름) 에서 섹션별로 고친다. Address 섹션의 Example 줄이 결과를 바로 보인다.
   - **Address**: Skip = 경로 앞에서 버릴 마디 수 (1 = `Assets/`). 파일 이름을 넘는 값은 무시한다. 순서는 Skip, Separator, File Name Only, Strip Extension. File Name Only 를 켜면 Skip · Separator 는 쓰지 않아 비활성이 된다. Example 의 Cut 줄이 버려지는 앞부분을 보인다.
   - **Labels**: 그룹 레이블 목록은 없다. 레이블은 기본이 각 파일의 현재 레이블이라 Apply 해도 바뀌지 않는다. Prefix Label 은 파일 이름 접두 검사만 한다 (경고, 레이블을 붙이지 않음). 새 레이블은 Addressables Groups 창에서 만든다. Prefix Label 은 파일 이름 접두 검사(경고만).
4. **3. Preview** 에서 바뀌는 행을 확인한다 (Changes only 기본 켬. Rule 패널과 Preview 사이 손잡이를 위로 끌면 Preview 가 커지고, Preview 는 Footer 위까지 채운다). 빨간 행(collision, missing asset)이 있으면 Apply 가 막힌다. `-이름` 레이블은 Apply 때 빠진다. 각 행 맨 앞 토글을 끄면 그 파일은 Apply 에서 빠진다 (주소 · 레이블 유지). 끈 상태는 설정 에셋에 저장되어 다음 Apply 에서도 빠지고, Changes only 가 켜져 있어도 보인다.
   - 열 이름 줄은 스크롤 밖에 고정된다. 툴바 **Select All** 은 보이는 행 전체 선택 (모두 선택이면 눌린 모양, 다시 누르면 해제).
   - 행 선택은 윈도우 탐색기와 같다: 클릭 (선택된 행을 다시 누르면 그 행만 해제), Shift+클릭 범위, Ctrl+클릭 개별, 방향키 · Shift+방향키, Ctrl+A, Esc. 빈 곳 클릭 · 다른 컨트롤로 포커스 이동 · Preview 밖 클릭 · 창 포커스 잃음은 선택을 푼다. 자산 이름 Ping 은 더블클릭.
   - Space: 선택 행 중 하나라도 꺼져 있으면 모두 켜고, 모두 켜져 있으면 모두 끈다.
   - **Current Labels** 는 지금 레이블, **Labels** 는 Apply 뒤 레이블이다 (`+` 초록 추가, `-` 빨강 제거). 처음에는 둘이 같다. Labels 칸을 누르면 레이블 선택 창이 열리고, 선택된 행에서 열면 보이는 선택 행 모두에 적용된다 (일부에만 있는 레이블은 혼합 표시).
5. 창 맨 아래 **Apply** 를 누르고 확인 대화상자에서 Apply 한다. 결과는 Apply 위 로그에 쌓인다. Undo 되지 않으니 먼저 커밋한다.

### 이름 규칙

규칙이 엔트리 주소를 만든다. **앞에서 버릴 마디 수(Skip)** 로 시작점을 정해 그룹 안 모든 파일이 같은 위치부터 시작한다.

| 대상 | 계산 | 코드 |
|---|---|---|
| 파일 엔트리 주소 | 에셋 경로 → 확장자 제거(선택) → 앞쪽 `Skip` 마디 버림 (File Name Only 면 마지막 마디만) → `Separator` 로 잇기 | `AddressComposerNaming.cs:37` |
| 폴더 엔트리 주소 | 같은 계산. 확장자 제거 없음 | `:50` |

- Skip 이 마지막 마디(파일 이름 또는 마지막 폴더)까지 지울 만큼 크면 넘치는 만큼 무시한다 (`ClampSkip`, `:69`).
- 예: `Assets/Characters/Eliza/Sounds/Eliza_hit.mp3` 는 Skip 1 → `Characters/Eliza/Sounds/Eliza_hit`, Skip 2 → `Eliza/Sounds/Eliza_hit`, Skip 99 → `Eliza_hit`.
- 오디오 로드 키 `{path}/{token}` 은 Skip 을 오디오 루트까지로 두어 만든다.

### 흐름

```mermaid
sequenceDiagram
    participant W as AddressComposerWindow
    participant P as AddressComposerPlanner
    participant N as AddressComposerNaming
    participant A as AddressComposerApplier
    participant S as AddressableAssetSettings

    W->>P: Build(settings, composer, 선택 그룹) - Layout 이벤트에서만
    P->>S: groups / entries / GatherAllAssets(폴더)
    P->>N: BuildFileAddress / BuildFolderAddress
    P-->>W: AddressComposerPlan (행, 충돌, 규칙 오류)
    W->>W: 미리보기 표, 레이블 토글 (설정 에셋에 엔트리 예외 기록)
    W->>P: Apply 직전 Build 다시
    W->>W: DisplayDialog (Undo 불가 안내)
    W->>A: Apply(settings, plan)
    A->>S: SetAddress(a, false) / SetLabel(l, v, true, false)
    A->>S: SetDirty(BatchModification) 1회 + SaveAssets
```

**경계는 계획 객체 하나다.** 창은 계획을 그리기만 하고, 쓰기는 `AddressComposerApplier` 만 한다. Apply 직전에 계획을 다시 만들어 그린 뒤 바뀐 상태로 쓰는 일을 막는다 (`AddressComposerWindow.cs:915`).

### 검사

| 종류 | 판정 | Apply |
|---|---|---|
| 주소 충돌 | 서로 다른 에셋이 같은 주소. 프로젝트 전체 명시 엔트리 + 폴더 파생 주소로 검사하되, 이번 계획 행이 낀 충돌만 보고한다 (`AddressComposerPlanner.cs:275`) | 차단 |
| 에셋 없음 | 엔트리의 에셋 경로가 비었다 (에셋이 지워짐) | 차단 |
| 규칙 오류 | 읽기 전용 그룹, 규칙 없음, 금지 구분 문자 (`AddressComposerPlanner.cs:110`, `AddressComposerNaming.cs:91`) | 차단 |
| 접두 불일치 | 대표 레이블이 있는 그룹의 파일 엔트리. 앞쪽 숫자 마디를 건너뛴 첫 마디가 대표 레이블이 아니다 (`AddressComposerNaming.cs:79`) | 경고만 |

파일 이름 중복은 검사하지 않는다. 같은 경로에 같은 이름은 있을 수 없고, 경로가 다르면 경로 + 이름이 하나의 토큰이다.

### 계약

1. **되돌릴 수 없다.** Addressables 설정은 Undo 대상이 아니다. 창이 확인 대화상자에서 이 사실을 알린다 (`AddressComposerWindow.cs:924`).
2. **레이블은 규칙 목록과 1:1 로 맞춘다.** Apply 후 엔트리 레이블 = Prefix Label + 체크한 그룹 레이블(`AddressComposerGroupRule.cs:80`) - 엔트리별 예외. 목록에 없는 레이블은 빠진다. 새 규칙은 엔트리에 지금 붙은 레이블로 시작해 첫 Apply 가 레이블을 지우지 않는다. 엔트리별 예외는 엔트리 GUID 로 저장한다.
3. **폴더 엔트리 하위 주소는 바꿀 수 없다.** Addressables 가 `폴더 주소 + 상대 경로` 로 파생하고 확장자가 붙는다 (`AddressComposerPlanner.cs:247`). 확장자 없는 로드 키가 필요한 파일은 명시 엔트리로 등록한다.
4. **이벤트는 마지막에 한 번이다.** `SetAddress` · `SetLabel` 은 `postEvent=false` 이고, 끝에 `BatchModification` 1회 (`AddressComposerApplier.cs:62`).

### 정리 대상

5. **폴더 구조가 내용과 맞지 않는다.** 경로가 `Editor/Inspector/Addressables/` 인데 인스펙터 코드가 아니다. 옛 도구 위치를 따라 같은 폴더에 두었다.

### 확장 지점

| 하고 싶은 것 | 손댈 곳 |
|---|---|
| 새 검사 종류 | `AddressComposerIssueType` + `AddressComposerPlanner._FindRowIssues` |
| 주소 정규화(소문자화 등) | `AddressComposerNaming._JoinFrom` 직전 |
| 새 카탈로그 타입의 열거형 생성 | `BaseEnumGeneratorPanel<TCatalog, TSettings>` 파생 + `BaseEnumGeneratorSettingsSO<TCatalog>` 파생 + 호스트 창 |

---

</content>
## 열거형 생성기 슈퍼클래스 (`EnumGenerator/`)

**카탈로그 SO 에서 열거형을 만드는 일 중 대상에 따라 달라지는 것은 "원소를 어떻게 꺼내는가" 하나다.** 화면 골조, 출력 검증, 충돌 판정, 본문 생성, 파일 저장은 공통이라 이 어셈블리에 두고, 파생은 훅만 구현한다.

| 제네릭 | 제약 | 쓰이는 곳 |
| --- | --- | --- |
| `TCatalog` | `ScriptableObject` | 대상 슬롯 `ObjectField` 타입, 폴더 스캔 필터(`t:{TCatalog}`), 대상 목록 |
| `TSettings` | `BaseEnumGeneratorSettingsSO<TCatalog>` | 설정 찾기, `CreateInstance<TSettings>()` |

| 훅 | 기본 | 파생이 하는 일 |
| --- | --- | --- |
| `Title` · `HelpText` · `GenerateButtonLabel` · `MissingSettingsMessage` · `SettingsDefaultFileName` | 추상 | 화면 문구 (`BaseEnumGeneratorPanel.cs:62-66`) |
| `HeaderLines` · `EnumSummary` | 추상 | 생성 파일 머리 주석, 열거형 summary (`:68-70`) |
| `FindSettings()` | 추상 | 프로젝트의 설정 에셋 찾기 (`:72`) |
| `CollectSources(catalog, sources, errors)` | 추상 | 대상 하나에서 `(이름, 값, 원본)` 꺼내기 (`:74`) |
| `AddExtraFiles` | 없음 | 열거형 외 생성 파일 (`:77`) |
| `OnSettingsChanged` · `OnGenerated` | 없음 | 캐시 무효화 등 (`:78-79`) |
| `EnumUnderlyingType` | null (int) | 바탕 타입. 예 `"long"` (`:81`) |
| `CompareMembers` | 값 오름차순 | 원소 정렬 (`:82`) |

```mermaid
sequenceDiagram
    participant H as 호스트 EditorWindow
    participant P as 파생 패널
    participant B as BaseEnumGeneratorPanel
    participant C as EnumGeneratorCore

    H->>B: Draw(owner)
    B->>B: 설정 슬롯 / 대상 목록 / 출력 / Generate 버튼
    B->>C: TryValidateOutput
    loop 대상 SO
        B->>P: CollectSources
    end
    B->>C: TryMerge - 같은 값 + 같은 원본은 한 번, 다른 원본은 값 충돌, 같은 이름은 이름 충돌
    B->>B: members.Sort(CompareMembers)
    B->>C: BuildEnumSource(..., EnumUnderlyingType)
    B->>P: AddExtraFiles
    B->>C: Write - UTF-8 BOM, ImportAsset
    B->>P: OnGenerated
```

| 파생 | 대상 SO | 값 | 부가 파일 |
| --- | --- | --- | --- |
| `HUnityLocalization.Editor.LocalizationKeyEnumPanel` | `SharedTableData` | 패키지 키 Id (`long`) | `LocalizationTable.g.cs` |

- `HAudio.Editor.AudioClipEnumPanel` 은 2026-12-04 부터 이 골조를 상속하지 않는다. 설정 에셋 없이 생성 파일을 정본으로 쓰며 `EnumGeneratorCore` 만 부른다.

### 계약

6. **충돌은 자동 개명하지 않고 실패로 끝낸다** (`EnumGeneratorCore.cs:54-88`). 원본 이름을 고치는 것이 유일한 해소 경로다.
7. **출력 폴더가 HCUP 패키지 안이면 거부한다** (`EnumGeneratorCore.cs:26`, `:33`). 생성물은 프로젝트별 산출물이다.
8. **설정 SO 의 필드 이름은 파생과 무관하게 고정이다** (`catalogs`, `outputFolder`, `namespaceName`, `enumTypeName`). 파생을 구체 타입으로 선언해야 Unity 가 이 베이스의 필드를 직렬화한다.
9. **패널은 창이 아니다.** 호스트 창이 패널을 `[SerializeField]` 로 들어야 스캔 폴더 · 스크롤 상태가 도메인 리로드 뒤에도 남는다.
10. **생성되는 `long` 바탕 열거형은 직렬화 필드 타입으로 쓰지 않는다.** Unity 는 `long` 바탕 열거형 필드를 직렬화하지 않는다 (2026-10-03 에디터 실측: `SerializedProperty` 가 null, `EditorJsonUtility` 출력에 필드 없음). 인스펙터에 저장할 값은 `long` 필드로 두고 코드에서 열거형으로 캐스팅한다.

---

## `StableHash` (`Hash/`)

`string.GetHashCode()` 는 프로세스 · 플랫폼 · 런타임 버전에 따라 값이 바뀔 수 있어 저장용으로 쓸 수 없다. `StableHash.Fnv1a32` 는 FNV-1a 32비트(offset basis 2166136261, prime 16777619, `StableHash.cs:26-27`)로 UTF-16 코드 단위를 섞어 언제나 같은 `int` 를 낸다. null 이면 `ArgumentNullException` 을 던진다 (`:31`).

**현재 HCUP 안에 호출처는 없다.** 로컬라이즈 열거형이 패키지 키 Id 를 값으로 쓰게 되면서 해시가 필요 없어졌다. 문자열에서 안정된 정수가 필요한 에디터 생성기용 공용 도구로 남겨 둔다.

---

## 히스토리

### 2026-12-10 :: AddressKeys 생성기 추가

- Addressables 그룹의 주소 · 레이블을 `const string` 클래스 파일로 생성한다 (`AddressKeyGenerator`, `AddressKeyNaming`).
- 출력 폴더 · 네임스페이스 · 클래스 이름은 `AddressComposerSettingsSO` 의 새 필드이고, Address Composer 창 AddressKeys 섹션과 메뉴 `HCUP/Addressables/Generate AddressKeys` 로 실행한다. 자동 실행은 없다.

### 2026-12-07 :: Address Composer 레이블 기본값을 현재 레이블로, Group Labels 제거

- 이전: 그룹 레이블 목록이 그룹 전 파일의 목표였다. 새 규칙은 그룹 레이블 합집합으로 시작해, 아무것도 안 고쳐도 파일마다 다른 레이블이 모두에 더해지는 변경이 잡혔다 (Voice 그룹 60행에서 180건). 목록을 고치면 모든 행에 바로 퍼졌다.
- 현재: 목표 = 현재 레이블 + 파일별 추가 - 파일별 제거. 그룹 레이블 목록 · Use current 를 지웠다. 여러 파일은 행을 선택하고 그중 한 행의 Labels 드롭다운에서 고친다. 기존 `labelExceptions` 는 `labelRemovals` 로 읽는다 (`FormerlySerializedAs`).
- 주의: 기존 설정 에셋은 다음 저장 때 새 형식으로 다시 쓰인다 (`groupLabels` 가 빠짐).

### 2026-12-07 :: Address Composer Rule 패널 필드 순서, Group Labels 드롭다운

- 이전: Skip, File Name Only, Separator, Strip Extension 순이었고 File Name Only 를 켜도 Skip · Separator 가 편집됐다. Group Labels 는 접기 + 3열 토글이었다.
- 현재: Skip, Separator, File Name Only, Strip Extension 순. File Name Only 면 Skip · Separator 비활성. Group Labels 는 버튼 + 레이블 선택 창 (`AddressComposerLabelPopup`).

### 2026-12-07 :: Address Composer Preview 고정 머리줄, 탐색기식 행 선택, 레이블 드롭다운

- 이전: 열 이름이 행과 함께 스크롤됐다. 레이블은 그룹 레이블 토글뿐이라 그룹 밖 레이블을 파일 하나에 붙일 수 없었다. 여러 행의 Apply 토글을 하나씩 눌러야 했다.
- 현재: 고정 머리줄과 전체 선택 (같은 날 툴바 Select All 버튼으로 옮김), `AddressComposerRowSelection` (탐색기식 선택), Space 로 선택 행 토글 통일, `AddressComposerLabelPopup` (레이블 드롭다운), Current Labels 열, 엔트리 추가 레이블 (`labelAdditions`).
- 주의: 자산 이름 클릭은 행 선택이라 Ping 은 더블클릭이다. `EditorStyles.toggleMixed` 는 internal 이라 혼합 표시는 스킨 스타일 `ToggleMixed` 를 쓴다.

### 2026-12-07 :: Address Composer Preview 엔트리별 Apply 토글

- 이전: 체크한 그룹의 모든 엔트리가 한 규칙으로 바뀌었다. 같은 그룹 안에서 특정 파일만 바꾸거나 일부 파일을 다른 주소 · 레이블로 둘 수 없었다.
- 현재: Preview 각 행 맨 앞 토글. 끈 엔트리는 그룹 규칙의 제외 목록 (`excludedEntryGuids`, 엔트리 GUID) 에 저장되고 Apply 가 주소 · 레이블을 건드리지 않는다. 충돌 검사에는 현재 주소로 들어간다. 요약 줄에 Excluded 수.
- 주의: 제외 목록은 지운 엔트리의 GUID 를 정리하지 않는다 (레이블 예외와 같음).

### 2026-10-04 :: Address Composer 의 그룹 이름 변경(Group Rename) 제거

- 이전: 규칙에 Group Rename(엔트리 공통 폴더로 그룹 이름 바꾸기)이 있었다. Apply 가 그룹 이름을 바꾸면 그룹 · 스키마 에셋이 이동하고 번들 이름이 바뀌었다.
- 현재: 기능과 관련 타입(`AddressComposerGroupRename`), 그룹 이름 충돌 검사, 그룹 구분 문자 검사를 지웠다. 그룹 이름은 Addressables 그룹 창에서 사람이 짓는다.

### 2026-10-04 :: 주소 규칙을 앞에서 버릴 마디 수(Skip) 하나로 통일

- 이전: Address Root(앞에서 자름) + Depth(뒤에서 남김) 두 값으로 주소를 만들었다. 뒤에서 세는 Depth 는 한 그룹 안에서 깊이가 다른 파일의 주소 시작점을 제각각으로 만들었다.
- 현재: Skip(앞에서 버릴 마디 수)과 File Name Only 토글. 그룹 이름도 Skip. 파일 이름을 넘는 Skip 은 무시한다. 규칙 오류에서 기준 폴더 검사가 빠졌고, 문제 종류 OutsideBaseFolder 가 MissingAsset 이 됐다.
- 주의: 이전 형식의 규칙(baseFolder, addressDepth, groupNameDepth)은 읽히지 않고 Skip 1 로 시작한다.

### 2026-10-04 :: Address Composer 레이아웃 재구성, 레이블 1:1 동기화

- 이전: 레이블은 문자열 리스트로 입력했고, 목록에서 지운 레이블은 엔트리에서 빠지지 않았다. Base Folder · Style · Representative 의 뜻이 화면에서 드러나지 않았다. Apply 와 로그가 미리보기 아래에 붙어 있었다.
- 현재: 레이블은 프로젝트 레이블 토글로 고르고, Apply 가 엔트리 레이블을 목록과 같게 맞춘다 (없으면 추가, 빠졌으면 제거). Representative 는 Prefix Label 팝업이 됐다.
- 현재: Base Folder 를 Address Root 로 바꾸고 섹션(HTitle 구분선)마다 한 줄 설명을 붙였다. Style 버튼을 지웠다. 그룹 목록 접기 · 정렬, 고정 높이 규칙 패널, 높이 조절 미리보기, 창 맨 아래 고정 Footer(로그 스택 + Apply).
- 현재: asmdef 가 `HCUP.HInspector.Editor` 를 참조한다 (`HTitleDrawer`).

### 2026-10-04 :: Address Composer 사용 흐름 단순화, 옛 일괄 메뉴 삭제

- 이전: 그룹 체크, 이름 클릭, Add Rule 세 동작을 거쳐야 규칙을 볼 수 있었고, 규칙 결과는 미리보기 표에서만 보였다. 옛 메뉴 `AddressableBatchRenameTool` 이 남아 있었다.
- 현재: 이름 클릭 한 번이 포커스 · 기본 규칙 생성 · Apply 대상 포함을 한다. 규칙 아래 예시 한 줄과 새 그룹 이름, 주소 깊이 빠른 선택, 바뀌는 행만 보기, 그룹별 머리줄이 추가됐다. 계획기에 `TryBuildSample` / `BuildGroupName` 이 공개됐다.
- 현재: `AddressableBatchRenameTool.cs` 를 삭제했다 (사용자 승인).

### 2026-10-03 :: Address Composer 추가, Addressables 의존 조건부화

- 이전: Addressables 도구는 메뉴 하나(`AddressableBatchRenameTool`)였다. 모든 그룹의 주소를 파일명으로 덮어쓰고, 충돌은 적용 뒤 경고만 했다. asmdef 는 `Unity.Addressables.Editor` 를 조건 없이 참조했다.
- 현재: `AddressComposerWindow` 와 규칙 · 계획 · 반영 타입 14개가 추가됐다. 그룹 선택, 그룹별 규칙(설정 에셋), 미리보기, 충돌 차단, 레이블 토글, 그룹 이름 규칙을 가진다.
- 현재: asmdef `versionDefines` 가 `HCUP_ADDRESSABLES` 를 정의하고 Addressables 파일은 이 심볼 안에 있다. 옛 도구도 같은 심볼로 감쌌다.
- 현재: `BaseEnumGeneratorSettingsSO.FindFirst` 본문을 `Util/EditorAssetFinder` 로 옮겼다.

### 2026-10-03 :: 열거형 생성기 슈퍼클래스와 `StableHash` 추가

- 이전: 파일 1개(`AddressableBatchRenameTool`)짜리 어셈블리였다.
- 현재: `EnumGenerator/` 5파일과 `Hash/StableHash` 가 추가됐다. 오디오 열거형 생성기의 골조 · 공통 규칙을 일반화한 것이고, 같은 날 값 타입을 `long` 으로 넓히고 바탕 타입 훅을 더했다.

### 2026-08-07 :: 미사용 TMP 참조 제거

- 이전: asmdef 가 `Unity.TextMeshPro` / `Unity.TextMeshPro.Editor` 를 참조했으나 이 어셈블리의 유일한 파일은 TMP 를 쓰지 않았다 (`using` 은 `System`, `System.IO`, `System.Collections.Generic`, `UnityEditor`, `UnityEditor.AddressableAssets*`, `HDiagnosis.Logger`).
- 현재: 두 참조를 asmdef 에서 제거했다. 참조는 `Unity.Addressables.Editor`, `HCUP.HUtil`, `HCUP.HDiagnosis` 셋이다.
