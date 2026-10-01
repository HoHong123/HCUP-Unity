# HCUP.HDevice

> 어셈블리: `HCUP.HDevice` (`Runtime/HCUP.HDevice.asmdef`, rootNamespace `HDevice`)
> 의존: 없음

---

## 요약

앱 시작 시 `Screen.safeArea` 와 `Screen.cutouts` 를 **1회** 읽어 캐시하고, 쓰는 쪽 Unity API 단위에 맞는 표현으로 공개한다.
안전 영역을 쓰는 컴포넌트가 각자 매 프레임 `Screen` 을 폴링하지 않도록 측정 지점을 하나로 모으는 것이 목적이다.

---

## 파일 지도

| 경로 | 종류 | 역할 |
|---|---|---|
| `AssemblyInfo.cs` | 어셈블리 attribute | `[assembly: AlwaysLinkAssembly]`. 코드 스트리핑이 이 어셈블리를 빼지 않게 한다 |
| `Display/DeviceDisplay.cs` | `static class` | 진입점. 1회 측정, 캐시, 공개. 측정 상태(`State`)에 따라 조회 가능 여부가 갈린다 |
| `Display/DisplayMeasureState.cs` | `enum` | `NotMeasured` / `Measured` / `Failed` |
| `Display/DisplayCalculator.cs` | `static class` | 순수 계산. `Screen` 에 접근하지 않는다 |
| `Display/SafeAreaInfo.cs` | `readonly struct` | safeArea 결과 (ScreenSize / PixelRect / NormalizedRect / Insets / IsFullScreen) |
| `Display/SafeAreaInsets.cs` | `readonly struct` | 가장자리별 px 여백 (Left / Right / Top / Bottom / IsZero) |
| `Display/CutoutInfo.cs` | `readonly struct` | cutout 1개 (PixelRect / NormalizedRect) |

---

## 수명과 상태

```mermaid
sequenceDiagram
    participant U as Unity Runtime
    participant D as DeviceDisplay
    participant C as 소비자
    U->>D: SubsystemRegistration - 캐시 리셋 (State = NotMeasured)
    U->>C: 첫 씬 Awake, OnEnable
    C-->>D: (여기서 읽으면) InvalidOperationException
    U->>D: AfterSceneLoad - Screen 1회 읽기, 계산, 캐시 (State = Measured 또는 Failed)
    U->>C: Start 이후
    C->>D: State 확인 후 SafeArea / Cutouts 읽기
```

| `State` | 뜻 | `SafeArea` / `Cutouts` 조회 |
|---|---|---|
| `NotMeasured` | 측정 전 (기본값) | `InvalidOperationException` - "Start 이후에 읽거나 State 를 먼저 확인하라" |
| `Measured` | 측정 완료 | 캐시 값 반환 |
| `Failed` | 측정 중 `ArgumentException` 계열 발생 | `InvalidOperationException`, 원래 예외를 `InnerException` 으로 담는다 |

- 실행 순서 근거는 `RuntimeInitializeOnLoadMethodAttribute` 문서다. 첫 씬 로드 후 Awake 와 OnEnable 이 먼저 호출되고, 그다음 `AfterSceneLoad` 가 호출된다. 같은 LoadType 안의 실행 순서는 보장되지 않는다.
- `SubsystemRegistration` 리셋은 Enter Play Mode Options 로 도메인 리로드를 끈 에디터를 위한 것이다. Domain Reloading 매뉴얼은 이때 static 변수가 Play 세션 사이에 값을 유지한다고 적고, 같은 방식의 리셋을 권한다.
- `Failed` 는 앱이 다시 시작될 때까지 바뀌지 않는다. 값을 기다리지 말고 대체 배치로 넘어간다.
- 이후 씬 로드, 회전, 폴더블, 멀티윈도우, 해상도 변경에서 다시 측정하지 않는다. `SafeAreaInfo.ScreenSize` 로 측정 기준 해상도를 확인할 수 있다.

---

## 계산식

화면 크기 `W = Screen.width`, `H = Screen.height`, 입력 사각형 `r`.

