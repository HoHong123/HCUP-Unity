#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Address Composer 가 특정 엔트리에 더하거나 빼기로 고른 레이블 하나입니다. 에디터 전용입니다.
 *
 * 특징 / 지원기능 ::
 * + 엔트리 GUID 와 레이블 이름 한 쌍입니다. 주소나 경로가 바뀌어도 GUID 로 같은 엔트리를 가리킵니다.
 *
 * 주의사항 ::
 * + 추가인지 제거인지는 담긴 목록 (규칙의 labelAdditions · labelRemovals) 이 정합니다.
 * =========================================================
 */
#endif

#if HCUP_ADDRESSABLES
using System;
using UnityEngine;

namespace HUtil.Editor.Addressables {
    [Serializable]
    public struct AddressComposerLabelException {
        #region Serialized
        [SerializeField]
        string entryGuid;
        [SerializeField]
        string label;
        #endregion

        #region Properties
        public string EntryGuid => entryGuid;
        public string Label => label;
        #endregion

        #region Constructors
        public AddressComposerLabelException(string entryGuid, string label) {
            this.entryGuid = entryGuid;
            this.label = label;
        }
        #endregion

        #region Public
        public bool Matches(string otherEntryGuid, string otherLabel) =>
            string.Equals(entryGuid, otherEntryGuid, StringComparison.Ordinal) &&
            string.Equals(label, otherLabel, StringComparison.Ordinal);
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.07 추가 · 제거 기록 공용으로
 *
 * # 변경
 * - 헤더 설명을 엔트리별 추가 · 제거 레이블 기록으로 바꿨다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-07): Preview 를 열면 각 파일의 레이블이 현재 레이블 그대로여야 실수로 Apply 해도 원치 않는 레이블 수정이 없다. Rule (Group Labels) 변경이 모든 행에 자동으로 퍼지면 원치 않는 변경을 하나씩 지워야 한다. 새 그룹은 비어 있어야 한다. 여러 파일의 일괄 편집은 선택 행에서 연 Labels 드롭다운으로 하고 Group Labels 는 없앤다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 AddressComposerLabelException.cs 베이스 코드 생성
 *
 * # 목적
 * - 그룹 레이블을 엔트리별로 끄는 예외를 설정 에셋에 저장한다 (사용자 결정: 엔트리 GUID 키).
 *
 * =============================================================================
 */
#endif
