#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Address Composer 미리보기의 Labels 칸을 누르면 열리는 레이블 선택 창입니다. 에디터 전용입니다.
 *
 * 특징 / 지원기능 ::
 * + 프로젝트 Addressables 레이블을 체크 목록으로 보입니다. 체크할 때마다 호출자에게 알리고 창은 열린 채로 둡니다.
 *
 * 주의사항 ::
 * + 체크 상태는 매번 호출자에게 묻습니다 (isChecked). 창이 상태를 따로 들고 있지 않아 규칙과 어긋나지 않습니다.
 * + 레이블을 새로 만들지 않습니다. 새 레이블은 Addressables Groups 창에서 만듭니다.
 * =========================================================
 */
#endif

#if HCUP_ADDRESSABLES
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HUtil.Editor.Addressables {
    public sealed class AddressComposerLabelPopup : PopupWindowContent {
        #region Const
        const float WINDOW_WIDTH = 240f;
        const float MAX_WINDOW_HEIGHT = 360f;
        const float ROW_HEIGHT = 20f;
        const float WINDOW_PADDING = 8f;
        const string NO_LABELS_TEXT = "No Addressables labels in this project. Create one in the Addressables Groups window.";
        #endregion

        #region Fields
        readonly IReadOnlyList<string> labels;
        readonly Func<string, bool> isChecked;
        readonly Action<string, bool> onToggled;
        readonly Action onClosed;
        Vector2 scroll;
        #endregion

        #region Constructors
        public AddressComposerLabelPopup(
            IReadOnlyList<string> labels,
            Func<string, bool> isChecked,
            Action<string, bool> onToggled,
            Action onClosed) {

            this.labels = labels;
            this.isChecked = isChecked;
            this.onToggled = onToggled;
            this.onClosed = onClosed;
        }
        #endregion

        #region PopupWindowContent
        public override Vector2 GetWindowSize() {
            float height = Mathf.Max(1, labels.Count) * ROW_HEIGHT + WINDOW_PADDING * 2f;
            return new Vector2(WINDOW_WIDTH, Mathf.Min(MAX_WINDOW_HEIGHT, height));
        }

        public override void OnGUI(Rect rect) {
            if (labels.Count < 1) {
                EditorGUILayout.LabelField(NO_LABELS_TEXT, EditorStyles.wordWrappedMiniLabel);
                return;
            }

            scroll = EditorGUILayout.BeginScrollView(scroll);
            for (int k = 0; k < labels.Count; k++) {
                string label = labels[k];
                bool isOn = isChecked(label);
                bool next = EditorGUILayout.ToggleLeft(label, isOn);
                if (next == isOn) continue;

                onToggled(label, next);
                editorWindow.Repaint();
            }
            EditorGUILayout.EndScrollView();
        }

        public override void OnClose() => onClosed();
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.07 최초 설계
 *
 * # 변경
 * - 미리보기 Labels 칸의 드롭다운 패널을 만들었다 (사용자 승인 이름). 체크 목록, 연달아 체크해도 닫히지 않음.
 *
 * # 이유
 * - 사용자 요청 (2026-12-07): 레이블 칸을 Flag 형태로 바꿔 클릭하면 드롭다운이 열리고 레이블을 고르게 한다.
 * - EditorGUI.MaskField 는 고를 때마다 닫히고 항목이 32개로 묶여, 여러 레이블을 연달아 고르는 쓰임에 맞지 않는다.
 * =============================================================================
 */
#endif
