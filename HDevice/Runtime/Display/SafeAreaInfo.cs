#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Screen.safeArea 1회 측정 결과를 세 가지 표현으로 담는 불변 값입니다.
 *
 * 특징 / 지원기능 ::
 * + PixelRect : px, 좌하단 원점. 터치 좌표·Camera.pixelRect·ReadPixels 와 같은 단위
 * + NormalizedRect : 화면 대비 0~1. anchorMin/Max·Camera.rect 에 그대로 대입
 * + Insets : 가장자리별 px 여백. 한 방향만 조정할 때
 *
 * 주의사항 ::
 * 값은 화면 기준입니다. 화면 일부만 덮는 카메라의 Canvas 는 소비자가 다시 매핑합니다.
 * IsFullScreen 이 true 여도 정상입니다 (노치 없는 기기, 에디터 Game 뷰, WebGL).
 * =========================================================
 */
#endif

using UnityEngine;

namespace HDevice.Display {
    public readonly struct SafeAreaInfo {
        public Vector2Int ScreenSize { get; }
        public Rect PixelRect { get; }
        public Rect NormalizedRect { get; }
        public SafeAreaInsets Insets { get; }

        public bool IsFullScreen => Insets.IsZero;

        public SafeAreaInfo(Vector2Int screenSize, Rect pixelRect, Rect normalizedRect, SafeAreaInsets insets) {
            ScreenSize = screenSize;
            PixelRect = pixelRect;
            NormalizedRect = normalizedRect;
            Insets = insets;
        }
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.01 최초 설계
 *
 * # 목적
 * - 안전 영역을 한 번 측정하고, 쓰는 쪽 API 단위에 맞는 세 표현을 함께 제공한다
 * - 측정 이후 값이 바뀌지 않으므로 readonly struct 로 외부 수정을 막는다
 *
 * # 결정
 * - NormalizedRect 는 클램프하지 않는다. Screen.safeArea 는 화면을 넘지 않는다 (Unity 문서)
 * - ScreenSize 를 함께 보관한다. Insets 를 다른 해상도 기준으로 오해하지 않게 측정 기준을 남긴다
 * =============================================================================
 */
#endif
