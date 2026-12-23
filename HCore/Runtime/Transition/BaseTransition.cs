#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 씬 전환 연출의 공통 베이스입니다. 모든 연출(페이드, 슬라이드 등)이 상속합니다.
 *
 * 구조 ::
 * Play   : 자기 연출 + With 자식 동시 시작 -> 자기 연출 종료 -> After 자식 시작 -> 전부 종료 -> IsCompleted
 * Rewind : After 자식 끝까지 -> 자기 역연출 + With 자식 동시 -> 전부 종료 -> IsCompleted
 * Close  : 진행 중 실행 취소 -> 자신과 모든 자식 CloseSelf -> IsCompleted
 *
 * 특징 ::
 * - 상태는 IsCompleted 하나입니다. 실행 중이 아니면 true 입니다.
 * - 새 Play / Rewind 는 진행 중인 실행을 취소하고 새로 시작합니다.
 * - 게임 오브젝트가 비활성이면 시작하지 않고 즉시 완료 + 경고 로그를 남깁니다.
 *
 * 사용 ::
 * - 파생 클래스가 PlaySelfAsync / RewindSelfAsync 를 구현하고, 필요하면 CloseSelf 로 현재 상태에서 멈춥니다.
 * - 연출 리소스는 파생 클래스가 직렬화 필드로 받습니다.
 *
 * 주의사항 ::
 * - 시간은 unscaled 입니다. 파생 연출도 unscaled 시간을 씁니다 (timeScale 0 에서도 흐름).
 * - 순환 · 중복 참조 검사는 에디터 전용입니다. 빌드에서는 검사하지 않습니다.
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
    /// <summary>
    /// 씬 전환 연출의 베이스. 자기 연출과 자식 트랜지션(With / After)을 함께 돌리고, 전부 끝나면 IsCompleted 가 true 가 된다.
    /// 파생 연출은 unscaled 시간(DelayType.UnscaledDeltaTime, 트윈의 unscaled 업데이트 등)을 쓴다. 로더와 트랜지션은 일시정지하지 않는다.
    /// </summary>
    public abstract class BaseTransition : MonoBehaviour {
        #region Fields
        [SerializeField]
        List<TransitionChild> children = new();

        CancellationTokenSource runCts;
        int runId;
        #endregion

        #region Properties
        /// <summary> 자신과 모든 자식이 끝났으면 true. 실행 중이 아니면 true 다. </summary>
        public bool IsCompleted { get; private set; } = true;
        #endregion

        #region Public - Control
        /// <summary> 정방향 재생. 진행 중인 실행은 취소하고 새로 시작한다. </summary>
        public void Play() => PlayTreeAsync(CancellationToken.None).Forget();

        /// <summary> 역방향 재생. After 자식이 먼저 끝까지 돌고, 그다음 자기 연출과 With 자식이 함께 돈다. </summary>
        public void Rewind() => RewindTreeAsync(CancellationToken.None).Forget();

        /// <summary> 강제 정지. 진행 중인 실행을 취소하고 자신과 모든 자식을 현재 상태에서 멈춘 뒤 완료 처리한다. </summary>
        public void Close() {
            runId++;
            _CancelRun();
            CloseSelf();
            foreach (TransitionChild child in children) {
                if (child.Transition != null) child.Transition.Close();
            }
            IsCompleted = true;
        }
        #endregion

        #region Internal - Tree
        /// <summary> 부모 · 컨트롤러가 기다리는 정방향 진입점. 호출자 토큰이 취소되면 이 실행도 취소된다. 취소는 예외 없이 끝난다. </summary>
        internal UniTask PlayTreeAsync(CancellationToken callerCt) => _RunTreeAsync(callerCt, _PlayTreeBodyAsync);

        /// <summary> 부모 · 컨트롤러가 기다리는 역방향 진입점. 호출자 토큰이 취소되면 이 실행도 취소된다. 취소는 예외 없이 끝난다. </summary>
        internal UniTask RewindTreeAsync(CancellationToken callerCt) => _RunTreeAsync(callerCt, _RewindTreeBodyAsync);
        #endregion

        #region Protected - Hooks
        /// <summary> 자기 연출을 정방향으로 재생한다. unscaled 시간을 쓰고, 취소되면 OperationCanceledException 으로 빠져나간다. </summary>
        protected abstract UniTask PlaySelfAsync(CancellationToken ct);

        /// <summary> 자기 연출을 역방향으로 재생한다. unscaled 시간을 쓰고, 취소되면 OperationCanceledException 으로 빠져나간다. </summary>
        protected abstract UniTask RewindSelfAsync(CancellationToken ct);

        /// <summary> 자기 연출을 현재 상태에서 멈춘다. 기본은 아무것도 하지 않는다. </summary>
        protected virtual void CloseSelf() { }
        #endregion

        #region Private - Run
        private async UniTask _RunTreeAsync(CancellationToken callerCt, Func<CancellationToken, UniTask> runBody) {
            int id = ++runId;
            IsCompleted = false;
            CancellationToken ct = _ReplaceRun(callerCt);
            try {
                if (ct.IsCancellationRequested) return;
                if (!gameObject.activeInHierarchy) {
                    _WarnInactive();
                    return;
                }

                await runBody(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) {
                // 취소는 정상 종료 경로다. 완료 처리는 finally 가 맡는다.
            }
            finally {
                _EndRun(id);
            }
        }

        private CancellationToken _ReplaceRun(CancellationToken callerCt) {
            _CancelRun();
            runCts = CancellationTokenSource.CreateLinkedTokenSource(callerCt, destroyCancellationToken);
            return runCts.Token;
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

        private void _WarnInactive() {
            HLogger.Warning($"[Transition] '{name}': GameObject is inactive, so the transition did not start and was marked completed. Activate the GameObject before calling Play or Rewind.", gameObject);
        }
        #endregion

        #region Private - Play
        private UniTask _PlayTreeBodyAsync(CancellationToken ct) =>
            UniTask.WhenAll(_PlayChildrenAsync(TransitionInnerType.With, ct), _PlaySelfThenAfterAsync(ct));

        private async UniTask _PlaySelfThenAfterAsync(CancellationToken ct) {
            await PlaySelfAsync(ct);
            ct.ThrowIfCancellationRequested();
            await _PlayChildrenAsync(TransitionInnerType.After, ct);
        }

        private UniTask _PlayChildrenAsync(TransitionInnerType innerType, CancellationToken ct) {
            List<UniTask> tasks = new();
            foreach (TransitionChild child in children) {
                if (child.Transition == null || child.InnerType != innerType) continue;
                tasks.Add(child.Transition.PlayTreeAsync(ct));
            }
            return UniTask.WhenAll(tasks);
        }
        #endregion

        #region Private - Rewind
        private async UniTask _RewindTreeBodyAsync(CancellationToken ct) {
            await _RewindChildrenAsync(TransitionInnerType.After, ct);
            // 자식은 취소를 삼키고 정상 종료하므로 자기 역연출 전에 취소를 다시 확인한다.
            ct.ThrowIfCancellationRequested();
            await UniTask.WhenAll(RewindSelfAsync(ct), _RewindChildrenAsync(TransitionInnerType.With, ct));
        }

        private UniTask _RewindChildrenAsync(TransitionInnerType innerType, CancellationToken ct) {
            List<UniTask> tasks = new();
            foreach (TransitionChild child in children) {
                if (child.Transition == null || child.InnerType != innerType) continue;
                tasks.Add(child.Transition.RewindTreeAsync(ct));
            }
            return UniTask.WhenAll(tasks);
        }
        #endregion

#if UNITY_EDITOR
        #region Editor - Validation
        /// <summary> 자식 항목의 빈 칸과 자식 트리의 순환 · 중복 참조를 검사한다. 파생 클래스가 재정의하면 base 를 부른다. </summary>
        protected virtual void OnValidate() {
            _ValidateEmptyChildren();

            HashSet<BaseTransition> path = new() { this };
            HashSet<BaseTransition> visited = new() { this };
            _ValidateChildTree(this, path, visited);
        }

        private void _ValidateEmptyChildren() {
            for (int k = 0; k < children.Count; k++) {
                if (children[k].Transition != null) continue;
                HLogger.Warning($"[Transition] '{name}': child entry {k} has no transition assigned. It is skipped at runtime. Assign a transition or remove the entry.", gameObject);
            }
        }

        // path 는 현재 경로(조상)라 다시 나오면 순환, visited 는 트리 전체라 다시 나오면 중복이다.
        private void _ValidateChildTree(BaseTransition node, HashSet<BaseTransition> path, HashSet<BaseTransition> visited) {
            foreach (TransitionChild child in node.children) {
                BaseTransition transition = child.Transition;
                if (transition == null) continue;

                if (path.Contains(transition)) {
                    HLogger.Error($"[Transition] '{name}': '{transition.name}' appears again under '{node.name}' in its own child tree (cycle). Playback would recurse forever. Remove the entry that points back to an ancestor.", gameObject);
                    continue;
                }

                if (!visited.Add(transition)) {
                    HLogger.Error($"[Transition] '{name}': '{transition.name}' is referenced more than once in the child tree (again under '{node.name}'). The second run cancels the first. Keep one entry per transition.", gameObject);
                    continue;
                }

                path.Add(transition);
                _ValidateChildTree(transition, path, visited);
                path.Remove(transition);
            }
        }
        #endregion
#endif
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.23 최초 설계
 *
 * # 변경
 * - 씬 전환 연출 베이스를 추가했다. Play / Rewind / Close, IsCompleted, 자식 리스트(With / After), 에디터 전용 순환 · 중복 검사.
 * - 파생 훅은 PlaySelfAsync / RewindSelfAsync (abstract) 와 CloseSelf (virtual, 기본 빈 동작).
 * - 부모 · 컨트롤러는 internal PlayTreeAsync / RewindTreeAsync 를 기다린다. 공개 Play / Rewind 는 이 함수를 Forget 으로 돌린다.
 *
 * # 이유
 * - 연출마다 따로 있던 시작 · 대기 · 취소 처리를 베이스 한 곳에 둔다. 파생은 자기 연출만 구현한다.
 * - Play 와 Rewind 는 순서가 달라 본문 함수를 나눴다. 방향 bool 매개변수를 두지 않는다.
 *
 * # 주의
 * - 실행마다 노드가 자기 CancellationTokenSource 를 만든다. 호출자 토큰과 destroyCancellationToken 에 연결돼, 부모 취소 · 파괴 때 함께 취소된다.
 * - 완료 처리는 실행 번호(runId)가 같을 때만 한다. 새 실행 · Close 가 번호를 올려 취소된 옛 실행의 finally 를 무시한다.
 * - 트리 진입점은 OperationCanceledException 을 삼키고 정상 종료한다. 그래서 자식 대기 뒤 자기 연출 전에 토큰을 다시 확인한다.
 * - 자기 연출이 다른 예외를 던지면 그대로 전파되고 finally 가 IsCompleted 를 복구한다. 이때 이미 시작한 With 자식은 계속 돈다.
 * - 순환 참조는 런타임에 막지 않는다. 에디터 검증의 Error 로그를 보고 고친다 (빌드 비용 0).
 * - OnValidate 는 protected virtual 이다. 파생 클래스가 OnValidate 를 쓰려면 override 하고 base 를 부른다.
 *
 * =============================================================================
 */
#endif
