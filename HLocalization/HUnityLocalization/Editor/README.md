# HCUP.HUnityLocalization.Editor

> 어셈블리: `HCUP.HUnityLocalization.Editor` (`HUnityLocalization/Editor/HCUP.HUnityLocalization.Editor.asmdef`, rootNamespace `HUnityLocalization`, `includePlatforms: ["Editor"]`)
> 의존: `HCUP.HExcel.Editor`, `HCUP.HUnityLocalization`, `HCUP.HcupLocalization`, `HCUP.HDiagnosis`, `HCUP.HUtil.Editor`, `HCUP.HInspector`, `HCUP.HInspector.Editor`, `Unity.Localization`, `Unity.Localization.Editor`, `Unity.TextMeshPro`
> 컴파일 조건: `defineConstraints: ["HCUP_UNITY_LOCALIZATION"]` + `versionDefines` - `com.unity.localization` `[1.5, 999.0.0]` 설치 시 자동 정의
> 동반 어셈블리: `HCUP.HUnityLocalization` (같은 갈래의 런타임. 언어 전환과 토큰 조회 - `../Runtime/README.md`), `HCUP.HcupLocalization` (별개 시스템 - 아래 "두 시스템의 선택" 참조)

---

## 요약

이 어셈블리는 **엑셀 → Unity 네이티브 Localization 데이터 파이프라인**과 그 데이터를 쓰는 **저작 도구**다. 하는 일은 넷이다.

1. **로컬라이제이션 엑셀을 `Locale` 5개 + `StringTableCollection` 1개로 변환한다** (`HUnityLocalizationTableLoader`).
2. **텍스트 컴포넌트에 `LocalizeStringEvent` 를 붙여 준다** (`LocalizationWiringWindow`).
3. **string(키) 또는 long(패키지 키 Id) 필드에 키 검색과 영어 미리보기를 붙인다** (`[HSearchLocalization]` 의 `HSearchLocalizationDrawer`).
4. **공유 키 데이터에서 키 열거형을 생성한다** (`HCUP/Localization/Key Enum Generator`. 값 = 패키지 키 Id).

넷 모두 에디터 저작 단계에서 끝난다. **런타임 소비는 이 어셈블리를 거치지
않는다.** UI 텍스트는 Unity 네이티브 API (`LocalizationSettings`, `LocalizeStringEvent`)가
직접 담당하고, 언어 전환과 코드용 토큰 조회는 런타임 동반 어셈블리
`HCUP.HUnityLocalization` 이 맡는다 (`../Runtime/README.md`).

### 두 시스템의 선택

`HLocalization/` 우산 폴더 아래에는 **서로 독립적인 두 갈래**가 있다. 네이티브 갈래는
어셈블리가 둘(이 문서의 Editor + 동반 Runtime)이고, 자체 구현 갈래는 하나다.

| | 네이티브 갈래 (`HCUP.HUnityLocalization[.Editor]`) | 자체 구현 갈래 (`HCUP.HcupLocalization`) |
|---|---|---|
| 성격 | Unity Localization 연동. **에디터 파이프라인 + 런타임 전환** | 자체 구현 **런타임** |
| 산출물 | `Locale` 에셋 + `StringTableCollection` | `LocalizationSO` 5개 |
| 런타임 소비 | `LocalizeStringEvent` (UI) + `UnityLocalizationManager.GetText` (코드) | `HTextLocalizer.GetText` 델리게이트 |
| 외부 패키지 | `com.unity.localization` 1.5+ **필수** | 없음 (Addressables/UniTask 만) |
| 언어 전환 API | `UnityLocalizationManager.SetLanguageAsync` | `LocalizationManager.SwitchLanguageAsync` |
| 얻는 것 | Smart String, Locale 자동 감지, 폰트/에셋 테이블, Addressables 통합 | 의존 최소화, 코드 전량 소유 |

**둘은 같은 엑셀에서 출발한다.** 헤더 규격(`UID | Korean | English | Japanese | Chinese |
Russian`)과 파서(`LocalizationExcelParser.HEADER_KEYS`)를 공유하므로, 같은 파일로 어느
쪽 데이터든 만들 수 있다. 다만 **런타임 소비 경로가 완전히 달라 한 프로젝트에서 둘 다
쓸 이유는 없다.**

`LocalizationLanguage` enum 은 `HCUP.HcupLocalization` 소유다. 이 어셈블리는 그것을
참조만 하고, `LocaleCodeMap` 으로 Unity 의 `SystemLanguage` 에 매핑한다.

