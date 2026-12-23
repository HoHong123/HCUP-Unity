#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * BaseTransition 의 자식 항목입니다. 자식 트랜지션과 시작 시점(With / After)을 한 쌍으로 묶습니다.
 *
 * 사용 ::
 * - 부모 BaseTransition 의 children 리스트에 인스펙터로 추가합니다.
 *
 * 주의사항 ::
 * - Transition 이 비면 런타임에 건너뜁니다. 에디터 검증이 경고를 남깁니다.
 * =========================================================
 */
#endif

using System;

namespace HCore.Transition {
    [Serializable]
    public struct TransitionChild {
        public BaseTransition Transition;
        public TransitionInnerType InnerType;
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.23 최초 설계
 *
 * # 변경
 * - 자식 트랜지션 + 시작 시점 직렬화 구조체를 추가했다.
 *
 * # 이유
 * - 자식마다 시작 시점이 다르다. 리스트를 With / After 둘로 나누지 않고 항목마다 고르게 한다.
 *
 * # 주의
 * - 필드 이름 Transition · InnerType 은 에셋 YAML 키다. 바꾸면 기존 값이 끊긴다.
 *
 * =============================================================================
 */
#endif
