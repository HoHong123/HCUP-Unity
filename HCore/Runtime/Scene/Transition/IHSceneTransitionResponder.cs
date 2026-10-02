#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 씬 전환 라우터의 방송을 받아 응답하는 씬 쪽 계약입니다.
 *
 * 특징 / 지원기능 ::
 * + 라우터는 이 계약만 압니다. 씬 쪽 구현(컨트롤러)의 타입과 데이터를 모릅니다.
 *
 * 주의사항 ::
 * + OnTransitionRequested 안에서 데이터를 확인하고 동기로 Accept 합니다. 실행은 비동기로 이어갑니다.
 * + Cover 단계는 From, Reveal 단계는 To 가 자기 SceneKey 일 때만 응답합니다.
 * + 데이터가 없으면 Accept 하지 않습니다.
 * + Accept 로 넘긴 태스크는 라우터 소유입니다. 응답자가 같은 태스크를 다시 await 하지 않습니다.
 * =========================================================
 */
#endif

namespace HCore.Scene.Transition {
    public interface IHSceneTransitionResponder {
        SceneKey SceneKey { get; }

        void OnTransitionRequested(HSceneTransitionRequest request);
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.02 IHSceneTransitionResponder.cs 베이스 코드 생성
 *
 * # 목적
 * - 라우터 등록부가 씬 쪽 구현 타입에 의존하지 않도록 응답 계약을 분리한다.
 *
 * # 설계 메모
 * - 씬 전환 컨트롤러가 이 계약을 구현하고 Awake 에서 라우터에 등록, OnDestroy 에서 해제한다.
 *
 * =============================================================================
 */
#endif