---

## 파일 지도

| 경로 | 행수 | 역할 |
|---|---|---|
| `HUnityLocalization/HUnityLocalizationTableLoader.cs` | 246 | 엑셀 Import / Export. `ExcelLoader<T>` 파생 |
| `HUnityLocalization/LocalizationWiringWindow.cs` | 875 | 텍스트 컴포넌트에 `LocalizeStringEvent` 배선. `EditorWindow` 파생. 메뉴 `HCUP/Localization/Wiring Window` (`LocalizationWiringWindow.cs:86`, `:152`) |
| `HUnityLocalization/LocalizationKeyReader.cs` | 58 | 컬렉션의 공유 키 목록을 서수 정렬로 읽는다 |
| `HUnityLocalization/LocalizationKeySearchCache.cs` | 152 | 컬렉션별 키 목록 캐시, 검색 라벨 규칙(`auth.signup` → `auth/auth.signup`), 키 ↔ 패키지 Id 변환(`GetKeyId` `:57`, `GetKey` `:64`), `.asset` 변경 시 캐시를 버리는 `AssetPostprocessor` (`LocalizationKeySearchCache.cs:103`) |
| `HUnityLocalization/LocalizationKeyEditorText.cs` | 125 | 키 또는 패키지 Id → 영어(`en`) 문자열 미리보기 (`:39`, `:50`). 컬렉션별 테이블 참조 캐시 |
| `HUnityLocalization/HSearchLocalizationGUI.cs` | 106 | 검색 버튼과 미리보기 줄 그리기. 검색 팝업은 `HCUP.HInspector.Editor` 의 `HDropdownSearchPopup` 재사용 (`HSearchLocalizationGUI.cs:53`) |
| `HUnityLocalization/HSearchLocalizationDrawer.cs` | 216 | `[HSearchLocalization]` 의 `PropertyDrawer`. string 은 키, long 은 패키지 Id 를 쓴다. Odin 환경에서도 이 드로어 하나가 그린다 |
| `HUnityLocalization/LocalizationKeyEnumSettingsSO.cs` | 60 | 키 열거형 생성 설정. `BaseEnumGeneratorSettingsSO<SharedTableData>` 파생 |
| `HUnityLocalization/LocalizationKeyEnumPanel.cs` | 132 | 키 열거형 생성 패널. `BaseEnumGeneratorPanel<SharedTableData, LocalizationKeyEnumSettingsSO>` 파생 |
| `HUnityLocalization/LocalizationKeyEnumWindow.cs` | 60 | 패널 호스트 창. 메뉴 `HCUP/Localization/Key Enum Generator` (`LocalizationKeyEnumWindow.cs:22`) |

`LocaleCodeMap` 은 런타임 어셈블리에 있다 (`../Runtime/HUnityLocalization/LocaleCodeMap.cs`). Import 와 런타임 전환이 같은 매핑을 써야 해서 단일 소스를 런타임에 두고 이 어셈블리가 참조한다.

---

## 계층 구조

```mermaid
flowchart TD
    XL["로컬라이제이션 엑셀<br/>UID / Korean / ... / Russian"]

    subgraph HE["HCUP.HExcel.Editor"]
    EL["ExcelLoader&lt;T&gt; - NPOI"]
    PARSE["LocalizationExcelParser<br/>HEADER_KEYS / Parse"]
    LD["LocalizationData"]
    AFU["AssetFolderUtility"]
    end

    subgraph HUL["HCUP.HUnityLocalization.Editor"]
    TLD["HUnityLocalizationTableLoader"]
    WIRE["LocalizationWiringWindow"]
    SLD["HSearchLocalizationDrawer"]
    KCA["LocalizationKeySearchCache"]
    KTX["LocalizationKeyEditorText"]
    KEP["LocalizationKeyEnumPanel"]
    end

    subgraph HUE["HCUP.HUtil.Editor"]
    BEP["BaseEnumGeneratorPanel"]
    end

    subgraph HIE["HCUP.HInspector.Editor"]
    HSP["HDropdownSearchPopup"]
    end

    subgraph HULR["HCUP.HUnityLocalization (Runtime)"]
    LCM["LocaleCodeMap"]
    MGR["UnityLocalizationManager"]
    ATT["HSearchLocalizationAttribute"]
    end

    subgraph HCL["HCUP.HcupLocalization"]
    EN["LocalizationLanguage (enum)"]
    end

    subgraph UL["com.unity.localization"]
    LOC["Locale"]
    STC["StringTableCollection"]
    ST["StringTable ×5"]
    LES["LocalizationEditorSettings"]
    end

    XL --> EL
    TLD --> EL
    TLD --> PARSE
    PARSE --> LD
    TLD --> LCM
    MGR --> LCM
    WIRE --> STC
    LCM --> EN
    LCM -->|"SystemLanguage"| LOC
    TLD --> AFU
    TLD --> LES
    LES --> LOC
    LES --> STC
    STC --> ST
    SLD --> ATT
    SLD --> HSP
    SLD --> KCA
    SLD --> KTX
    KTX -->|"en 테이블"| ST
    KEP --> BEP
    KEP -->|"Key, Id"| STC
```

