# HCUP.HUnityLocalization

> 어셈블리: `HCUP.HUnityLocalization` (`HUnityLocalization/Runtime/HCUP.HUnityLocalization.asmdef`, rootNamespace `HUnityLocalization`)
> 의존: `UniTask`, `Unity.Localization`, `Unity.ResourceManager`, `HCUP.HCore`, `HCUP.HDiagnosis`, `HCUP.HInspector`, `HCUP.HcupLocalization`
> 컴파일 조건: `defineConstraints: ["HCUP_UNITY_LOCALIZATION"]` + `versionDefines` - `com.unity.localization` `[1.5, 999.0.0]` 설치 시 자동 정의
> 동반 어셈블리: `HCUP.HUnityLocalization.Editor` (엑셀 → Locale / StringTableCollection 변환 파이프라인)

---

## 요약

Unity 네이티브 Localization 의 **언어 전환 단일 경로**, **코드용 문자열 토큰 조회**, **코드용 키 Id 조회**를 담는다. 에디터 전용 속성 `[HSearchLocalization]` 의 선언도 이 어셈블리에 있다 (드로어는 Editor 어셈블리).

이 어셈블리가 없어도 네이티브 Localization 은 동작한다. `LocalizeStringEvent` 로 배선된 UI 는
`LocalizationSettings.SelectedLocale` 만 바뀌면 스스로 갱신된다. 이 어셈블리가 메우는 것은 그
경로가 답하지 못하는 세 가지다.

1. **전환 경로가 흩어진다.** 씬마다 코드마다 `SelectedLocale` 을 직접 대입하면 전환 시점에
   함께 해야 할 일(폰트 교체 등)을 걸 지점이 없다.
2. **동적 값이 끼는 문자열은 배선으로 만들 수 없다.** `{count}개` 처럼 값이 런타임에 정해지는
   문자열은 코드가 토큰을 조회해 조립해야 한다.
3. **문자열 키는 오타를 컴파일러가 잡지 못한다.** 생성 열거형 `LocalizationKeys`(값 = 패키지 키 Id)로 부르면 키가 컴파일 대상이 되고, 조회는 `GetText(long)` 이 패키지의 Id 표로 끝낸다.

## 파일 지도

| 경로 | 역할 |
|---|---|
| `HUnityLocalization/UnityLocalizationManager.cs` | 싱글톤 매니저 + static 파사드. 전환과 토큰 조회 |
| `HUnityLocalization/LocaleCodeMap.cs` | `LocalizationLanguage` ↔ Unity 언어 식별자 매핑 단일 소스 |
| `HUnityLocalization/HSearchLocalizationAttribute.cs` | 에디터 전용 속성 선언. string(키) 또는 long(패키지 키 Id) 필드에 키 검색 + 영어 미리보기를 붙인다. `[Conditional("UNITY_EDITOR")]` (`HSearchLocalizationAttribute.cs:29`) |

Import 와 런타임 전환이 같은 매핑을 써야 하므로 `LocaleCodeMap` 은 런타임에 두고 Editor 어셈블리가 참조한다.

---

## API

| 멤버 | 성격 | 하는 일 |
|---|---|---|
| `SetLanguage(LocalizationLanguage)` | static | 전환한다. 완료를 기다리지 않는다 |
| `SetLanguageAsync(LocalizationLanguage)` | static, `UniTask<bool>` | 전환하고 테이블 준비까지 기다린다 |
| `GetText(string token)` | static | 토큰의 현재 언어 문자열. 자리표시자는 그대로 둔다 |
| `GetText(string token, params (string, object)[])` | static | 이름 있는 자리표시자를 치환한 문자열 |
| `GetText(long keyId)` | static | 패키지 키 Id 의 현재 언어 문자열. 실패하면 빈 문자열 |
| `GetText(long keyId, params (string, object)[])` | static | Id 조회 + 자리표시자 치환 |
| `IsReady` | static | 테이블 캐시 완료 여부 |
| `LanguageChanged` | static event | 전환이 적용된 뒤 1회 발화 |
| `DefaultLanguage` / `AppliedLanguage` / `TableName` | 인스턴스 | 등록된 기본값(미사용 시 null)과 실제 적용값 |

