#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * [HSearchLocalization] 의 검색 버튼과 미리보기 줄을 그리는 공용 도우미입니다.
 *
 * 특징 / 지원기능 ::
 * + HSearchLocalizationDrawer 가 씁니다. 검색 팝업 열기와 미리보기 줄을 맡습니다.
 * + 검색은 HInspector 의 HDropdownSearchPopup ('/' 계층, 검색어 필터)을 씁니다. 값은 키 목록의 인덱스입니다.
 *
 * 주의사항 ::
 * + 선택 콜백은 GUI 주기 밖에서 불립니다. 호출자가 값을 직렬화 대상에 반영합니다.
 * =========================================================
 */
#endif

#if HCUP_UNITY_LOCALIZATION
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using HDiagnosis.Logger;
using HInspector.Editor;

namespace HUnityLocalization.Editor {
    public static class HSearchLocalizationGUI {
        #region Const
        public const float SEARCH_BUTTON_WIDTH = 22f;
        const string SEARCH_ICON = "Search Icon";
        const string SEARCH_TOOLTIP = "Search localization keys";
        const string PREVIEW_LABEL = "Preview (en)";
        const int SEARCH_THRESHOLD = 0;
        const int NOT_FOUND_INDEX = -1;
        #endregion

        #region Public - Draw
        public static void DrawSearchButton(Rect rect, string currentKey, string collectionName, Action<string> onPicked) {
            GUIContent content = EditorGUIUtility.IconContent(SEARCH_ICON);
            content.tooltip = SEARCH_TOOLTIP;
            if (!GUI.Button(rect, content, EditorStyles.miniButton)) return;

            if (!LocalizationKeySearchCache.TryGetKeys(collectionName, out IReadOnlyList<string> keys, out string error)) {
                HLogger.Error(error);
                return;
            }

            var options = new List<HDropdownOption>(keys.Count);
            int currentIndex = NOT_FOUND_INDEX;
            for (int k = 0; k < keys.Count; k++) {
                options.Add(new HDropdownOption(k, LocalizationKeySearchCache.ToLabel(keys[k])));
                if (keys[k] == currentKey) currentIndex = k;
            }

            var popup = new HDropdownSearchPopup(options, false, SEARCH_THRESHOLD, currentIndex, rect.width, picked => onPicked(keys[picked]));
            PopupWindow.Show(rect, popup);
        }

        /// <summary> 읽기 전용 미리보기 줄. 문자열은 호출자가 키 또는 Id 로 구해 넘긴다. </summary>
        public static void DrawPreviewText(Rect rect, string previewText) {
            using (new EditorGUI.DisabledScope(true)) {
                EditorGUI.TextField(rect, PREVIEW_LABEL, previewText);
            }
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
 * - SearchLocalizationGUI 를 HSearchLocalizationGUI 로 바꿨다. 속성 · 드로어와 같이 옮겼다.
 *
 * # 이유
 * - HCUP 속성 접두 H 와 "드로어 이름 = 속성 이름" 관례(HSpritePreviewAttribute / HSpritePreviewDrawer)를 맞췄다 (사용자 지시).
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 미리보기를 문자열 입력으로 변경
 *
 * # 변경
 * - DrawPreview(rect, key, collection) 를 DrawPreviewText(rect, previewText) 로 바꿨다. 키 / Id 조회는 드로어가 한다.
 *
 * # 이유
 * - long 필드(패키지 키 Id) 지원으로 미리보기를 구하는 경로가 두 갈래가 됐다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 Odin 드로어 삭제 반영
 *
 * # 변경
 * - 헤더에서 Odin 드로어 언급을 뺐다. 사용처는 SearchLocalizationDrawer 하나다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 SearchLocalizationGUI.cs 베이스 코드 생성
 *
 * # 목적
 * - [SearchLocalization] 을 IMGUI 와 Odin 두 렌더 경로에서 같은 모양으로 그린다. Odin 설치 환경에서는 IMGUI 드로어가 불리지 않는다.
 *
 * # 설계 메모
 * - 검색 팝업은 새로 만들지 않고 HDropdownSearchPopup 을 재사용했다. int 값 자리에 키 목록 인덱스를 넣는다.
 *
 * =============================================================================
 */
#endif
