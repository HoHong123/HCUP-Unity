#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 씬 전환 컨트롤러의 Reveal 항목입니다. 어느 씬에서 이 씬으로 왔을 때 어떤 트랜지션으로 걷을지 담습니다.
 *
 * 특징 / 지원기능 ::
 * + 항목 하나는 출발 씬 하나입니다. 한 번의 전환에 쓰는 트랜지션은 여러 개를 동시에 실행합니다.
 *
 * 주의사항 ::
 * + 로더 씬을 거쳐 와도 출발 씬은 논리상 출발 씬입니다. 로더 씬을 출발 씬으로 지정하지 않습니다.
 * =========================================================
 */
#endif

using System;
using System.Collections.Generic;
using UnityEngine;

namespace HCore.Scene.Transition {
    [Serializable]
    public sealed class HSceneRevealEntry {
        #region Fields
        [SerializeField]
        SceneKey from;
        [SerializeField]
        List<BaseHSceneTransition> transitions = new();
        #endregion

        #region Properties
        public SceneKey From => from;
        public IReadOnlyList<BaseHSceneTransition> Transitions => transitions;
        #endregion

        #region Public - Query
        public bool Accepts(SceneKey origin) => from == origin;
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.02 출발 씬을 단일 키로 변경
 *
 * # 변경
 * - from 을 List<SceneKey> 에서 SceneKey 로 바꿨다. 리스트는 transitions 하나로 통일한다.
 *
 * # 이유
 * - 항목을 찾을 때마다 출발 씬 리스트를 다시 훑는 연산이 낭비다. 단일 키는 정수 비교 한 번이다 (사용자 결정).
 *
 * =============================================================================
 * @Jason - PKH 2026.10.02 HSceneRevealEntry.cs 베이스 코드 생성
 *
 * # 목적
 * - 컨트롤러가 Reveal 요청의 출발 씬으로 항목을 찾는다.
 *
 * =============================================================================
 */
#endif