```csharp
// 전환 - 전역 단일 경로
await UnityLocalizationManager.SetLanguageAsync(LocalizationLanguage.English);

// 조회 - 값이 끼지 않는 문자열
string title = UnityLocalizationManager.GetText("some.token");

// 조립 - 이름 있는 자리표시자
string amount = UnityLocalizationManager.GetText("some.count_token", ("count", 3));

// 키 Id - 게임 코드에 생성된 열거형 확장. 내부는 GetText((long)key)
string fail = LocalizationKeys.auth_fail_network.GetText();

// 인스펙터에서 고른 키 - long 필드에 패키지 키 Id 가 저장된다
[HSearchLocalization] [SerializeField] long toolTipId;
string tip = ((LocalizationKeys)toolTipId).GetText();
```

---

## 동작

```mermaid
flowchart TD
    S["Start"] --> I["InitializationOperation 대기"]
    I --> P1{"PlayerPrefs 저장값 있나"}
    P1 -->|있음| AP["_ApplyLanguageAsync"]
    P1 -->|없음| P2{"useDefaultLanguage 켜져 있나"}
    P2 -->|있음| AP
    P2 -->|없음| P3{"앱 언어가 LocaleCodeMap 에 있나"}
    P3 -->|예| AP
    P3 -->|아니오| SS["Startup Selector 결과 사용"]
    AP --> C["_CacheTableAsync - StringTable 1회 캐시"]
    SS --> C
    AP --> SV["_SetAppliedLanguage - 값이 바뀌면 PlayerPrefs 저장"]
    SS --> SV

    R["SetLanguageAsync(language)"] --> M{"LocaleCodeMap 매핑 있나"}
    M -->|없음| E2["HLogger.Error - 매핑 추가"]
    M -->|있음| L{"Locale 에셋 있나"}
    L -->|없음| E3["HLogger.Error - Import 실행"]
    L -->|있음| C2["테이블 캐시"]
    C2 --> A["SelectedLocale 대입"]
    A --> EV["LanguageChanged 발화"]

    G["GetText(token)"] --> T{"table 캐시됐나"}
    T -->|아니오| E4["에러 로그 + 토큰 반환"]
    T -->|예| GE["table.GetEntry(token).LocalizedValue"]

    GI["GetText(long keyId)"] --> T2{"table 캐시됐나"}
    T2 -->|아니오| E5["에러 로그 + 빈 문자열"]
    T2 -->|예| GL["table.GetEntry(keyId) - Id 표 직접"]
```

### 시작 언어 결정 순서

`Start` 가 시작 언어를 정한다. 순서는 **저장값 → 매니저 기본값 → 앱(기기) 언어**다. 적용 언어가
바뀌면 그때마다 `PlayerPrefsHandler` 로 저장되므로, 두 번째 실행부터는 항상 1번 갈래로 들어온다.
세 갈래가 모두 비면(앱 언어가 `LocaleCodeMap` 에 없는 경우) 강제하지 않고 Startup Locale Selector
결과를 그대로 쓴다. 그 결과는 Localization Settings 에셋의 Startup Locale Selectors 구성 순서가 정한다. 이 경로도 `_SyncAppliedLanguage` 를 거쳐 적용 언어를 저장한다.

인스펙터에는 토글 `useDefaultLanguage` 와 언어 `defaultLanguage` 가 있다. 토글이 꺼져 있으면 2번 갈래를
건너뛰고 앱 언어를 쓴다. 매니저가 씬에 없으면 Startup Selector 가 시작 언어를 정하고, 배선된 UI
텍스트는 그대로 동작한다.

직렬화 필드에 `Nullable<T>` 를 쓰지 않는다. Odin 환경에서 직렬화된 `Nullable<enum>` 필드를 인스펙터에
그리면 `OnInspectorGUI` 에서 빠져나오지 못해 에디터가 멈추는 것을 확인했다. 선택적 값은 동반 `bool` 로
표현하고, `Nullable<T>` 는 프로퍼티 반환형으로만 쓴다.

### 조회는 동기 API 를 쓰지 않는다

