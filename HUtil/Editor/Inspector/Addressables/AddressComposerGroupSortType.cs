#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Address Composer 그룹 목록의 정렬 기준입니다.
 *
 * 특징 / 지원기능 ::
 * + Order = Addressables 그룹 창 순서. 나머지는 이름 순을 두 번째 기준으로 씁니다.
 * =========================================================
 */
#endif

#if HCUP_ADDRESSABLES
namespace HUtil.Editor.Addressables {
    public enum AddressComposerGroupSortType {
        Order = 0,
        Name = 1,
        Checked = 2,
        HasRule = 3,
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.04 AddressComposerGroupSortType.cs 베이스 코드 생성
 *
 * # 목적
 * - 그룹 목록 정렬 (사용자 요청). 체크된 그룹 · 규칙 있는 그룹을 위로 모아 볼 수 있게 한다.
 *
 * =============================================================================
 */
#endif
