#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 화면 가장자리 4방향의 안전 영역 여백(px)을 담는 불변 값입니다.
 *
 * 특징 / 지원기능 ::
 * + Left = safe.xMin / Bottom = safe.yMin
 * + Right = 화면 너비 - safe.xMax / Top = 화면 높이 - safe.yMax
 *
 * 주의사항 ::
 * 픽셀 단위입니다. UI 에 쓰려면 canvas.scaleFactor 로 나눠 Canvas 단위로 바꿉니다.
 *
 * 사용 예 ::
 * topBar.offsetMax = new Vector2(0f, -insets.Top / canvas.scaleFactor);
 * =========================================================
 */
#endif

namespace HDevice.Display {
    public readonly struct SafeAreaInsets {
        public float Left { get; }
        public float Right { get; }
        public float Top { get; }
        public float Bottom { get; }

        public bool IsZero => Left == 0f && Right == 0f && Top == 0f && Bottom == 0f;

        public SafeAreaInsets(float left, float right, float top, float bottom) {
            Left = left;
            Right = right;
            Top = top;
            Bottom = bottom;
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
 * - 사각형 전체가 아니라 한 방향만 조정하는 소비자(상단 바, 하단 버튼, 레이아웃 패딩)를 위한 값
 * - Rect 두 개(PixelRect, NormalizedRect)만으로는 "위쪽만 얼마나" 를 바로 읽을 수 없다
 *
 * # 결정
 * - IsZero 는 SafeAreaInfo.IsFullScreen 의 판정 근거. 여백 4개를 아는 쪽이 판정을 갖는다
 * - float 비교를 0f 와 직접 한다. safeArea 가 화면 가장자리와 정확히 같은 값으로 온다는 가정이다
 *   (Unity 문서 근거 없음. Device Simulator 측정으로 확인할 항목)
 * =============================================================================
 */
#endif