`LocalizedStringDatabase.GetLocalizedString` 의 동기 오버로드는 `AsyncOperationUtility.SynchronousLoad`
를 타고, 그 구현은 `op.IsDone ? op.Result : op.WaitForCompletion()` 이다. 미로드 핸들에서는
`WaitForCompletion` 으로 떨어지고 **WebGL 은 이를 지원하지 않는다.**

그래서 전환 시점에 `StringTable` 을 캐시하고, 조회는 `GetEntry(token)` 의 메모리 조회로 끝낸다.
WebGL 안전성이 구조로 보장되고, 조회 비용이 프레임에 영향을 주지 않는다.

### 자리표시자를 직접 치환한다

Import 는 `SmartFormatTag` 메타데이터를 심지 않으므로 **생성된 엔트리는 전부 비 Smart** 다.
비 Smart 엔트리는 `string.Format` 규칙을 따르는데, 엑셀의 자리표시자는 `{0}` 이 아니라
`{count}` 같은 **이름 형태**다. 이 조합에서는 인자를 넘기면 `FormatException` 이 나고, 넘기지
않으면 중괄호가 그대로 출력된다.

`GetText(token, ("count", 3))` 는 원문을 받아 `StringBuilder.Replace` 로 직접 치환한다. 엑셀
표기와 importer 를 건드리지 않고 이름 있는 자리표시자를 쓸 수 있다.

### 키 Id 조회는 역표를 만들지 않는다

키 열거형의 값은 패키지가 키마다 발급한 `SharedTableEntry.Id`(long)다. 엑셀 Import 는 같은 키를 갱신만 하므로 Id 가 유지된다.

| 조회 | 패키지 내부 경로 | 런타임에 새로 생기는 것 |
| --- | --- | --- |
| `GetText(string)` | 공유 키 데이터의 키 표(`m_KeyDictionary`) → Id → 번역 표 | 키 표. 첫 문자열 조회 때 전체 키를 돌며 만든다 (패키지 `SharedTableData.FindWithKey`) |
| `GetText(long)` | 번역 표(`StringTable.m_TableEntries`)만 | 없음. 번역 표는 테이블 로드 때 이미 있다 |

열거형 → long 은 캐스팅이라 비용이 0 이다. 실제 키 608개로 잰 값 (Unity Mono, x64): 문자열 키 조회 27.8 ns, `enum.ToString()` 276.7 ns + 매 호출 할당. 열거형 이름을 문자열로 바꿔 조회하는 방식은 쓰지 않는다.

키 열거형 파일은 이 어셈블리가 아니라 게임 코드 폴더에 생성된다 (Editor 어셈블리의 `LocalizationKeyEnumPanel`).

---

## 주의할 점

1. **static 파사드는 씬에 매니저가 있어야 동작한다.** 없으면 에러 로그를 남기고 전환은 무동작,
   조회는 토큰 문자열을 반환한다. 조용한 실패를 만들지 않는다.
2. **조회 실패는 에러 로그를 남기고, 문자열 조회는 토큰을, Id 조회는 빈 문자열을 반환한다.** 미로드 / 키 없음 / 값이 빈 문자열 세 경우를 각각 다른 메시지로 구분한다 (문자열 `UnityLocalizationManager.cs:321-345`, Id `:348-372`). 엑셀에서 비워 둔 언어 칸은 세 번째 경우에 걸린다. Id 는 사람이 읽을 대체 문자열이 없어 빈 문자열을 돌려준다.
3. **테이블 이름은 Import 규약과 같아야 한다.** 기본값 `"Localization"` 은
   `HUnityLocalizationTableLoader.TABLE_COLLECTION_NAME` 과 같은 값이다. 한쪽을 바꾸면 양쪽을 바꾼다.
4. **클래스 이름이 `LocalizationManager` 가 아니다.** `HCUP.HcupLocalization` 에 같은 이름의
   매니저가 있고 두 어셈블리 모두 `autoReferenced` 라, 한 파일에서 두 네임스페이스를 함께 쓰면
   `CS0104` 가 난다. 타입 이름으로 갈래를 드러내 충돌을 없앤다.
