#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 대상 Transform 의 크기를 원래 값과 지정 값 사이에서 바꾸는 직렬화 단위입니다.
 *
 * 특징 / 지원기능 ::
 * + Scale / Reset 으로 지정 크기와 원래 크기를 오갑니다. 애니메이션을 켜면 DOTween 으로 바뀝니다.
 *
 * 주의사항 ::
 * + 자기가 시작한 크기 트윈만 끕니다. 같은 대상의 이동 · 다른 트윈과 함께 쓸 수 있습니다.
 * + 크기는 x·y 만 저장합니다. z 는 대상의 현재 값을 유지합니다.
 * =========================================================
 */
#endif

using System;
using UnityEngine;
using DG.Tweening;
using HInspector;

namespace HUI.Entity {
    [Serializable]
    public class ScalingUiEntity {
        [HTitle("Target")]
        [SerializeField]
        [HOnValueChanged(nameof(_Init))]
        Transform target;

        [HTitle("Option")]
        [SerializeField]
        bool useAnimation = false;
        [HShowIf(nameof(useAnimation)), SerializeField]
        float animationDuration = 0.2f;

        [HTitle("Scales")]
        [Tooltip("MUST consider the pivot relation with parent.")]
        public bool UseAbsoluteScale = false;
        [SerializeField]
        Vector2 originalScale;
        [HShowIf("UseAbsoluteScale")]
        [SerializeField]
        Vector2 absoluteScale = Vector2.zero;
        [HHideIf("UseAbsoluteScale")]
        [SerializeField]
        float scaleFactor = 1f;

        [NonSerialized]
        Tween scaleTween;


        private void _Init() {
            originalScale = target.localScale;
        }


        public void Reset(bool immediate = false) => _ApplyScale(originalScale, immediate);
        public void Scale(bool immediate = false) => _ApplyScale(UseAbsoluteScale ? absoluteScale : originalScale * scaleFactor, immediate);


        private bool _CanAnimate() {
            if (!useAnimation) return false;
            if (target == null) return false;
            return target.gameObject.activeInHierarchy;
        }

        // 저장 값은 x·y 뿐이다. z 는 대상의 현재 값을 유지한다 (0 이 되면 UI 레이캐스트가 깨진다).
        private void _ApplyScale(Vector2 scale, bool immediate = false) {
            scaleTween?.Kill();

            Vector3 next = new Vector3(scale.x, scale.y, target.localScale.z);
            if (_CanAnimate() && !immediate) {
                scaleTween = target.DOScale(next, animationDuration).SetUpdate(true);
                return;
            }

            target.localScale = next;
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
 * - target.DOKill() 대신 자기가 만든 크기 트윈만 끈다.
 *
 * # 이유
 * - DOKill 은 대상의 모든 트윈을 끈다. 같은 Transform 에 이동 단위와 함께 걸면 나중에 시작한 쪽이 이동 트윈을 시작 프레임에 죽인다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.05 z 크기 0 버그 수정
 *
 * # 변경
 * - _ApplyScale 이 Vector2 를 받고, z 는 대상의 현재 localScale.z 를 유지한다.
 *
 * # 이유
 * - Vector2 저장 값이 Vector3 로 넘어가며 z 가 0 이 됐다. 한 번 누르면 원래 크기로 돌아가도 z 가 0 으로 남는다.
 * - z 크기 0 은 변환 행렬의 역행렬이 없어 UI 레이캐스트 판정을 깨뜨릴 수 있다.
 *
 * =============================================================================
 */
#endif
