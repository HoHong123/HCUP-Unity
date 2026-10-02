#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 씬 전환 컨트롤러의 Cover 항목입니다. 이 씬에서 어느 씬으로 갈 때 어떤 트랜지션으로 덮을지 담습니다.
 *
 * 특징 / 지원기능 ::
 * + 목적 씬은 여러 개를 지정할 수 있습니다 (같은 연출을 여러 목적지에 공유).
 * + useLoadingScene 이면 그 목적지로는 로더 씬을 거쳐 전환합니다 (정본. 전환 SO 는 사본).
 *
 * 주의사항 ::
 * + 트랜지션마다 timing(로드 전 / 후) 으로 요청 단계가 갈립니다.
 * =========================================================
 */
#endif

using System;
using System.Collections.Generic;
using UnityEngine;

namespace HCore.Scene.Transition {
    [Serializable]
    public sealed class HSceneCoverEntry {
        #region Fields
        [SerializeField]
        List<SceneKey> to = new();
        [SerializeField]
        bool useLoadingScene;
        [SerializeField]
        List<BaseHSceneTransition> transitions = new();
        #endregion

        #region Properties
        public IReadOnlyList<SceneKey> To => to;
        public bool UseLoadingScene => useLoadingScene;
        public IReadOnlyList<BaseHSceneTransition> Transitions => transitions;
        #endregion

        #region Public - Query
        public bool Targets(SceneKey destination) => to.Contains(destination);
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.02 HSceneCoverEntry.cs 베이스 코드 생성
 *
 * # 목적
 * - 컨트롤러가 Cover 요청의 목적 씬으로 항목을 찾는다. 로더 씬 사용 여부도 여기에 둔다 (설계 v1.2 D25).
 *
 * =============================================================================
 */
#endif
