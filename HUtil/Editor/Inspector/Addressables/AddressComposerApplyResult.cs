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
        public int MissingEntryCount { get; }
        #endregion

        #region Constructors
        public AddressComposerApplyResult(int addressCount, int labelCount, int missingEntryCount) {
            AddressCount = addressCount;
            LabelCount = labelCount;
            MissingEntryCount = missingEntryCount;
        }
        #endregion

        #region Public
        public override string ToString() =>
            $"addresses={AddressCount}, labels={LabelCount}, missingEntries={MissingEntryCount}";
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.04 Group Rename 제거
 *
 * # 변경
 * - GroupNameCount 를 지웠다.
 *
 * # 이유
 * - 사용자 결정: Group Rename 제거 (설계 v1.7 D38). 그룹 이름은 로드에 쓰이지 않는 이름표인데, 바꾸면 그룹 · 스키마 파일 이동과 번들 이름 변경이 따르고, 파일이 흩어진 그룹은 공통 폴더가 너무 위로 올라가 이름이 뜻을 잃는다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 AddressComposerApplyResult.cs 베이스 코드 생성
 *
 * # 목적
 * - Apply 가 실제로 바꾼 수를 창 로그와 콘솔에 남긴다.
 *
 * =============================================================================
 */
#endif
