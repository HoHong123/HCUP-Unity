#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 미리보기 행 하나의 레이블 하나에 대한 현재 상태와 Apply 후 상태입니다.
 *
 * 주의사항 ::
 * + IsInRule 이 false 면 규칙 목록에도 엔트리 추가 레이블에도 없는 레이블입니다. Apply 때 엔트리에서 빠집니다.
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
        /// <summary> 규칙의 레이블 목록(대표 레이블 포함) 또는 엔트리 추가 레이블에 있는가. 없으면 Apply 때 제거 대상이다. </summary>
        public bool IsInRule { get; }
        public bool HasChange => IsEnabled != IsCurrentlyOn;
        #endregion

        #region Constructors
        public AddressComposerLabelState(string label, bool isEnabled, bool isCurrentlyOn, bool isInRule) {
            Label = label;
            IsEnabled = isEnabled;
            IsCurrentlyOn = isCurrentlyOn;
            IsInRule = isInRule;
        }
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.07 엔트리 추가 레이블 반영
 *
 * # 변경
 * - IsInRule 설명에 엔트리 추가 레이블을 넣었다.
 *
 * # 이유
 * - 사용자 요청 (2026-12-07): Preview 고정 머리줄과 전체 선택 토글, 탐색기식 행 선택 (Shift · Ctrl · 방향키 · Ctrl+A · Esc), Space 로 선택 행 Apply 토글 통일, Labels 칸을 드롭다운으로, Current Labels 열 추가. 같은 그룹 안에서 파일마다 다른 레이블을 두기 위해서다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.04 규칙 밖 레이블 표시
 *
 * # 변경
 * - IsInRule 을 추가했다. 규칙 목록에 없는데 엔트리에 붙은 레이블은 IsEnabled = false 로 제거 대상이 된다.
 *
 * # 이유
 * - 사용자 지적: 그룹 레이블 목록에서 지운 레이블이 엔트리에서 빠지지 않았다. 목록과 엔트리 레이블을 1:1 로 맞춘다 (설계 v1.5 D31, D28 대체).
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 AddressComposerLabelState.cs 베이스 코드 생성
 *
 * # 목적
 * - 레이블 변경 여부를 미리보기와 반영이 같은 값으로 판단한다.
 *
 * =============================================================================
 */
#endif
