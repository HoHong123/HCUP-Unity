#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 선택 그룹 하나의 그룹 이름 변경 계획입니다.
 *
 * 주의사항 ::
 * + 규칙의 그룹 이름 토글이 꺼져 있으면 미리보기에만 보이고 반영하지 않습니다.
 * + 새 이름을 만들 수 없거나 다른 그룹 이름과 겹치면, 토글이 켜진 경우에만 Apply 를 막습니다.
 * =========================================================
 */
#endif

#if HCUP_ADDRESSABLES
using System;

namespace HUtil.Editor.Addressables {
    public sealed class AddressComposerGroupRename {
        #region Properties
        public string GroupGuid { get; }
        public string CurrentName { get; }
        /// <summary> 만들 수 없으면 null (공통 상위 폴더가 기준 폴더 밖이거나 기준 폴더 자신). </summary>
        public string NewName { get; }
        public bool IsEnabled { get; }
        public bool HasConflict { get; private set; }

        public bool IsComputable => NewName != null;
        public bool HasChange => IsComputable && !string.Equals(CurrentName, NewName, StringComparison.Ordinal);
        public bool IsBlocking => IsEnabled && (!IsComputable || HasConflict);
        #endregion

        #region Constructors
        public AddressComposerGroupRename(string groupGuid, string currentName, string newName, bool isEnabled) {
            GroupGuid = groupGuid;
            CurrentName = currentName;
            NewName = newName;
            IsEnabled = isEnabled;
        }
        #endregion

        #region Internal
        internal void MarkConflict() => HasConflict = true;
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.03 AddressComposerGroupRename.cs 베이스 코드 생성
 *
 * # 목적
 * - 그룹 이름 규칙(설계 v1.2 D20)을 그룹별 토글로 반영한다 (설계 v1.4 D25).
 *
 * =============================================================================
 */
#endif
