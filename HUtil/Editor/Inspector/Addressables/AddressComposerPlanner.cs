#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Address Composer 의 미리보기 계획을 만듭니다. Addressables 설정을 읽기만 합니다. 에디터 전용입니다.
 *
 * 특징 / 지원기능 ::
 * + 선택 그룹의 엔트리마다 새 주소 · 관리 레이블 상태 · 문제를 계산합니다.
 * + 주소 충돌은 프로젝트 전체 명시 엔트리와 폴더 엔트리의 파생 주소로 검사합니다.
 * + 선택 그룹의 그룹 이름 변경과 이름 충돌을 계산합니다.
 *
 * 주의사항 ::
 * + 선택하지 않은 그룹은 현재 주소로 충돌 검사에만 들어갑니다.
 * + 이번 계획 행이 끼지 않은 기존 충돌은 보고하지 않습니다. 다른 그룹의 Apply 를 막지 않기 위해서입니다.
 * + 폴더 엔트리 하위 주소는 Addressables 와 같은 식(폴더 주소 + 폴더 기준 상대 경로)으로 계산합니다.
 * =========================================================
 */
#endif

#if HCUP_ADDRESSABLES
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;

namespace HUtil.Editor.Addressables {
    public static class AddressComposerPlanner {
        #region Inner Types
        readonly struct DerivedAddress {
            public readonly string Address;
            public readonly string AssetPath;

            public DerivedAddress(string address, string assetPath) {
                Address = address;
                AssetPath = assetPath;
            }
        }

        sealed class RowAddresses {
            public readonly AddressComposerEntryRow Row;
            public readonly List<string> Addresses;

            public RowAddresses(AddressComposerEntryRow row, List<string> addresses) {
                Row = row;
                Addresses = addresses;
            }
        }
        #endregion

        #region Const
        const char PATH_SEPARATOR = '/';
        const char WINDOWS_PATH_SEPARATOR = '\\';
        #endregion

        #region Public
        public static AddressComposerPlan Build(AddressableAssetSettings settings, AddressComposerSettingsSO composer, ICollection<string> selectedGroupGuids) {
            var plan = new AddressComposerPlan();
            var owners = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            var planned = new List<RowAddresses>();

            List<AddressableAssetGroup> groups = settings.groups;
            for (int k = 0; k < groups.Count; k++) {
                AddressableAssetGroup group = groups[k];
                if (group == null) continue;

                if (!selectedGroupGuids.Contains(group.Guid) || !_TryGetPlannedRule(group, composer, plan, out AddressComposerGroupRule rule)) {
                    _RegisterGroup(group, owners);
                    continue;
                }

                _PlanGroup(group, rule, plan, owners, planned);
            }

            _MarkCollisions(plan, owners, planned);
            _MarkGroupNameConflicts(plan, groups);
            return plan;
        }

        /// <summary>
        /// 규칙 편집 화면의 예시 한 줄. 그룹의 첫 엔트리(경로 순)를 규칙으로 계산한다.
        /// 엔트리가 없으면 false. 기준 폴더 밖이면 address 는 null 이고 true 를 돌려준다.
        /// </summary>
        public static bool TryBuildSample(AddressableAssetGroup group, AddressComposerGroupRule rule, out string assetPath, out string address) {
            assetPath = string.Empty;
            address = null;

            AddressableAssetEntry first = null;
            foreach (AddressableAssetEntry entry in group.entries) {
                if (first == null || string.CompareOrdinal(entry.AssetPath, first.AssetPath) < 0) first = entry;
            }

            if (first == null) return false;

            assetPath = first.AssetPath;
            address = _BuildAddress(assetPath, rule);
            return true;
        }

        /// <summary> 그룹 엔트리에 지금 붙은 레이블 합집합 (서수 정렬). 새 규칙의 시작 레이블과 "Load current labels" 에 쓴다. </summary>
        public static List<string> CollectCurrentLabels(AddressableAssetGroup group) {
            var labels = new SortedSet<string>(StringComparer.Ordinal);
            foreach (AddressableAssetEntry entry in group.entries) {
                labels.UnionWith(entry.labels);
            }

            return new List<string>(labels);
        }

