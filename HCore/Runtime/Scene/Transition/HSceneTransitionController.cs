#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 씬마다 하나씩 두는 씬 전환 트랜지션 컨트롤러입니다. 라우터의 요청에 응답해 자기 씬의 트랜지션을 실행합니다.
 *
 * 특징 / 지원기능 ::
 * + Awake 에서 씬 매니저의 라우터에 등록하고 OnDestroy 에서 해제합니다.
 * + Cover 는 목적 씬, Reveal 은 출발 씬으로 항목을 찾아 해당 트랜지션을 동시에 실행합니다.
 * + 이 씬으로 Reveal 이 예정되어 있을 때만 Awake 에서 Reveal 트랜지션의 시작 상태(덮임)를 적용합니다.
 * + 선택: waitReady 면 Reveal 전에 MarkReady 를 readyTimeout 까지 기다립니다.
 * + Reveal 은 프레임이 안정될 때까지(연속 stableFrameCount 프레임이 stableFrameSeconds 이하) 기다린 뒤 재생합니다.
 *
 * 주의사항 ::
 * + 씬 매니저나 라우터가 없으면 등록하지 않습니다. 씬은 저작한 그대로 보입니다 (트랜지션은 옵션).
 * + 요청 처리기 안에서 동기로 Accept 합니다. 넘긴 태스크는 라우터 소유입니다.
 * + sceneKey 는 카탈로그와 같아야 합니다 (연결 도구가 검증).
 *
 * 사용법 ::
 * + 씬 루트에 두고 sceneKey, Cover / Reveal 항목을 채웁니다. 준비 대기가 필요하면 초기화 흐름에서 MarkReady 를 호출합니다.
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
    public sealed class HSceneTransitionController : MonoBehaviour, IHSceneTransitionResponder {
        #region Const
        const float DEFAULT_READY_TIMEOUT_SECONDS = 5f;
        const float MIN_READY_TIMEOUT_SECONDS = 0f;
        const int READY_TIMEOUT_TASK_INDEX = 1;
        const int DEFAULT_STABLE_FRAME_COUNT = 3;
        const int MIN_STABLE_FRAME_COUNT = 0;
        const float DEFAULT_STABLE_FRAME_SECONDS = 0.05f;
        const float DEFAULT_STABILIZE_TIMEOUT_SECONDS = 3f;
        const float MIN_STABILIZE_SECONDS = 0f;
        #endregion

        #region Fields
        [HTitle("Scene")]
        [SerializeField]
        SceneKey sceneKey;

        [HTitle("Cover")]
        [SerializeField]
        List<HSceneCoverEntry> covers = new();

        [HTitle("Reveal")]
        [SerializeField]
        List<HSceneRevealEntry> reveals = new();

        [HTitle("Ready Gate (Optional)")]
        [SerializeField]
        bool waitReady;
        [Min(MIN_READY_TIMEOUT_SECONDS)]
        [SerializeField]
        float readyTimeout = DEFAULT_READY_TIMEOUT_SECONDS;

        [HTitle("Reveal Stabilize")]
        [Tooltip("Reveal 전 연속으로 안정된 프레임 수. 0 이면 기다리지 않는다.")]
        [Min(MIN_STABLE_FRAME_COUNT)]
        [SerializeField]
        int stableFrameCount = DEFAULT_STABLE_FRAME_COUNT;
        [Tooltip("이 시간(초) 이하로 그려진 프레임을 안정된 프레임으로 본다.")]
        [Min(MIN_STABILIZE_SECONDS)]
        [SerializeField]
        float stableFrameSeconds = DEFAULT_STABLE_FRAME_SECONDS;
        [Tooltip("안정 대기 상한(초). 넘으면 경고 후 Reveal 을 시작한다.")]
        [Min(MIN_STABILIZE_SECONDS)]
        [SerializeField]
        float stabilizeTimeout = DEFAULT_STABILIZE_TIMEOUT_SECONDS;

        HSceneTransitionRouter router;
        readonly UniTaskCompletionSource readySource = new();
        #endregion

        #region Properties
        public SceneKey SceneKey => sceneKey;
        #endregion

        #region Unity Life Cycle
        private void Awake() {
            _ValidateReadyTimeout();
            _ValidateStabilizeSettings();
            router = _FindRouter();
            if (router == null) return;

            router.Register(this);
            if (router.TryGetPendingRevealOrigin(sceneKey, out SceneKey origin)) _ApplyRevealInitialState(origin);
        }

        private void OnDestroy() {
            readySource.TrySetCanceled();
            if (router != null) router.Unregister(this);
        }
        #endregion

        #region Public - Ready
        /// <summary> 씬 준비가 끝났음을 알립니다. waitReady 인 Reveal 은 이 신호 뒤에 시작합니다. </summary>
        public void MarkReady() => readySource.TrySetResult();

        /// <summary> waitReady 면 MarkReady 를 readyTimeout 까지 기다립니다. waitReady 가 아니면 바로 끝납니다. 시간을 넘기면 오류를 남기고 끝납니다. </summary>
        public async UniTask WaitReadyAsync(CancellationToken ct) {
            if (!waitReady) return;

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            int winner;
            try {
                UniTask timeout = UniTask.Delay(TimeSpan.FromSeconds(readyTimeout), DelayType.Realtime, PlayerLoopTiming.Update, timeoutCts.Token);
                winner = await UniTask.WhenAny(readySource.Task, timeout);
            }
            finally {
                timeoutCts.Cancel();
            }

            if (winner != READY_TIMEOUT_TASK_INDEX) return;

            HLogger.Error(
                $"[HSceneTransitionController] '{name}' ({sceneKey}) did not receive MarkReady within {readyTimeout:0.##}s. Continuing anyway. " +
                $"Call MarkReady from the scene initialization flow, or turn off waitReady.");
        }
        #endregion

        #region Public - Respond
        public void OnTransitionRequested(HSceneTransitionRequest request) {
            List<BaseHSceneTransition> selected = _SelectTransitions(request);
            if (selected.Count == 0) return;

            float maxDuration = _GetMaxDuration(selected);
            if (request.Stage == HSceneTransitionStageType.Reveal) {
                request.Accept(_PlayRevealAsync(selected, destroyCancellationToken), maxDuration + _GetRevealWaitLimit());
                return;
            }

            request.Accept(_PlayAllAsync(selected, destroyCancellationToken), maxDuration);
        }
        #endregion

        #region Private - Select
        private List<BaseHSceneTransition> _SelectTransitions(HSceneTransitionRequest request) => request.Stage switch {
            HSceneTransitionStageType.CoverBeforeLoad => _SelectCover(request, HSceneTransitionTimingType.BeforeLoad),
            HSceneTransitionStageType.CoverAfterLoad => _SelectCover(request, HSceneTransitionTimingType.AfterLoad),
            HSceneTransitionStageType.Reveal => _SelectReveal(request),
            _ => throw new ArgumentOutOfRangeException(nameof(request), request.Stage,
                "[HSceneTransitionController] Unknown stage. Add the new stage to the selection mapping."),
        };

        private List<BaseHSceneTransition> _SelectCover(HSceneTransitionRequest request, HSceneTransitionTimingType timing) {
            var selected = new List<BaseHSceneTransition>();
            if (request.From != sceneKey) return selected;

            HSceneCoverEntry entry = covers.Find(candidate => candidate != null && candidate.Targets(request.To));
            if (entry == null) {
                HLogger.Error(
                    $"[HSceneTransitionController] '{name}' ({sceneKey}) has no Cover entry for '{request.To}' but the transition SO expects one. " +
                    $"Add the entry or re-run the wire tool.");
                return selected;
            }

            foreach (BaseHSceneTransition transition in entry.Transitions) {
                if (!_IsUsable(transition)) continue;
                if (transition.Timing == timing) selected.Add(transition);
            }
            return selected;
        }

        private List<BaseHSceneTransition> _SelectReveal(HSceneTransitionRequest request) {
            var selected = new List<BaseHSceneTransition>();
            if (request.To != sceneKey) return selected;

            HSceneRevealEntry entry = _FindRevealEntry(request.From);
            if (entry == null) {
                HLogger.Error(
                    $"[HSceneTransitionController] '{name}' ({sceneKey}) has no Reveal entry for '{request.From}' but the transition SO expects one. " +
                    $"Add the entry or re-run the wire tool.");
                return selected;
            }

            foreach (BaseHSceneTransition transition in entry.Transitions) {
                if (_IsUsable(transition)) selected.Add(transition);
            }
            return selected;
        }

        private HSceneRevealEntry _FindRevealEntry(SceneKey origin) => reveals.Find(candidate => candidate != null && candidate.Accepts(origin));

        private bool _IsUsable(BaseHSceneTransition transition) {
            if (transition != null) return true;

            HLogger.Error($"[HSceneTransitionController] '{name}' ({sceneKey}) has an empty transition slot. Remove it or assign a transition.");
            return false;
        }

        private static float _GetMaxDuration(List<BaseHSceneTransition> transitions) {
            float maxDuration = 0f;
            foreach (BaseHSceneTransition transition in transitions) {
                maxDuration = Mathf.Max(maxDuration, transition.Duration);
            }
            return maxDuration;
        }
        #endregion

        #region Private - Play
        private static UniTask _PlayAllAsync(List<BaseHSceneTransition> transitions, CancellationToken ct) {
            var plays = new UniTask[transitions.Count];
            for (int index = 0; index < transitions.Count; index++) {
                plays[index] = transitions[index].PlayAsync(ct);
            }
            return UniTask.WhenAll(plays);
        }

        // Reveal 은 씬 로드 직후 시작된다. 로드 직후 몇 프레임은 Start / 첫 렌더가 몰려 길어지고, 그 사이 연출 시간이
        // 소비되어 화면에 그려지지 않는다. 준비 신호(선택)와 프레임 안정을 기다린 뒤 재생한다. 기다리는 동안 화면은 덮여 있다.
        private async UniTask _PlayRevealAsync(List<BaseHSceneTransition> transitions, CancellationToken ct) {
            await WaitReadyAsync(ct);
            await _WaitStableFramesAsync(ct);
            await _PlayAllAsync(transitions, ct);
        }

        private async UniTask _WaitStableFramesAsync(CancellationToken ct) {
            double startTime = Time.realtimeSinceStartupAsDouble;
            int stableFrames = 0;
            while (stableFrames < stableFrameCount) {
                await UniTask.NextFrame(PlayerLoopTiming.Update, ct);
                stableFrames = Time.unscaledDeltaTime <= stableFrameSeconds ? stableFrames + 1 : 0;
                if (Time.realtimeSinceStartupAsDouble - startTime < stabilizeTimeout) continue;

                HLogger.Warning(
                    $"[HSceneTransitionController] '{name}' ({sceneKey}) frames did not stabilize within {stabilizeTimeout:0.##}s. Revealing anyway. " +
                    $"Raise stableFrameSeconds or stabilizeTimeout for slow devices.");
                return;
            }
        }

        private float _GetRevealWaitLimit() {
            float limit = stabilizeTimeout;
            if (waitReady) limit += readyTimeout;
            return limit;
        }

        #endregion

        #region Private - Setup
        private static HSceneTransitionRouter _FindRouter() {
            if (!BaseSceneManager.HasInstance) return null;

            return BaseSceneManager.Instance.TransitionRouter;
        }

        private void _ApplyRevealInitialState(SceneKey origin) {
            HSceneRevealEntry entry = _FindRevealEntry(origin);
            if (entry == null) return;

            foreach (BaseHSceneTransition transition in entry.Transitions) {
                if (transition != null) transition.ApplyInitialState();
            }
        }

        // [Min] 은 인스펙터 입력만 막는다. 코드로 들어온 음수 / NaN 은 Delay 생성에서 예외가 되므로 기본값으로 되돌린다.
        private void _ValidateReadyTimeout() {
            if (float.IsFinite(readyTimeout) && readyTimeout >= MIN_READY_TIMEOUT_SECONDS) return;

            HLogger.Error($"[HSceneTransitionController] Invalid readyTimeout {readyTimeout} on '{name}'. Reset to {DEFAULT_READY_TIMEOUT_SECONDS}. Use a finite value of 0 or more.");
            readyTimeout = DEFAULT_READY_TIMEOUT_SECONDS;
        }

        // 안정 대기 값이 비정상이면 대기가 끝나지 않거나 라우터 상한 계산이 깨진다. 기본값으로 되돌린다.
        private void _ValidateStabilizeSettings() {
            if (stableFrameCount < MIN_STABLE_FRAME_COUNT) {
                HLogger.Error($"[HSceneTransitionController] Invalid stableFrameCount {stableFrameCount} on '{name}'. Reset to {DEFAULT_STABLE_FRAME_COUNT}. Use 0 or more.");
                stableFrameCount = DEFAULT_STABLE_FRAME_COUNT;
            }
            if (!float.IsFinite(stableFrameSeconds) || stableFrameSeconds < MIN_STABILIZE_SECONDS) {
                HLogger.Error($"[HSceneTransitionController] Invalid stableFrameSeconds {stableFrameSeconds} on '{name}'. Reset to {DEFAULT_STABLE_FRAME_SECONDS}. Use a finite value of 0 or more.");
                stableFrameSeconds = DEFAULT_STABLE_FRAME_SECONDS;
            }
            if (!float.IsFinite(stabilizeTimeout) || stabilizeTimeout < MIN_STABILIZE_SECONDS) {
                HLogger.Error($"[HSceneTransitionController] Invalid stabilizeTimeout {stabilizeTimeout} on '{name}'. Reset to {DEFAULT_STABILIZE_TIMEOUT_SECONDS}. Use a finite value of 0 or more.");
                stabilizeTimeout = DEFAULT_STABILIZE_TIMEOUT_SECONDS;
            }
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.14 준비 대기 공개 (WaitReadyAsync)
 *
 * # 변경
 * - private _WaitReadyAsync 를 public WaitReadyAsync 로 열었다. waitReady 가 꺼져 있으면 바로 끝나도록 확인을 함수 안으로 옮겼다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-14): 로더 씬을 목적 씬이 준비될 때까지 유지한다. 씬 매니저가 같은 준비 신호 (MarkReady) 를 기다린다. 준비 신호는 하나로 유지한다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.02 Reveal 전 프레임 안정 대기 추가
 *
 * # 변경
 * - Reveal 은 연속 stableFrameCount 프레임이 각각 stableFrameSeconds 이하로 그려질 때까지 기다린 뒤 재생한다.
 *   stabilizeTimeout 을 넘으면 경고 후 재생한다. 대기 상한은 Accept 의 maxDuration 에 더해 라우터에 보고한다.
 *
 * # 이유
 * - 씬 로드 직후 Start / 첫 렌더가 몰린 프레임이 길어져, 그 사이 Reveal 연출 시간이 소비되고 화면에는 그려지지
 *   않았다 (검정 -> 바로 씬). 같은 길이의 Cover 는 안정된 프레임에서 재생되어 정상으로 보였다.
 *
 * # 주의
 * - 대기 중에는 Reveal 시작 상태(덮임)가 유지된다. stableFrameCount 0 이면 기다리지 않는다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.02 HSceneTransitionController.cs 베이스 코드 생성
 *
 * # 목적
 * - 씬 쪽 정본. 라우터의 단계별 요청을 받아 자기 씬의 트랜지션만 실행하고 완료를 돌려준다.
 *
 * # 사용 흐름
 * - Awake: 라우터 등록 -> 이 씬으로 Reveal 이 예정돼 있으면 해당 출발 씬 항목의 시작 상태 적용.
 * - 요청: 자기 키와 단계로 항목 선택 -> 데이터가 있으면 동기 Accept(WhenAll 태스크, duration 최대값) -> 비동기 실행.
 * - OnDestroy: 준비 대기 취소, 라우터 해제.
 *
 * # 설계 메모
 * - 시작 상태를 트랜지션 Awake 가 아니라 "Reveal 예정일 때만" 컨트롤러가 적용한다. 트랜지션이 스스로 덮인 상태로
 *   시작하면 Reveal 요청이 오지 않는 경우(씬 단독 실행, 간선 없음, 데이터 불일치) 화면이 덮인 채 남는다.
 * - 같은 SceneKey 의 씬이 다시 들어올 때의 등록 정책은 라우터의 첫 등록 유지를 따른다. 재진입 정책은 후속 결정 (점검 R4).
 *
 * =============================================================================
 */
#endif
