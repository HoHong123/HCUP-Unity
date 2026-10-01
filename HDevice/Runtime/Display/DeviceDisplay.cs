#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 앱 시작 시 Screen.safeArea 와 Screen.cutouts 를 1회 측정해 캐시하고 공개하는 진입점입니다.
 *
 * 특징 / 지원기능 ::
 * + State : NotMeasured / Measured / Failed. SafeArea, Cutouts 는 Measured 일 때만 읽힙니다.
 * + SafeArea : SafeAreaInfo (PixelRect / NormalizedRect / Insets). Cutouts : cutout 마다 위치와 크기, 없으면 빈 목록
 * + AfterSceneLoad 에서 1회 측정합니다. 이후 씬 로드, 회전, 해상도 변경에서 다시 재지 않습니다.
 *
 * 주의사항 ::
 * 첫 씬의 Awake·OnEnable, 같은 AfterSceneLoad 단계의 다른 메서드, Edit Mode 에서는 읽지 않습니다. Start 이후에 읽습니다.
 * IsFullScreen true 와 빈 Cutouts 는 오류가 아닌 정상 결과입니다 (노치 없는 기기, 에디터 Game 뷰).
 * 값은 화면 기준입니다. Canvas·카메라 기준 변환은 소비자가 합니다.
 *
 * 사용 예 ::
 * void Start() { if (DeviceDisplay.State == DisplayMeasureState.Measured) Apply(DeviceDisplay.SafeArea); }
 * =========================================================
 */
#endif

using System;
using System.Collections.Generic;
using UnityEngine;

namespace HDevice.Display {
    public static class DeviceDisplay {
        const string NOT_MEASURED_MESSAGE =
            "DeviceDisplay was read before measurement. "
            + "Measurement runs once after the first scene's Awake and OnEnable. "
            + "Read it in Start or later, or check DeviceDisplay.State first.";
        const string MEASURE_FAILED_MESSAGE =
            "DeviceDisplay measurement failed at startup, so no display values are available. "
            + "See the inner exception for the cause and fix the screen state it reports.";

        static DisplayMeasureState state;
        static SafeAreaInfo cachedSafeArea;
        static IReadOnlyList<CutoutInfo> cachedCutouts;
        static ArgumentException measureFailure;

        public static DisplayMeasureState State => state;

        public static SafeAreaInfo SafeArea {
            get {
                _ThrowIfUnavailable();
                return cachedSafeArea;
            }
        }

        public static IReadOnlyList<CutoutInfo> Cutouts {
            get {
                _ThrowIfUnavailable();
                return cachedCutouts;
            }
        }

        // 도메인 리로드가 꺼진 에디터에서 이전 Play 의 캐시가 읽히지 않게 비운다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void _ResetCache() {
            state = DisplayMeasureState.NotMeasured;
            cachedSafeArea = default;
            cachedCutouts = null;
            measureFailure = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void _Measure() {
            var screenSize = new Vector2Int(Screen.width, Screen.height);
            try {
                cachedSafeArea = DisplayCalculator.CalculateSafeArea(Screen.safeArea, screenSize);
                cachedCutouts = DisplayCalculator.CalculateCutouts(Screen.cutouts, screenSize);
                state = DisplayMeasureState.Measured;
            }
            catch (ArgumentException exception) {
                // 조회 시 "측정 전" 으로 오인되지 않게 원인을 보관하고, 시작 시점에도 그대로 다시 던진다.
                measureFailure = exception;
                state = DisplayMeasureState.Failed;
                throw;
            }
        }

        private static void _ThrowIfUnavailable() {
            switch (state) {
                case DisplayMeasureState.Measured:
                    return;
                case DisplayMeasureState.Failed:
                    throw new InvalidOperationException(MEASURE_FAILED_MESSAGE, measureFailure);
                default:
                    throw new InvalidOperationException(NOT_MEASURED_MESSAGE);
            }
        }
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.01 리뷰 반영 : 측정 상태 공개, 접근 시점 안내 보강
 *
 * # 변경
 * - IsMeasured(bool) 를 State(DisplayMeasureState) 로 바꿨다. 실패 시 Failed 로 전이한다
 * - _ThrowIfNotMeasured 를 _ThrowIfUnavailable 로 바꾸고 State 로 분기한다
 * - 헤더와 NOT_MEASURED_MESSAGE 에 첫 씬 OnEnable, Edit Mode 를 추가했다. private 함수에 private 을 명시했다
 *
 * # 이유
 * - bool 로는 측정 전과 영구 실패를 구분할 수 없어, 값을 기다리는 소비자가 실패 시 무한 대기했다
 * - RuntimeInitializeOnLoadMethodAttribute 문서의 실행 순서 : Awake 와 OnEnable 다음에 AfterSceneLoad 가 호출된다
 * - 도메인 리로드 OFF 에서는 Play 종료 후 Edit Mode 조회가 마지막 Play 값을 예외 없이 돌려준다
 *
 * # 주의
 * - 같은 LoadType 안의 실행 순서는 보장되지 않는다 (같은 문서). 다른 AfterSceneLoad 메서드에서 읽지 않는다
 * - 보관하는 실패 원인은 ArgumentException 계열뿐이다. 그 밖의 예외로 끝나면 State 는 NotMeasured 로 남는다
 *
 * =============================================================================
 * @Jason - PKH 2026.10.01 측정 실패 원인 보존
 *
 * # 변경
 * - _Measure 가 ArgumentException 으로 끝나면 measureFailure 에 보관하고 다시 던진다
 * - 이후 조회는 측정 실패 메시지 + InnerException 으로 던진다. 리셋 시 measureFailure 도 비운다
 *
 * # 이유
 * - 이전에는 측정 실패 뒤 모든 조회가 "Start 이후에 읽어라" 로 실패해 실제 원인이 가려졌다
 * - 받는 예외는 DisplayCalculator 가 던지는 ArgumentException 계열로 한정한다 (포괄 catch 금지)
 *
 * # 주의
 * - 같은 AfterSceneLoad 단계의 다른 메서드와 실행 순서에 기대지 않는다. 헤더 주의사항에 명시
 *
 * =============================================================================
 * @Jason - PKH 2026.10.01 최초 설계
 *
 * # 목적
 * - 안전 영역을 쓰는 컴포넌트마다 매 프레임 Screen 을 폴링하던 구조를 대신할 단일 측정 지점
 * - 측정 결과를 공개해 UI 앵커 외의 소비자(입력 판정, 카메라, 캡처)도 같은 값을 쓰게 한다
 *
 * # 결정
 * - 측정 시점 : AfterSceneLoad 1회. 회전·폴더블·멀티윈도우 재측정은 범위 밖으로 두었다
 * - 측정 전 접근 : InvalidOperationException. 기본값(전체 화면)을 돌려주면 틀린 값이 UI 에 섞인다
 * - 전체 화면 safeArea 에 런타임 경고를 두지 않는다. 노치 없는 기기에서 정상 결과라 헤더 주의사항으로 대신한다
 * - SubsystemRegistration 리셋 : Enter Play Mode Options 로 도메인 리로드가 꺼지면 static 이 Play 사이에 남는다
 *
 * # 사용 흐름
 * - SubsystemRegistration(리셋) → 첫 씬 Awake·OnEnable(접근 시 예외) → AfterSceneLoad(측정) → Start 이후 조회
 * =============================================================================
 */
#endif
