#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 씬 매니저 하위에서 씬 전환 트랜지션 요청을 발행하고 완료를 기다리는 라우터입니다.
 *
 * 특징 / 지원기능 ::
 * + 씬 응답자(컨트롤러) 등록부. 같은 SceneKey 이중 등록은 에러 로그 후 첫 등록을 유지합니다.
 * + SO 간선의 단계 비트가 있을 때만 요청을 만들어 등록된 응답자 전체에 방송합니다.
 * + 응답이 없으면 대기 없이 통과합니다. 응답이 있으면 maxDuration + graceSeconds 까지 기다립니다.
 *
 * 주의사항 ::
 * + 씬 로드 / 언로드는 하지 않습니다. 단계 순서는 씬 매니저가 정합니다.
 * + 트랜지션은 옵션입니다. 응답자 예외, 타임아웃, 데이터 불일치는 로그만 남기고 전환을 계속합니다.
 *
 * 사용법 ::
 * + 씬 매니저 오브젝트의 자식 또는 같은 오브젝트에 두고, 씬 매니저의 transitionRouter 에 연결합니다.
 * =========================================================
 */
#endif

using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using HDiagnosis.Logger;
using HInspector;

namespace HCore.Scene.Transition {
    public sealed class HSceneTransitionRouter : MonoBehaviour {
        #region Const
        const float DEFAULT_GRACE_SECONDS = 1f;
        const float MIN_GRACE_SECONDS = 0f;
        const float MAX_TIMEOUT_SECONDS = 60f;
        const int TIMEOUT_TASK_INDEX = 1;
        #endregion

        #region Fields
        [HTitle("Transition Data")]
        [SerializeField]
        HSceneTransitionSO transitionData;

        [HTitle("Timeout")]
        [Min(MIN_GRACE_SECONDS)]
        [SerializeField]
        float graceSeconds = DEFAULT_GRACE_SECONDS;

        readonly List<IHSceneTransitionResponder> responders = new();
        readonly List<IHSceneTransitionResponder> broadcastBuffer = new();

        bool hasPendingReveal;
        SceneKey pendingRevealFrom;
        SceneKey pendingRevealTo;
        #endregion

        #region Unity Life Cycle
        private void Awake() {
            _ValidateTransitionData();
            _ValidateGraceSeconds();
        }
        #endregion

        #region Public - Registry
        public void Register(IHSceneTransitionResponder responder) {
            if (responder == null) {
                HLogger.Error("[HSceneTransitionRouter] Register received null. Pass the transition controller itself.");
                return;
            }

            foreach (IHSceneTransitionResponder registered in responders) {
                if (registered.SceneKey != responder.SceneKey) continue;

                HLogger.Error(
                    $"[HSceneTransitionRouter] SceneKey '{responder.SceneKey}' already has a registered responder. The first one is kept. " +
                    $"Keep one transition controller per scene and check its SceneKey with the wire tool.");
                return;
            }

            responders.Add(responder);
        }

        public void Unregister(IHSceneTransitionResponder responder) => responders.Remove(responder);
        #endregion

        #region Public - Query
        /// <summary> SO 가 없으면 false 입니다 (원인은 Awake 에서 한 번 로그로 남깁니다). </summary>
        public bool TryGetEdge(SceneKey from, SceneKey to, out HSceneTransitionEdge edge) {
            edge = null;
            if (transitionData == null) return false;

            return transitionData.TryGetEdge(from, to, out edge);
        }

        /// <summary> 진행 중인 전환이 to 씬으로 Reveal 을 보낼 예정이면 출발 씬 키를 돌려줍니다. </summary>
        public bool TryGetPendingRevealOrigin(SceneKey to, out SceneKey from) {
            from = pendingRevealFrom;
            return hasPendingReveal && pendingRevealTo == to;
        }

        public bool TryGetLoadingScene(out SceneKey loadingScene) {
            loadingScene = default;
            if (transitionData == null) return false;

            loadingScene = transitionData.LoadingScene;
            return true;
        }
        #endregion

        #region Public - Pending Reveal
        /// <summary> 간선에 Reveal 이 있으면 예정으로 기록합니다. 목적 씬 컨트롤러가 Awake 에서 시작 상태를 적용하는 근거입니다. </summary>
        public void BeginPendingReveal(HSceneTransitionEdge edge) {
            if (!edge.HasStage(HSceneTransitionStageType.Reveal)) return;

            hasPendingReveal = true;
            pendingRevealFrom = edge.From;
            pendingRevealTo = edge.To;
        }

