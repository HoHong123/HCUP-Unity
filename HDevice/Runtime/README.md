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
| `Display/DeviceDisplay.cs` | `static class` | 진입점. 1회 측정, 캐시, 공개. 측정 전 접근 시 예외 |
| `Display/DisplayCalculator.cs` | `static class` | 순수 계산. `Screen` 에 접근하지 않는다 |
| `Display/SafeAreaInfo.cs` | `readonly struct` | safeArea 결과 (ScreenSize / PixelRect / NormalizedRect / Insets / IsFullScreen) |
| `Display/SafeAreaInsets.cs` | `readonly struct` | 가장자리별 px 여백 (Left / Right / Top / Bottom / IsZero) |
| `Display/CutoutInfo.cs` | `readonly struct` | cutout 1개 (PixelRect / NormalizedRect) |

---

## 수명

```mermaid
sequenceDiagram
    participant U as Unity Runtime
    participant D as DeviceDisplay
    participant C as 소비자
    U->>D: SubsystemRegistration - 캐시 리셋 (IsMeasured = false)
    U->>C: 첫 씬 Awake
    C-->>D: (여기서 읽으면) InvalidOperationException
    U->>D: AfterSceneLoad - Screen 1회 읽기, 계산, 캐시 (IsMeasured = true)
    U->>C: Start 이후
    C->>D: SafeArea / Cutouts 읽기
```

- `SubsystemRegistration` 리셋은 Enter Play Mode Options 로 도메인 리로드를 끈 에디터를 위한 것이다. 리셋이 없으면 이전 Play 의 값이 다음 Play 의 Awake 에서 예외 없이 읽힌다.
- 이후 씬을 로드해도 다시 측정하지 않는다. 회전·폴더블·멀티윈도우 재측정은 범위 밖이다.

---

## 계산식

화면 크기 `W = Screen.width`, `H = Screen.height`, 입력 사각형 `r`.

| 값 | 식 |
|---|---|
| `PixelRect` | `r` 그대로 |
| `NormalizedRect` | `Rect(r.x / W, r.y / H, r.width / W, r.height / H)` |
| `Insets.Left` / `Insets.Bottom` | `r.xMin` / `r.yMin` |
| `Insets.Right` / `Insets.Top` | `W - r.xMax` / `H - r.yMax` |
| `IsFullScreen` | 네 Insets 가 모두 0 |

- 클램프하지 않는다. 입력이 어긋나면 결과에서 그대로 보여야 한다.
- `W` 또는 `H` 가 1 미만이면 `ArgumentOutOfRangeException`.

예시 (1080 x 2400, safeArea `Rect(0, 96, 1080, 2238)`):

| 값 | 결과 |
|---|---|
| `Insets` | Left 0 / Right 0 / Top 66 / Bottom 96 |
| `NormalizedRect` | `(0, 0.04, 1, 0.9325)` → anchorMin `(0, 0.04)` / anchorMax `(1, 0.9725)` |

---

## 값의 쓰임새

판단 기준은 **값의 단위와 Unity API 입력 단위가 같은가** 다.

| 값 | 그대로 넣을 수 있는 API | 할 수 없는 것 |
|---|---|---|
| `PixelRect` | `PointerEventData.position` 비교, `Camera.pixelRect`, `Texture2D.ReadPixels` | RectTransform 직접 대입 |
| `NormalizedRect` | `RectTransform.anchorMin/Max`, `Camera.rect`, `WorldToViewportPoint` 결과 비교 | 화면 일부만 덮는 카메라 Canvas 직접 대입 |
| `Insets` | 없음. `canvas.scaleFactor` 로 나눠 Canvas 단위로 바꾼다 | 사각형 전체 적용 |

`Insets.Bottom > 0` 인데 하단 cutout 이 없으면 그 여백은 하드웨어가 아니라 OS 제스처바다.

---

## 주의할 점

1. `IsFullScreen == true` 와 빈 `Cutouts` 는 정상 결과다. 노치 없는 기기, 에디터 Game 뷰, WebGL 이 해당한다.
2. `Screen.cutouts` 의 지원 플랫폼과 좌표 원점은 Unity 문서에 적혀 있지 않다. 기기에서 값을 확인한 뒤 쓴다.
3. 값은 화면 기준이다. Canvas·카메라 기준 변환은 소비자가 한다.
4. 측정이 실패하면(화면 크기 0 등) 시작 시점에 원래 예외가 로그에 남고, 이후 조회는 그 예외를 `InnerException` 으로 담은 `InvalidOperationException` 을 던진다.
5. 같은 `AfterSceneLoad` 단계의 다른 메서드에서 읽지 않는다. 실행 순서에 기대지 않는다.
