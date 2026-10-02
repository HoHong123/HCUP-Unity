#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 씬 전환 연출 하나를 표현하는 트랜지션의 베이스 클래스입니다.
 *
 * 특징 / 지원기능 ::
 * + 모든 트랜지션은 공통 값 duration(초) 과 timing(로드 전 / 후) 을 가집니다.
 * + 시작 상태는 Reveal 이 예정된 씬에서만 컨트롤러가 Awake 에 적용합니다. 첫 렌더 전이라 깜빡임이 없습니다.
 * + PlayAsync 는 시작 값부터 연출 1회를 재생하고 끝나면 반환합니다. 여러 트랜지션은 호출 측이 WhenAll 로 묶습니다.
 *
 * 주의사항 ::
 * + 씬 매니저, 전환 컨트롤러, 다른 씬을 모릅니다. 자기 대상과 시간만 다룹니다.
 * + duration 은 컨트롤러가 대기 상한을 보고하는 근거입니다. 실제 재생 시간과 맞춥니다.
 * + 색상 / 웨이브 / 셰이더 같은 부가 연출은 대상 오브젝트에 붙은 별도 스크립트 몫입니다.
 * + 대상은 씬에 "트랜지션이 없을 때의 모습"(덮개 투명 등)으로 저작합니다. 시작 상태는 스스로 적용하지 않습니다.
 *
 * 사용법 ::
 * + H{종류}SceneTransition 으로 파생하고 Kind, ApplyInitialState, PlayAsync 를 구현합니다.
 * =========================================================
 */
#endif

using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using HInspector;

namespace HCore.Scene.Transition {
    public abstract class BaseHSceneTransition : MonoBehaviour {
        #region Const
        const float DEFAULT_DURATION = 0.4f;
        const float MIN_DURATION = 0f;
        #endregion

        #region Fields
        [HTitle("Transition")]
        [Min(MIN_DURATION)]
        [SerializeField]
        float duration = DEFAULT_DURATION;
        [SerializeField]
        HSceneTransitionTimingType timing = HSceneTransitionTimingType.BeforeLoad;
        #endregion

        #region Properties
        public float Duration => duration;
        public HSceneTransitionTimingType Timing => timing;
        public abstract HSceneTransitionKind Kind { get; }
        #endregion

        #region Public - Play
        /// <summary> 연출 1회를 재생합니다. 시작 값부터 재생하며, 재생이 끝나거나 ct 가 취소되면 반환합니다. </summary>
        public abstract UniTask PlayAsync(CancellationToken ct);
        #endregion

        #region Public - State
        /// <summary> 재생 시작 값을 대상에 적용합니다. Reveal 이 예정된 씬에서 컨트롤러가 Awake 에 호출합니다. </summary>
        public abstract void ApplyInitialState();
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.02 시작 상태 적용 주체를 컨트롤러로 이동
 *
 * # 변경
 * - Awake 자동 적용을 없애고 ApplyInitialState 를 public 으로 열었다. 컨트롤러가 Reveal 예정일 때만 호출한다.
 * - PlayAsync 는 시작 값부터 재생한다 (Cover 처럼 미리 적용되지 않은 경우에도 같은 결과).
 *
 * # 이유
 * - Reveal 트랜지션이 스스로 덮인 상태로 시작하면, Reveal 요청이 오지 않는 경우(씬 단독 실행, 간선 없음,
 *   데이터 불일치) 화면이 덮인 채 남는다. 트랜지션은 옵션이라는 원칙과 충돌한다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.02 BaseHSceneTransition.cs 베이스 코드 생성
 *
 * # 목적
 * - 레거시 전역 슬라이드 연출을 씬 단위 트랜지션으로 대체하기 위한 공통 계약.
 * - 한 번의 씬 전환에 여러 트랜지션이 동시에 돌 수 있다 (예: 카메라 이동 + 단색 페이드).
 *   종료 시각은 달라도 되고, 전부 끝났다는 사실을 UniTask 완료로 맞춘다.
 *
 * # 사용 흐름
 * - 씬 전환 컨트롤러가 Cover / Reveal 항목에 트랜지션을 직렬화로 담는다.
 * - 라우터 요청을 받으면 컨트롤러가 해당 트랜지션들의 PlayAsync 를 WhenAll 로 실행하고,
 *   duration 최대값을 대기 상한으로 보고한다.
 *
 * # 설계 메모
 * - 시작 상태는 "재생 시작 값" 이다. Cover 페이드는 투명, Reveal 페이드는 불투명에서 시작한다.
 *   같은 클래스가 Cover / Reveal 어느 쪽에도 쓰일 수 있도록 시작 / 끝 값은 파생 클래스가 직렬화로 가진다.
 * - 역재생(씬을 얹었다가 돌아오는 경우)은 이번 범위에 넣지 않았다. 필요해지면 PlayReverseAsync 를 분리해 추가한다.
 * - Kind 는 미리보기 전용 값이지만 abstract 멤버를 에디터 전용으로 감싸면 모든 파생 클래스가 같은 가드를
 *   반복해야 하므로 런타임 멤버로 둔다.
 *
 * =============================================================================
 */
#endif
