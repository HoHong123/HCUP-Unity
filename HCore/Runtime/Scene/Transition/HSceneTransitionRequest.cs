#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 씬 전환 단계 1건의 요청과 그 응답을 담는 객체입니다.
 *
 * 특징 / 지원기능 ::
 * + From / To / Stage 로 요청을 표현합니다. 응답 대상 씬은 Stage 로 정해집니다 (Cover = From, Reveal = To).
 * + 응답자는 Accept(completion, maxDuration) 로 완료 태스크와 대기 상한 근거를 넘깁니다.
 *
 * 주의사항 ::
 * + Accept 는 한 번만 유효합니다. 두 번째 응답은 에러 로그 후 무시되고, 그 태스크는 로그만 남기며 흘려보냅니다.
 * + 완료 태스크와 대기 상한은 같은 어셈블리의 라우터만 읽습니다.
 * =========================================================
 */
#endif

using Cysharp.Threading.Tasks;
using HDiagnosis.Logger;

namespace HCore.Scene.Transition {
    public sealed class HSceneTransitionRequest {
        #region Const
        const float MIN_MAX_DURATION = 0f;
        #endregion

        #region Fields
        readonly SceneKey from;
        readonly SceneKey to;
        readonly HSceneTransitionStageType stage;

        bool isAccepted;
        UniTask completion;
        float maxDuration;
        #endregion

        #region Properties
        public SceneKey From => from;
        public SceneKey To => to;
        public HSceneTransitionStageType Stage => stage;
        public bool IsAccepted => isAccepted;

        internal UniTask Completion => completion;
        internal float MaxDuration => maxDuration;
        #endregion

        #region Constructor
        public HSceneTransitionRequest(SceneKey from, SceneKey to, HSceneTransitionStageType stage) {
            this.from = from;
            this.to = to;
            this.stage = stage;
        }
        #endregion

        #region Public - Respond
        /// <summary>
        /// 이 단계를 맡겠다고 응답합니다. maxDuration 은 이번 단계 트랜지션 duration 의 최대값입니다.
        /// completion 은 라우터가 소유하고 한 번만 await 합니다. 응답자는 같은 태스크를 다시 await 하지 않습니다.
        /// </summary>
        public void Accept(UniTask completion, float maxDuration) {
            if (isAccepted) {
                HLogger.Error(
                    $"[HSceneTransitionRequest] Duplicate Accept for ({from} -> {to}, {stage}). The first response is kept. " +
                    $"Check that only one transition controller is registered for the target SceneKey.");
                completion.Forget();
                return;
            }

            if (!float.IsFinite(maxDuration) || maxDuration < MIN_MAX_DURATION) {
                HLogger.Error(
                    $"[HSceneTransitionRequest] Invalid maxDuration {maxDuration} for ({from} -> {to}, {stage}). Clamped to 0. " +
                    $"Report a finite value of 0 or more from the transition durations.");
                maxDuration = MIN_MAX_DURATION;
            }

            isAccepted = true;
            this.completion = completion;
            this.maxDuration = maxDuration;
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.02 점검 반영 (maxDuration 유한값 검사, 태스크 소유 명시)
 *
 * # 수정
 * - NaN / 무한대 maxDuration 도 0 으로 보정한다. NaN 은 음수 비교를 통과해 라우터의 대기 생성에서 예외가 될 수 있었다.
 * - Accept 로 넘긴 태스크는 라우터가 한 번만 await 한다는 소유 규칙을 계약에 적었다 (UniTask 는 이중 await 를 허용하지 않는다).
 *
 * =============================================================================
 * @Jason - PKH 2026.10.02 HSceneTransitionRequest.cs 베이스 코드 생성
 *
 * # 목적
 * - 라우터가 방송 직후 "응답이 있었는가" 를 즉시 판정한다 (응답 없음 = 대기 없이 통과).
 * - 응답이 있으면 응답자가 넘긴 maxDuration 으로 대기 상한을 정한다 (데이터 기반 타임아웃).
 *
 * # 설계 메모
 * - 응답 대상은 Stage 로 계산되므로 별도 Target 값을 두지 않는다 (설계 v1.2 D28).
 * - 중복 응답의 태스크를 버리면 예외가 로그 없이 사라진다. Forget 으로 예외만 기록한다.
 *
 * =============================================================================
 */
#endif
