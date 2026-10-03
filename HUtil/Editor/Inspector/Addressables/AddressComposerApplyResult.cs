#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Address Composer Apply 결과 집계입니다.
 * =========================================================
 */
#endif

#if HCUP_ADDRESSABLES
namespace HUtil.Editor.Addressables {
    public readonly struct AddressComposerApplyResult {
        #region Properties
        public int AddressCount { get; }
        public int LabelCount { get; }
        public int GroupNameCount { get; }
        public int MissingEntryCount { get; }
        #endregion

        #region Constructors
        public AddressComposerApplyResult(int addressCount, int labelCount, int groupNameCount, int missingEntryCount) {
            AddressCount = addressCount;
            LabelCount = labelCount;
            GroupNameCount = groupNameCount;
            MissingEntryCount = missingEntryCount;
        }
        #endregion

        #region Public
        public override string ToString() =>
            $"addresses={AddressCount}, labels={LabelCount}, groupNames={GroupNameCount}, missingEntries={MissingEntryCount}";
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.03 AddressComposerApplyResult.cs 베이스 코드 생성
 *
 * # 목적
 * - Apply 가 실제로 바꾼 수를 창 로그와 콘솔에 남긴다.
 *
 * =============================================================================
 */
#endif
