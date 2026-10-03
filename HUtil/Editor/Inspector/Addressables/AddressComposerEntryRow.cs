#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Address Composer 미리보기의 명시 엔트리 한 줄입니다.
 *
 * 특징 / 지원기능 ::
 * + 현재 주소와 새 주소, 관리 레이블 상태, 폴더 엔트리의 파생 하위 수, 문제 플래그를 담습니다.
 *
 * 주의사항 ::
 * + 새 주소가 null 이면 에셋 경로가 비었습니다(에셋 없음). 충돌 검사에는 현재 주소로 들어갑니다.
 * =========================================================
 */
#endif

#if HCUP_ADDRESSABLES
using System;
using System.Collections.Generic;

namespace HUtil.Editor.Addressables {
    public sealed class AddressComposerEntryRow {
        #region Const
        const AddressComposerIssueType BLOCKING_ISSUES =
            AddressComposerIssueType.AddressCollision | AddressComposerIssueType.MissingAsset;
        #endregion

        #region Properties
        public string GroupGuid { get; }
        public string GroupName { get; }
        public string EntryGuid { get; }
        public string AssetPath { get; }
        public bool IsFolder { get; }
        public string CurrentAddress { get; }
        public string NewAddress { get; }
        public int DerivedCount { get; }
        public IReadOnlyList<AddressComposerLabelState> Labels { get; }
        public AddressComposerIssueType Issues { get; private set; }

        /// <summary> 충돌 검사에 쓰는 최종 주소. 새 주소를 만들 수 없으면 현재 주소. </summary>
        public string FinalAddress => NewAddress ?? CurrentAddress;
        public bool HasAddressChange => NewAddress != null && !string.Equals(CurrentAddress, NewAddress, StringComparison.Ordinal);
        public bool HasLabelChange => _CountLabelChanges() > 0;
        public bool IsBlocking => (Issues & BLOCKING_ISSUES) != AddressComposerIssueType.None;
        public bool HasWarning => (Issues & ~BLOCKING_ISSUES) != AddressComposerIssueType.None;
        public int LabelChangeCount => _CountLabelChanges();
        #endregion

        #region Constructors
        public AddressComposerEntryRow(
            string groupGuid,
            string groupName,
            string entryGuid,
            string assetPath,
            bool isFolder,
            string currentAddress,
            string newAddress,
            int derivedCount,
            IReadOnlyList<AddressComposerLabelState> labels,
            AddressComposerIssueType issues) {

            GroupGuid = groupGuid;
            GroupName = groupName;
            EntryGuid = entryGuid;
            AssetPath = assetPath;
            IsFolder = isFolder;
            CurrentAddress = currentAddress;
            NewAddress = newAddress;
            DerivedCount = derivedCount;
            Labels = labels;
            Issues = issues;
        }
        #endregion

        #region Internal
        internal void AddIssue(AddressComposerIssueType issue) => Issues |= issue;
        #endregion

        #region Private
        int _CountLabelChanges() {
            int count = 0;
            for (int k = 0; k < Labels.Count; k++) {
                if (Labels[k].HasChange) count++;
            }

            return count;
        }
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.04 MissingAsset 반영
 *
 * # 변경
 * - 차단 문제를 AddressCollision · MissingAsset 으로 바꿨다.
 *
 * # 이유
 * - 사용자 지적: 뒤에서 세는 깊이는 한 그룹 안에서 깊이가 다른 파일의 주소 시작점을 제각각으로 만든다. 앞에서 버릴 마디 수 하나로 통일한다 (설계 v1.6 D35).
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 AddressComposerEntryRow.cs 베이스 코드 생성
 *
 * # 목적
 * - 미리보기 표와 Apply 가 같은 행 데이터를 읽는다. Apply 는 이 행의 변경만 쓴다.
 *
 * =============================================================================
 */
#endif
