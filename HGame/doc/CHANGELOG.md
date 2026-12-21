# HGame Changelog

## [Unreleased] - 2026-08-04

### 주요 변경

- `InitManager<TSelf>` 를 `SceneFlowManager<TSelf>` 로 개칭했습니다 (2026-12-22). 이 매니저는 초기화만이 아니라 진행 · 일시정지 · 재개 · 종료까지 씬 흐름 전체를 다룹니다. 파일 guid 는 보존되어 기존 씬/프리팹 참조는 유지됩니다. 모듈 계열(`BaseInitModule`, `IInitModule`, `InitContext`, `InitPhaseType`)과 폴더 `InitModule` 은 이름을 유지합니다.
- `GameModule` 을 `InitModule` 로 개칭했습니다. 폴더(`Runtime/HGame/InitModule`, `Samples~/InitModule`)와 클래스(`BaseGameModule` → `BaseInitModule`, `IGamePhaseModule` → `IInitModule`, `GameManager<TSelf>` → `InitManager<TSelf>`, `GameContext` → `InitContext`, `GamePhaseType` → `InitPhaseType`)를 함께 정리했습니다. 파일 guid 는 보존되어 기존 씬/프리팹 참조는 유지됩니다.
- 구현체와 호출부가 없던 `IGameInitRequire` 인터페이스를 삭제했습니다.
- 파일명과 타입명이 불일치하던 `IGamePhase.cs` 를 `IInitModule.cs` 로 정리했습니다.

### 마이그레이션 / 주의

- `InitManager<TSelf>` 를 상속하던 코드는 `SceneFlowManager<TSelf>` 로 치환하십시오. 공개 API(`Game*Async`, `Phase`, `PhaseEntered`)는 변경 없습니다.
- `BaseGameModule` / `IGamePhaseModule` / `GameManager<TSelf>` / `GameContext` / `GamePhaseType` 을 코드에서 직접 참조하던 경우 `BaseInitModule` / `IInitModule` / `InitManager<TSelf>` / `InitContext` / `InitPhaseType` 으로 치환하십시오. 페이즈 전환 메서드명(`GamePrepareAsync` 등)은 변경 없습니다.
- `OnEnterResume` / `OnEnterExit` 은 여전히 `IInitModule` 계약에 없는 베이스 전용 확장 훅입니다.

## [1.0.3] - 2026-05-05

### 주요 변경

- 오디오 도메인 (Audio/Sound) 을 `HCUP.HAudio` 패키지로 분리했습니다. namespace 는 `HGame.Audio.*` / `HGame.Sound.*` 에서 `HAudio.*` 로 평탄화되었습니다.
- audio 분리 후 dead 가 된 `Editor/HCUP.HGame.Editor.asmdef` 와 `Odin/HCUP.HGame.Odin.asmdef` 를 삭제했습니다.

### 마이그레이션 / 주의

- 오디오 caller 측 using 을 `using HAudio.*` 계열로 교체하십시오 (`HAudio`, `HAudio.Catalog`, `HAudio.Repository`, `HAudio.Core`, `HAudio.AddOn`, `HAudio.Load`, `HAudio.Enum`, `HAudio.Editor`).
- 자세한 분리 변경 내역은 `HAudio/doc/CHANGELOG.md` 의 1.0.0 항목을 참고하십시오.

## [1.0.0] - 2026-03-31

### 주요 변경
- 사운드 런타임을 대폭 확장했습니다. `SoundCatalogSO`, `SoundCatalogPolicySO`, `SoundManager`, `AudioClipProvider`, `SoundClipRepository`를 추가해 카탈로그 기반 오디오 관리 흐름을 구축했습니다.
- 레거시 사운드 API를 즉시 제거하지 않고 `Runtime/HGame/Audio/Legacy`에 분리해 마이그레이션 완충 지점을 유지했습니다.
- 사운드 카탈로그 생성/편집/미리보기/디버깅을 위한 에디터 도구(`SoundCatalogGeneratorWindow`, `SoundCatalogEditorWindow`, `SoundClipDebugWindow`)를 추가했습니다.
- `2D`, `Camera`, `World` 영역을 확장했습니다. `MapManager`, 바운드 소스 계열, `MinimapTracker`, 카메라 바운더리 계열, `EventPoint`/`EventAction` 구조를 추가해 월드 제어 계층을 보강했습니다.
- `GameModule`, `Player`, `Skill` 런타임 구성을 확장하고 샘플 의존 흐름을 정리했습니다.
- 샘플 콘텐츠를 크게 확장했습니다. `GameModule`, `Player`, `Skill`, `Sound`, `World2D` 샘플 씬과 관련 에셋을 추가했습니다.

### 마이그레이션/주의
- 신규 사운드 작업은 레거시 API보다 카탈로그 기반 런타임(`Runtime/HGame/Sound`)을 우선 사용하십시오.
- Addressables 기반 오디오를 사용할 경우 `HUtil`의 로드/캐시 계층과 함께 초기화 순서를 명확히 관리해야 합니다.
- 샘플(`Samples~`)은 참고용입니다. 실제 배포 빌드에는 포함하지 않거나 별도 패키지로 분리하십시오.
- 입력/플레이어/스킬 관련 샘플은 프로젝트 입력 시스템 규칙에 맞게 래핑해서 사용하십시오.

### 검증 체크리스트
- Sound: 카탈로그 등록 누락, 중복 키, 동시 재생, 프리로드/해제 흐름, 레거시 호환 경로를 점검하십시오.
- Camera/2D/World: 경계 계산, 추적 대상 변경, 패럴랙스, 미니맵 좌표 동기화, 이벤트 포인트 재진입을 검증하십시오.
- GameModule/Player/Skill: 상태 전환, 스킬 제안/선택, 쿨타임, 샘플 UI 연동 흐름의 재진입 안전성을 확인하십시오.

## [0.2.1] - 2025-11-27

### 주요 변경
- 리포지토리 이름을 **HCUP-Unity**로 갱신하고 패키지 디렉터리를 `HoHong123/HGame` 기준으로 안내했습니다.
- README에 최신 UPM 설치 URL을 추가해 새로운 저장소/폴더 구조와 동기화했습니다.

### 마이그레이션/주의
- UPM으로 설치할 때 `HCUP-Unity` 저장소와 `HoHong123/HGame` 경로를 사용하십시오.

## [0.2.0] - 2025-11-27

### 주요 변경
- 중복 스크립트를 제거하고 런타임 구성을 53개로 정리했습니다.
- 패키지 버전을 0.2.0으로 상향해 HUtil/HUI와 일관성을 확보했습니다.
- README에 카테고리별 파일 수와 업그레이드 가이드를 추가했습니다.

### 마이그레이션/주의
- 씬/상태 전환 시 비동기 흐름이 중복 호출되지 않도록 직렬화하거나 토큰을 관리하십시오.
- 샘플(`Samples~`)은 참고용이며 실제 빌드에서는 제외하거나 별도 패키지로 분리합니다.
- 입력/플레이어/스킬 관련 코드는 프로젝트 입력 시스템에 맞게 래핑해 사용하십시오.

### 검증 체크리스트
- GameModule: 상태 전환/취소/재진입 경계 테스트.
- Camera/2D: 패럴랙스·팔로우 동작을 타임스케일/해상도 변화에서 검증.
- Skill/Player: 쿨타임·충돌·인터랙션 경합 상황에서 안전성 확인.