        public void EndPendingReveal() => hasPendingReveal = false;
        #endregion

        #region Public - Stage
        /// <summary> 간선에 해당 단계 비트가 있으면 방송하고, 응답이 있으면 완료 또는 타임아웃까지 기다립니다. </summary>
        public async UniTask RunStageAsync(HSceneTransitionEdge edge, HSceneTransitionStageType stage, CancellationToken ct) {
            if (!edge.HasStage(stage)) return;

            var request = new HSceneTransitionRequest(edge.From, edge.To, stage);
            _Broadcast(request);
            if (!request.IsAccepted) {
                HLogger.Error(
                    $"[HSceneTransitionRouter] Edge ({edge.From} -> {edge.To}) has stage '{stage}' but no controller accepted it. " +
                    $"Proceeding without it. Re-run the wire tool to sync the SO with the scene controllers.");
                return;
            }

            await _AwaitWithTimeoutAsync(request, ct);
        }

        /// <summary> 로드 방식 때문에 요청할 수 없는 단계에 데이터가 있으면 경고합니다. </summary>
        public void ReportSkippedStage(HSceneTransitionEdge edge, HSceneTransitionStageType stage, string reason) {
            if (!edge.HasStage(stage)) return;

            HLogger.Warning($"[HSceneTransitionRouter] Stage '{stage}' of ({edge.From} -> {edge.To}) is skipped: {reason}");
        }
        #endregion

        #region Private - Broadcast
        private void _Broadcast(HSceneTransitionRequest request) {
            // 처리기 안에서 등록이 바뀌어도 순회가 깨지지 않도록 사본을 순회한다.
            broadcastBuffer.Clear();
            broadcastBuffer.AddRange(responders);
            foreach (IHSceneTransitionResponder responder in broadcastBuffer) {
                try {
                    responder.OnTransitionRequested(request);
                }
                catch (Exception e) {
                    // 응답자는 씬마다 다른 외부 코드다. 한 응답자의 예외가 씬 전환 자체를 멈추면 안 된다 (트랜지션은 옵션).
                    HLogger.Error($"[HSceneTransitionRouter] Responder for '{responder.SceneKey}' threw while handling ({request.From} -> {request.To}, {request.Stage}): {e}");
                }
            }
            broadcastBuffer.Clear();
        }
        #endregion

        #region Private - Wait
        private async UniTask _AwaitWithTimeoutAsync(HSceneTransitionRequest request, CancellationToken ct) {
            float limitSeconds = _ResolveTimeoutSeconds(request);
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);

            int winner;
            try {
                UniTask timeout = UniTask.Delay(TimeSpan.FromSeconds(limitSeconds), DelayType.Realtime, PlayerLoopTiming.Update, timeoutCts.Token);
                winner = await UniTask.WhenAny(_ObserveCompletionAsync(request, ct), timeout);
            }
            finally {
                timeoutCts.Cancel();
            }

            if (winner != TIMEOUT_TASK_INDEX) return;

            HLogger.Error(
                $"[HSceneTransitionRouter] Transition ({request.From} -> {request.To}, {request.Stage}) did not finish within {limitSeconds:0.##}s " +
                $"(maxDuration {request.MaxDuration:0.##}s + grace {graceSeconds:0.##}s). Proceeding. " +
                $"Check that the transition durations match their actual playback.");
        }

        // WhenAny 는 진 쪽의 예외를 버린다. 타임아웃 뒤에 끝난 트랜지션의 실패도 남도록 완료 태스크를 직접 관측한다.
        private static async UniTask _ObserveCompletionAsync(HSceneTransitionRequest request, CancellationToken ct) {
            try {
                await request.Completion;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) {
                throw;
            }
            catch (Exception e) {
                // 트랜지션 실패가 씬 전환을 멈추면 안 된다 (트랜지션은 옵션). 원인만 남기고 완료로 본다.
                HLogger.Error($"[HSceneTransitionRouter] Transition ({request.From} -> {request.To}, {request.Stage}) failed and is treated as finished: {e}");
            }
        }