5. **언어 선택은 `PlayerPrefsHandler` 로 보존된다.** 적용 언어가 바뀔 때마다 키
   `UnityLocalizationManager.Language` 에 저장되고 다음 실행에서 가장 먼저 복원된다.
   `PlayerPrefLocaleSelector` 는 쓰지 않는다. 그 클래스는 XML 주석과 달리 `PostInitialization` 에서
   1회만 기록하고, 평문 `PlayerPrefs` 를 쓴다. 첫 실행 이후에는 저장값이 우선하므로 OS 언어를 바꿔도
   앱 언어는 따라 바뀌지 않는다.
6. **`LocalizationLanguage` enum 을 확장하면 `LocaleCodeMap` 도 확장한다.** 매핑이 없으면
   전환이 에러 로그를 남기고 실패한다.
7. **패키지 키 Id 는 테이블 컬렉션을 지우고 다시 만들면 바뀐다.** 그때는 키 열거형을 다시 생성한다. 엑셀 Import 로 갱신만 하면 유지된다.
8. **`[HSearchLocalization]` 은 런타임 동작이 없다.** `[Conditional("UNITY_EDITOR")]` 라 빌드에서 사용처 메타데이터가 사라진다. string(키) 또는 long(패키지 키 Id) 필드에 붙인다.
9. **키 열거형(`LocalizationKeys`, 바탕 `long`) 타입 필드는 Unity 가 직렬화하지 않는다.** 에디터 실측에서 `SerializedProperty` 가 null 이고 `EditorJsonUtility` 출력에 필드가 없었으며, 씬에 적힌 값은 0 으로 읽혔다. 인스펙터 값은 `[HSearchLocalization] long` 필드에 저장하고 코드에서 `((LocalizationKeys)id).GetText()` 로 쓴다.

---

## 확장 지점

| 하고 싶은 것 | 손댈 곳 |
|---|---|
| 언어 추가 | `LocalizationLanguage` enum(`HCUP.HcupLocalization`) → `LocaleCodeMap.systemLanguageMap` |
| 전환 시 폰트 교체 | `UnityLocalizationManager.LanguageChanged` 구독 |
| 테이블 컬렉션 이름 변경 | 매니저의 `tableName` 필드 + `HUnityLocalizationTableLoader.TABLE_COLLECTION_NAME` |
| 저장 키 변경 | `UnityLocalizationManager` 의 `PREFS_LANGUAGE_KEY` |
| 기기 언어를 다시 따르게 | 저장 키(`UnityLocalizationManager.Language`) 삭제 |
| 토큰 조회 실패 정책 변경 | `_TryGetEntryValue(string)` (현재는 에러 로그 + 토큰 반환) |
| 키 열거형 다시 생성 | Editor 메뉴 `HCUP/Localization/Key Enum Generator` |

---

## 히스토리

### 2026-10-03 :: 키 Id 조회와 `HSearchLocalizationAttribute` 추가

- 이전: 조회는 `GetText(string)` 하나였다. 2026-10-02 에 해시 값 키 Id 와 `GetText(int)` 를 넣었는데, 첫 호출 때 전체 키를 해시해 역표를 만드는 구조였다.
- 현재: 해시 키 Id 와 역표를 제거하고, 패키지 키 Id 로 번역 표를 바로 찾는 `GetText(long)` / `GetText(long, values)` 를 두었다. 에디터 전용 속성 `HSearchLocalizationAttribute` 를 추가했다.
- 현재: `[HSearchLocalization]` 이 long 필드(패키지 키 Id)도 받는다. 키 열거형 타입 필드가 직렬화되지 않는 것을 에디터에서 확인한 뒤의 결정이다.
- 현재: 같은 날 `SearchLocalization*` 이름을 `HSearchLocalization*` 으로 바꿨다 (HCUP 속성 접두 H, 드로어 이름 = 속성 이름 관례).

### 2026-09-17 :: `LocaleCodeMap` 을 Editor 에서 Runtime 으로 이동

- 이전: `LocaleCodeMap` 은 `HCUP.HUnityLocalization.Editor` 소속이었다.
- 현재: 이 어셈블리로 옮기고 역방향 조회(`TryGetLanguage(LocaleIdentifier, out LocalizationLanguage)`)를 추가했다.