        /// <summary> 엔트리 공통 상위 폴더로 만든 새 그룹 이름. 만들 수 없으면 null. </summary>
        public static string BuildGroupName(AddressableAssetGroup group, AddressComposerGroupRule rule) {
            var containingFolders = new List<string>();
            foreach (AddressableAssetEntry entry in group.entries) {
                string path = entry.AssetPath;
                containingFolders.Add(AssetDatabase.IsValidFolder(path) ? path : _GetDirectory(path));
            }

            return AddressComposerNaming.BuildGroupName(AddressComposerNaming.FindCommonFolder(containingFolders), rule);
        }
        #endregion

        #region Private - Rule
        /// <summary> 계획에 넣을 수 있는 그룹이면 규칙을 돌려준다. 못 넣으면 이유를 규칙 오류로 남긴다. </summary>
        static bool _TryGetPlannedRule(AddressableAssetGroup group, AddressComposerSettingsSO composer, AddressComposerPlan plan, out AddressComposerGroupRule rule) {
            rule = null;

            if (group.ReadOnly) {
                plan.AddRuleError($"[{group.Name}] is read-only. Its owner package manages its addresses. Deselect it.");
                return false;
            }

            if (!composer.TryGetRule(group.Guid, out rule)) {
                plan.AddRuleError($"[{group.Name}] has no rule. Focus the group and press Add Rule.");
                return false;
            }

            if (!AddressComposerNaming.TryValidateSeparators(rule, out string error)) {
                plan.AddRuleError($"[{group.Name}] {error}");
                return false;
            }

            return true;
        }
        #endregion

        #region Private - Plan
        static void _PlanGroup(
            AddressableAssetGroup group,
            AddressComposerGroupRule rule,
            AddressComposerPlan plan,
            Dictionary<string, List<string>> owners,
            List<RowAddresses> planned) {

            List<string> managedLabels = rule.GetManagedLabels();
            string representativeLabel = rule.RepresentativeLabel == null ? string.Empty : rule.RepresentativeLabel.Trim();

            List<AddressableAssetEntry> entries = new List<AddressableAssetEntry>(group.entries);
            entries.Sort((a, b) => string.CompareOrdinal(a.AssetPath, b.AssetPath));

            for (int k = 0; k < entries.Count; k++) {
                AddressableAssetEntry entry = entries[k];
                string path = entry.AssetPath;
                bool isFolder = AssetDatabase.IsValidFolder(path);

                string newAddress = _BuildAddress(path, rule);

                AddressComposerIssueType issues = _FindRowIssues(path, isFolder, newAddress, representativeLabel);
                List<AddressComposerLabelState> labels = _BuildLabelStates(entry, rule, managedLabels);

                string finalAddress = newAddress ?? entry.address;
                List<DerivedAddress> derived = _CollectDerived(entry, finalAddress);

                var row = new AddressComposerEntryRow(
                    group.Guid, group.Name, entry.guid, path, isFolder,
                    entry.address, newAddress, derived.Count, labels, issues);
                plan.AddRow(row);

                var addresses = new List<string> { finalAddress };
                _Register(owners, finalAddress, path);

                for (int d = 0; d < derived.Count; d++) {
                    addresses.Add(derived[d].Address);
                    _Register(owners, derived[d].Address, derived[d].AssetPath);
                }

                planned.Add(new RowAddresses(row, addresses));
            }

            plan.AddGroupRename(new AddressComposerGroupRename(group.Guid, group.Name, BuildGroupName(group, rule), rule.ApplyGroupName));
        }

        static string _BuildAddress(string assetPath, AddressComposerGroupRule rule) =>
            AssetDatabase.IsValidFolder(assetPath)
                ? AddressComposerNaming.BuildFolderAddress(assetPath, rule)
                : AddressComposerNaming.BuildFileAddress(assetPath, rule);

        static AddressComposerIssueType _FindRowIssues(string path, bool isFolder, string newAddress, string representativeLabel) {
            AddressComposerIssueType issues = AddressComposerIssueType.None;

            if (newAddress == null) issues |= AddressComposerIssueType.MissingAsset;

            bool checksPrefix = !isFolder && representativeLabel.Length > 0;
            if (checksPrefix && !AddressComposerNaming.HasLabelPrefix(path, representativeLabel)) {
                issues |= AddressComposerIssueType.PrefixMismatch;
            }

            return issues;
        }

