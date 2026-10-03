#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 미리보기 행 하나의 관리 레이블 하나에 대한 현재 상태와 Apply 후 상태입니다.
 * =========================================================
 */
#endif

#if HCUP_ADDRESSABLES
namespace HUtil.Editor.Addressables {
    public readonly struct AddressComposerLabelState {
        #region Properties
        public string Label { get; }
        /// <summary> Apply 후 상태. 규칙의 엔트리 예외가 없으면 켜진다. </summary>
        public bool IsEnabled { get; }
        /// <summary> 지금 엔트리에 붙어 있는가. </summary>
        public bool IsCurrentlyOn { get; }
        public bool HasChange => IsEnabled != IsCurrentlyOn;
        #endregion

        #region Constructors
        public AddressComposerLabelState(string label, bool isEnabled, bool isCurrentlyOn) {
            Label = label;
            IsEnabled = isEnabled;
            IsCurrentlyOn = isCurrentlyOn;
        }
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.03 AddressComposerLabelState.cs 베이스 코드 생성
 *
 * # 목적
 * - 레이블 변경 여부를 미리보기와 반영이 같은 값으로 판단한다.
 *
 * =============================================================================
 */
#endif
