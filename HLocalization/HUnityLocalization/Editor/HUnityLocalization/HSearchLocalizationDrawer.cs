#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * [HSearchLocalization] 의 드로어입니다. Odin 유무와 관계없이 이 드로어 하나가 그립니다.
 *
 * 렌더 구성 ::
 * + 1줄: string 필드는 키 문자열 입력, long 필드는 고른 키 이름(읽기 전용) + 검색 버튼.
 * + 2줄: 읽기 전용 영어 미리보기.
 *
 * 주의사항 ::
 * + Odin 이 설치된 프로젝트에서는 Odin 이 PropertyAttribute 의 Unity 드로어로 이 클래스를 호출합니다. Odin 전용 코드는 없습니다.
 * + string 은 키 문자열을, long 은 패키지 키 Id 를 저장합니다. 그 밖의 타입이면 오류 문구를 그립니다.
 * =========================================================
 */
#endif

#if HCUP_UNITY_LOCALIZATION
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using HDiagnosis.Logger;

namespace HUnityLocalization.Editor {
    [CustomPropertyDrawer(typeof(HSearchLocalizationAttribute))]
    public sealed class HSearchLocalizationDrawer : PropertyDrawer {
        #region Const
        const int LINE_COUNT = 2;
        const string WRONG_TYPE_MESSAGE = "[HSearchLocalization] needs a string or long field.";
        const string LONG_TYPE_NAME = "long";
        const string NO_KEY_LABEL = "(None)";
        #endregion

        #region Fields
        // 팝업 콜백은 GUI 주기 밖이라 바로 쓴 값이 덮일 수 있다. 다음 OnGUI 에서 한 번 더 쓴다 (HDropdownField 와 같은 방식).
        static readonly Dictionary<string, string> pendingPicks = new();
        #endregion

        #region PropertyDrawer
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) {
            if (!_IsSupported(property)) return EditorGUIUtility.singleLineHeight;

            return EditorGUIUtility.singleLineHeight * LINE_COUNT + EditorGUIUtility.standardVerticalSpacing;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label) {
            if (!_IsSupported(property)) {
                EditorGUI.LabelField(position, label.text, WRONG_TYPE_MESSAGE);
                return;
            }

            var attribute = (HSearchLocalizationAttribute)this.attribute;
            _ApplyPending(property, attribute.CollectionName);
            float lineHeight = EditorGUIUtility.singleLineHeight;

            Rect fieldRect = new Rect(position.x, position.y, position.width - HSearchLocalizationGUI.SEARCH_BUTTON_WIDTH, lineHeight);
            Rect buttonRect = new Rect(fieldRect.xMax, position.y, HSearchLocalizationGUI.SEARCH_BUTTON_WIDTH, lineHeight);
            Rect previewRect = new Rect(position.x, position.y + lineHeight + EditorGUIUtility.standardVerticalSpacing, position.width, lineHeight);

            _DrawKeyField(fieldRect, property, label, attribute.CollectionName);
            _DrawSearchButton(buttonRect, property, attribute.CollectionName);
            _DrawPreview(previewRect, property, attribute.CollectionName);
        }
        #endregion

        #region Private - Type
        private static bool _IsSupported(SerializedProperty property) => property.propertyType == SerializedPropertyType.String || _IsLong(property);

        private static bool _IsLong(SerializedProperty property) => property.propertyType == SerializedPropertyType.Integer && property.type == LONG_TYPE_NAME;

        // 현재 값을 키 문자열로 읽는다. long 은 패키지 Id -> 키.
        private static string _ReadKey(SerializedProperty property, string collectionName) {
            return _IsLong(property) ? LocalizationKeySearchCache.GetKey(property.longValue, collectionName) : property.stringValue;
        }

        // 고른 키를 필드 타입에 맞게 쓴다. long 은 키 -> 패키지 Id.
        private static void _WriteKey(SerializedProperty property, string key, string collectionName) {
            if (!_IsLong(property)) {
                property.stringValue = key;
                return;
            }

            long keyId = LocalizationKeySearchCache.GetKeyId(key, collectionName);
            if (keyId == 0) {
                HLogger.Error($"[HSearchLocalizationDrawer] Key '{key}' has no id in collection '{collectionName}'. Run the localization import and pick the key again.");
                return;
            }
            property.longValue = keyId;
        }
        #endregion

