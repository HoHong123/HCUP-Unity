#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Address Composer 의 미리보기 계획입니다. 계획기가 만들고, 창이 그리고, 반영기가 씁니다.
 *
 * 특징 / 지원기능 ::
 * + 엔트리 행, 그룹 이름 변경, 주소 충돌, 규칙 오류를 담습니다.
 * + Apply 가능 여부: 규칙 오류 0, 차단 행 0, 차단 그룹 이름 0, 바뀌는 것이 하나 이상.
 *
 * 주의사항 ::
 * + 만든 순간의 스냅샷입니다. Apply 직전에 다시 만들어야 합니다.
 * =========================================================
 */
#endif

#if HCUP_ADDRESSABLES
using System;
using System.Collections.Generic;

namespace HUtil.Editor.Addressables {
    public sealed class AddressComposerPlan {
        #region Fields
        readonly List<AddressComposerEntryRow> rows = new();
        readonly List<AddressComposerGroupRename> groupRenames = new();
        readonly List<AddressComposerCollision> collisions = new();
        readonly List<string> ruleErrors = new();
        #endregion

        #region Properties
        public IReadOnlyList<AddressComposerEntryRow> Rows => rows;
        public IReadOnlyList<AddressComposerGroupRename> GroupRenames => groupRenames;
        public IReadOnlyList<AddressComposerCollision> Collisions => collisions;
        public IReadOnlyList<string> RuleErrors => ruleErrors;

        public int AddressChangeCount => _CountRows(row => row.HasAddressChange);
        public int LabelChangeCount => _SumRows(row => row.LabelChangeCount);
        public int GroupNameChangeCount => _CountRenames(rename => rename.IsEnabled && rename.HasChange && !rename.IsBlocking);
        public int BlockingCount => ruleErrors.Count + _CountRows(row => row.IsBlocking) + _CountRenames(rename => rename.IsBlocking);
        public int WarningCount => _CountRows(row => row.HasWarning);
        public bool HasChanges => AddressChangeCount + LabelChangeCount + GroupNameChangeCount > 0;
        public bool CanApply => BlockingCount == 0 && HasChanges;
        #endregion

        #region Public
        /// <summary> 그룹 목록 배지용. 그 그룹의 차단 행 수 + 차단 그룹 이름 변경. </summary>
        public int CountBlocking(string groupGuid) {
            int count = 0;
            for (int k = 0; k < rows.Count; k++) {
                if (rows[k].IsBlocking && string.Equals(rows[k].GroupGuid, groupGuid, StringComparison.Ordinal)) count++;
            }

            for (int k = 0; k < groupRenames.Count; k++) {
                if (groupRenames[k].IsBlocking && string.Equals(groupRenames[k].GroupGuid, groupGuid, StringComparison.Ordinal)) count++;
            }

            return count;
        }
        #endregion

        #region Internal - Build
        internal void AddRow(AddressComposerEntryRow row) => rows.Add(row);
        internal void AddGroupRename(AddressComposerGroupRename rename) => groupRenames.Add(rename);
        internal void AddCollision(AddressComposerCollision collision) => collisions.Add(collision);
        internal void AddRuleError(string error) => ruleErrors.Add(error);
        #endregion

        #region Private
        int _CountRows(Func<AddressComposerEntryRow, bool> predicate) {
            int count = 0;
            for (int k = 0; k < rows.Count; k++) {
                if (predicate(rows[k])) count++;
            }

            return count;
        }

        int _SumRows(Func<AddressComposerEntryRow, int> selector) {
            int sum = 0;
            for (int k = 0; k < rows.Count; k++) {
                sum += selector(rows[k]);
            }

            return sum;
        }

        int _CountRenames(Func<AddressComposerGroupRename, bool> predicate) {
            int count = 0;
            for (int k = 0; k < groupRenames.Count; k++) {
                if (predicate(groupRenames[k])) count++;
            }

            return count;
        }
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.03 AddressComposerPlan.cs 베이스 코드 생성
 *
 * # 목적
 * - 미리보기와 Apply 의 판단 기준을 한 객체에 모은다. Apply 조건은 차단 0 + 변경 1 이상이다 (설계 v1.4 3절).
 *
 * =============================================================================
 */
#endif
