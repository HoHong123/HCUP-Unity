#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 씬 키를 프로젝트 열거형으로 저장하는 씬 카탈로그입니다.
 *
 * 구조 ::
 * entries (TKey, SceneRef) -> EnumerateEntries 에서 int 로 변환 -> SceneCatalogSO 조회 사전
 *
 * 특징 ::
 * - 인스펙터에 씬 키가 열거형 이름으로 보입니다.
 * - 열거형은 정수로 직렬화되므로 int 카탈로그 에셋의 값을 그대로 읽습니다.
 * - 인스펙터 하단 Sync Scene Refs 버튼이 모든 항목의 씬 이름 · 어드레서블 주소를 다시 맞춥니다.
 *
 * 사용 ::
 * - 프로젝트가 sealed 파생 클래스를 만들고 CreateAssetMenu 를 붙입니다. 예) class GameSceneCatalogSO : EnumSceneCatalogSO<SceneKey> { }
 *
 * 주의사항 ::
 * - 열거형 값은 int 범위여야 합니다. 밖이면 사전을 만들 때 OverflowException 이 납니다.
 * =========================================================
 */
#endif

using System;
using System.Collections.Generic;
using UnityEngine;
using HInspector;
using HDiagnosis.Logger;

namespace HCore.Scene {
    public abstract class EnumSceneCatalogSO<TKey> : SceneCatalogSO where TKey : Enum {
        #region Nested
        [Serializable]
        private struct Entry {
            public TKey Key;
            public SceneRef Scene;
        }
        #endregion

        #region Fields
        [SerializeField]
        List<Entry> entries = new();
        #endregion

        #region Protected - Entries
        protected override IEnumerable<KeyValuePair<int, SceneRef>> EnumerateEntries() {
            foreach (Entry entry in entries) {
                yield return new KeyValuePair<int, SceneRef>(Convert.ToInt32(entry.Key), entry.Scene);
            }
        }
        #endregion

#if UNITY_EDITOR
        #region Editor - Buttons
        // 어드레서블 그룹 주소만 바꾸면 OnValidate 가 돌지 않는다. 버튼으로 모든 항목을 다시 맞춘다.
        [HButton("Sync Scene Refs")]
        private void _EditorSyncSceneRefs() {
            UnityEditor.Undo.RecordObject(this, "Sync Scene Refs");
            int changedCount = SyncSceneRefs();
            if (changedCount > 0) UnityEditor.EditorUtility.SetDirty(this);

            HLogger.Log($"[SceneCatalog] '{name}': scene refs synced. Changed entries: {changedCount}.");
        }
        #endregion
#endif
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.23 강제 동기화 버튼
 *
 * # 변경
 * - [HButton("Sync Scene Refs")] 를 추가했다. SyncSceneRefs 를 부르고, 바뀐 항목이 있으면 에셋을 dirty 로 표시한다 (Undo 가능).
 *
 * # 이유
 * - 어드레서블 그룹에서 주소만 바꾸면 카탈로그 OnValidate 가 돌지 않아 옛 주소가 남는다.
 *
 * # 주의
 * - 버튼은 베이스가 아니라 이 클래스에 둔다. Odin 은 베이스 타입 멤버를 먼저 그려, 베이스에 두면 entries 위에 버튼이 놓인다.
 * - 에셋을 저장하지 않는다. 저장은 사용자가 한다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.23 최초 설계
 *
 * # 변경
 * - SceneCatalogSO 의 항목 저장을 열거형 키 제네릭 클래스로 옮겼다.
 *
 * # 이유
 * - 인스펙터의 씬 키를 정수 대신 이름으로 읽게 한다. 패키지는 열거형을 모르므로 프로젝트가 TKey 를 정한다.
 *
 * # 주의
 * - 열거형 -> int 변환은 Convert.ToInt32 로 항목마다 박싱한다. 사전을 만들 때 한 번만 돌아 비용은 무시한다.
 * - 필드 이름 entries · Key · Scene 은 기존 에셋 YAML 과 같아야 값이 이어진다.
 *
 * =============================================================================
 */
#endif
