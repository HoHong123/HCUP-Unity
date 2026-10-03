#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Address Composer 미리보기 행의 문제 종류입니다. 비트 플래그라 한 행이 여러 문제를 가질 수 있습니다.
 *
 * 주의사항 ::
 * + AddressCollision · OutsideBaseFolder 는 Apply 를 막습니다. PrefixMismatch 는 경고만 합니다.
 * =========================================================
 */
#endif

#if HCUP_ADDRESSABLES
using System;

namespace HUtil.Editor.Addressables {
    [Flags]
    public enum AddressComposerIssueType {
        None = 0,
        AddressCollision = 1 << 0,
        OutsideBaseFolder = 1 << 1,
        PrefixMismatch = 1 << 2,
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.03 AddressComposerIssueType.cs 베이스 코드 생성
 *
 * # 목적
 * - 미리보기 행의 문제를 차단(충돌, 기준 폴더 밖)과 경고(접두 불일치)로 구분한다 (설계 v1.4 3절).
 *
 * =============================================================================
 */
#endif