        private float _ResolveTimeoutSeconds(HSceneTransitionRequest request) {
            float limitSeconds = request.MaxDuration + graceSeconds;
            if (limitSeconds <= MAX_TIMEOUT_SECONDS) return limitSeconds;

            HLogger.Error(
                $"[HSceneTransitionRouter] Wait limit {limitSeconds:0.##}s for ({request.From} -> {request.To}, {request.Stage}) exceeds {MAX_TIMEOUT_SECONDS}s and is clamped. " +
                $"Check the transition durations of the responder.");
            return MAX_TIMEOUT_SECONDS;
        }
        #endregion

        #region Private - Validate
        private void _ValidateTransitionData() {
            if (transitionData != null) return;

            HLogger.Error($"[HSceneTransitionRouter] '{name}' has no HSceneTransitionSO, so every transit loads without transitions. Assign transitionData or remove the router.");
        }

        // [Min] 은 인스펙터 입력만 막는다. 코드로 들어온 음수 / NaN 은 Delay 생성에서 예외가 되므로 기본값으로 되돌린다.
        private void _ValidateGraceSeconds() {
            if (float.IsFinite(graceSeconds) && graceSeconds >= MIN_GRACE_SECONDS) return;

            HLogger.Error($"[HSceneTransitionRouter] Invalid graceSeconds {graceSeconds} on '{name}'. Reset to {DEFAULT_GRACE_SECONDS}. Use a finite value of 0 or more.");
            graceSeconds = DEFAULT_GRACE_SECONDS;
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.02 Reveal 예정 기록 추가
 *
 * # 변경
 * - BeginPendingReveal / EndPendingReveal / TryGetPendingRevealOrigin 을 추가했다. 씬 매니저가 전환 시작과 끝에 호출한다.
 *
 * # 이유
 * - 목적 씬 컨트롤러가 Awake 에서 "나에게 Reveal 이 올 예정인가" 를 알아야 덮인 시작 상태를 적용할 수 있다.
 *   예정이 없으면 시작 상태를 적용하지 않아 화면이 덮인 채 남지 않는다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.02 점검 반영 (대기 시간 검증, 늦은 실패 관측)
 *
 * # 수정
 * - 대기 상한을 MAX_TIMEOUT_SECONDS 로 제한하고, Delay 생성을 try 안으로 옮겼다.
 *   종전에는 비정상 대기 값이 Delay 생성에서 예외를 내 씬 전환 전체가 중단될 수 있었다.
 * - graceSeconds 를 Awake 에서 검증한다. [Min] 은 인스펙터 입력만 막는다.
 * - 완료 태스크를 관측 래퍼로 감싼다. 타임아웃 뒤에 끝난 트랜지션의 예외가 로그 없이 사라지던 경로를 막는다.
 * - SO 누락 로그를 전환마다가 아니라 Awake 에서 한 번 남긴다. 호출처 없는 HasTransitionData 를 제거했다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.02 HSceneTransitionRouter.cs 베이스 코드 생성
 *
 * # 목적
 * - 씬 매니저가 트랜지션 구현을 모른 채 단계별 연출을 실행하고 끝을 기다리게 한다.
 * - 데이터가 없으면 시작하지 않고, 데이터가 있으면 그 duration 으로 대기 상한을 정한다.
 *
 * # 사용 흐름
 * - 씬 매니저: TryGetEdge -> RunStageAsync(CoverBeforeLoad) -> 로드 -> RunStageAsync(CoverAfterLoad / Reveal) -> 언로드.
 * - 씬 컨트롤러: Awake 에서 Register, OnDestroy 에서 Unregister. 방송 처리기 안에서 동기 Accept.
 *
 * # 설계 메모
 * - 등록부는 컨트롤러 타입이 아니라 IHSceneTransitionResponder 를 받는다 (컨트롤러는 후속 단계 산출물).
 * - 대기는 Realtime 지연으로 잰다. timeScale 과 프레임 지연 스파이크에 상한이 흔들리지 않게 한다.
 * - 응답자 예외와 트랜지션 실패는 Exception 으로 받는다. 씬마다 다른 외부 코드의 실패를 구체 타입으로
 *   한정할 수 없고, 어떤 실패도 씬 전환을 멈추지 않아야 한다는 옵션 원칙이 우선한다. 취소는 다시 던진다.
 *
 * =============================================================================
 */
#endif
