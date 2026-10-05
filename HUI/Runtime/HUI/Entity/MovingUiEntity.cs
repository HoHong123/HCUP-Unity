#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 대상 Transform 의 로컬 위치를 원래 값과 지정 값 사이에서 옮기는 직렬화 단위입니다.
 *
 * 특징 / 지원기능 ::
 * + Move / Reset 으로 지정 위치와 원래 위치를 오갑니다. 애니메이션을 켜면 DOTween 으로 옮깁니다.
 *
 * 주의사항 ::
 * + 자기가 시작한 이동 트윈만 끕니다. 같은 대상의 크기 · 다른 트윈과 함께 쓸 수 있습니다.
 * =========================================================
 */
#endif

using System;
using UnityEngine;
using DG.Tweening;
using HInspector;

namespace HUI.Entity {
    [Serializable]
    public class MovingUiEntity {
        [HTitle("Target")]
        [SerializeField]
        [HOnValueChanged(nameof(_Init))]
        Transform target;

        [HTitle("Option")]
        [SerializeField]
        bool useAnimation = false;
        [HShowIf(nameof(useAnimation)), SerializeField]
        float animationDuration = 0.2f;

        [HTitle("Positions")]
        [Tooltip("MUST consider the pivot relation with parent.")]
        public bool UseAbsolutePosition = false;
        [SerializeField]
        Vector3 originPosition;
        [HShowIf("UseAbsolutePosition")]
        [SerializeField]
        Vector3 absolutePosition = Vector3.zero;
        [HHideIf("UseAbsolutePosition")]
        [SerializeField]
        Vector3 moveAmount = Vector3.zero;

        [NonSerialized]
        Tween moveTween;


        private void _Init() {
            originPosition = target.localPosition;
        }


        public void Reset(bool immediate = false) => _ApplyMove(originPosition, immediate);
        public void Move(bool immediate = false) => _ApplyMove(UseAbsolutePosition ? absolutePosition : (originPosition + moveAmount), immediate);


        private bool _CanAnimate() {
            if (!useAnimation) return false;
            if (target == null) return false;
            return target.gameObject.activeInHierarchy;
        }

        private void _ApplyMove(Vector3 pos, bool immediate = false) {
            moveTween?.Kill();

            if (_CanAnimate() && !immediate) {
                moveTween = target.DOLocalMove(pos, animationDuration).SetUpdate(true);
                return;
            }

            target.localPosition = pos;
        }
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.05 자기 트윈만 끄기
 *
 * # 변경
 * - target.DOKill() 대신 자기가 만든 이동 트윈만 끈다.
 *
 * # 이유
 * - DOKill 은 대상의 모든 트윈을 끈다. 같은 Transform 에 크기 단위와 함께 걸면 나중에 시작한 쪽이 이동 트윈을 시작 프레임에 죽인다.
 *
 * =============================================================================
 */
#endif
