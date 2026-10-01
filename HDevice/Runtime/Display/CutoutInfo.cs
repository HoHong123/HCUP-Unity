#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Screen.cutouts 의 항목 1개(펀치홀, 노치)의 위치와 크기를 담는 불변 값입니다.
 *
 * 특징 / 지원기능 ::
 * + PixelRect : px. x, y = 위치 / width, height = 크기
 * + NormalizedRect : 화면 대비 0~1
 *
 * 주의사항 ::
 * 안전 사각형으로 변환하지 않은 하드웨어 영역 원본입니다. 좌표는 safeArea 와 같은 좌하단 원점 px 입니다.
 * 원점 근거는 Screen.cutouts 페이지가 아니라 Screen.safeArea 페이지의 UI Toolkit 좌표 반전 안내입니다.
 * 지원 플랫폼과 cutout 이 없을 때 빈 배열을 주는지는 문서에 없습니다. 기기에서 값을 확인한 뒤 씁니다.
 * =========================================================
 */
#endif

using UnityEngine;

namespace HDevice.Display {
    public readonly struct CutoutInfo {
        public Rect PixelRect { get; }
        public Rect NormalizedRect { get; }

        public CutoutInfo(Rect pixelRect, Rect normalizedRect) {
            PixelRect = pixelRect;
            NormalizedRect = normalizedRect;
        }
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.01 리뷰 반영 : 좌표 원점 서술 정정
 *
 * # 변경
 * - 헤더의 "좌표 원점은 Unity 문서에 적혀 있지 않다" 를 "좌하단 원점" 으로 정정하고 근거 위치를 적었다
 * - 최초 설계 목적의 "cutout 인지 제스처바인지 구분" 을 "구분을 돕는다" 로 낮췄다
 *
 * # 이유
 * - Screen.safeArea 문서 : "if you intend to use Screen.safeArea or Screen.cutouts with a UI system like
 *   UI Toolkit (where origin is at the top-left corner), you must invert the coordinates."
 *   cutouts 도 safeArea 와 같은 좌하단 원점이라는 뜻이다. Screen.cutouts 페이지만 보고 미기재로 판단했었다
 * - 같은 문서는 안전 영역 밖이 생기는 원인으로 비사각형 화면과 TV overscan 도 든다. 하단 cutout 이 없다고 제스처바로 단정할 수 없다
 *
 * # 주의
 * - 지원 플랫폼, 빈 배열 여부, 실제 기기에서의 좌표는 여전히 문서 근거가 없다. Device Simulator 와 기기로 확인한다
 *
 * =============================================================================
 * @Jason - PKH 2026.10.01 최초 설계
 *
 * # 목적
 * - 안전 영역 사각형과 별개로 하드웨어가 비어 있는 영역의 원본 좌표와 크기를 제공한다
 * - 하단 여백이 하드웨어 cutout 때문인지 다른 원인 때문인지 소비자가 구분하는 것을 돕는다
 *
 * # 결정
 * - NormalizedRect 를 클램프하지 않는다. 플랫폼별 동작이 미확인이라 클램프하면 어긋난 좌표가 0~1 안에 숨는다
 * =============================================================================
 */
#endif