`HcupLocalizationTableLoader`(같은 엑셀로 `LocalizationSO` 를 만드는 쌍둥이 로더)는
`HCUP.HExcel.Editor` 소속이지 이 어셈블리가 아니다.

**저작 도구 쪽 경계는 `HSearchLocalizationAttribute` 하나다.** 속성은 런타임 어셈블리에 있어 게임 코드 필드에 붙일 수 있고, 그리는 일과 키 · 미리보기 조회는 전부 이 어셈블리에 있다. 키 열거형 생성물은 게임 코드 폴더에 쓰이고, 런타임에서는 `UnityLocalizationManager.GetText(long)` 만 부른다.

---

## 데이터 모델

```csharp
// ../Runtime/HUnityLocalization/LocaleCodeMap.cs:28-34 - 매직 값 금지. 언어 식별의 유일한 기준이다.
static readonly Dictionary<LocalizationLanguage, SystemLanguage> systemLanguageMap = new() {
    { LocalizationLanguage.Korean,   SystemLanguage.Korean },
    { LocalizationLanguage.English,  SystemLanguage.English },
    { LocalizationLanguage.Japanese, SystemLanguage.Japanese },
    { LocalizationLanguage.Chinese,  SystemLanguage.ChineseSimplified },
    { LocalizationLanguage.Russian,  SystemLanguage.Russian },
};
```

`LocaleIdentifier` 를 **코드 문자열(`"ko"`, `"zh-Hans"`)이 아니라
`new LocaleIdentifier(SystemLanguage)` 로 만든다.** 코드 문자열 하드코딩을 피하려는
선택이고, 결과적으로 `ko` / `en` / `ja` / `zh-Hans` / `ru` 가 자동 결정된다.

**Chinese 는 간체(`ChineseSimplified`)로 고정이다** (`LocaleCodeMap.cs:32`). 번체가 필요하면
`LocalizationLanguage` enum 자체를 확장해야 한다.

| 산출물 | 위치 | 이름 |
|---|---|---|
| `Locale` ×5 | `{dataOutputPath}/Locales/` | `{LocalizationLanguage}.asset` (예: `Korean.asset`) |
| `StringTableCollection` | `{dataOutputPath}` | `"Localization"` |
| `StringTable` ×5 | 컬렉션 내부 | `LocaleIdentifier` 별 |

---

## 흐름 1 - Import (엑셀 → Unity Localization)

**Import 는 멱등하고, 원자성을 위해 순서가 설계돼 있다.**

```mermaid
sequenceDiagram
    participant U as DataEditorWindow
    participant L as HUnityLocalizationTableLoader
    participant P as LocalizationExcelParser
    participant M as LocaleCodeMap
    participant LES as LocalizationEditorSettings

    U->>L: ImportData()
    L->>L: workBook null 검사 / DataOutputPath 검사
    L->>P: Parse(ExcelToJsonAllSheets())
    P-->>L: LocalizationData 목록 - null 이면 중단

    rect rgb(245,250,255)
    Note over L,M: ① _EnsureLocales - 매핑 전량 검증 후에만 생성
    loop 전 언어
        L->>M: TryGetSystemLanguage(lang)
        alt 매핑 없음
            M-->>L: false → HLogger.Error → null 반환 (아무것도 만들지 않음)
        end
    end
    L->>L: AssetFolderUtility.EnsureFolder(localesPath)
    loop 전 언어
        L->>LES: GetLocales 에서 동일 Identifier 탐색
        alt 없음
            L->>LES: Locale.CreateLocale + CreateAsset + AddLocale
        end
    end
    end

    rect rgb(250,255,245)
    Note over L,LES: ② _EnsureTableCollection - 없으면 생성
    L->>LES: GetStringTableCollection("Localization")
    alt 없음
        L->>LES: CreateStringTableCollection("Localization", DataOutputPath, locales)
    end
    end

    rect rgb(255,250,240)
    Note over L,LES: ③ 전 언어 StringTable 확보 - 실패 시 데이터 변형 전에 중단
    loop locales
        L->>L: collection.GetTable ?? collection.AddNewTable
        alt 실패
            L-->>U: HLogger.Error 후 return - stale 제거 전이라 무손실
        end
    end
    end

    rect rgb(255,245,245)
    Note over L: ④ 확보 완료 후에만 stale 제거 + 기록
    L->>L: _RemoveStaleEntries - 엑셀에 없는 UID 를 컬렉션에서 제거
    loop tables × dataList
        L->>L: table.AddEntry(uid, text) + SetDirty
    end
    L->>L: SetDirty(SharedData) + SaveAssets + Refresh
    end
```