        /// <summary>
        /// 규칙 레이블은 엔트리 예외가 없으면 켜고, 규칙에 없는데 엔트리에 붙은 레이블은 끈다 (Apply 때 제거).
        /// </summary>
        static List<AddressComposerLabelState> _BuildLabelStates(AddressableAssetEntry entry, AddressComposerGroupRule rule, List<string> managedLabels) {
            HashSet<string> current = entry.labels;
            var states = new List<AddressComposerLabelState>(managedLabels.Count + current.Count);

            for (int k = 0; k < managedLabels.Count; k++) {
                string label = managedLabels[k];
                bool isEnabled = !rule.IsLabelDisabled(entry.guid, label);
                states.Add(new AddressComposerLabelState(label, isEnabled, current.Contains(label), true));
            }

            var outside = new List<string>();
            foreach (string label in current) {
                if (!managedLabels.Contains(label)) outside.Add(label);
            }

            outside.Sort(StringComparer.Ordinal);
            for (int k = 0; k < outside.Count; k++) {
                states.Add(new AddressComposerLabelState(outside[k], false, true, false));
            }

            return states;
        }
        #endregion

        #region Private - Addresses
        static void _RegisterGroup(AddressableAssetGroup group, Dictionary<string, List<string>> owners) {
            foreach (AddressableAssetEntry entry in group.entries) {
                _Register(owners, entry.address, entry.AssetPath);

                List<DerivedAddress> derived = _CollectDerived(entry, entry.address);
                for (int d = 0; d < derived.Count; d++) {
                    _Register(owners, derived[d].Address, derived[d].AssetPath);
                }
            }
        }

        /// <summary>
        /// 폴더 엔트리 하위 파일의 주소. Addressables 의 GatherFolderEntries 와 같은 식이다
        /// (폴더 주소 + 파일 경로에서 폴더 경로를 뗀 나머지).
        /// </summary>
        static List<DerivedAddress> _CollectDerived(AddressableAssetEntry entry, string folderAddress) {
            var derived = new List<DerivedAddress>();
            string folderPath = entry.AssetPath;
            if (!AssetDatabase.IsValidFolder(folderPath)) return derived;

            var subEntries = new List<AddressableAssetEntry>();
            entry.GatherAllAssets(subEntries, false, true, false);

            for (int k = 0; k < subEntries.Count; k++) {
                string subPath = subEntries[k].AssetPath;
                if (string.IsNullOrEmpty(subPath) || !subPath.StartsWith(folderPath, StringComparison.Ordinal)) continue;

                derived.Add(new DerivedAddress(folderAddress + subPath.Substring(folderPath.Length), subPath));
            }

            return derived;
        }

        static void _Register(Dictionary<string, List<string>> owners, string address, string assetPath) {
            if (string.IsNullOrEmpty(address)) return;

            if (!owners.TryGetValue(address, out List<string> paths)) {
                paths = new List<string>();
                owners[address] = paths;
            }

            if (!paths.Contains(assetPath)) paths.Add(assetPath);
        }

        static string _GetDirectory(string assetPath) {
            string directory = Path.GetDirectoryName(assetPath);
            return directory == null ? string.Empty : directory.Replace(WINDOWS_PATH_SEPARATOR, PATH_SEPARATOR);
        }
        #endregion

        #region Private - Conflicts
        static void _MarkCollisions(AddressComposerPlan plan, Dictionary<string, List<string>> owners, List<RowAddresses> planned) {
            var plannedAddresses = new HashSet<string>(StringComparer.Ordinal);
            for (int k = 0; k < planned.Count; k++) {
                plannedAddresses.UnionWith(planned[k].Addresses);
            }

            var colliding = new HashSet<string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, List<string>> pair in owners) {
                if (pair.Value.Count < 2) continue;
                if (!plannedAddresses.Contains(pair.Key)) continue;

                colliding.Add(pair.Key);
                plan.AddCollision(new AddressComposerCollision(pair.Key, pair.Value));
            }

            if (colliding.Count < 1) return;

            for (int k = 0; k < planned.Count; k++) {
                if (!colliding.Overlaps(planned[k].Addresses)) continue;
                planned[k].Row.AddIssue(AddressComposerIssueType.AddressCollision);
            }
        }

