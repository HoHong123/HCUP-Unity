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
 * 안전 사각형으로 변환하지 않은 하드웨어 영역 원본입니다.
 * Screen.cutouts 의 좌표 원점은 Unity 문서에 적혀 있지 않습니다. 기기에서 확인한 뒤 씁니다.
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
 * @Jason - PKH 2026.10.01 최초 설계
 *
 * # 목적
 * - 안전 영역 사각형과 별개로 하드웨어가 비어 있는 영역의 원본 좌표와 크기를 제공한다
 * - 하단 여백이 cutout 인지 OS 제스처바인지 소비자가 구분할 수 있게 한다
 *
 * # 결정
 * - NormalizedRect 를 클램프하지 않는다. 원점이 미확인이라 클램프하면 어긋난 좌표가 0~1 안에 숨는다
 * =============================================================================
 */
#endif
