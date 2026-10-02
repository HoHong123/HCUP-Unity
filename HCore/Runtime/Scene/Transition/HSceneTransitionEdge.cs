#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 씬 전환 SO 의 간선 1개입니다. 출발 씬과 목적 씬 사이에 어떤 단계의 트랜지션이 있는지 기록합니다.
 *
 * 특징 / 지원기능 ::
 * + stages 는 런타임 관문입니다. 비트가 없는 단계는 요청도 대기도 하지 않습니다.
 * + useLoadingScene 이면 로더 씬을 거쳐 전환합니다.
 * + 에디터에서는 Cover / Reveal 에 쓰이는 트랜지션 종류를 Flag 로 미리 봅니다.
 *
 * 주의사항 ::
 * + 값은 연결 도구가 씬 컨트롤러를 읽어 생성합니다. 손으로 고치지 않습니다 (컨트롤러가 정본).
 * =========================================================
 */
#endif

using System;
using UnityEngine;

namespace HCore.Scene.Transition {
    [Serializable]
    public sealed class HSceneTransitionEdge {
        #region Fields
        [SerializeField]
        SceneKey from;
        [SerializeField]
        SceneKey to;
        [SerializeField]
        bool useLoadingScene;
        [SerializeField]
        HSceneTransitionStageFlags stages;

#if UNITY_EDITOR
        [SerializeField]
        HSceneTransitionKind coverKinds;
        [SerializeField]
        HSceneTransitionKind revealKinds;
#endif
        #endregion

        #region Properties
        public SceneKey From => from;
        public SceneKey To => to;
        public bool UseLoadingScene => useLoadingScene;
        public HSceneTransitionStageFlags Stages => stages;
        #endregion

        #region Public - Query
        public bool Connects(SceneKey from, SceneKey to) => this.from == from && this.to == to;

        public bool HasStage(HSceneTransitionStageType stage) => (stages & _ToFlag(stage)) != HSceneTransitionStageFlags.None;
        #endregion

        #region Private - Convert
        private static HSceneTransitionStageFlags _ToFlag(HSceneTransitionStageType stage) => stage switch {
            HSceneTransitionStageType.CoverBeforeLoad => HSceneTransitionStageFlags.CoverBeforeLoad,
            HSceneTransitionStageType.CoverAfterLoad => HSceneTransitionStageFlags.CoverAfterLoad,
            HSceneTransitionStageType.Reveal => HSceneTransitionStageFlags.Reveal,
            _ => throw new ArgumentOutOfRangeException(nameof(stage), stage,
                "[HSceneTransitionEdge] Unknown stage. Add the new stage to HSceneTransitionStageFlags and this mapping."),
        };
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.02 HSceneTransitionEdge.cs 베이스 코드 생성
 *
 * # 목적
 * - 씬별 연결선을 간선 목록 하나로 저장한다. 씬별 보기는 에디터가 from / to 로 걸러 보여준다.
 *
 * # 설계 메모
 * - 종류 미리보기 필드는 에디터 전용이다. 같은 방식(에디터 전용 직렬화 필드)을 SceneRef 가 이미 쓴다.
 * - 간선의 쓰기 API 는 연결 도구 단계에서 추가한다. 지금은 읽기만 둔다.
 *
 * =============================================================================
 */
#endif
