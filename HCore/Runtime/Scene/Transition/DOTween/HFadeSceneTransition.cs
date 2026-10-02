#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 화면을 덮는 Graphic 의 알파를 바꾸는 단색 페이드 트랜지션입니다.
 *
 * 특징 / 지원기능 ::
 * + fromAlpha -> toAlpha 로 duration 동안 재생합니다. Cover 는 0 -> 1, Reveal 은 1 -> 0 으로 씁니다.
 * + timeScale 과 무관하게 재생합니다 (unscaled).
 * + 알파가 0 이면 Graphic 을 꺼서 투명한 덮개가 입력을 막지 않게 합니다.
 *
 * 주의사항 ::
 * + 대상은 화면 전체를 덮는 Graphic(Image) 1개입니다. 색상은 대상에 저작한 RGB 를 그대로 씁니다.
 * + 대상은 씬에 투명(알파 0, 꺼짐) 상태로 저작합니다.
 * =========================================================
 */
#endif

using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using HDiagnosis.Logger;
using HInspector;

namespace HCore.Scene.Transition {
    public sealed class HFadeSceneTransition : BaseHSceneTransition {
        #region Const
        const float TRANSPARENT_ALPHA = 0f;
        const float OPAQUE_ALPHA = 1f;
        #endregion

        #region Fields
        [HTitle("Fade")]
        [SerializeField]
        Graphic target;
        [Range(TRANSPARENT_ALPHA, OPAQUE_ALPHA)]
        [SerializeField]
        float fromAlpha = TRANSPARENT_ALPHA;
        [Range(TRANSPARENT_ALPHA, OPAQUE_ALPHA)]
        [SerializeField]
        float toAlpha = OPAQUE_ALPHA;
        #endregion

        #region Properties
        public override HSceneTransitionKind Kind => HSceneTransitionKind.Fade;
        #endregion

        #region Public - State
        public override void ApplyInitialState() {
            if (!_HasTarget()) return;

            _SetAlpha(fromAlpha);
        }
        #endregion

        #region Public - Play
        public override async UniTask PlayAsync(CancellationToken ct) {
            if (!_HasTarget()) return;

            _SetAlpha(fromAlpha);
            target.enabled = true;
            Tween tween = target.DOFade(toAlpha, Duration).SetEase(Ease.Linear).SetUpdate(true);
            try {
                await UniTask.WaitWhile(() => tween.IsActive(), PlayerLoopTiming.Update, ct);
            }
            finally {
                // 취소(씬 파괴)로 빠져나오면 트윈이 남아 파괴된 대상에 접근하지 않도록 정리한다.
                if (tween.IsActive()) tween.Kill();
            }
            _SetAlpha(toAlpha);
        }
        #endregion

        #region Private - Target
        private bool _HasTarget() {
            if (target != null) return true;

            HLogger.Error($"[HFadeSceneTransition] '{name}' has no target Graphic, so the fade is skipped. Assign the full screen Image.");
            return false;
        }

        private void _SetAlpha(float alpha) {
            Color color = target.color;
            color.a = alpha;
            target.color = color;
            target.enabled = alpha > TRANSPARENT_ALPHA;
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.02 HFadeSceneTransition.cs 베이스 코드 생성
 *
 * # 목적
 * - 씬 전환 1차 구현 트랜지션. 단색 덮개로 Cover(덮기) / Reveal(걷기) 를 같은 클래스로 표현한다.
 *
 * # 설계 메모
 * - DOTween 을 쓰는 트랜지션은 HCUP.HCore 와 분리된 어셈블리에 둔다. HCore 본체는 DOTween 을 모른다.
 * - 트윈 종료는 IsActive 로 기다린다. UniTask 의 DOTween 확장(ToUniTask)은 UNITASK_DOTWEEN_SUPPORT 가 UPM 패키지 설치로만
 *   켜지는데, DOTween 을 Assets/Plugins 로 넣은 프로젝트에서는 꺼져 있다. 그래서 DOTween 자체 API 만 쓴다.
 * - 취소(씬 파괴)되면 finally 에서 트윈을 죽인다. 라우터는 원인을 로그로 남기고 완료로 처리한다.
 * - 투명한 전체 화면 Image 가 켜져 있으면 레이캐스트를 막으므로 알파 0 에서 Graphic 을 끈다.
 *
 * =============================================================================
 */
#endif
