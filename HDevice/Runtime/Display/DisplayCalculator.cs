#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 화면 크기와 입력 Rect 로 안전 영역·cutout 결과 값을 만드는 순수 계산입니다.
 *
 * 특징 / 지원기능 ::
 * + Screen 에 접근하지 않습니다. 가상의 노치 Rect 로 경계 입력을 확인할 수 있습니다.
 * + 정규화는 x, width 를 화면 너비로, y, height 를 화면 높이로 나눕니다.
 *
 * 주의사항 ::
 * 화면 크기가 1x1 px 미만이면 ArgumentOutOfRangeException 을 던집니다 (0 나눗셈 방지).
 * cutouts 목록이 null 이면 ArgumentNullException 을 던집니다. cutout 이 없으면 빈 목록을 넘깁니다.
 * =========================================================
 */
#endif

using System;
using System.Collections.Generic;
using UnityEngine;

namespace HDevice.Display {
    public static class DisplayCalculator {
        const int MIN_SCREEN_LENGTH_PX = 1;

        public static SafeAreaInfo CalculateSafeArea(Rect safeArea, Vector2Int screenSize) {
            _ValidateScreenSize(screenSize);

            var insets = new SafeAreaInsets(
                left: safeArea.xMin,
                right: screenSize.x - safeArea.xMax,
                top: screenSize.y - safeArea.yMax,
                bottom: safeArea.yMin);
            return new SafeAreaInfo(screenSize, safeArea, _Normalize(safeArea, screenSize), insets);
        }

        public static IReadOnlyList<CutoutInfo> CalculateCutouts(IReadOnlyList<Rect> cutouts, Vector2Int screenSize) {
            if (cutouts == null) {
                throw new ArgumentNullException(
                    nameof(cutouts),
                    "Cutout list is null. Pass an empty list when the display has no cutouts.");
            }
            _ValidateScreenSize(screenSize);

            var results = new CutoutInfo[cutouts.Count];
            for (int k = 0; k < cutouts.Count; k++) {
                results[k] = new CutoutInfo(cutouts[k], _Normalize(cutouts[k], screenSize));
            }
            return Array.AsReadOnly(results);
        }

        private static Rect _Normalize(Rect rect, Vector2Int screenSize) {
            return new Rect(
                rect.x / screenSize.x,
                rect.y / screenSize.y,
                rect.width / screenSize.x,
                rect.height / screenSize.y);
        }

        private static void _ValidateScreenSize(Vector2Int screenSize) {
            if (screenSize.x >= MIN_SCREEN_LENGTH_PX && screenSize.y >= MIN_SCREEN_LENGTH_PX) return;

            throw new ArgumentOutOfRangeException(
                nameof(screenSize),
                screenSize,
                $"Screen size {screenSize} is smaller than {MIN_SCREEN_LENGTH_PX}x{MIN_SCREEN_LENGTH_PX} px, so display rects cannot be normalized. "
                + "Pass the size of a screen that is already displayed.");
        }
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.01 리뷰 반영 : 예외 문구 일반화, 표기 정리
 *
 * # 변경
 * - 화면 크기 예외 문구에서 측정 시점 안내를 뺐다. 입력 크기와 MIN_SCREEN_LENGTH_PX 를 보간한다
 * - null 검증을 같은 파일의 줄바꿈 형식으로 맞추고, private 함수에 private 을 명시했다
 *
 * # 이유
 * - 이 클래스는 Screen 을 모르는 공개 순수 계산이라 "언제 측정하라" 는 호출자 문맥을 알 수 없다
 * - 상수가 있는데 문구에 1x1 을 따로 적으면 상수만 바뀌었을 때 문구가 틀어진다
 *
 * =============================================================================
 * @Jason - PKH 2026.10.01 cutouts null 검증 추가
 *
 * # 변경
 * - CalculateCutouts 첫 줄에서 null 이면 ArgumentNullException
 *
 * # 이유
 * - 이전에는 NullReferenceException 으로 끝나 원인이 드러나지 않았고, 화면 크기 검증과 방식이 달랐다
 * - ArgumentException 계열로 맞춰 DeviceDisplay 가 측정 실패 원인으로 보관할 수 있게 한다
 *
 * =============================================================================
 * @Jason - PKH 2026.10.01 최초 설계
 *
 * # 목적
 * - Screen 읽기(DeviceDisplay)와 계산을 분리해 계산을 Unity 실행 없이 검증할 수 있게 한다
 *
 * # 결정
 * - 화면 크기 검증 실패는 조용히 기본값을 돌려주지 않고 예외로 알린다
 * - Cutout 결과는 Array.AsReadOnly 로 감싼다. 배열로 캐스팅해 항목을 바꾸는 경로를 막는다
 * - 클램프하지 않는다. 입력 좌표가 어긋났을 때 결과에서 그대로 보여야 한다
 * =============================================================================
 */
#endif
