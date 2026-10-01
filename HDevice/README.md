# HDevice - 패키지 카드

> 모듈: `HDevice/` · 소스 7파일 · `package.json` v1.0.0 (`com.hohong123.hdevice`)
> 구성 어셈블리 1개
> 코드 문서: **[Runtime README](Runtime/README.md)**

---

## 이 패키지가 담는 것

앱 시작 시 1회 측정하는 디바이스 정보. 현재는 **Display** 한 영역뿐이다.

| 영역 | 진입점 | 제공 값 |
|---|---|---|
| Display | `HDevice.Display.DeviceDisplay` | 측정 상태 `State`, `Screen.safeArea` 측정 결과 (PixelRect / NormalizedRect / Insets), `Screen.cutouts` 항목별 위치와 크기 |

다른 디바이스 정보(해상도 등급, 플랫폼 정보 등)는 `Runtime/` 아래 형제 폴더로 추가한다.

---

## 구성 어셈블리

| asmdef | 범위 | 소스 | 참조 |
|---|---|---|---|
| `HCUP.HDevice` | Runtime | 7 | 없음 |

Runtime 7파일의 내역: `Display` 6 · `AssemblyInfo.cs` 1 (`AlwaysLinkAssembly`).

---

## 설치 · 요구 사항

저장소를 통째로 가져다 쓴다 ([루트 README 의 설치 절](../README.md#설치) 참조).
참조 어셈블리가 없으므로 이 패키지는 단독으로도 컴파일된다.

| 항목 | 비고 |
|---|---|
| Unity | 최소 2021.3 (`package.json` 의 `unity` 필드) |

---

## 주의할 점

1. **측정은 첫 씬의 Awake·OnEnable 이후(`AfterSceneLoad`)에 1회 일어난다.** 첫 씬의 Awake·OnEnable 에서 값을 읽으면 `InvalidOperationException` 이 난다. Start 이후에 `DeviceDisplay.State` 를 확인하고 읽는다.
2. 이 카드는 설치·구성만 다룬다. 값의 계산식과 쓰임새는 [Runtime README](Runtime/README.md) 에 있다.

---

## 히스토리

### 2026-10-01 :: 리뷰 반영 (측정 상태 공개, AlwaysLinkAssembly)

- 이전: 측정 여부를 `bool IsMeasured` 로만 공개했고, 측정 실패와 측정 전을 구분할 수 없었다. 어셈블리 스트리핑 보호가 없었다.
- 현재: `DisplayMeasureState State` (`NotMeasured` / `Measured` / `Failed`) 를 공개한다. `AssemblyInfo.cs` 에 `[assembly: AlwaysLinkAssembly]` 를 둔다.

### 2026-10-01 :: 패키지 신설 (Display 안전 영역 측정)

- 이전: 없음.
- 현재: `DeviceDisplay` 가 `Screen.safeArea` 와 `Screen.cutouts` 를 앱 시작 시 1회 측정해 공개한다.
