#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 씬 전환 요청 1건이 가리키는 단계를 나타내는 열거형입니다.
 *
 * 특징 / 지원기능 ::
 * + 전환 한 번은 CoverBeforeLoad -> (로드) -> CoverAfterLoad + Reveal 순서로 단계별 요청이 나갑니다.
 *
 * 주의사항 ::
 * + Cover 단계의 응답 대상은 출발 씬, Reveal 단계의 응답 대상은 목적 씬입니다.
 * =========================================================
 */
#endif

namespace HCore.Scene.Transition {
    public enum HSceneTransitionStageType {
        CoverBeforeLoad,
        CoverAfterLoad,
        Reveal
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.02 HSceneTransitionStageType.cs 베이스 코드 생성
 *
 * # 목적
 * - 전환 라우터가 단계마다 따로 요청해 로드 타이밍 결정권을 라우터에 남긴다.
 *   한 씬의 Cover 에 BeforeLoad / AfterLoad 트랜지션이 섞여 있어도 단계별로 나눠 응답받는다.
 *
 * # 설계 메모
 * - 같은 단계 집합의 비트 표현은 HSceneTransitionStageFlags 가 맡는다 (전환 SO 간선의 런타임 관문).
 *
 * =============================================================================
 */
#endif
