#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Address Composer 의 그룹 하나에 대한 이름 규칙과 레이블 규칙입니다. 에디터 전용입니다.
 *
 * 특징 / 지원기능 ::
 * + 주소: 에셋 경로에서 앞쪽 Skip 마디를 버린 나머지 + 구분 문자 + 확장자 제거. File Name Only 면 파일 이름만.
 * + 레이블: 기본은 각 엔트리의 현재 레이블입니다. 사람이 고른 엔트리별 추가 · 제거만 기록합니다.
 * + Prefix Label (representativeLabel): 파일 이름 접두 검사용입니다. 레이블을 붙이지 않습니다.
 * + 제외 엔트리: Preview 토글로 끈 엔트리는 Apply 가 주소 · 레이블을 건드리지 않습니다. 엔트리 GUID 로 저장합니다.
 *
 * 주의사항 ::
 * + Skip 1 = 'Assets/' 만 버림. 파일 이름(마지막 마디)까지 지울 만큼 큰 값은 무시합니다.
 * + 그룹 전체 레이블 목록은 없습니다. 규칙을 바꿔도 엔트리 레이블은 자동으로 바뀌지 않습니다.
 * =========================================================
 */
#endif

#if HCUP_ADDRESSABLES
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace HUtil.Editor.Addressables {
    [Serializable]
    public sealed class AddressComposerGroupRule {
        #region Const
        public const string DEFAULT_ADDRESS_SEPARATOR = "/";
        public const int DEFAULT_SKIP_SEGMENTS = 1;
        const int NOT_FOUND = -1;

        public const string SKIP_SEGMENTS_FIELD = nameof(skipSegments);
        public const string FILE_NAME_ONLY_FIELD = nameof(fileNameOnly);
        public const string ADDRESS_SEPARATOR_FIELD = nameof(addressSeparator);
        public const string STRIP_EXTENSION_FIELD = nameof(stripExtension);
        public const string STRIP_NAME_TAG_FIELD = nameof(stripNameTag);
        public const string REPRESENTATIVE_LABEL_FIELD = nameof(representativeLabel);
        #endregion

        #region Serialized
        [SerializeField]
        string groupGuid;

        [Min(0)]
        [SerializeField]
        int skipSegments = DEFAULT_SKIP_SEGMENTS;
        [SerializeField]
        bool fileNameOnly = false;
        [SerializeField]
        string addressSeparator = DEFAULT_ADDRESS_SEPARATOR;
        [SerializeField]
        bool stripExtension = true;
        // Addressables 빌드는 주소의 '[' ']' 를 거부한다. 파일 이름 앞 태그 ('[View] ') 를 주소에서만 뗀다.
        [SerializeField]
        bool stripNameTag = true;

        [SerializeField]
        string representativeLabel = string.Empty;
        // 이전 판의 엔트리 예외 (그룹 레이블을 끈 것) 를 그대로 "엔트리에서 뺄 레이블" 로 읽는다.
        [FormerlySerializedAs("labelExceptions")]
        [SerializeField]
        List<AddressComposerLabelException> labelRemovals = new();
        [SerializeField]
        List<AddressComposerLabelException> labelAdditions = new();
        [SerializeField]
        List<string> excludedEntryGuids = new();
        #endregion

        #region Properties
        public string GroupGuid => groupGuid;
        public int SkipSegments => skipSegments;
        public bool FileNameOnly => fileNameOnly;
        public string AddressSeparator => addressSeparator;
        public bool StripExtension => stripExtension;
        public bool StripNameTag => stripNameTag;
        public string RepresentativeLabel => representativeLabel;
        #endregion

        #region Constructors
        public AddressComposerGroupRule(string groupGuid) {
            this.groupGuid = groupGuid;
        }
        #endregion

        #region Public - Labels
        public bool IsLabelAdded(string entryGuid, string label) => _IndexOf(labelAdditions, entryGuid, label) != NOT_FOUND;

        public bool IsLabelRemoved(string entryGuid, string label) => _IndexOf(labelRemovals, entryGuid, label) != NOT_FOUND;

        /// <summary> 이 엔트리에 더하기로 고른 레이블. </summary>
        public List<string> GetAddedLabels(string entryGuid) {
            var added = new List<string>();
            for (int k = 0; k < labelAdditions.Count; k++) {
                if (string.Equals(labelAdditions[k].EntryGuid, entryGuid, StringComparison.Ordinal)) added.Add(labelAdditions[k].Label);
            }

            return added;
        }

        /// <summary> 엔트리의 Apply 후 레이블에 넣는다. 같은 레이블의 제거 기록은 지운다. </summary>
        public void AddEntryLabel(string entryGuid, string label) {
            _RemoveRecord(labelRemovals, entryGuid, label);
            if (IsLabelAdded(entryGuid, label)) return;

            labelAdditions.Add(new AddressComposerLabelException(entryGuid, label));
        }

        /// <summary> 엔트리의 Apply 후 레이블에서 뺀다. 같은 레이블의 추가 기록은 지운다. </summary>
        public void RemoveEntryLabel(string entryGuid, string label) {
            _RemoveRecord(labelAdditions, entryGuid, label);
            if (IsLabelRemoved(entryGuid, label)) return;

            labelRemovals.Add(new AddressComposerLabelException(entryGuid, label));
        }
        #endregion

        #region Public - Entries
        /// <summary> Preview 토글로 끈 엔트리면 true. Apply 가 이 엔트리의 주소 · 레이블을 바꾸지 않는다. </summary>
        public bool IsEntryExcluded(string entryGuid) => excludedEntryGuids.Contains(entryGuid);

        public void ExcludeEntry(string entryGuid) {
            if (IsEntryExcluded(entryGuid)) return;
            excludedEntryGuids.Add(entryGuid);
        }

        public void IncludeEntry(string entryGuid) => excludedEntryGuids.Remove(entryGuid);
        #endregion

        #region Private
        static void _RemoveRecord(List<AddressComposerLabelException> list, string entryGuid, string label) {
            int index = _IndexOf(list, entryGuid, label);
            if (index == NOT_FOUND) return;

            list.RemoveAt(index);
        }

        static int _IndexOf(List<AddressComposerLabelException> list, string entryGuid, string label) {
            for (int k = 0; k < list.Count; k++) {
                if (list[k].Matches(entryGuid, label)) return k;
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
 * @Jason - PKH 2026.12.11 파일 이름 앞 태그 제거 옵션
 *
 * # 변경
 * - stripNameTag (기본 켜짐) 를 추가했다. 켜면 파일 이름 앞의 대괄호 태그 ('[View] Popup_X' 의 '[View] ') 를 주소에서 뗀다.
 *
 * # 이유
 * - Addressables 콘텐츠 빌드는 주소에 '[' ']' 가 있으면 바로 실패한다 ("cannot contain '[ ]'"). 에디터 AssetDatabase 모드 로드는 되므로 Play 로는 드러나지 않는다.
 *
 * # 주의
 * - 기존 설정 에셋에는 이 칸이 없다. 처음 읽을 때의 값은 인스펙터에서 확인한다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.07 레이블 기본값을 현재 레이블로, 그룹 레이블 목록 제거
 *
 * # 변경
 * - groupLabels (그룹 전체 레이블 목록), GetManagedLabels, IsLabelDisabled, EnableLabel, DisableLabel, 시작 레이블 생성자 인자를 지웠다.
 * - 엔트리 예외 labelExceptions 를 labelRemovals 로 바꿨다 (FormerlySerializedAs 로 기존 값 유지). AddEntryLabel · RemoveEntryLabel 은 추가 · 제거 기록을 서로 지우며 남긴다.
 * - Prefix Label 은 접두 검사에만 쓴다. 레이블로 붙지 않는다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-07): Preview 를 열면 각 파일의 레이블이 현재 레이블 그대로여야 실수로 Apply 해도 원치 않는 레이블 수정이 없다. Rule (Group Labels) 변경이 모든 행에 자동으로 퍼지면 원치 않는 변경을 하나씩 지워야 한다. 새 그룹은 비어 있어야 한다. 여러 파일의 일괄 편집은 선택 행에서 연 Labels 드롭다운으로 하고 Group Labels 는 없앤다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.07 Preview 레이블 드롭다운용 엔트리 추가 레이블
 *
 * # 변경
 * - 엔트리 추가 레이블 목록 labelAdditions 와 IsLabelAdded · GetAddedLabels · AddEntryLabel · RemoveEntryLabel 을 추가했다.
 * - AddEntryLabel · RemoveEntryLabel 은 그룹 레이블이면 엔트리 예외를, 아니면 추가 레이블을 고친다. _IndexOfException 을 목록을 받는 _IndexOf 로 바꿨다.
 *
 * # 이유
 * - 사용자 요청 (2026-12-07): Preview 고정 머리줄과 전체 선택 토글, 탐색기식 행 선택 (Shift · Ctrl · 방향키 · Ctrl+A · Esc), Space 로 선택 행 Apply 토글 통일, Labels 칸을 드롭다운으로, Current Labels 열 추가. 같은 그룹 안에서 파일마다 다른 레이블을 두기 위해서다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.07 Preview 엔트리별 Apply 토글
 *
 * # 변경
 * - 제외 엔트리 목록 excludedEntryGuids 와 IsEntryExcluded · ExcludeEntry · IncludeEntry 를 추가했다.
 * - 레이블 예외처럼 엔트리 GUID 로 저장해 주소 · 경로가 바뀌어도 같은 엔트리를 가리킨다.
 *
 * # 이유
 * - 사용자 요청 (2026-12-07): 그룹 전체를 한 번에 바꾸므로 같은 그룹 안에서 특정 파일만 바꾸거나 다른 레이블을 둘 수 없다. Preview 맨 앞에 파일마다 토글을 넣어 정할 수 있게 한다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.04 Group Rename 제거
 *
 * # 변경
 * - applyGroupName · groupNameSkipSegments · groupNameSeparator 와 그 상수 · 속성을 지웠다.
 *
 * # 이유
 * - 사용자 결정: Group Rename 제거 (설계 v1.7 D38). 그룹 이름은 로드에 쓰이지 않는 이름표인데, 바꾸면 그룹 · 스키마 파일 이동과 번들 이름 변경이 따르고, 파일이 흩어진 그룹은 공통 폴더가 너무 위로 올라가 이름이 뜻을 잃는다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.04 기준 폴더 · 깊이를 Skip 으로 교체
 *
 * # 변경
 * - baseFolder · addressDepth · groupNameDepth 를 skipSegments · fileNameOnly · groupNameSkipSegments 로 바꿨다. 기존 에셋의 옛 값은 읽히지 않고 Skip 1 로 시작한다.
 *
 * # 이유
 * - 사용자 지적: 뒤에서 세는 깊이는 한 그룹 안에서 깊이가 다른 파일의 주소 시작점을 제각각으로 만든다. 앞에서 버릴 마디 수 하나로 통일한다 (설계 v1.6 D35).
 *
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
