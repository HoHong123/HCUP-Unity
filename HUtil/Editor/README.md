# HCUP.HUtil.Editor

> 어셈블리: `HCUP.HUtil.Editor` (`Editor/HCUP.HUtil.Editor.asmdef`, rootNamespace `HUtil.Editor`, `includePlatforms: ["Editor"]`)
> 의존: `Unity.Addressables.Editor`, `HCUP.HUtil`, `HCUP.HDiagnosis`
> 동반 어셈블리: `HCUP.HUtil`(런타임), `HCUP.HUtil.Odin.Editor`(`ODIN_INSPECTOR` 조건부)
> 사용처: `HCUP.HAudio.Editor`, `HCUP.HUnityLocalization.Editor` (열거형 생성기 파생)

---

## 요약

에디터 전용 도구 세 갈래를 담는다.

1. **Addressables 주소 일괄 변경** - 엔트리 address 를 파일명 기준으로 재설정하는 메뉴 커맨드.
2. **열거형 생성기 슈퍼클래스** - 카탈로그 SO 목록에서 C# 열거형 파일을 생성하는 패널 골조와 공통 규칙. 파생은 원소 수집과 부가 파일만 구현한다.
3. **`StableHash`** - 실행 환경과 무관하게 같은 값을 내는 문자열 해시 (FNV-1a 32). 에디터 어셈블리에 있어 런타임 코드에서 부를 수 없다.

| 파일 | 행수 | 진입 |
|---|---|---|
| `Inspector/Addressables/AddressableBatchRenameTool.cs` | 120 | 메뉴 `HCUP/Addressables/Rename All Addresses To File Name` |
| `EnumGenerator/BaseEnumGeneratorPanel.cs` | 338 | 열거형 생성 패널 골조 (`[Serializable]` 추상 클래스). 호스트 `EditorWindow` 가 `Draw(owner)` 를 부른다 |
| `EnumGenerator/BaseEnumGeneratorSettingsSO.cs` | 117 | 대상 SO 목록 + 출력 폴더 · 네임스페이스 · 열거형 이름 (추상 SO) |
| `EnumGenerator/EnumGeneratorCore.cs` | 195 | 출력 검증, 원소 병합(충돌 판정), 식별자 변환, 열거형 본문, UTF-8 BOM 저장 |
| `EnumGenerator/EnumGeneratorMember.cs` | 54 | 원소 원본 `(RawName, long Value, Source)` |
| `EnumGenerator/EnumGeneratorFile.cs` | 39 | 생성 파일 `(FileStem, Content)` |
| `Hash/StableHash.cs` | 62 | `Fnv1a32(string)` |

아래 "동작" 절부터 "확장 지점" 까지는 Addressables 주소 일괄 변경 도구의 설명이다. 열거형 생성기와 `StableHash` 는 그 뒤 별도 절에 있다.

---

## 동작

```mermaid
flowchart TD
    M["메뉴 실행"] --> S{"AddressableAssetSettingsDefaultObject.Settings"}
    S -->|null| L0["HLogger.Log 후 종료"]
    S -->|있음| G["settings.groups 순회"]
    G --> E["group.entries 순회"]
    E --> P{"entry.AssetPath 가 비었나"}
    P -->|예| SKIP["스킵"]
    P -->|아니오| B["_BuildAddressFromPath<br/>GetFileNameWithoutExtension → _NormalizeAddress"]
    B --> N["_NormalizeAddress<br/>Trim + ' '→'_' + '-'→'_'"]
    N --> T["duplicatedAddressTable 에 (address → path) 누적"]
    T --> C{"entry.address 와 같은가"}
    C -->|예| SKIP2["변경 없음"]
    C -->|아니오| W["entry.SetAddress(newAddress, false)<br/>changedCount++"]
    W --> FIN
    SKIP2 --> FIN["전체 순회 종료"]
    FIN --> D["settings.SetDirty(EntryModified) + AssetDatabase.SaveAssets"]
    D --> LG["_LogDuplicateAddresses - 2건 이상인 address 만 Warning"]
    LG --> OK["HLogger.Log 'Rename complete. Changed=n'"]
```

