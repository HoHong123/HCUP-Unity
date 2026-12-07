#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Address Composer 의 미리보기 계획입니다. 계획기가 만들고, 창이 그리고, 반영기가 씁니다.
 *
 * 특징 / 지원기능 ::
 * + 엔트리 행, 주소 충돌, 규칙 오류를 담습니다.
 * + Apply 가능 여부: 규칙 오류 0, 차단 행 0, 바뀌는 것이 하나 이상. 제외 행은 바뀌는 것 · 차단에 세지 않습니다.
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
        readonly List<AddressComposerCollision> collisions = new();
        readonly List<string> ruleErrors = new();
        #endregion

        #region Properties
        public IReadOnlyList<AddressComposerEntryRow> Rows => rows;
        public IReadOnlyList<AddressComposerCollision> Collisions => collisions;
        public IReadOnlyList<string> RuleErrors => ruleErrors;

        public int AddressChangeCount => _CountRows(row => row.HasAddressChange);
        public int LabelChangeCount => _SumRows(row => row.LabelChangeCount);
        public int BlockingCount => ruleErrors.Count + _CountRows(row => row.IsBlocking);
        public int WarningCount => _CountRows(row => row.HasWarning);
        public int ExcludedCount => _CountRows(row => row.IsExcluded);
        public bool HasChanges => AddressChangeCount + LabelChangeCount > 0;
        public bool CanApply => BlockingCount == 0 && HasChanges;
        #endregion

        #region Public
        /// <summary> 그룹 목록 배지용. 그 그룹의 차단 행 수. </summary>
        public int CountBlocking(string groupGuid) {
            int count = 0;
            for (int k = 0; k < rows.Count; k++) {
                if (rows[k].IsBlocking && string.Equals(rows[k].GroupGuid, groupGuid, StringComparison.Ordinal)) count++;
            }

            return count;
        }
        #endregion

        #region Internal - Build
        internal void AddRow(AddressComposerEntryRow row) => rows.Add(row);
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
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.07 Preview 엔트리별 Apply 토글
 *
 * # 변경
 * - ExcludedCount (제외 행 수) 를 추가했다. 요약 줄에 쓴다.
 *
 * # 이유
 * - 사용자 요청 (2026-12-07): 그룹 전체를 한 번에 바꾸므로 같은 그룹 안에서 특정 파일만 바꾸거나 다른 레이블을 둘 수 없다. Preview 맨 앞에 파일마다 토글을 넣어 정할 수 있게 한다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.04 Group Rename 제거
 *
 * # 변경
 * - 그룹 이름 변경 목록 · 개수 · 차단을 지웠다.
 *
 * # 이유
 * - 사용자 결정: Group Rename 제거 (설계 v1.7 D38). 그룹 이름은 로드에 쓰이지 않는 이름표인데, 바꾸면 그룹 · 스키마 파일 이동과 번들 이름 변경이 따르고, 파일이 흩어진 그룹은 공통 폴더가 너무 위로 올라가 이름이 뜻을 잃는다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 AddressComposerPlan.cs 베이스 코드 생성
 *
 * # 목적
 * - 미리보기와 Apply 의 판단 기준을 한 객체에 모은다. Apply 조건은 차단 0 + 변경 1 이상이다 (설계 v1.4 3절).
 *
 * =============================================================================
 */
#endif