| 단계 | 코드 | 행 |
|---|---|---|
| 사전 검증 (workBook / DataOutputPath) | `ImportData` 도입부 | `:53-61` |
| 파싱 | `LocalizationExcelParser.Parse(ExcelToJsonAllSheets())` | `:63-64` |
| Locale 확보 | `_EnsureLocales()` | `:66-67`, `:147-187` |
| 컬렉션 확보 | `_EnsureTableCollection(locales)` | `:69-70`, `:191-201` |
| **전 테이블 선확보** | `tables` 딕셔너리 구성 | `:72-83` |
| stale 제거 | `_RemoveStaleEntries` | `:86`, `:203-214` |
| 기록 | `pair.Value.AddEntry(uid, text)` | `:88-93` |
| 저장 | `SetDirty` + `SaveAssets` + `Refresh` | `:95-98` |

### 두 번의 "선검증" 이 원자성의 핵심이다

**① `_EnsureLocales` 는 매핑 검증 루프를 Locale 생성 루프 앞으로 분리했다** (`:150-158`).
enum 이 확장됐는데 `LocaleCodeMap` 에 매핑을 안 넣으면, 검증 없이는 앞쪽 언어만 Locale
에셋으로 만들어지고 뒤에서 실패해 **고아 Locale** 이 남는다.

**② `ImportData` 는 전 언어 `StringTable` 확보를 stale 제거 앞으로 옮겼다** (`:72-83`
주석). 순서가 반대면 `AddNewTable` 이 중간에 실패했을 때 "stale 은 이미 지웠는데 일부
언어만 갱신된" 상태가 남는다. 테이블 신설은 추가적 부수효과라 무손실이다.

```csharp
// HUnityLocalizationTableLoader.cs:72-83
// 1) 모든 언어의 StringTable 을 먼저 확보 - 실패 시 데이터 변형 전에 중단 (테이블 신설은 추가적 부수효과라 무손실)
var tables = new Dictionary<LocalizationLanguage, StringTable>(locales.Count);
foreach (var pair in locales) {
    var identifier = pair.Value.Identifier;
    var table = collection.GetTable(identifier) as StringTable;
    if (table == null) table = collection.AddNewTable(identifier) as StringTable;
    if (table == null) {
        HLogger.Error($"[HUnityLocalizationTableLoader] '{identifier.Code}' StringTable 생성 실패. ...");
        return;
    }
    tables[pair.Key] = table;
}
```

### stale UID 정리

```csharp
// HUnityLocalizationTableLoader.cs:203-214 - 역방향 순회로 RemoveEntry
var sharedEntries = collection.SharedData.Entries;
for (int k = sharedEntries.Count - 1; k >= 0; k--) {
    if (importedUids.Contains(sharedEntries[k].Key)) continue;
    collection.RemoveEntry(sharedEntries[k].Id);
}
```

**엑셀에서 지운 UID 는 컬렉션에서도 사라진다.** 엑셀이 유일한 source of truth 라는 뜻이고,
Localization Tables 창에서 직접 추가한 항목은 다음 Import 때 조용히 삭제된다.

---

## 흐름 2 - Export (Unity Localization → 엑셀)