        #region Private - Draw
        private static void _DrawKeyField(Rect rect, SerializedProperty property, GUIContent label, string collectionName) {
            if (!_IsLong(property)) {
                EditorGUI.PropertyField(rect, property, label);
                return;
            }

            // long 필드는 숫자 대신 키 이름을 보인다. 값은 검색 버튼으로만 바꾼다.
            string key = _ReadKey(property, collectionName);
            string shown = property.longValue == 0 ? NO_KEY_LABEL : key ?? $"(Missing id {property.longValue})";
            using (new EditorGUI.DisabledScope(true)) {
                EditorGUI.TextField(rect, label, shown);
            }
        }

        private static void _DrawPreview(Rect rect, SerializedProperty property, string collectionName) {
            if (_IsLong(property)) {
                HSearchLocalizationGUI.DrawPreviewText(rect, LocalizationKeyEditorText.GetPreviewText(property.longValue, collectionName));
                return;
            }
            HSearchLocalizationGUI.DrawPreviewText(rect, LocalizationKeyEditorText.GetPreviewText(property.stringValue, collectionName));
        }
        #endregion

        #region Private - Pick
        private static void _DrawSearchButton(Rect rect, SerializedProperty property, string collectionName) {
            SerializedObject serializedObject = property.serializedObject;
            string propertyPath = property.propertyPath;
            string pendingKey = _BuildPendingKey(property);

            HSearchLocalizationGUI.DrawSearchButton(rect, _ReadKey(property, collectionName), collectionName, key => {
                _WriteNow(serializedObject, propertyPath, key, collectionName);
                if (pendingKey != null) pendingPicks[pendingKey] = key;
                InternalEditorUtility.RepaintAllViews();
            });
        }

        private static void _ApplyPending(SerializedProperty property, string collectionName) {
            string pendingKey = _BuildPendingKey(property);
            if (pendingKey == null || !pendingPicks.TryGetValue(pendingKey, out string key)) return;

            pendingPicks.Remove(pendingKey);
            _WriteKey(property, key, collectionName);
        }

        private static void _WriteNow(SerializedObject serializedObject, string propertyPath, string key, string collectionName) {
            if (serializedObject == null || serializedObject.targetObject == null) return;

            serializedObject.Update();
            SerializedProperty property = serializedObject.FindProperty(propertyPath);
            if (property == null) return;

            _WriteKey(property, key, collectionName);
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
 * @Jason - PKH 2026.10.03 HSearchLocalization 으로 이름 변경
 *
 * # 변경
 * - SearchLocalizationDrawer 를 HSearchLocalizationDrawer 로 바꿨다. 대상 속성 · GUI 도우미 · 오류 문구 · 로그 태그를 함께 옮겼다.
 *
 * # 이유
 * - HCUP 속성 접두 H 와 "드로어 이름 = 속성 이름" 관례(HSpritePreviewAttribute / HSpritePreviewDrawer)를 맞췄다 (사용자 지시).
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 long 필드(패키지 키 Id) 지원
 *
 * # 변경
 * - string 과 long 필드를 모두 받는다. long 은 1줄에 고른 키 이름을 읽기 전용으로 보이고, 검색으로 고르면 패키지 키 Id 를 쓴다.
 * - 읽기 · 쓰기를 _ReadKey / _WriteKey 로 모아 필드 타입별 분기를 한 곳에 둔다. 보류 쓰기도 같은 경로를 탄다.
 *
 * # 이유
 * - Unity 는 long 바탕 열거형(LocalizationKeys) 필드를 직렬화하지 않는다 (2026-10-03 에디터 실측: SerializedProperty null, EditorJsonUtility 출력 없음).
 *   인스펙터는 같은 숫자를 long 으로 저장하고 코드는 (LocalizationKeys) 캐스팅으로 열거형을 쓴다 (사용자 결정 A).
 *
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
