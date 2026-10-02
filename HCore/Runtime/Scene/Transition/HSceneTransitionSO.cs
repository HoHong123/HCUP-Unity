#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 씬 전환 간선 목록을 담는 ScriptableObject 입니다. 씬 컨트롤러 데이터의 사본입니다.
 *
 * 특징 / 지원기능 ::
 * + 라우터가 전환 요청마다 (From, To) 간선을 찾아 단계 관문으로 씁니다.
 * + 로더 씬 하나의 SceneKey 를 가집니다 (로더 씬은 Additive 로 띄우는 약속).
 *
 * 주의사항 ::
 * + 간선은 연결 도구가 생성합니다. 손으로 고치지 않습니다.
 * + 같은 (From, To) 간선이 둘이면 앞의 것을 씁니다. 연결 도구가 중복을 로그로 알립니다.
 * =========================================================
 */
#endif

using System.Collections.Generic;
using UnityEngine;

namespace HCore.Scene.Transition {
    [CreateAssetMenu(menuName = "HCUP/Scene/Scene Transition")]
    public sealed class HSceneTransitionSO : ScriptableObject {
        #region Fields
        [SerializeField]
        SceneKey loadingScene = SceneKey.Loading;
        [SerializeField]
        List<HSceneTransitionEdge> edges = new();
        #endregion

        #region Properties
        public SceneKey LoadingScene => loadingScene;
        #endregion

        #region Public - Query
        public bool TryGetEdge(SceneKey from, SceneKey to, out HSceneTransitionEdge edge) {
            foreach (HSceneTransitionEdge candidate in edges) {
                if (candidate == null || !candidate.Connects(from, to)) continue;

                edge = candidate;
                return true;
            }

            edge = null;
            return false;
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.02 HSceneTransitionSO.cs 베이스 코드 생성
 *
 * # 목적
 * - 라우터가 방송 전에 "이 경로에 트랜지션 데이터가 있는가" 를 판정하는 관문 데이터.
 *
 * # 설계 메모
 * - 간선 수가 씬 연결 수 수준이고 조회는 전환 1회당 1번이라 선형 탐색으로 둔다.
 *
 * =============================================================================
 */
#endif
