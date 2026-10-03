#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Address Composer 미리보기 행의 문제 종류입니다. 비트 플래그라 한 행이 여러 문제를 가질 수 있습니다.
 *
 * 주의사항 ::
 * + AddressCollision · MissingAsset 은 Apply 를 막습니다. PrefixMismatch 는 경고만 합니다.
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
        MissingAsset = 1 << 1,
        PrefixMismatch = 1 << 2,
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.04 OutsideBaseFolder → MissingAsset
 *
 * # 변경
 * - 기준 폴더가 없어져 같은 비트를 '에셋 경로가 비었음' 으로 바꿨다.
 *
 * # 이유
 * - 사용자 지적: 뒤에서 세는 깊이는 한 그룹 안에서 깊이가 다른 파일의 주소 시작점을 제각각으로 만든다. 앞에서 버릴 마디 수 하나로 통일한다 (설계 v1.6 D35).
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 AddressComposerIssueType.cs 베이스 코드 생성
 *
 * # 목적
 * - 미리보기 행의 문제를 차단(충돌, 기준 폴더 밖)과 경고(접두 불일치)로 구분한다 (설계 v1.4 3절).
 *
 * =============================================================================
 */
#endif
