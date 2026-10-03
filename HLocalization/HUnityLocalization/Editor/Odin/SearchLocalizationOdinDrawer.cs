#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * [SearchLocalization] 의 Odin 드로어입니다. Odin 이 설치된 프로젝트에서 쓰입니다.
 *
 * 렌더 구성 ::
 * + 1줄: 다음 드로어(문자열 필드) + 검색 버튼.
 * + 2줄: 읽기 전용 영어 미리보기.
 *
 * 주의사항 ::
 * + 팝업 선택은 GUI 주기 밖에서 오므로 보류해 두었다가 다음 그리기에서 ValueEntry 에 씁니다.
 * =========================================================
 */
#endif

#if HCUP_UNITY_LOCALIZATION && ODIN_INSPECTOR
using Sirenix.OdinInspector.Editor;
using Sirenix.Utilities.Editor;
using UnityEditor;
using UnityEngine;

namespace HUnityLocalization.Editor.Odin {
    public sealed class SearchLocalizationOdinDrawer : OdinAttributeDrawer<SearchLocalizationAttribute, string> {
        #region Fields
        string pendingKey;
        bool hasPending;
        #endregion

        #region OdinDrawer
        protected override void DrawPropertyLayout(GUIContent label) {
            _ApplyPending();
            string collectionName = Attribute.CollectionName;

            EditorGUILayout.BeginHorizontal();
            CallNextDrawer(label);
            Rect buttonRect = GUILayoutUtility.GetRect(
                SearchLocalizationGUI.SEARCH_BUTTON_WIDTH,
                EditorGUIUtility.singleLineHeight,
                GUILayout.Width(SearchLocalizationGUI.SEARCH_BUTTON_WIDTH));
            SearchLocalizationGUI.DrawSearchButton(buttonRect, ValueEntry.SmartValue, collectionName, _OnPicked);
            EditorGUILayout.EndHorizontal();

            Rect previewRect = EditorGUILayout.GetControlRect();
            SearchLocalizationGUI.DrawPreview(previewRect, ValueEntry.SmartValue, collectionName);
        }
        #endregion

        #region Private
        private void _OnPicked(string key) {
            pendingKey = key;
            hasPending = true;
            GUIHelper.RequestRepaint();
        }

        private void _ApplyPending() {
            if (!hasPending) return;

            hasPending = false;
            ValueEntry.SmartValue = pendingKey;
        }
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.03 SearchLocalizationOdinDrawer.cs 베이스 코드 생성
 *
 * # 목적
 * - Odin 설치 환경에서는 IMGUI PropertyDrawer 가 불리지 않는다. 같은 모양을 Odin 경로에서 그린다.
 *
 * # 설계 메모
 * - 어셈블리를 HCUP.HUnityLocalization.Odin.Editor 로 분리하고 ODIN_INSPECTOR · HCUP_UNITY_LOCALIZATION 을 제약으로 둔다 (HInspector Odin 어셈블리와 같은 방식).
 *
 * =============================================================================
 */
#endif
