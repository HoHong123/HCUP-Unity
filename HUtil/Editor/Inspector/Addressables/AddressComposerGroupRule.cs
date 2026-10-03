#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Address Composer 의 그룹 하나에 대한 이름 규칙과 레이블 규칙입니다. 에디터 전용입니다.
 *
 * 특징 / 지원기능 ::
 * + 주소: 기준 폴더 아래 상대 경로의 끝 N 마디 + 구분 문자 + 확장자 제거.
 * + 그룹 이름: 같은 기준 폴더에서 엔트리 공통 상위 폴더의 끝 N 마디 + 그룹 구분 문자.
 * + 레이블: 대표 레이블 + 그룹 레이블 목록을 관리하고, 엔트리별로 끌 수 있습니다.
 *
 * 주의사항 ::
 * + 깊이 0 은 상대 경로 전체입니다.
 * + 레이블 목록이 정답입니다. Apply 는 엔트리 레이블을 목록과 같게 맞춥니다 (목록에 없으면 제거).
 * =========================================================
 */
#endif

#if HCUP_ADDRESSABLES
using System;
using System.Collections.Generic;
using UnityEngine;

namespace HUtil.Editor.Addressables {
    [Serializable]
    public sealed class AddressComposerGroupRule {
        #region Const
        public const string DEFAULT_BASE_FOLDER = "Assets";
        public const string DEFAULT_ADDRESS_SEPARATOR = "/";
        public const string DEFAULT_GROUP_NAME_SEPARATOR = "_";
        public const int DEFAULT_ADDRESS_DEPTH = 0;
        public const int DEFAULT_GROUP_NAME_DEPTH = 2;
        const int NOT_FOUND = -1;

        public const string BASE_FOLDER_FIELD = nameof(baseFolder);
        public const string ADDRESS_DEPTH_FIELD = nameof(addressDepth);
        public const string ADDRESS_SEPARATOR_FIELD = nameof(addressSeparator);
        public const string STRIP_EXTENSION_FIELD = nameof(stripExtension);
        public const string APPLY_GROUP_NAME_FIELD = nameof(applyGroupName);
        public const string GROUP_NAME_DEPTH_FIELD = nameof(groupNameDepth);
        public const string GROUP_NAME_SEPARATOR_FIELD = nameof(groupNameSeparator);
        public const string REPRESENTATIVE_LABEL_FIELD = nameof(representativeLabel);
        public const string GROUP_LABELS_FIELD = nameof(groupLabels);
        #endregion

        #region Serialized
        [SerializeField]
        string groupGuid;

        [SerializeField]
        string baseFolder = DEFAULT_BASE_FOLDER;
        [Min(0)]
        [SerializeField]
        int addressDepth = DEFAULT_ADDRESS_DEPTH;
        [SerializeField]
        string addressSeparator = DEFAULT_ADDRESS_SEPARATOR;
        [SerializeField]
        bool stripExtension = true;

        [SerializeField]
        bool applyGroupName = false;
        [Min(0)]
        [SerializeField]
        int groupNameDepth = DEFAULT_GROUP_NAME_DEPTH;
        [SerializeField]
        string groupNameSeparator = DEFAULT_GROUP_NAME_SEPARATOR;

        [SerializeField]
        string representativeLabel = string.Empty;
        [SerializeField]
        List<string> groupLabels = new();
        [SerializeField]
        List<AddressComposerLabelException> labelExceptions = new();
        #endregion

        #region Properties
        public string GroupGuid => groupGuid;
        public string BaseFolder => baseFolder;
        public int AddressDepth => addressDepth;
        public string AddressSeparator => addressSeparator;
        public bool StripExtension => stripExtension;
        public bool ApplyGroupName => applyGroupName;
        public int GroupNameDepth => groupNameDepth;
        public string GroupNameSeparator => groupNameSeparator;
        public string RepresentativeLabel => representativeLabel;
        public IReadOnlyList<string> GroupLabels => groupLabels;
        #endregion

        #region Constructors
        /// <summary> initialLabels 는 새 규칙의 레이블 목록 시작값. 그룹에 이미 붙은 레이블을 넘겨 첫 Apply 가 레이블을 지우지 않게 한다. </summary>
        public AddressComposerGroupRule(string groupGuid, IEnumerable<string> initialLabels) {
            this.groupGuid = groupGuid;
            groupLabels.AddRange(initialLabels);
        }
        #endregion

        #region Public - Labels
        /// <summary> 대표 레이블 + 그룹 레이블. 빈 값과 중복을 뺀다. Apply 후 엔트리 레이블은 이 목록(엔트리 예외 제외)과 같아진다. </summary>
        public List<string> GetManagedLabels() {
            var managed = new List<string>();
            _AddManaged(managed, representativeLabel);

            for (int k = 0; k < groupLabels.Count; k++) {
                _AddManaged(managed, groupLabels[k]);
            }

            return managed;
        }

        public bool IsLabelDisabled(string entryGuid, string label) => _IndexOfException(entryGuid, label) != NOT_FOUND;

        public void DisableLabel(string entryGuid, string label) {
            if (IsLabelDisabled(entryGuid, label)) return;
            labelExceptions.Add(new AddressComposerLabelException(entryGuid, label));
        }

        public void EnableLabel(string entryGuid, string label) {
            int index = _IndexOfException(entryGuid, label);
            if (index == NOT_FOUND) return;
            labelExceptions.RemoveAt(index);
        }
        #endregion

        #region Private
        static void _AddManaged(List<string> managed, string label) {
            if (string.IsNullOrWhiteSpace(label)) return;

            string trimmed = label.Trim();
            if (managed.Contains(trimmed)) return;

            managed.Add(trimmed);
        }

        int _IndexOfException(string entryGuid, string label) {
            for (int k = 0; k < labelExceptions.Count; k++) {
                if (labelExceptions[k].Matches(entryGuid, label)) return k;
            }

            return NOT_FOUND;
        }
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.04 레이블 목록 1:1 동기화
 *
 * # 변경
 * - 생성자가 시작 레이블을 받는다. 레이블 목록을 엔트리 레이블의 정답으로 본다.
 *
 * # 이유
 * - 사용자 지적: 그룹 레이블 목록에서 지운 레이블이 엔트리에서 빠지지 않았다. 목록과 엔트리 레이블을 1:1 로 맞춘다 (설계 v1.5 D31, D28 대체).
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 AddressComposerGroupRule.cs 베이스 코드 생성
 *
 * # 목적
 * - 그룹별 주소 · 그룹 이름 · 레이블 규칙을 프로젝트 설정 에셋에 저장한다 (설계 v1.4 D25, D28).
 *
 * # 설계 메모
 * - 기준 폴더는 경로 문자열로 저장한다. 폴더 에셋 참조보다 diff 에서 읽기 쉽다.
 * - 그룹 이름 구분 문자를 주소 구분 문자와 따로 둔다. 그룹 이름 setter 가 '/' 를 '-' 로 바꾸기 때문이다.
 * - 필드 이름 상수는 창이 SerializedProperty 로 편집할 때 쓴다 (Undo 지원).
 *
 * =============================================================================
 */
#endif
