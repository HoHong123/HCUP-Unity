#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * CanvasGroup 을 즉시 켜고 끄는 트랜지션입니다. Play 는 보이기, Rewind 는 숨기기입니다.
 *
 * 특징 ::
 * - 시간이 들지 않습니다. 켜고 끄는 시점은 부모 트랜지션의 자식 종류(With / After)로 정합니다.
 * - 보일 때 alpha 1 · interactable · blocksRaycasts 를 켜고, 숨길 때 모두 끕니다.
 *
 * 사용 ::
 * - 다른 연출의 After 자식으로 두면 그 연출이 화면을 덮은 뒤 나타나고, Rewind 때는 그 연출이 걷히기 전에 사라집니다.
 * - 시작 상태(보통 숨김)는 인스펙터의 CanvasGroup 값으로 저작합니다.
 *
 * 주의사항 ::
 * - canvasGroup 이 비어 있으면 에러 로그를 남기고 아무것도 하지 않습니다.
 * =========================================================
 */
#endif

using System.Threading;
using Cysharp.Threading.Tasks;
using HDiagnosis.Logger;
using UnityEngine;

namespace HCore.Transition {
    /// <summary> CanvasGroup 을 즉시 켜고(Play) 끄는(Rewind) 트랜지션. </summary>
    public sealed class CanvasGroupToggleTransition : BaseTransition {
        #region Const
        const float VISIBLE_ALPHA = 1f;
        const float HIDDEN_ALPHA = 0f;
        #endregion

        #region Fields
        [SerializeField]
        CanvasGroup canvasGroup;
        #endregion

        #region Protected - Transition
        protected override UniTask PlaySelfAsync(CancellationToken ct) {
            _Show();
            return UniTask.CompletedTask;
        }

        protected override UniTask RewindSelfAsync(CancellationToken ct) {
            _Hide();
            return UniTask.CompletedTask;
        }
        #endregion

        #region Private - Toggle
        void _Show() {
            if (!_HasCanvasGroup()) return;

            canvasGroup.alpha = VISIBLE_ALPHA;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
        }

        void _Hide() {
            if (!_HasCanvasGroup()) return;

            canvasGroup.alpha = HIDDEN_ALPHA;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        bool _HasCanvasGroup() {
            if (canvasGroup != null) return true;

            HLogger.Error($"[CanvasGroupToggleTransition] '{name}': canvasGroup is not assigned, so nothing was shown or hidden.\nAssign the CanvasGroup to toggle in the inspector.", gameObject);
            return false;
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
 * - CanvasGroup 을 즉시 켜고 끄는 BaseTransition 파생을 추가했다. Play = 보이기, Rewind = 숨기기.
 *
 * # 이유
 * - 화면을 덮는 연출 위에 얹는 UI 를 덮기가 끝난 뒤에 보이고 걷기 전에 숨기려면, 그 UI 를 After 자식으로 켜고 끄는 부품이 필요하다.
 * - 페이드 없이 즉시 바꾼다. 시간이 드는 연출은 별도 트랜지션이 맡는다.
 *
 * # 주의
 * - Close 는 베이스 규칙대로 현재 상태에서 멈춘다. 즉시 바뀌므로 중간 상태가 없다.
 *
 * =============================================================================
 */
#endif