| 단계 | 코드 | 행 |
|---|---|---|
| 메뉴 등록 | `[MenuItem("HCUP/Addressables/Rename All Addresses To File Name")]` | `:25` |
| 설정 부재 가드 | `if (settings == null) { HLogger.Log(...); return; }` | `:27-31` |
| 중복 후보 수집 | `Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)` | `:33` |
| address 생성 | `_BuildAddressFromPath` → `Path.GetFileNameWithoutExtension` | `:72-76` |
| 정규화 | `_NormalizeAddress`. `Trim()`, 공백·하이픈을 `_` 로 | `:78-81` |
| 변경 없으면 스킵 | `string.Equals(entry.address, newAddress, Ordinal)` | `:55` |
| 반영 | `entry.SetAddress(newAddress, false)` | `:57` |
| 저장 | `settings.SetDirty(...)` + `AssetDatabase.SaveAssets()` | `:62-63` |
| 중복 경고 | `_LogDuplicateAddresses` | `:83-90` |

**중복 검사는 사후 보고다.** 중복이 발생해도 rename 을 되돌리지 않고, 전부 적용한 뒤
경고만 출력한다 (`:65`). address 충돌은 사용자가 수동으로 해결해야 한다.

**중복 판정만 대소문자 무시다.** `duplicatedAddressTable` 은 `OrdinalIgnoreCase` 이지만
(`:33`) 실제 `SetAddress` 여부 판정은 `StringComparison.Ordinal` 이다 (`:55`). 즉
`Icon` 과 `icon` 은 "중복" 으로 경고되지만 각자 다른 address 로 기록된다.

---

## 사용 예

메뉴에서 실행하는 것이 정상 경로다. 코드 호출도 가능하다.

```csharp
// public static 이므로 다른 에디터 스크립트에서 직접 호출할 수 있다
AddressableBatchRenameTool.RenameAllAddressesToFileName();
```

실행 전 **버전관리 커밋 상태를 정리해 둘 것.** 되돌리기 기능이 없고
`AssetDatabase.SaveAssets()` 로 즉시 디스크에 반영된다 (`:8-9` 헤더 주석).

---

## 주의할 점

### 계약

1. **되돌릴 수 없다.** Undo 기록을 남기지 않고 `SaveAssets()` 로 즉시 저장한다 (`:62-63`).
2. **address 충돌은 막지 않는다.** 파일명만 쓰므로 서로 다른 폴더의 동명 에셋이 같은
   address 를 갖게 된다. 도구는 경고만 남긴다 (`:83-90`).
3. **공백과 하이픈은 `_` 로 치환된다** (`:79`). 기존 address 규약이 하이픈을 쓰고 있었다면
   전부 바뀐다.
4. **`entry.SetAddress(newAddress, false)` 의 두 번째 인자는 `postEvent`** 다. `false` 라
   개별 변경 이벤트가 발생하지 않고, 루프가 끝난 뒤 `SetDirty` 한 번으로 묶는다 (`:62`).

### 정리 대상

5. **헤더의 메뉴 경로가 실제와 다르다.** 하단 주석은 `Tools/DR2/Addressables/Rename All
   Addresses To File Name` 라고 안내하지만(`:105`), 실제 `[MenuItem]` 은
   `HCUP/Addressables/...` 다 (`:25`). 어셈블리 prefix 가 `HCUP.*` 로 통일되기 전의 잔재다.
6. **주석 템플릿이 채워지지 않은 채 남아 있다.** "변수 설명 ::" 아래가 `X` / `XX` /
   `XXX` 다 (`:108-111`).
7. **폴더 구조가 내용과 맞지 않는다.** 경로가 `Editor/Inspector/Addressables/` 인데
   인스펙터 코드가 아니다. `Editor/Addressables/` 가 맞다.

---

## 확장 지점