```mermaid
flowchart TD
    E["ExportData()"] --> C{"GetStringTableCollection('Localization')"}
    C -->|null| E1["HLogger.Error 'Import를 먼저 실행하세요' → 종료"]
    C -->|있음| L["전 언어 순회"]
    L --> M{"LocaleCodeMap 매핑 있나"}
    M -->|아니오| E2["HLogger.Error → 종료 (부분 Export 없음)"]
    M -->|예| T{"collection.GetTable 이 있나"}
    T -->|아니오| E3["HLogger.Error → 종료"]
    T -->|예| MAP["tableMap[lang] = table"]
    MAP --> UID["SharedData.Entries 의 Key 수집 → Ordinal 정렬"]
    UID --> J["UID 별 JObject 구성<br/>없는 값은 빈 문자열"]
    J --> X["JsonToExcel(arr, 'Localization')"]
```

Export 도 Import 와 같은 방침이다 - **전 언어 테이블을 먼저 확보하고, 하나라도 없으면
아무것도 내보내지 않는다** (`:113-124`).

UID 를 `StringComparer.Ordinal` 로 정렬하므로(`:130`) Export 결과는 결정적이다. diff 가
의미를 갖는다.

---

## 흐름 3 - 키 검색 드로어 (`[HSearchLocalization]`)

```mermaid
flowchart TD
    G["OnGUI"] --> TY{"string 또는 long 필드인가"}
    TY -->|아니오| ER["오류 문구 표시"]
    TY -->|예| PEND["_ApplyPending - 보류된 선택 반영"]
    PEND --> ROW1["1줄 - string 은 키 입력, long 은 키 이름 읽기 전용 + 검색 버튼"]
    PEND --> ROW2["2줄 - 읽기 전용 미리보기 (en)"]
    ROW1 -->|"버튼"| KEYS["LocalizationKeySearchCache.TryGetKeys"]
    KEYS --> POP["HDropdownSearchPopup - 값은 키 목록 인덱스"]
    POP -->|"선택"| WR["_WriteKey - string 은 키, long 은 GetKeyId(키)"]
    ROW2 --> PV["GetPreviewText(키) 또는 GetPreviewText(Id)"]
```

- 팝업 선택 콜백은 GUI 주기 밖에서 불린다. 그래서 바로 쓰고(`_WriteNow`, `HSearchLocalizationDrawer.cs:137`), 덮였을 때를 대비해 다음 `OnGUI` 에서 한 번 더 쓴다(`_ApplyPending`, `:129`). `HDropdownField` 와 같은 방식이다.
- 필드 타입별 차이는 `_ReadKey`(`:72`) / `_WriteKey`(`:77`) 두 곳에만 있다. long 필드는 숫자 대신 키 이름을 읽기 전용으로 보이고(`_DrawKeyField`, `:93`), 값은 검색 버튼으로만 바꾼다. 고른 키에 Id 가 없으면 에러 로그를 남기고 쓰지 않는다.
- 보류 키는 `{대상 EntityId}:{propertyPath}` 다 (`:149`). `GetInstanceID` 폐기 경고를 피해 `GetEntityId` 를 쓴다.
- **Odin 전용 드로어를 두지 않는다.** Odin 은 `PropertyAttribute` 의 Unity 드로어를 다음 단계로 직접 호출한다. Odin 드로어와 이 드로어를 둘 다 두면 버튼과 미리보기가 두 번 그려진다 (2026-10-03 관측).
- 미리보기는 컬렉션의 영어(`en`) 테이블에서 읽는다 (`LocalizationKeyEditorText.cs:29`). 키가 비었거나(long 은 0) 테이블에 없으면 빈칸이고, `en` 테이블이 없을 때만 괄호 문구를 보인다 (`:43`, `:54`).

---

## 흐름 4 - 키 열거형 생성

```mermaid
sequenceDiagram
    participant W as LocalizationKeyEnumWindow
    participant P as LocalizationKeyEnumPanel
    participant B as BaseEnumGeneratorPanel
    participant C as EnumGeneratorCore
    participant S as SharedTableData

    W->>P: Draw(this)
    P->>B: 설정 슬롯 / 대상 목록 / 출력 / Generate
    B->>C: TryValidateOutput - 열거형 이름, 폴더 존재, HCUP 밖
    B->>P: CollectSources(대상)
    P->>S: Entries 순회
    S-->>P: (Key, Id) - 빈 키 · Id 0 은 오류
    B->>C: TryMerge - 값 충돌 · 이름 충돌이면 중단
    B->>B: 정렬 - 키 서수 순 (CompareMembers)
    B->>C: BuildEnumSource(..., "long")
    B->>P: AddExtraFiles - LocalizationTable.g.cs
    B->>C: Write - UTF-8 BOM, ImportAsset
```