        /// <summary>
        /// 새 그룹 이름이 다른 그룹의 현재 이름이나 다른 그룹의 새 이름과 같으면 충돌이다.
        /// 현재 이름과 겹치면 그룹 에셋 파일 이동이 실패하므로 맞바꾸기도 충돌로 본다.
        /// </summary>
        static void _MarkGroupNameConflicts(AddressComposerPlan plan, List<AddressableAssetGroup> groups) {
            IReadOnlyList<AddressComposerGroupRename> renames = plan.GroupRenames;

            for (int k = 0; k < renames.Count; k++) {
                AddressComposerGroupRename rename = renames[k];
                if (!rename.IsEnabled || !rename.HasChange) continue;

                if (_IsNameUsedByOtherGroup(rename, groups) || _IsNameClaimedByOtherRename(rename, renames)) rename.MarkConflict();
            }
        }

        static bool _IsNameUsedByOtherGroup(AddressComposerGroupRename rename, List<AddressableAssetGroup> groups) {
            for (int k = 0; k < groups.Count; k++) {
                AddressableAssetGroup group = groups[k];
                if (group == null || string.Equals(group.Guid, rename.GroupGuid, StringComparison.Ordinal)) continue;
                if (string.Equals(group.Name, rename.NewName, StringComparison.Ordinal)) return true;
            }

            return false;
        }

        static bool _IsNameClaimedByOtherRename(AddressComposerGroupRename rename, IReadOnlyList<AddressComposerGroupRename> renames) {
            for (int k = 0; k < renames.Count; k++) {
                AddressComposerGroupRename other = renames[k];
                if (ReferenceEquals(other, rename) || !other.IsEnabled || !other.HasChange) continue;
                if (string.Equals(other.NewName, rename.NewName, StringComparison.Ordinal)) return true;
            }

            return false;
        }
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.04 기준 폴더 검사 제거
 *
 * # 변경
 * - 규칙 검사에서 기준 폴더 존재 확인을 지웠다. 주소가 null 이면 MissingAsset 이다.
 *
 * # 이유
 * - 사용자 지적: 뒤에서 세는 깊이는 한 그룹 안에서 깊이가 다른 파일의 주소 시작점을 제각각으로 만든다. 앞에서 버릴 마디 수 하나로 통일한다 (설계 v1.6 D35).
 *
 * =============================================================================
 * @Jason - PKH 2026.10.04 레이블 1:1 동기화
 *
 * # 변경
 * - 규칙 밖 레이블을 제거 대상으로 계산한다. CollectCurrentLabels 를 공개했다.
 *
 * # 이유
 * - 사용자 지적: 그룹 레이블 목록에서 지운 레이블이 엔트리에서 빠지지 않았다. 목록과 엔트리 레이블을 1:1 로 맞춘다 (설계 v1.5 D31, D28 대체).
 *
 * =============================================================================
 * @Jason - PKH 2026.10.04 규칙 예시 · 그룹 이름 공개 함수
 *
 * # 변경
 * - TryBuildSample, BuildGroupName 을 공개했다. 창이 규칙 바로 아래에 예시 한 줄과 새 그룹 이름을 보인다.
 * - _PlanGroup 의 주소 · 그룹 이름 계산을 같은 함수로 모았다 (_BuildAddress, BuildGroupName).
 *
 * # 이유
 * - 깊이 · 구분 문자만으로는 결과를 떠올리기 어렵다는 사용자 피드백. 계산은 계획기에 두고 창은 그리기만 한다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 AddressComposerPlanner.cs 베이스 코드 생성
 *
 * # 목적
 * - 선택 그룹의 주소 · 레이블 · 그룹 이름 변경을 Apply 전에 계산하고, 충돌을 찾는다 (설계 v1.4).
 *
 * # 설계 메모
 * - 파생 주소 계산은 AddressableAssetEntry.GatherFolderEntries 의 address + GetRelativePath 와 같다 (패키지 2.9.1).
 * - 이번 계획 행이 끼지 않은 기존 충돌은 보고하지 않는다. 그룹 하나씩 정리해 나갈 수 있어야 한다.
 * - 파일 이름 중복 검사는 하지 않는다 (설계 v1.4 D27).
 *
 * # 주의
 * - GatherAllAssets 는 폴더 엔트리의 SubAssets 와 IsFolder 를 메모리에서 갱신한다. Addressables 그룹 창도 같은 호출을 한다.
 *
 * =============================================================================
 */
#endif
