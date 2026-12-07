#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Address Composer 미리보기의 명시 엔트리 한 줄입니다.
 *
 * 특징 / 지원기능 ::
 * + 현재 주소와 새 주소, 관리 레이블 상태, 폴더 엔트리의 파생 하위 수, 문제 플래그, 제외 여부를 담습니다.
 *
 * 주의사항 ::
 * + 새 주소가 null 이면 에셋 경로가 비었습니다(에셋 없음). 충돌 검사에는 현재 주소로 들어갑니다.
 * + 제외 행은 바뀌는 것이 없고 차단 · 경고도 되지 않습니다. 충돌 검사에는 현재 주소로 들어갑니다.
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
        public bool IsExcluded { get; }

        /// <summary> 충돌 검사에 쓰는 최종 주소. 새 주소를 만들 수 없으면 현재 주소. </summary>
        public string FinalAddress => IsExcluded ? CurrentAddress : NewAddress ?? CurrentAddress;
        public bool HasAddressChange => !IsExcluded && NewAddress != null && !string.Equals(CurrentAddress, NewAddress, StringComparison.Ordinal);
        public bool HasLabelChange => LabelChangeCount > 0;
        public bool IsBlocking => !IsExcluded && (Issues & BLOCKING_ISSUES) != AddressComposerIssueType.None;
        public bool HasWarning => !IsExcluded && (Issues & ~BLOCKING_ISSUES) != AddressComposerIssueType.None;
        public int LabelChangeCount => IsExcluded ? 0 : _CountLabelChanges();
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
            AddressComposerIssueType issues,
            bool isExcluded) {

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
            IsExcluded = isExcluded;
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
 * @Jason - PKH 2026.12.07 Preview 엔트리별 Apply 토글
 *
 * # 변경
 * - IsExcluded 를 추가했다. 제외 행은 HasAddressChange · LabelChangeCount 가 0 이고 IsBlocking · HasWarning 이 false 다.
 * - FinalAddress 는 제외 행이면 현재 주소다 (Apply 뒤에도 그 주소가 남기 때문).
 *
 * # 이유
 * - 사용자 요청 (2026-12-07): 그룹 전체를 한 번에 바꾸므로 같은 그룹 안에서 특정 파일만 바꾸거나 다른 레이블을 둘 수 없다. Preview 맨 앞에 파일마다 토글을 넣어 정할 수 있게 한다.
 *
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