생성물 (게임 코드 폴더):

```csharp
public enum LocalizationKeys : long {
    /// <summary> auth.checking </summary>
    auth_checking = 3929808922,
    // ...
}
public static class LocalizationTable {
    public static string GetText(this LocalizationKeys key) => UnityLocalizationManager.GetText((long)key);
    public static string GetText(this LocalizationKeys key, params (string name, object value)[] values) => UnityLocalizationManager.GetText((long)key, values);
}
```

- 원소 이름은 키를 식별자로 바꾼 것이다 (`.` → `_`). `a.b` 와 `a_b` 처럼 같은 이름이 되는 키가 있으면 생성이 실패한다. 자동 개명하지 않는다.
- 값은 `SharedTableEntry.Id` 그대로다 (`LocalizationKeyEnumPanel.cs:64-79`). 실제 키 608개 모두 int 범위를 넘어 바탕 타입이 `long` 이다 (`:31`).
- 대상(`SharedTableData`)은 `UnityLocalizationManager.tableName` 과 같은 컬렉션이어야 한다. 다른 컬렉션의 Id 는 매니저가 찾지 못한다.

---

## 사용 예

**코드로 호출하는 경로가 아니다.** `[DataEditorEntry("01. HUnityLocalization")]` 로
`HExcel` 의 Data Editor Window 에 항목으로 등록된다 (`:40`).

1. `HCUP/Windows/Data Editor Window` → `01. HUnityLocalization` 선택
2. 엑셀 파일 할당 (컬럼: `UID | Korean | English | Japanese | Chinese | Russian`)
3. `dataOutputPath` 지정 (예: `Assets/Data/Localization`) - **필수**
4. `ImportData()` 실행 → `{경로}/Locales/*.asset` 5개 + `Localization` 컬렉션 생성 확인

런타임에서는 이 어셈블리를 전혀 쓰지 않는다.

```csharp
// 전환은 런타임 동반 어셈블리의 단일 경로다 (HcupLocalization 의 LocalizationManager 가 아니다)
await UnityLocalizationManager.SetLanguageAsync(LocalizationLanguage.English);

// 코드에서 동적 값이 끼는 문자열을 조립한다
string amount = UnityLocalizationManager.GetText("some.count_token", ("count", 3));
```

```csharp
// 인스펙터에서 키를 고르는 필드 - 검색 버튼 + 영어 미리보기 (에디터 전용 표시)
[HSearchLocalization]
[SerializeField]
string toolTipKey;      // 키 문자열 저장 -> UnityLocalizationManager.GetText(toolTipKey)

[HSearchLocalization]
[SerializeField]
long toolTipId;         // 패키지 키 Id 저장 -> ((LocalizationKeys)toolTipId).GetText()

// 코드에서 키를 쓸 때 - 생성된 키 열거형 (값 = 패키지 키 Id)
string fail = LocalizationKeys.auth_fail_network.GetText();
```

---

## 주의할 점

### 계약

1. **`com.unity.localization` 1.5 미만 / 미설치 환경에서는 어셈블리 자체가 컴파일되지
   않는다.** `versionDefines` 가 `[1.5,999.0.0]` 범위에서만
   `HCUP_UNITY_LOCALIZATION` 을 정의하고, `defineConstraints` 가 그것을 요구한다.
2. **`dataOutputPath` 설정이 필수다** (`:58-61`). `Locale` 은
   `{dataOutputPath}/Locales/` 에, 컬렉션은 `{dataOutputPath}` 에 만들어진다. Assets
   하위의 유효한 경로여야 한다 (`:198` 에러 메시지).
3. **엑셀이 유일한 source of truth 다.** Import 는 엑셀에 없는 UID 를
   `collection.RemoveEntry` 로 제거한다 (`:203-214`). Localization Tables 창에서 직접
   넣은 항목은 다음 Import 에 사라진다.
4. **Import 는 멱등하다.** `AddEntry` 는 같은 키를 갱신하고, `Locale` 과 컬렉션은
   존재하면 재사용한다 (`:171-182`, `:192-193`).
5. **`LocalizationLanguage` enum 을 확장하면 `LocaleCodeMap` 도 반드시 확장해야 한다.**
   매핑이 없으면 Import / Export 모두 **아무것도 하지 않고** 실패한다 (`:153-156`,
   `:114-117`). 이는 부분 생성을 막기 위한 의도된 설계다.
