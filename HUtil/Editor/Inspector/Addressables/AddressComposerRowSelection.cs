#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Address Composer 미리보기의 행 선택 상태와 조작 규칙입니다. 그리기와 입력 판별은 창이 하고, 이 클래스는 규칙만 가집니다.
 *
 * 특징 / 지원기능 ::
 * + 클릭: 선택 안 된 행이면 그 행만 선택, 선택된 행이면 그 행만 해제합니다. 클릭한 행이 범위 기준점이 됩니다.
 * + Shift+클릭: 기준점부터 클릭한 행까지 범위 선택. Ctrl(또는 Command)+클릭: 그 행만 추가 · 해제.
 * + 방향키: 선택을 위 · 아래로 옮기고, Shift 와 함께면 기준점부터 범위를 늘립니다. 전체 선택 · 전체 해제.
 *
 * 주의사항 ::
 * + 범위와 방향키는 "지금 보이는 행 순서" 를 따릅니다. 호출자가 보이는 행의 엔트리 GUID 목록을 넘깁니다.
 * + 보이지 않게 된 행은 RemoveHidden 으로 선택에서 뺍니다. 숨은 행이 Space 로 바뀌지 않게 합니다.
 * =========================================================
 */
#endif

#if HCUP_ADDRESSABLES
using System;
using System.Collections.Generic;
using UnityEngine;

namespace HUtil.Editor.Addressables {
    public sealed class AddressComposerRowSelection {
        #region Const
        const int NOT_FOUND = -1;
        #endregion

        #region Fields
        readonly HashSet<string> selected = new(StringComparer.Ordinal);
        // 범위 선택의 시작점. 마지막으로 단독 클릭 · Ctrl 클릭 · 방향키 이동한 행.
        string anchor;
        // 방향키 이동의 현재 위치.
        string cursor;
        #endregion

        #region Properties
        public int Count => selected.Count;
        public string Cursor => cursor;
        #endregion

        #region Public - Query
        public bool IsSelected(string entryGuid) => selected.Contains(entryGuid);

        public bool AreAllSelected(IReadOnlyList<string> visible) {
            if (visible.Count < 1) return false;

            for (int k = 0; k < visible.Count; k++) {
                if (!selected.Contains(visible[k])) return false;
            }

            return true;
        }
        #endregion

        #region Public - Mouse
        /// <summary> 행 클릭. isRange = Shift, isToggle = Ctrl(Command). 둘 다면 기존 선택에 범위를 더한다. </summary>
        public void Click(IReadOnlyList<string> visible, string entryGuid, bool isRange, bool isToggle) {
            if (isRange && _TrySelectRange(visible, entryGuid, isToggle)) {
                cursor = entryGuid;
                return;
            }

            anchor = entryGuid;
            cursor = entryGuid;

            if (isToggle) {
                _Toggle(entryGuid);
                return;
            }

            // 선택된 행을 다시 누르면 그 행만 푼다 (사용자 결정 2026-12-07).
            if (selected.Remove(entryGuid)) return;

            selected.Clear();
            selected.Add(entryGuid);
        }
        #endregion

        #region Public - Keyboard
        /// <summary> step 은 -1 (위) 또는 1 (아래). isRange 면 기준점부터 범위를 늘린다. </summary>
        public void Move(IReadOnlyList<string> visible, int step, bool isRange) {
            if (visible.Count < 1) return;

            int index = cursor == null ? NOT_FOUND : _IndexOf(visible, cursor);
            int next = index == NOT_FOUND
                ? (step > 0 ? 0 : visible.Count - 1)
                : Mathf.Clamp(index + step, 0, visible.Count - 1);
            string target = visible[next];

            if (isRange) {
                if (anchor == null || _IndexOf(visible, anchor) == NOT_FOUND) anchor = cursor ?? target;
                _SelectRange(visible, anchor, target, false);
            }
            else {
                selected.Clear();
                selected.Add(target);
                anchor = target;
            }

            cursor = target;
        }

        public void SelectAll(IReadOnlyList<string> visible) {
            selected.Clear();
            selected.UnionWith(visible);
        }

        public void Clear() {
            selected.Clear();
            anchor = null;
            cursor = null;
        }

        /// <summary> 보이지 않게 된 행 (필터 · Changes only · 계획 갱신) 을 선택과 기준점에서 뺀다. </summary>
        public void RemoveHidden(IReadOnlyList<string> visible) {
            if (selected.Count < 1 && anchor == null && cursor == null) return;

            var visibleSet = new HashSet<string>(visible, StringComparer.Ordinal);
            selected.RemoveWhere(entryGuid => !visibleSet.Contains(entryGuid));
            if (anchor != null && !visibleSet.Contains(anchor)) anchor = null;
            if (cursor != null && !visibleSet.Contains(cursor)) cursor = null;
        }
        #endregion

        #region Private
        bool _TrySelectRange(IReadOnlyList<string> visible, string entryGuid, bool isAdditive) {
            if (anchor == null || _IndexOf(visible, anchor) == NOT_FOUND) return false;

            _SelectRange(visible, anchor, entryGuid, isAdditive);
            return true;
        }

        void _SelectRange(IReadOnlyList<string> visible, string from, string to, bool isAdditive) {
            int start = _IndexOf(visible, from);
            int end = _IndexOf(visible, to);
            if (start == NOT_FOUND || end == NOT_FOUND) return;

            if (!isAdditive) selected.Clear();

            int low = Mathf.Min(start, end);
            int high = Mathf.Max(start, end);
            for (int k = low; k <= high; k++) {
                selected.Add(visible[k]);
            }
        }

        void _Toggle(string entryGuid) {
            if (selected.Remove(entryGuid)) return;
            selected.Add(entryGuid);
        }

        static int _IndexOf(IReadOnlyList<string> visible, string entryGuid) {
            for (int k = 0; k < visible.Count; k++) {
                if (string.Equals(visible[k], entryGuid, StringComparison.Ordinal)) return k;
            }

            return NOT_FOUND;
        }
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
 * - Address Composer 미리보기 행 선택 규칙을 창에서 떼어 이 클래스로 만들었다 (사용자 승인 이름).
 * - 클릭 (선택 행 재클릭은 그 행만 해제), Shift 범위, Ctrl 개별, 방향키 · Shift 방향키, 전체 선택, 해제, 숨은 행 정리.
 *
 * # 이유
 * - 사용자 요청 (2026-12-07): 윈도우 탐색기와 같은 선택 로직. 선택한 행들의 Apply 토글을 Space 로 한 번에 바꾼다.
 * - 선택 규칙을 창 그리기와 떼어 창 없이 검증할 수 있게 한다.
 * =============================================================================
 */
#endif
