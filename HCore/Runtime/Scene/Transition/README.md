# HCore.Scene.Transition

> 어셈블리: `HCUP.HCore` (네임스페이스 `HCore.Scene.Transition`)
> 상태: 3단계 (씬 컨트롤러) + 4단계 일부 (단색 페이드). 커버 이미지 / 캔버스 슬라이드 / 연결 도구는 후속 단계

---

## 목표

씬 전환 연출을 **씬 단위 트랜지션**으로 구성한다. 전역 연출 클래스가 씬 오브젝트를 찾아 조작하는
구조를 쓰지 않는다.

| 번호 | 목표 |
|---|---|
| G1 | 트랜지션은 **옵션**이다. 라우터 / SO / 씬 컨트롤러 / 데이터 중 무엇이 없거나 어긋나도 로그만 남기고 지정한 로드는 그대로 진행한다 |
| G2 | 한 번의 전환에 **여러 트랜지션이 동시에** 돈다. 모든 트랜지션은 공통 값 `duration`(시간)을 가지며, 전부 끝나면 전환 단계가 끝난다 |
| G3 | **하향식 경계.** 트랜지션은 씬 로드 흐름을 모르고, 라우터는 트랜지션 구현을 모른다. 씬끼리는 서로를 모른다 |
| G4 | 데이터가 없으면 트랜지션을 **시작하지 않는다.** 데이터가 있으면 그 `duration` 으로 **최대 대기 시간**을 정해 타임아웃한다 |
| G5 | 로드 방식(Single / Additive)을 제약하지 않는다. 조용한 로드(트랜지션 없는 로드)는 기존 로드 API 를 그대로 쓴다 |

---

## 구성 (계획)

| 타입 | 위치 | 역할 | 단계 |
|---|---|---|---|
| `BaseHSceneTransition` | 이 폴더 | 트랜지션 베이스. `duration`, `timing`, `ApplyInitialState`, `PlayAsync` | 1 (구현) |
| `HSceneTransitionTimingType` | 이 폴더 | `BeforeLoad` / `AfterLoad` (Cover 에서만 의미) | 1 (구현) |
| `HSceneTransitionStageType` | 이 폴더 | 요청 단계 `CoverBeforeLoad` / `CoverAfterLoad` / `Reveal` | 1 (구현) |
| `HSceneTransitionStageFlags` | 이 폴더 | 간선의 단계 비트. 런타임 관문 | 1 (구현) |
| `HSceneTransitionKind` | 이 폴더 | 트랜지션 종류 비트. 미리보기 | 1 (구현) |
| `HSceneTransitionRequest` | 이 폴더 | `From`, `To`, `Stage`, `Accept(completion, maxDuration)` | 2 (구현) |
| `IHSceneTransitionResponder` | 이 폴더 | 라우터가 아는 씬 쪽 응답 계약 (`SceneKey`, `OnTransitionRequested`). 씬 컨트롤러가 구현 | 2 (구현) |
| `HSceneTransitionEdge` | 이 폴더 | 간선 1개. `HasStage` 로 단계 관문 판정 | 2 (구현) |
| `HSceneTransitionSO` | 이 폴더 | 간선 목록 (`from`, `to`, 로더 씬 사용, 단계 비트, 종류 미리보기). 연결 도구가 생성 | 2 (구현) |
| `HSceneTransitionRouter` | 이 폴더 | 씬 매니저 하위 객체. 응답자 등록부, SO 관문, 방송, 완료 대기 | 2 (구현) |
| `BaseSceneManager.TransitSceneAsync` | 상위 `Scene/` | 라우터가 있으면 단계별 전환, 없으면 일반 로드. Single / Additive / 로더 씬 경유 경로 | 2 (구현) |
| `HSceneTransitionController` | 이 폴더 | 씬마다 1개. Awake 등록 / OnDestroy 해제. Cover / Reveal 항목 보유. Reveal 예정일 때만 시작 상태 적용 | 3 (구현) |
| `HSceneCoverEntry` / `HSceneRevealEntry` | 이 폴더 | 목적지별 Cover, 출발지별 Reveal 트랜지션 목록 | 3 (구현) |
| `HFadeSceneTransition` | `DOTween/` (asm `HCUP.HCore.Transition.DOTween`) | 단색 페이드. Graphic 알파, unscaled, 알파 0 이면 Graphic 끔 | 4 (구현) |
| 그 밖의 `H{종류}SceneTransition` | 같은 어셈블리 | 커버 이미지 페이드, 커버 이미지 슬라이드, 캔버스 슬라이드 | 4 |
| 연결 도구 (에디터 윈도우) | Editor | 씬 컨트롤러를 읽어 SO 간선 생성, 키 검증 | 5 |