6. **Chinese 는 간체 고정이다** (`LocaleCodeMap.cs:32`). 번체 지원은 enum 확장 경로다.
7. **`Locale` 매칭은 파일명이 아니라 `LocaleIdentifier` 비교다** (`:171-176`). 이미
   프로젝트에 같은 Identifier 의 Locale 이 있으면 그것을 재사용하고 새로 만들지 않는다 -
   에셋 파일명이 `Korean.asset` 이 아니어도 상관없다.

### 정리 대상

8. **클래스 본체가 `#if UNITY_EDITOR` 로 한 번 더 감싸여 있다** (`:42`, `:216`).
   asmdef 가 이미 `includePlatforms: ["Editor"]` 이므로 중복 가드다. 다만 파일 헤더의
   Dev Log 가 "디렉터리 관용 정합" 을 이유로 명시했으므로 의도된 중복이다.
9. **`Export` 의 언어 순회가 `Enum.GetValues` 순서에 의존한다** (`:110`, `:136`).
   `LocalizationLanguage` 항목 순서를 바꾸면 Export 엑셀의 컬럼 순서가 바뀐다. Import
   쪽은 `HEADER_KEYS` 기준이라 영향이 없어, 두 방향의 컬럼 순서 기준이 다르다.
10. **`_EnsureTableCollection` 은 기존 컬렉션의 Locale 구성을 검증하지 않는다**
    (`:191-201`). 이미 `"Localization"` 컬렉션이 있으면 그대로 반환하므로, 그 컬렉션이
    5개 언어를 다 갖고 있지 않아도 통과한다. 뒤의 `AddNewTable` 이 메워주긴 하지만,
    컬렉션 자체가 다른 목적으로 만들어진 동명 컬렉션이어도 그대로 쓴다.
11. **`ExportData` 는 `dataOutputPath` 를 검사하지 않는다** (`:103-143`). `JsonToExcel`
    이 어디에 쓰는지가 `HExcel` 쪽 규약에 달려 있고, Import 와 달리 사전 가드가 없다.
12. **`Newtonsoft.Json.Linq` 를 쓰지만 asmdef 에 명시 참조가 없다** (`:33`). asmdef 가 `overrideReferences: false` 라 프로젝트의 자동 참조 precompiled DLL(`Newtonsoft.Json.dll`)로 해석된다. asmdef `references` 는 전이되지 않으므로 `HCUP.HExcel.Editor` 를 거쳐 들어오는 것이 아니다. Newtonsoft.Json 이 없는 프로젝트에서는 `HExcel` 과 함께 컴파일되지 않는다.

### 계약 (키 검색 · 키 열거형)

13. **`[HSearchLocalization]` 은 string 또는 long 필드에 붙인다.** 다른 타입이면 오류 문구를 그린다 (`HSearchLocalizationDrawer.cs:29`, `:46`).
14. **이 속성에 Odin 드로어를 만들지 않는다.** 흐름 3 참조. Odin 종속은 이 어셈블리에 없다.
15. **키 열거형 설정 에셋은 프로젝트당 1개다.** 2개 이상이면 경고 후 첫 번째를 쓴다 (`LocalizationKeyEnumSettingsSO.cs:40`).
16. **테이블 컬렉션을 지우고 다시 만들면 키 Id 가 바뀐다.** 키 열거형을 다시 생성한다. 엑셀 Import 는 같은 키의 Id 를 유지한다.
17. **출력 폴더가 HCUP 패키지 안이면 생성을 거부한다** (`EnumGeneratorCore.TryValidateOutput`, `HCUP.HUtil.Editor`).
18. **생성된 키 열거형 타입은 직렬화 필드로 쓰지 않는다.** 바탕 타입이 `long` 이라 Unity 가 직렬화하지 않는다 (2026-10-03 에디터 실측). 인스펙터에 저장할 키는 `[HSearchLocalization] long` 필드에 둔다.

---

## 확장 지점

