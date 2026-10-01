#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 앱 시작 시 Screen.safeArea 와 Screen.cutouts 를 1회 측정해 캐시하고 공개하는 진입점입니다.
 *
 * 특징 / 지원기능 ::
 * + SafeArea : SafeAreaInfo (PixelRect / NormalizedRect / Insets)
 * + Cutouts : cutout 마다 위치와 크기. 없으면 빈 목록
 * + 측정은 RuntimeInitializeLoadType.AfterSceneLoad 에서 1회. 이후 씬 로드에서 다시 재지 않습니다.
 *
 * 주의사항 ::
 * SafeArea 가 전체 화면(IsFullScreen)이어도 정상입니다 (노치 없는 기기, 에디터 Game 뷰, WebGL).
 * Cutouts 가 빈 목록이어도 정상입니다 (노치 없는 기기, WebGL).
 * 측정은 첫 씬 오브젝트의 Awake 이후입니다. 첫 씬 Awake 나 다른 AfterSceneLoad 메서드에서 읽지 말고 Start 이후에 읽습니다.
 * 측정이 실패하면 이후 조회는 그 원인을 InnerException 으로 담은 예외를 던집니다.
 * 값은 화면 기준입니다. Canvas·카메라 기준 변환은 소비자가 합니다.
 *
 * 사용 예 ::
 * void Start() => rect.anchorMin = DeviceDisplay.SafeArea.NormalizedRect.min;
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
            + "Measurement runs once after the first scene's Awake. "
            + "Read it in Start or later, or check DeviceDisplay.IsMeasured first.";
        const string MEASURE_FAILED_MESSAGE =
            "DeviceDisplay measurement failed at startup, so no display values are available. "
            + "See the inner exception for the cause and fix the screen state it reports.";

        static bool isMeasured;
        static SafeAreaInfo cachedSafeArea;
        static IReadOnlyList<CutoutInfo> cachedCutouts;
        static ArgumentException measureFailure;

        public static bool IsMeasured => isMeasured;

        public static SafeAreaInfo SafeArea {
            get {
                _ThrowIfNotMeasured();
                return cachedSafeArea;
            }
        }

        public static IReadOnlyList<CutoutInfo> Cutouts {
            get {
                _ThrowIfNotMeasured();
                return cachedCutouts;
            }
        }

        // 도메인 리로드가 꺼진 에디터에서 이전 Play 의 캐시가 읽히지 않게 비운다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void _ResetCache() {
            isMeasured = false;
            cachedSafeArea = default;
            cachedCutouts = null;
            measureFailure = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void _Measure() {
            var screenSize = new Vector2Int(Screen.width, Screen.height);
            try {
                cachedSafeArea = DisplayCalculator.CalculateSafeArea(Screen.safeArea, screenSize);
                cachedCutouts = DisplayCalculator.CalculateCutouts(Screen.cutouts, screenSize);
                isMeasured = true;
            }
            catch (ArgumentException exception) {
                // 조회 시 "측정 전" 으로 오인되지 않게 원인을 보관한 뒤 시작 시점에도 그대로 알린다.
                measureFailure = exception;
                throw;
            }
        }

        static void _ThrowIfNotMeasured() {
            if (isMeasured) return;
            if (measureFailure != null) throw new InvalidOperationException(MEASURE_FAILED_MESSAGE, measureFailure);
            throw new InvalidOperationException(NOT_MEASURED_MESSAGE);
        }
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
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
 * - 측정 시점 : AfterSceneLoad 1회. 세로 고정 앱을 전제로 회전·멀티윈도우 재측정은 넣지 않았다
 * - 측정 전 접근 : InvalidOperationException. 기본값(전체 화면)을 돌려주면 틀린 값이 UI 에 섞인다
 * - 전체 화면 safeArea 에 런타임 경고를 두지 않는다. 노치 없는 기기에서 정상 결과라 헤더 주의사항으로 대신한다
 * - SubsystemRegistration 리셋 : Enter Play Mode Options 로 도메인 리로드가 꺼지면 static 이 Play 사이에 남는다
 *
 * # 사용 흐름
 * - SubsystemRegistration(리셋) → 첫 씬 Awake(접근 시 예외) → AfterSceneLoad(측정) → Start 이후 조회
 * =============================================================================
 */
#endif