| 하고 싶은 것 | 손댈 곳 |
|---|---|
| 폴더명 prefix 로 충돌 회피 | `_BuildAddressFromPath` (`:72-76`). 상위 폴더명을 붙여 반환 |
| 정규화 규칙 변경 (소문자화 등) | `_NormalizeAddress` (`:78-81`) |
| 충돌 시 rename 자체를 중단 | 현재 구조로는 불가. 1패스로 수집·적용을 동시에 한다. 수집 패스와 적용 패스를 분리해야 한다 |
| 특정 그룹만 대상 | `foreach (var group in settings.groups)` (`:36`)에 그룹명 필터 추가 |
| 새 카탈로그 타입의 열거형 생성 | `BaseEnumGeneratorPanel<TCatalog, TSettings>` 파생 + `BaseEnumGeneratorSettingsSO<TCatalog>` 파생 + 호스트 창 |

---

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
| `HAudio.Editor.AudioClipEnumPanel` | `AudioCatalogSO` | 토큰 `{uid}_{name}` 의 uid (int) | `{Enum}PlayExtensions.g.cs` |
| `HUnityLocalization.Editor.LocalizationKeyEnumPanel` | `SharedTableData` | 패키지 키 Id (`long`) | `{Enum}Text.g.cs` |

### 계약

8. **충돌은 자동 개명하지 않고 실패로 끝낸다** (`EnumGeneratorCore.cs:54-88`). 원본 이름을 고치는 것이 유일한 해소 경로다.
9. **출력 폴더가 HCUP 패키지 안이면 거부한다** (`EnumGeneratorCore.cs:26`, `:33`). 생성물은 프로젝트별 산출물이다.
10. **설정 SO 의 필드 이름은 파생과 무관하게 고정이다** (`catalogs`, `outputFolder`, `namespaceName`, `enumTypeName`). 파생을 구체 타입으로 선언해야 Unity 가 이 베이스의 필드를 직렬화한다.
11. **패널은 창이 아니다.** 호스트 창이 패널을 `[SerializeField]` 로 들어야 스캔 폴더 · 스크롤 상태가 도메인 리로드 뒤에도 남는다.
12. **생성되는 `long` 바탕 열거형은 직렬화 필드 타입으로 쓰지 않는다.** Unity 는 `long` 바탕 열거형 필드를 직렬화하지 않는다 (2026-10-03 에디터 실측: `SerializedProperty` 가 null, `EditorJsonUtility` 출력에 필드 없음). 인스펙터에 저장할 값은 `long` 필드로 두고 코드에서 열거형으로 캐스팅한다.

---

## `StableHash` (`Hash/`)

`string.GetHashCode()` 는 프로세스 · 플랫폼 · 런타임 버전에 따라 값이 바뀔 수 있어 저장용으로 쓸 수 없다. `StableHash.Fnv1a32` 는 FNV-1a 32비트(offset basis 2166136261, prime 16777619, `StableHash.cs:26-27`)로 UTF-16 코드 단위를 섞어 언제나 같은 `int` 를 낸다. null 이면 `ArgumentNullException` 을 던진다 (`:31`).

**현재 HCUP 안에 호출처는 없다.** 로컬라이즈 열거형이 패키지 키 Id 를 값으로 쓰게 되면서 해시가 필요 없어졌다. 문자열에서 안정된 정수가 필요한 에디터 생성기용 공용 도구로 남겨 둔다.

---

## 히스토리

### 2026-10-03 :: 열거형 생성기 슈퍼클래스와 `StableHash` 추가

- 이전: 파일 1개(`AddressableBatchRenameTool`)짜리 어셈블리였다.
- 현재: `EnumGenerator/` 5파일과 `Hash/StableHash` 가 추가됐다. 오디오 열거형 생성기의 골조 · 공통 규칙을 일반화한 것이고, 같은 날 값 타입을 `long` 으로 넓히고 바탕 타입 훅을 더했다.

### 2026-08-07 :: 미사용 TMP 참조 제거

- 이전: asmdef 가 `Unity.TextMeshPro` / `Unity.TextMeshPro.Editor` 를 참조했으나 이 어셈블리의 유일한 파일은 TMP 를 쓰지 않았다 (`using` 은 `System`, `System.IO`, `System.Collections.Generic`, `UnityEditor`, `UnityEditor.AddressableAssets*`, `HDiagnosis.Logger`).
- 현재: 두 참조를 asmdef 에서 제거했다. 참조는 `Unity.Addressables.Editor`, `HCUP.HUtil`, `HCUP.HDiagnosis` 셋이다.