| 하고 싶은 것 | 손댈 곳 |
|---|---|
| 언어 추가 | `LocalizationLanguage` enum(`HCUP.HcupLocalization`) → `LocaleCodeMap.systemLanguageMap` (`LocaleCodeMap.cs:28-34`) → 엑셀 컬럼 |
| 중국어 번체 지원 | enum 에 `ChineseTraditional` 추가 후 `LocaleCodeMap` 매핑 (`LocaleCodeMap.cs:32` 주변) |
| 컬렉션 이름 변경 | `TABLE_COLLECTION_NAME` (`:44`) - Export 의 조회 키이기도 하다 |
| Locale 출력 폴더 변경 | `LOCALES_FOLDER_NAME` (`:45`) + `_EnsureLocales` 의 `localesPath` (`:161`) |
| stale 제거 비활성화 | `ImportData` 에서 `_RemoveStaleEntries` 호출 제거 (`:86`) |
| 엑셀 헤더 규격 변경 | `LocalizationExcelParser.HEADER_KEYS` (`HCUP.HExcel.Editor`) - 두 로더가 공유하므로 양쪽에 반영된다 |
| Data Editor Window 표시명 | `[DataEditorEntry("01. HUnityLocalization")]` (`:40`) |
| 미리보기 언어 변경 | `LocalizationKeyEditorText.PREVIEW_LOCALE_CODE` (`LocalizationKeyEditorText.cs:29`) |
| 키 열거형 부가 출력 추가 | `LocalizationKeyEnumPanel.AddExtraFiles` (`LocalizationKeyEnumPanel.cs:83`) |
| 열거형 생성 공통 규칙 | `HCUP.HUtil.Editor` 의 `EnumGeneratorCore` / `BaseEnumGeneratorPanel` |

---

## 히스토리

### 2026-10-04 :: GetText 확장 클래스 이름을 `LocalizationTable` 로 고정

- 이전: 부가 파일이 `{열거형 이름}Text.g.cs` (예: `LocalizationKeysText`) 였다.
- 현재: 클래스 · 파일 이름이 `LocalizationTable` 이다. 사용자가 생성물에서 정한 이름을 생성기가 그대로 만든다. Unity Localization 의 `UnityEngine.Localization.Tables.LocalizationTable` 과 이름이 같지만 게임 네임스페이스에 있고 `key.GetText()` 확장으로만 쓰므로 충돌하지 않는다.

### 2026-10-03 :: 키 검색 드로어와 키 열거형 생성기 추가

- 이전: 파일은 `HUnityLocalizationTableLoader.cs` 와 `LocalizationWiringWindow.cs` 두 개였다. 2026-10-02 에 해시 값 키 열거형 생성기(`LocalizationKeyEnumGenerator` 등)와 int 드롭다운 공급자를 넣었다가 2026-10-03 에 제거했다.
- 현재: `[HSearchLocalization]` 드로어 계열(`LocalizationKeyReader`, `LocalizationKeySearchCache`, `LocalizationKeyEditorText`, `HSearchLocalizationGUI`, `HSearchLocalizationDrawer`)과 패키지 Id 키 열거형 생성기(`LocalizationKeyEnumSettingsSO`, `LocalizationKeyEnumPanel`, `LocalizationKeyEnumWindow`)가 있다. asmdef 에 `HCUP.HUtil.Editor` · `HCUP.HInspector(.Editor)` 참조가 추가됐다.
- 현재: 같은 날 만든 Odin 드로어 어셈블리는 Odin 비종속 방침에 따라 삭제됐다.
- 현재: `[HSearchLocalization]` 이 long 필드(패키지 키 Id)를 지원한다. 키 ↔ Id 변환(`LocalizationKeySearchCache.GetKeyId` / `GetKey`)과 Id 미리보기가 추가됐다.
- 현재: 같은 날 `SearchLocalization*` 이름을 `HSearchLocalization*` 으로 바꿨다 (HCUP 속성 접두 H, 드로어 이름 = 속성 이름 관례).

### 2026-09-17 :: `LocaleCodeMap` 을 Runtime 어셈블리로 이동, `LocalizationWiringWindow` 추가

- 이전: 이 어셈블리가 `LocaleCodeMap` 을 소유했고, `HUnityLocalization` 갈래 전체가 에디터 전용이었다. 파일은 `HUnityLocalizationTableLoader.cs` 와 `LocaleCodeMap.cs` 였다.
- 현재: `LocaleCodeMap` 은 `HCUP.HUnityLocalization`(Runtime) 으로 옮겨 이 어셈블리가 참조한다. 텍스트 컴포넌트 배선 창 `LocalizationWiringWindow` 가 추가됐고, asmdef 에 `HCUP.HUnityLocalization` / `Unity.TextMeshPro` 참조가 추가됐다.