---

## 전환 흐름 (요약)

```
요청 (To, mode)
 -> 라우터 없음: 일반 로드
 -> SO 간선 (From, To) 의 단계 비트 확인
 -> CoverBeforeLoad 방송 -> 출발 씬 컨트롤러 동기 Accept -> 완료 또는 타임아웃
 -> 로드 (Additive 면 목적 씬을 활성 씬으로)
 -> CoverAfterLoad (Additive 만) + Reveal 방송 -> 완료 또는 타임아웃
 -> Additive 면 출발 씬 언로드
```

- `TransitSceneAsync` 는 **전환**이다. 간선이 있든 없든 출발 씬은 내려간다 (Single 은 Unity 가, Additive 는 매니저가). 출발 씬을 남기는 로드는 `LoadSceneAsync` 를 쓴다.
- 간선이 로더 씬을 쓰면 요청한 mode 와 무관하게 로더 씬 경로(Additive)로 간다.
- 되돌릴 수 없는 Cover 를 재생하기 전에 로드 가능 여부(진행 중 로드, 카탈로그 매핑, 빌드 목록)를 먼저 검사한다.
- 방송 처리기 안에서 **동기로 Accept** 하고 실행은 비동기로 이어간다. 방송이 반환되면 응답 여부가 확정되므로 응답을 기다리지 않는다.
- Reveal 은 기본적으로 즉시 시작한다. 씬이 원하면 준비 완료 신호를 기다린 뒤 시작한다 (이 대기도 타임아웃 대상).

---

## 타이밍 트레이드오프

| 로드 방식 | Cover BeforeLoad | Cover AfterLoad |
|---|---|---|
| Single | 로드 전에 연출을 끝낸다 | 나가는 씬이 파괴되어 재생되지 않는다. 요청하지 않고 경고 |
| Additive | 가능. 새 씬과 맞물리는 타이밍은 잃을 수 있다 | 새 씬 Reveal 과 동시 진행. 출발 씬은 대기 후 언로드 |
| 로더 씬 경유 | 로더 씬 표시 전에 연출을 끝낸다 | 출발 씬이 먼저 내려가므로 재생되지 않는다. 요청하지 않고 경고 |

---

## 규약

| 대상 | 규약 |
|---|---|
| 트랜지션 명명 | `H{종류}SceneTransition`. 트랜지션마다 고유 값이 달라 ScriptableObject 로 만들지 않는다 |
| 트랜지션 범위 | 자기 동작에 필요한 최소 구성요소만 참조한다. 색상 / 웨이브 / 셰이더 같은 부가 연출은 대상의 별도 스크립트 몫 |
| 시작 상태 | 대상은 "트랜지션이 없을 때의 모습"(덮개 투명)으로 저작한다. 이 씬으로 Reveal 이 예정되면 컨트롤러가 Awake 에서 Reveal 시작 값(덮임)을 적용한다. 예정이 없으면 적용하지 않아 화면이 덮인 채 남지 않는다 |
| DOTween 대기 | UniTask 의 DOTween 확장은 `UNITASK_DOTWEEN_SUPPORT` 가 UPM 설치로만 켜진다. DOTween 을 Assets 에 넣은 프로젝트를 위해 트윈 종료는 DOTween 자체 API(`IsActive`)로 기다린다 |
| 태스크 소유 | `Accept` 로 넘긴 완료 태스크는 라우터가 한 번만 await 한다. 응답자는 다시 await 하지 않는다 |
| 정본과 사본 | 씬 컨트롤러가 정본, SO 는 연결 도구가 만드는 사본이다. SO 를 손으로 고치지 않는다 |
| 로더 씬 | Additive 로 띄운다. AudioListener / EventSystem 을 두지 않고 전체 화면 입력을 막는다. 렌더 순서는 개발자가 정한다 |
| 씬 식별 | 저장은 `SceneKey`, 런타임 대조는 `Scene` handle |
