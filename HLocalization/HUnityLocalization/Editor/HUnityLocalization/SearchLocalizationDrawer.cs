#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * [SearchLocalization] 의 드로어입니다. Odin 유무와 관계없이 이 드로어 하나가 그립니다.
 *
 * 렌더 구성 ::
 * + 1줄: 키 문자열 필드 + 검색 버튼.
 * + 2줄: 읽기 전용 영어 미리보기.
 *
 * 주의사항 ::
 * + Odin 이 설치된 프로젝트에서는 Odin 이 PropertyAttribute 의 Unity 드로어로 이 클래스를 호출합니다. Odin 전용 코드는 없습니다.
 * + string 이 아닌 필드에 붙으면 오류 문구를 그립니다.
 * =========================================================
 */
#endif

#if HCUP_UNITY_LOCALIZATION
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace HUnityLocalization.Editor {
    [CustomPropertyDrawer(typeof(SearchLocalizationAttribute))]
    public sealed class SearchLocalizationDrawer : PropertyDrawer {
        #region Const
        const int LINE_COUNT = 2;
        const string WRONG_TYPE_MESSAGE = "[SearchLocalization] needs a string field.";
        #endregion

        #region Fields
        // 팝업 콜백은 GUI 주기 밖이라 바로 쓴 값이 덮일 수 있다. 다음 OnGUI 에서 한 번 더 쓴다 (HDropdownField 와 같은 방식).
        static readonly Dictionary<string, string> pendingPicks = new();
        #endregion

        #region PropertyDrawer
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) {
            if (property.propertyType != SerializedPropertyType.String) return EditorGUIUtility.singleLineHeight;

            return EditorGUIUtility.singleLineHeight * LINE_COUNT + EditorGUIUtility.standardVerticalSpacing;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label) {
            if (property.propertyType != SerializedPropertyType.String) {
                EditorGUI.LabelField(position, label.text, WRONG_TYPE_MESSAGE);
                return;
            }

            _ApplyPending(property);
            var attribute = (SearchLocalizationAttribute)this.attribute;
            float lineHeight = EditorGUIUtility.singleLineHeight;

            Rect fieldRect = new Rect(position.x, position.y, position.width - SearchLocalizationGUI.SEARCH_BUTTON_WIDTH, lineHeight);
            Rect buttonRect = new Rect(fieldRect.xMax, position.y, SearchLocalizationGUI.SEARCH_BUTTON_WIDTH, lineHeight);
            Rect previewRect = new Rect(position.x, position.y + lineHeight + EditorGUIUtility.standardVerticalSpacing, position.width, lineHeight);

            EditorGUI.PropertyField(fieldRect, property, label);
            _DrawSearchButton(buttonRect, property, attribute.CollectionName);
            SearchLocalizationGUI.DrawPreview(previewRect, property.stringValue, attribute.CollectionName);
        }
        #endregion

        #region Private
        private static void _DrawSearchButton(Rect rect, SerializedProperty property, string collectionName) {
            SerializedObject serializedObject = property.serializedObject;
            string propertyPath = property.propertyPath;
            string pendingKey = _BuildPendingKey(property);

            SearchLocalizationGUI.DrawSearchButton(rect, property.stringValue, collectionName, key => {
                _WriteNow(serializedObject, propertyPath, key);
                if (pendingKey != null) pendingPicks[pendingKey] = key;
                InternalEditorUtility.RepaintAllViews();
            });
        }

        private static void _ApplyPending(SerializedProperty property) {
            string pendingKey = _BuildPendingKey(property);
            if (pendingKey == null || !pendingPicks.TryGetValue(pendingKey, out string key)) return;

            pendingPicks.Remove(pendingKey);
            property.stringValue = key;
        }

        private static void _WriteNow(SerializedObject serializedObject, string propertyPath, string key) {
            if (serializedObject == null || serializedObject.targetObject == null) return;

            serializedObject.Update();
            SerializedProperty property = serializedObject.FindProperty(propertyPath);
            if (property == null) return;

            property.stringValue = key;
            serializedObject.ApplyModifiedProperties();
        }

        // 대상이 없으면 null. 보류 쓰기를 건너뛴다.
        private static string _BuildPendingKey(SerializedProperty property) {
            Object target = property.serializedObject.targetObject;
            if (target == null) return null;

            return $"{target.GetEntityId()}:{property.propertyPath}";
        }
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.03 Odin 종속 제거
 *
 * # 변경
 * - 컴파일 조건을 HCUP_UNITY_LOCALIZATION 하나로 되돌렸다. Odin 드로어 · Odin 어셈블리를 삭제했다.
 *
 * # 이유
 * - Odin 종속이 없어야 한다 (사용자 지시). 이중 그리기 관측으로 Odin 이 이 Unity 드로어를 직접 호출함을 확인했으므로 드로어 하나로 두 환경을 덮는다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 Odin 환경에서 제외
 *
 * # 변경
 * - 컴파일 조건을 HCUP_UNITY_LOCALIZATION && !ODIN_INSPECTOR 로 바꿨다.
 *
 * # 이유
 * - 사용자 확인: 검색 버튼 2개, 미리보기 2줄. Odin 드로어의 CallNextDrawer 가 PropertyAttribute 의 Unity 드로어(이 클래스)를 다음 단계로 불러
 *   필드 + 버튼 + 미리보기를 한 번 더 그렸다. Odin 이 있으면 이 드로어가 없어야 다음 단계가 Odin 기본 문자열 필드가 된다.
 *
 * # 주의
 * - Odin 이 설치되어 있지만 특정 타입에서 Odin 그리기를 끈 경우에는 검색 없이 일반 문자열 필드로 보인다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 SearchLocalizationDrawer.cs 베이스 코드 생성
 *
 * # 목적
 * - Odin 이 없는 프로젝트에서 [SearchLocalization] 을 그린다.
 *
 * # 설계 메모
 * - 팝업 선택 반영은 HDropdownField 의 "바로 쓰기 + 다음 OnGUI 보험" 방식을 따랐다.
 *
 * =============================================================================
 */
#endif
