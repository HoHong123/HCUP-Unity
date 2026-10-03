#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Address Composer 가 특정 엔트리에서 끄는 그룹 레이블 하나입니다. 에디터 전용입니다.
 *
 * 특징 / 지원기능 ::
 * + 엔트리 GUID 와 레이블 이름 한 쌍입니다. 주소나 경로가 바뀌어도 GUID 로 같은 엔트리를 가리킵니다.
 *
 * 주의사항 ::
 * + 그룹 레이블 목록에 없는 레이블의 예외는 의미가 없습니다. Composer 는 목록 밖 레이블을 건드리지 않습니다.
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
 * @Jason - PKH 2026.10.03 AddressComposerLabelException.cs 베이스 코드 생성
 *
 * # 목적
 * - 그룹 레이블을 엔트리별로 끄는 예외를 설정 에셋에 저장한다 (사용자 결정: 엔트리 GUID 키).
 *
 * =============================================================================
 */
#endif