| 값 | 식 |
|---|---|
| `PixelRect` | `r` 그대로 |
| `NormalizedRect` | `Rect(r.x / W, r.y / H, r.width / W, r.height / H)` |
| `Insets.Left` / `Insets.Bottom` | `r.xMin` / `r.yMin` |
| `Insets.Right` / `Insets.Top` | `W - r.xMax` / `H - r.yMax` |
| `IsFullScreen` | `Insets.IsZero` (네 여백이 모두 0) |

- 클램프하지 않는다. `Screen.safeArea` 의 최대 크기는 `Rect(0, 0, Screen.width, Screen.height)` 이고(Unity 문서), 입력이 어긋났을 때는 결과에서 그대로 보여야 한다.
- `W` 또는 `H` 가 1 미만이면 `ArgumentOutOfRangeException`. cutout 목록이 `null` 이면 `ArgumentNullException`.

예시 (1080 x 2400, safeArea `Rect(0, 96, 1080, 2238)`):

| 값 | 결과 |
|---|---|
| `Insets` | Left 0 / Right 0 / Top 66 / Bottom 96 |
| `NormalizedRect` | `(0, 0.04, 1, 0.9325)` → `.min` `(0, 0.04)` / `.max` `(1, 0.9725)` |

---

## cutout 좌표

| 항목 | 내용 | 근거 |
|---|---|---|
| 단위 | 픽셀 `Rect` | `Screen.cutouts` 문서 : "These areas are represented as Rect structures in pixels." |
| 원점 | 좌하단 (safeArea 와 같음) | `Screen.safeArea` 문서 : "if you intend to use `Screen.safeArea` or Screen.cutouts with a UI system like UI Toolkit (where origin is at the top-left corner), you must invert the coordinates." |
| 지원 플랫폼 | 미확인 | 두 문서 모두 기재 없음 |
| cutout 이 없을 때 | 미확인 (빈 배열로 예상) | 기재 없음. 이 모듈은 받은 배열 길이 그대로 결과를 만든다 |

원점 근거가 `Screen.cutouts` 페이지가 아니라 `Screen.safeArea` 페이지에 있다는 점에 주의한다. 실제 기기 값은 Device Simulator 와 실기기로 확인한다.

---

## 값의 쓰임새

판단 기준은 **값의 단위와 Unity API 입력 단위가 같은가** 다.

| 값 | 같은 단위의 API | 할 수 없는 것 |
|---|---|---|
| `PixelRect` | `PointerEventData.position` 비교, `Camera.pixelRect`, `Texture2D.ReadPixels` | RectTransform 직접 대입 |
| `NormalizedRect` | `.min` / `.max` → `RectTransform.anchorMin` / `anchorMax`, Rect 자체 → `Camera.rect`, `WorldToViewportPoint` 결과 비교 | 화면 일부만 덮는 카메라 Canvas 직접 대입 |
| `Insets` | 없음. `canvas.scaleFactor` 로 나눠 Canvas 단위로 바꾼다 | 사각형 전체 적용 |

`Insets.Bottom > 0` 인데 하단 cutout 이 없으면 그 여백은 하드웨어 cutout 이 아닌 다른 원인(제스처바 등)일 가능성이 높다. `Screen.safeArea` 문서는 비사각형 화면과 TV overscan 도 원인으로 들기 때문에 제스처바로 단정하지 않는다.

---

## 주의할 점

1. `IsFullScreen == true` 와 빈 `Cutouts` 는 오류가 아닌 정상 결과다. 노치 없는 기기, 에디터 Game 뷰가 해당한다. WebGL 에서의 값은 문서에 없어 미확인이다.
2. 첫 씬의 Awake·OnEnable, 같은 `AfterSceneLoad` 단계의 다른 메서드에서 읽지 않는다. Start 이후에 읽는다.
3. Edit Mode 에서 읽지 않는다. 도메인 리로드가 꺼진 에디터에서는 Play 종료 후에도 마지막 Play 값이 예외 없이 읽힌다.
4. 측정이 실패하면 `_Measure` 가 원래 예외를 다시 던지고 `State` 는 `Failed` 가 된다. 이 예외를 Unity 가 콘솔에 어떻게 남기는지는 문서에 없어 미확인이다.
5. 값은 화면 기준이다. Canvas·카메라 기준 변환은 소비자가 한다.
