#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * BaseTransition 리스트를 동시에 실행만 하는 컴포넌트입니다.
 *
 * 구조 ::
 * Play / Rewind -> 리스트의 모든 트랜지션 동시 실행 -> 전부 종료 또는 시간 제한 초과 -> IsCompleted
 *
 * 특징 ::
 * - Play / Rewind / Close, IsCompleted 의미는 BaseTransition 과 같습니다.
 * - timeoutSeconds(unscaled) 를 넘기면 경고 로그 후 전부 Close 하고 완료 처리합니다.
 * - 리스트가 비면 즉시 완료합니다.
 *
 * 사용 ::
 * - playOnEnable 을 켜면 오브젝트가 켜질 때 스스로 Play 합니다 (씬이 켜질 때 연출 시작).
 * - 외부 코드는 Play / Rewind 를 부르고 IsCompleted 를 기다립니다.
 *
 * 주의사항 ::
 * - 꺼지거나 파괴되면 진행 중인 실행을 취소합니다. 트랜지션은 현재 상태에서 멈춥니다.
 * =========================================================
 */
#endif

using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using HDiagnosis.Logger;

namespace HCore.Transition {
    public sealed class TransitionController : MonoBehaviour {
        #region Const
        const float MIN_TIMEOUT_SECONDS = 0.1f;
        const float DEFAULT_TIMEOUT_SECONDS = 10f;
        const int TASK_WINNER_INDEX = 0;
        #endregion

        #region Fields
        [SerializeField]
        List<BaseTransition> transitions = new();
        [Min(MIN_TIMEOUT_SECONDS)]
        [SerializeField]
        float timeoutSeconds = DEFAULT_TIMEOUT_SECONDS;
        [SerializeField]
        bool playOnEnable;

        CancellationTokenSource runCts;
        int runId;
        #endregion

        #region Properties
        /// <summary> 모든 트랜지션이 끝났거나 시간 제한으로 닫혔으면 true. 실행 중이 아니면 true 다. </summary>
        public bool IsCompleted { get; private set; } = true;
        #endregion

        #region Unity Life Cycle
        private void OnEnable() {
            if (playOnEnable) Play();
        }

        private void OnDisable() => _CancelRun();

        private void OnDestroy() => _CancelRun();
        #endregion

        #region Public - Control
        /// <summary> 모든 트랜지션을 정방향으로 동시에 재생한다. 진행 중인 실행은 취소하고 새로 시작한다. </summary>
        public void Play() => _RunAsync(_PlayAllAsync).Forget();

        /// <summary> 모든 트랜지션을 역방향으로 동시에 재생한다. 진행 중인 실행은 취소하고 새로 시작한다. </summary>
        public void Rewind() => _RunAsync(_RewindAllAsync).Forget();

        /// <summary> 강제 정지. 진행 중인 실행을 취소하고 모든 트랜지션을 Close 한 뒤 완료 처리한다. </summary>
        public void Close() {
            runId++;
            _CancelRun();
            foreach (BaseTransition transition in transitions) {
                if (transition != null) transition.Close();
            }
            IsCompleted = true;
        }
        #endregion

        #region Private - Run
        private async UniTaskVoid _RunAsync(Func<CancellationToken, UniTask> runAll) {
            int id = ++runId;
            IsCompleted = false;
            _CancelRun();
            runCts = new CancellationTokenSource();
            CancellationToken ct = runCts.Token;
            try {
                bool isFinished = await _WaitWithinTimeoutAsync(runAll(ct));
                // 취소됐으면 새 실행 · Close · 비활성화가 이미 처리했다. 시간 제한 처리는 이 실행이 살아 있을 때만 한다.
                if (!isFinished && !ct.IsCancellationRequested) _CloseOnTimeout();
            }
            finally {
                _EndRun(id);
            }
        }

        /// <summary> 작업이 시간 제한(unscaled) 안에 끝나면 true, 넘기면 false. </summary>
        private async UniTask<bool> _WaitWithinTimeoutAsync(UniTask task) {
            CancellationTokenSource delayCts = new();
            try {
                UniTask delayTask = UniTask.Delay(TimeSpan.FromSeconds(timeoutSeconds), DelayType.UnscaledDeltaTime, PlayerLoopTiming.Update, delayCts.Token);
                int winnerIndex = await UniTask.WhenAny(task, delayTask);
                return winnerIndex == TASK_WINNER_INDEX;
            }
            finally {
                delayCts.Cancel();
                delayCts.Dispose();
            }
        }

        private void _CloseOnTimeout() {
            HLogger.Warning($"[TransitionController] '{name}': transitions did not finish within {timeoutSeconds} seconds. All transitions were closed and the controller was marked completed. Find the transition that never finishes, or raise timeoutSeconds.", gameObject);
            Close();
        }

        private void _CancelRun() {
            CancellationTokenSource cts = runCts;
            runCts = null;
            if (cts == null) return;

            cts.Cancel();
            cts.Dispose();
        }

        // 실행 번호가 같을 때만 완료 처리한다. 취소된 옛 실행의 finally 가 새 실행의 상태를 덮지 않게 한다.
        private void _EndRun(int id) {
            if (id != runId) return;

            runCts?.Dispose();
            runCts = null;
            IsCompleted = true;
        }
        #endregion

        #region Private - Transitions
        private UniTask _PlayAllAsync(CancellationToken ct) {
            List<UniTask> tasks = new();
            foreach (BaseTransition transition in transitions) {
                if (transition != null) tasks.Add(transition.PlayTreeAsync(ct));
            }
            return UniTask.WhenAll(tasks);
        }

        private UniTask _RewindAllAsync(CancellationToken ct) {
            List<UniTask> tasks = new();
            foreach (BaseTransition transition in transitions) {
                if (transition != null) tasks.Add(transition.RewindTreeAsync(ct));
            }
            return UniTask.WhenAll(tasks);
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.23 최초 설계
 *
 * # 변경
 * - BaseTransition 리스트 실행 컴포넌트를 추가했다. Play / Rewind / Close, IsCompleted, timeoutSeconds, playOnEnable.
 *
 * # 이유
 * - 씬 쪽 코드는 연출 구성을 몰라도 컨트롤러 하나만 부르고 완료를 기다린다. 열거형 없이 리스트만 실행한다.
 * - 끝나지 않는 연출 하나가 씬 전환 전체를 붙잡지 않게 시간 제한을 둔다.
 *
 * # 주의
 * - 트랜지션은 internal PlayTreeAsync / RewindTreeAsync 로 컨트롤러 토큰을 받는다. 같은 어셈블리라 가능하다.
 * - 시간 제한은 UniTask.TimeoutWithoutException 을 쓰지 않았다. 그 함수는 작업 취소도 true(시간 초과)로 돌려줘 경고가 잘못 남을 수 있다.
 * - 시간 제한 판정은 실행 토큰이 살아 있을 때만 한다. 비활성화 · 새 실행 · Close 로 취소된 실행은 경고를 남기지 않는다.
 * - 리스트의 빈 항목은 건너뛴다. 별도 검증은 없다.
 *
 * =============================================================================
 */
#endif
