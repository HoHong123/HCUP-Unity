#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Addressables 그룹 정보를 읽어 주소 · 레이블 const string 클래스 파일({클래스 이름}.g.cs)을 최신화하는 에디터 도구입니다.
 *
 * 특징 / 지원기능 ::
 * + 메뉴 HCUP/Addressables/Generate AddressKeys 또는 Address Composer 창의 Generate AddressKeys 버튼을 눌렀을 때만 실행합니다 (자동 실행 없음).
 * + 출력 폴더 · 네임스페이스(비우면 최상위 클래스) · 클래스 이름은 AddressComposerSettingsSO 에서 읽습니다.
 * + 그룹 하나 = 내부 static class 하나, 엔트리 주소 하나 = const string 하나, 내부 Label 클래스 = 설정의 모든 레이블입니다.
 * + 이전 생성 파일을 읽어 신규 / 삭제 / 주소 변경 / 이름 변경 / 그룹 이동 / 레이블 추가 · 삭제를 GUID 기준으로 보고합니다.
 * + 결과 내용이 기존 파일과 같으면 파일을 쓰지 않습니다.
 *
 * 주의사항 ::
 * + 입력은 AddressableAssetSettingsDefaultObject.Settings 의 그룹 · 엔트리 · 레이블뿐입니다. 설정은 읽기만 합니다.
 * + 제외: 읽기 전용 그룹, Localization-* 그룹, 서브 에셋 엔트리. 폴더 엔트리는 하위 파일마다 파생 주소로 멤버를 만듭니다.
 * + 변경 보고는 코드 사용처를 검색하지 않습니다 (입력이 그룹 정보뿐). 삭제 · 이름 변경 · 이동된 옛 멤버는 직접 검색해야 합니다.
 * + 멤버 이름은 AddressKeyNaming 규칙입니다. 같은 클래스 안 이름 겹침은 GUID 접미사로 풀고 경고로 보고합니다.
 * + 출력 폴더는 HCUP 패키지 밖이어야 합니다 (EnumGeneratorCore.TryValidateOutput 이 검사).
 * =========================================================
 */
#endif

#if HCUP_ADDRESSABLES
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using HDiagnosis.Logger;
using HUtil.Editor.EnumGenerator;
using HUtil.Editor.Hash;

namespace HUtil.Editor.Addressables {
    public static class AddressKeyGenerator {
        const string MENU_PATH = "HCUP/Addressables/Generate AddressKeys";
        const string FILE_SUFFIX = ".g.cs";
        const char NAMESPACE_SEPARATOR = '.';
        const string LABEL_CLASS_NAME = "Label";
        const string LOCALIZATION_GROUP_PREFIX = "Localization-";
        const string LOG_PREFIX = "[AddressKeyGenerator] ";
        const string HASH_HEX_FORMAT = "x8";
        const string DIALOG_TITLE = "Generate AddressKeys";
        const string UNKNOWN_TYPE_NAME = "Unknown";
        const string MEMBER_CLASH_SUFFIX = "Key";
        const string RESERVED_CLASS_SUFFIX = "Group";
        const int DISCRIMINATOR_MIN_LENGTH = 6;
        const int LABEL_DISCRIMINATOR_LENGTH = 8;

        const string CLASS_PATTERN = @"^\s*public static class (\S+) \{\s*$";
        const string SUMMARY_PATTERN = @"^\s*/// <summary> (.*) \| (.*) \| guid=([0-9a-fA-F]+) </summary>\s*$";
        const string CONST_PATTERN = "^\\s*public const string (\\S+) = \"(.*)\";\\s*$";

        static readonly Regex CLASS_REGEX = new Regex(CLASS_PATTERN);
        static readonly Regex SUMMARY_REGEX = new Regex(SUMMARY_PATTERN);
        static readonly Regex CONST_REGEX = new Regex(CONST_PATTERN);

        // 설정에서 읽은 생성 대상. 출력 파일은 {FolderPath}/{ClassName}.g.cs 이다.
        sealed class GenerationTarget {
            public string FolderPath = string.Empty;
            public string NamespaceName = string.Empty;
            public string ClassName = string.Empty;

            public bool HasNamespace => NamespaceName.Length > 0;
            public string OutputPath => FolderPath + "/" + ClassName + FILE_SUFFIX;
        }

        sealed class KeyRecord {
            public string GroupName = string.Empty;
            public string GroupGuid = string.Empty;
            public string ClassName = string.Empty;
            public string MemberName = string.Empty;
            public string Address = string.Empty;
            public string Guid = string.Empty;
            public string AssetPath = string.Empty;
            public string TypeName = string.Empty;
        }

        sealed class ChangeReport {
            public readonly List<string> Lines = new List<string>();
            public int Added;
            public int Removed;
            public int AddressChanged;
            public int Renamed;
            public int Moved;
            public int LabelAdded;
            public int LabelRemoved;

            public bool HasChanges => Added + Removed + AddressChanged + Renamed + Moved + LabelAdded + LabelRemoved > 0;

            public string Summary =>
                $"New {Added}, Deleted {Removed}, Address changed {AddressChanged}, Renamed {Renamed}, Moved {Moved}, Label added {LabelAdded}, Label deleted {LabelRemoved}";
        }

        [MenuItem(MENU_PATH)]
        static void GenerateFromMenu() {
            AddressComposerSettingsSO settings = AddressComposerSettingsSO.Find();
            if (settings == null) {
                string message = "Address Composer settings asset was not found. Open HCUP/Addressables/Address Composer, create the settings asset, set the AddressKeys fields, then run this menu again.";
                HLogger.Error(LOG_PREFIX + message);
                if (!Application.isBatchMode) EditorUtility.DisplayDialog(DIALOG_TITLE, message, "OK");
                return;
            }

            bool succeeded = TryGenerate(settings, out string summary);
            if (!Application.isBatchMode) EditorUtility.DisplayDialog(DIALOG_TITLE, summary + (succeeded ? "\nSee the Console for the full list." : string.Empty), "OK");
        }

        /// <summary> 설정의 출력 폴더 · 네임스페이스 · 클래스 이름으로 생성한다. 실패하면 false 와 원인 · 조치를 summary 에 담는다. </summary>
        public static bool TryGenerate(AddressComposerSettingsSO settings, out string summary) {
            if (settings == null) {
                summary = "Settings are missing. Pass the Address Composer settings asset.";
                HLogger.Error(LOG_PREFIX + summary);
                return false;
            }

            GenerationTarget target = new GenerationTarget {
                FolderPath = settings.AddressKeyOutputFolderPath,
                NamespaceName = settings.AddressKeyNamespace.Trim(),
                ClassName = settings.AddressKeyClassName.Trim()
            };

            List<string> errors = new List<string>();
            _ValidateTarget(target, errors);
            AddressableAssetSettings addressableSettings = AddressableAssetSettingsDefaultObject.Settings;
            if (addressableSettings == null) {
                errors.Add("Addressables settings were not found. Create them from Window > Asset Management > Addressables > Groups, then run again.");
            }

            if (errors.Count > 0) {
                summary = string.Join("\n", errors);
                foreach (string error in errors) HLogger.Error(LOG_PREFIX + error);
                return false;
            }

            List<string> notes = new List<string>();
            List<KeyRecord> records = _CollectRecords(addressableSettings, notes);
            _AssignClassNames(records, target, notes);
            _AssignMemberNames(records, notes);
            List<KeyRecord> labels = _CollectLabels(addressableSettings, notes);

            string source = _BuildSource(records, labels, target);
            bool hadPreviousFile = File.Exists(target.OutputPath);
            ChangeReport report = _BuildReport(_ReadPreviousFile(target, out List<KeyRecord> previousLabels), previousLabels, records, labels);

            try {
                bool written = _WriteIfChanged(source, target);
                summary = _ReportResult(report, notes, target, hadPreviousFile, written);
                return true;
            } catch (IOException exception) {
                summary = $"Could not write '{target.OutputPath}': {exception.Message}. Check that the file is not locked by another program and that the disk has free space.";
            } catch (UnauthorizedAccessException exception) {
                summary = $"Could not write '{target.OutputPath}': {exception.Message}. Remove the read-only flag or check out the file from version control.";
            }

            HLogger.Error(LOG_PREFIX + summary);
            return false;
        }

        static void _ValidateTarget(GenerationTarget target, List<string> errors) {
            EnumGeneratorCore.TryValidateOutput(target.FolderPath, target.ClassName, errors);
            if (!target.HasNamespace) return;

            foreach (string part in target.NamespaceName.Split(NAMESPACE_SEPARATOR)) {
                if (EnumGeneratorCore.IsValidIdentifier(part) && !EnumGeneratorCore.IsCSharpKeyword(part)) continue;

                errors.Add($"Namespace is not valid. namespace={target.NamespaceName}. Use identifiers separated by '.', or leave it empty for a top-level class.");
                return;
            }
        }

        // ------------------------------------------------------------------ 수집
        static List<KeyRecord> _CollectRecords(AddressableAssetSettings settings, List<string> notes) {
            List<KeyRecord> records = new List<KeyRecord>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);

            foreach (AddressableAssetGroup group in settings.groups) {
                if (group == null || group.ReadOnly) continue;
                if (group.Name.StartsWith(LOCALIZATION_GROUP_PREFIX, StringComparison.OrdinalIgnoreCase)) continue;

                foreach (AddressableAssetEntry entry in group.entries) {
                    foreach (AddressableAssetEntry leaf in _ExpandEntry(entry)) {
                        if (string.IsNullOrEmpty(leaf.address) || string.IsNullOrEmpty(leaf.guid)) {
                            notes.Add($"Skipped an entry with an empty address or guid in group '{group.Name}' (asset path '{leaf.AssetPath}'). Fix the entry in the Addressables Groups window.");
                            continue;
                        }

                        string identity = group.Guid + "|" + leaf.guid + "|" + leaf.address;
                        if (!seen.Add(identity)) {
                            notes.Add($"Skipped a duplicate entry '{leaf.address}' in group '{group.Name}' (same group, address and guid appeared twice).");
                            continue;
                        }

                        records.Add(new KeyRecord {
                            GroupName = group.Name,
                            GroupGuid = group.Guid,
                            Address = leaf.address,
                            Guid = leaf.guid,
                            AssetPath = leaf.AssetPath ?? string.Empty,
                            TypeName = _GetTypeName(leaf)
                        });
                    }
                }
            }

            records.Sort(_CompareByAddress);
            return records;
        }

        // 폴더 엔트리는 하위 파일의 파생 엔트리로 펼치고, 서브 에셋 엔트리는 제외한다.
        static IEnumerable<AddressableAssetEntry> _ExpandEntry(AddressableAssetEntry entry) {
            if (entry == null || entry.IsSubAsset) yield break;

            if (!string.IsNullOrEmpty(entry.AssetPath) && AssetDatabase.IsValidFolder(entry.AssetPath)) {
                List<AddressableAssetEntry> children = new List<AddressableAssetEntry>();
                entry.GatherAllAssets(children, false, true, false);
                foreach (AddressableAssetEntry child in children) {
                    if (child != null && !child.IsSubAsset) yield return child;
                }

                yield break;
            }

            yield return entry;
        }

        static string _GetTypeName(AddressableAssetEntry entry) {
            Type type = entry.MainAssetType;
            return type == null ? UNKNOWN_TYPE_NAME : type.Name;
        }

        static List<KeyRecord> _CollectLabels(AddressableAssetSettings settings, List<string> notes) {
            List<string> values = new List<string>(settings.GetLabels());
            values.Sort(StringComparer.Ordinal);

            List<string> baseNames = new List<string>(values.Count);
            List<string> discriminators = new List<string>(values.Count);
            foreach (string value in values) {
                baseNames.Add(_AvoidClassNameClash(AddressKeyNaming.ToIdentifier(value), LABEL_CLASS_NAME));
                discriminators.Add(unchecked((uint)StableHash.Fnv1a32(value)).ToString(HASH_HEX_FORMAT));
            }

            List<string> names = _ResolveCollisions(baseNames, discriminators, values, LABEL_CLASS_NAME, notes);

            List<KeyRecord> labels = new List<KeyRecord>(values.Count);
            for (int i = 0; i < values.Count; i++) {
                labels.Add(new KeyRecord { ClassName = LABEL_CLASS_NAME, MemberName = names[i], Address = values[i] });
            }

            labels.Sort((a, b) => string.CompareOrdinal(a.MemberName, b.MemberName));
            return labels;
        }

        // ------------------------------------------------------------------ 이름 배정
        static void _AssignClassNames(List<KeyRecord> records, GenerationTarget target, List<string> notes) {
            List<string> groupGuids = new List<string>();
            Dictionary<string, string> groupNames = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyRecord record in records) {
                if (groupNames.ContainsKey(record.GroupGuid)) continue;

                groupNames.Add(record.GroupGuid, record.GroupName);
                groupGuids.Add(record.GroupGuid);
            }

            groupGuids.Sort((a, b) => string.CompareOrdinal(groupNames[a], groupNames[b]));

            List<string> baseNames = new List<string>(groupGuids.Count);
            List<string> labelsForReport = new List<string>(groupGuids.Count);
            foreach (string guid in groupGuids) {
                string identifier = AddressKeyNaming.ToIdentifier(groupNames[guid]);
                bool reserved = identifier == target.ClassName || identifier == LABEL_CLASS_NAME;
                baseNames.Add(reserved ? identifier + RESERVED_CLASS_SUFFIX : identifier);
                labelsForReport.Add($"group '{groupNames[guid]}'");
            }

            List<string> classNames = _ResolveCollisions(baseNames, groupGuids, labelsForReport, target.ClassName, notes);
            Dictionary<string, string> classByGroupGuid = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < groupGuids.Count; i++) classByGroupGuid.Add(groupGuids[i], classNames[i]);

            foreach (KeyRecord record in records) record.ClassName = classByGroupGuid[record.GroupGuid];
        }

        static void _AssignMemberNames(List<KeyRecord> records, List<string> notes) {
            Dictionary<string, List<KeyRecord>> byClass = new Dictionary<string, List<KeyRecord>>(StringComparer.Ordinal);
            foreach (KeyRecord record in records) {
                if (!byClass.TryGetValue(record.ClassName, out List<KeyRecord> list)) {
                    list = new List<KeyRecord>();
                    byClass.Add(record.ClassName, list);
                }

                list.Add(record);
            }

            foreach (KeyValuePair<string, List<KeyRecord>> pair in byClass) {
                List<KeyRecord> group = pair.Value;
                List<string> addresses = new List<string>(group.Count);
                foreach (KeyRecord record in group) addresses.Add(record.Address);

                int commonDirectoryCount = AddressKeyNaming.CommonDirectoryCount(addresses);
                List<string> baseNames = new List<string>(group.Count);
                List<string> discriminators = new List<string>(group.Count);
                foreach (KeyRecord record in group) {
                    string name = AddressKeyNaming.BuildMemberName(record.Address, commonDirectoryCount);
                    baseNames.Add(_AvoidClassNameClash(name, pair.Key));
                    discriminators.Add(record.Guid);
                }

                List<string> names = _ResolveCollisions(baseNames, discriminators, addresses, pair.Key, notes);
                for (int i = 0; i < group.Count; i++) group[i].MemberName = names[i];
            }

            records.Sort(_CompareByClassAndMember);
        }

        // 멤버 이름이 바깥 클래스 이름과 같으면 CS0542 이므로 접미사를 붙인다.
        static string _AvoidClassNameClash(string memberName, string className) {
            return memberName == className ? memberName + MEMBER_CLASH_SUFFIX : memberName;
        }

        // 같은 baseName 을 가진 항목마다 "_" + 식별자 접두를 붙여 유일하게 만든다. 입력 순서에 의존하지 않도록 겹친 항목 전체에 붙인다.
        static List<string> _ResolveCollisions(List<string> baseNames, List<string> discriminators, List<string> describers, string scope, List<string> notes) {
            Dictionary<string, List<int>> indexesByName = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            for (int i = 0; i < baseNames.Count; i++) {
                if (!indexesByName.TryGetValue(baseNames[i], out List<int> indexes)) {
                    indexes = new List<int>();
                    indexesByName.Add(baseNames[i], indexes);
                }

                indexes.Add(i);
            }

            List<string> result = new List<string>(baseNames);
            HashSet<string> taken = new HashSet<string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, List<int>> pair in indexesByName) {
                if (pair.Value.Count == 1) taken.Add(pair.Key);
            }

            foreach (KeyValuePair<string, List<int>> pair in indexesByName) {
                if (pair.Value.Count == 1) continue;

                List<string> suffixed = _SuffixColliders(pair.Key, pair.Value, discriminators, taken);
                List<string> shown = new List<string>(pair.Value.Count);
                for (int k = 0; k < pair.Value.Count; k++) {
                    result[pair.Value[k]] = suffixed[k];
                    taken.Add(suffixed[k]);
                    shown.Add($"{describers[pair.Value[k]]} -> {suffixed[k]}");
                }

                notes.Add($"Name collision in {scope}: '{pair.Key}' is shared, so each member got a stable suffix: {string.Join("; ", shown)}. Rename the assets or addresses if a shorter name is wanted.");
            }

            return result;
        }

        static List<string> _SuffixColliders(string baseName, List<int> indexes, List<string> discriminators, HashSet<string> taken) {
            int maxLength = 0;
            foreach (int index in indexes) maxLength = Math.Max(maxLength, discriminators[index].Length);

            for (int length = Math.Min(DISCRIMINATOR_MIN_LENGTH, maxLength); length <= maxLength; length++) {
                List<string> candidates = new List<string>(indexes.Count);
                foreach (int index in indexes) {
                    string discriminator = discriminators[index];
                    candidates.Add(baseName + "_" + discriminator.Substring(0, Math.Min(length, discriminator.Length)));
                }

                if (_AreUnique(candidates, taken)) return candidates;
            }

            // 식별자가 완전히 같은 항목은 입력 순번으로 구분한다 (입력은 주소 순 정렬이라 결정적).
            List<string> numbered = new List<string>(indexes.Count);
            for (int k = 0; k < indexes.Count; k++) numbered.Add(baseName + "_" + discriminators[indexes[k]] + "_" + k);
            return numbered;
        }

        static bool _AreUnique(List<string> candidates, HashSet<string> taken) {
            HashSet<string> local = new HashSet<string>(StringComparer.Ordinal);
            foreach (string candidate in candidates) {
                if (taken.Contains(candidate) || !local.Add(candidate)) return false;
            }

            return true;
        }

        static int _CompareByAddress(KeyRecord a, KeyRecord b) {
            int byAddress = string.CompareOrdinal(a.Address, b.Address);
            return byAddress != 0 ? byAddress : string.CompareOrdinal(a.Guid, b.Guid);
        }

        static int _CompareByClassAndMember(KeyRecord a, KeyRecord b) {
            int byClass = string.CompareOrdinal(a.ClassName, b.ClassName);
            return byClass != 0 ? byClass : string.CompareOrdinal(a.MemberName, b.MemberName);
        }

        // ------------------------------------------------------------------ 생성 파일 본문
        static string _BuildSource(List<KeyRecord> records, List<KeyRecord> labels, GenerationTarget target) {
            string outer = target.HasNamespace ? "    " : string.Empty;
            string inner = outer + "    ";
            string member = inner + "    ";

            StringBuilder builder = new StringBuilder();
            builder.Append("// <auto-generated/>\n");
            builder.Append("// =============================================================================\n");
            builder.Append("//  " + target.ClassName + " - 자동 생성 파일입니다. 직접 수정하지 마세요.\n");
            builder.Append("//  생성기 : HUtil.Editor.Addressables.AddressKeyGenerator\n");
            builder.Append("//  메뉴   : HCUP/Addressables/Generate AddressKeys (Address Composer 창의 Generate AddressKeys 버튼)\n");
            builder.Append("//  규칙   : 내부 클래스 = 그룹, 멤버 = 그룹 공통 폴더를 뺀 주소 마디의 Pascal, 값 = 실제 주소 전체\n");
            builder.Append("// =============================================================================\n");
            if (target.HasNamespace) builder.Append("namespace " + target.NamespaceName + " {\n");
            builder.Append(outer + "public static class " + target.ClassName + " {\n");

            string currentClass = null;
            foreach (KeyRecord record in records) {
                if (record.ClassName != currentClass) {
                    if (currentClass != null) builder.Append(inner + "}\n\n");
                    builder.Append(inner + "public static class " + record.ClassName + " {\n");
                    currentClass = record.ClassName;
                }

                builder.Append(member + "/// <summary> " + _EscapeXml(record.AssetPath) + " | " + _EscapeXml(record.TypeName) + " | guid=" + record.Guid + " </summary>\n");
                builder.Append(member + "public const string " + record.MemberName + " = \"" + AddressKeyNaming.EscapeLiteral(record.Address) + "\";\n");
            }

            if (currentClass != null) builder.Append(inner + "}\n\n");

            builder.Append(inner + "public static class " + LABEL_CLASS_NAME + " {\n");
            foreach (KeyRecord label in labels) {
                builder.Append(member + "public const string " + label.MemberName + " = \"" + AddressKeyNaming.EscapeLiteral(label.Address) + "\";\n");
            }

            builder.Append(inner + "}\n");
            builder.Append(outer + "}\n");
            if (target.HasNamespace) builder.Append("}\n");
            return builder.ToString();
        }

        static string _EscapeXml(string text) {
            return text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\r", " ").Replace("\n", " ");
        }

        // ------------------------------------------------------------------ 이전 파일 읽기
        static List<KeyRecord> _ReadPreviousFile(GenerationTarget target, out List<KeyRecord> previousLabels) {
            List<KeyRecord> previous = new List<KeyRecord>();
            previousLabels = new List<KeyRecord>();
            if (!File.Exists(target.OutputPath)) return previous;

            string currentClass = null;
            string pendingGuid = null;
            foreach (string line in File.ReadAllLines(target.OutputPath)) {
                Match classMatch = CLASS_REGEX.Match(line);
                if (classMatch.Success) {
                    currentClass = classMatch.Groups[1].Value == target.ClassName ? null : classMatch.Groups[1].Value;
                    pendingGuid = null;
                    continue;
                }

                Match summaryMatch = SUMMARY_REGEX.Match(line);
                if (summaryMatch.Success) {
                    pendingGuid = summaryMatch.Groups[3].Value;
                    continue;
                }

                Match constMatch = CONST_REGEX.Match(line);
                if (!constMatch.Success || currentClass == null) continue;

                KeyRecord record = new KeyRecord {
                    ClassName = currentClass,
                    MemberName = constMatch.Groups[1].Value,
                    Address = AddressKeyNaming.UnescapeLiteral(constMatch.Groups[2].Value),
                    Guid = pendingGuid ?? string.Empty
                };
                pendingGuid = null;

                if (currentClass == LABEL_CLASS_NAME) previousLabels.Add(record);
                else if (record.Guid.Length > 0) previous.Add(record);
            }

            return previous;
        }

        // ------------------------------------------------------------------ 변경 보고
        static ChangeReport _BuildReport(List<KeyRecord> previous, List<KeyRecord> previousLabels, List<KeyRecord> current, List<KeyRecord> currentLabels) {
            ChangeReport report = new ChangeReport();
            Dictionary<string, KeyRecord> before = _IndexByGuid(previous);
            Dictionary<string, KeyRecord> after = _IndexByGuid(current);

            foreach (KeyValuePair<string, KeyRecord> pair in after) {
                KeyRecord now = pair.Value;
                if (!before.TryGetValue(pair.Key, out KeyRecord old)) {
                    report.Added++;
                    report.Lines.Add($"[New] {_Full(now)} = \"{now.Address}\"");
                    continue;
                }

                if (old.ClassName != now.ClassName) {
                    report.Moved++;
                    report.Lines.Add($"[Moved] {_Full(old)} -> {_Full(now)}");
                }

                if (old.Address != now.Address) {
                    report.AddressChanged++;
                    report.Lines.Add($"[Address changed] {_Full(now)}: \"{old.Address}\" -> \"{now.Address}\"");
                }

                if (old.MemberName != now.MemberName) {
                    report.Renamed++;
                    report.Lines.Add($"[Renamed] {old.ClassName}.{old.MemberName} -> {now.ClassName}.{now.MemberName} (old member no longer exists)");
                }
            }

            foreach (KeyValuePair<string, KeyRecord> pair in before) {
                if (after.ContainsKey(pair.Key)) continue;

                report.Removed++;
                report.Lines.Add($"[Deleted] {_Full(pair.Value)} = \"{pair.Value.Address}\"");
            }

            _AppendLabelChanges(report, previousLabels, currentLabels);
            return report;
        }

        static void _AppendLabelChanges(ChangeReport report, List<KeyRecord> previousLabels, List<KeyRecord> currentLabels) {
            Dictionary<string, KeyRecord> before = new Dictionary<string, KeyRecord>(StringComparer.Ordinal);
            foreach (KeyRecord label in previousLabels) before[label.Address] = label;

            Dictionary<string, KeyRecord> after = new Dictionary<string, KeyRecord>(StringComparer.Ordinal);
            foreach (KeyRecord label in currentLabels) after[label.Address] = label;

            foreach (KeyValuePair<string, KeyRecord> pair in after) {
                if (!before.TryGetValue(pair.Key, out KeyRecord old)) {
                    report.LabelAdded++;
                    report.Lines.Add($"[Label added] {_Full(pair.Value)} = \"{pair.Key}\"");
                } else if (old.MemberName != pair.Value.MemberName) {
                    report.Renamed++;
                    report.Lines.Add($"[Renamed] {old.ClassName}.{old.MemberName} -> {pair.Value.ClassName}.{pair.Value.MemberName} (old member no longer exists)");
                }
            }

            foreach (KeyValuePair<string, KeyRecord> pair in before) {
                if (after.ContainsKey(pair.Key)) continue;

                report.LabelRemoved++;
                report.Lines.Add($"[Label deleted] {_Full(pair.Value)} = \"{pair.Key}\"");
            }
        }

        // GUID 로 매칭한다. 같은 GUID 가 여럿이면 (클래스, 멤버) 순서의 번호를 붙여 구분한다.
        static Dictionary<string, KeyRecord> _IndexByGuid(List<KeyRecord> records) {
            List<KeyRecord> sorted = new List<KeyRecord>(records);
            sorted.Sort(_CompareByClassAndMember);

            Dictionary<string, KeyRecord> index = new Dictionary<string, KeyRecord>(StringComparer.Ordinal);
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (KeyRecord record in sorted) {
                counts.TryGetValue(record.Guid, out int count);
                counts[record.Guid] = count + 1;
                index.Add(count == 0 ? record.Guid : record.Guid + "#" + count, record);
            }

            return index;
        }

        static string _Full(KeyRecord record) => $"{record.ClassName}.{record.MemberName}";

        // ------------------------------------------------------------------ 쓰기와 출력
        // 내용이 같으면 쓰지 않는다. 쓰기와 임포트는 EnumGeneratorCore.Write (UTF-8 BOM) 를 쓴다. 비교는 줄바꿈을 정규화한다.
        static bool _WriteIfChanged(string source, GenerationTarget target) {
            string normalized = source.Replace("\r\n", "\n");
            if (File.Exists(target.OutputPath) && File.ReadAllText(target.OutputPath).Replace("\r\n", "\n") == normalized) return false;

            EnumGeneratorFile file = new EnumGeneratorFile(target.ClassName, normalized.Replace("\n", "\r\n"));
            EnumGeneratorCore.Write(target.FolderPath, new List<EnumGeneratorFile> { file });
            return true;
        }

        // 전체 목록은 로그로, 한 줄 요약은 반환한다 (창 로그와 메뉴 대화상자가 쓴다).
        static string _ReportResult(ChangeReport report, List<string> notes, GenerationTarget target, bool hadPreviousFile, bool written) {
            StringBuilder log = new StringBuilder();
            log.Append(LOG_PREFIX).Append(written ? "Wrote " : "No file change for ").Append(target.OutputPath).Append('\n');
            if (!hadPreviousFile) log.Append("No previous file was found, so every entry is reported as new.\n");
            log.Append(report.Summary).Append('\n');
            foreach (string line in report.Lines) log.Append("  ").Append(line).Append('\n');
            log.Append("Code usages of deleted, renamed or moved members are NOT searched (the input is Addressables group information only). Search the project for the old ").Append(target.ClassName).Append(".<Class>.<Member> names listed above before the next compile.");
            HLogger.Log(log.ToString());

            foreach (string note in notes) HLogger.Warning(LOG_PREFIX + note);

            string state = written ? $"{target.ClassName}{FILE_SUFFIX} was updated." : $"{target.ClassName}{FILE_SUFFIX} is already up to date.";
            string noteLine = notes.Count > 0 ? $" {notes.Count} warning(s) in the Console." : string.Empty;
            return $"{state} {report.Summary}.{noteLine}";
        }
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.10 AddressKeyGenerator.cs 베이스 코드 생성
 *
 * # 목적
 * - 메뉴 또는 Address Composer 창의 버튼을 눌렀을 때 Addressables 그룹 정보로 주소 · 레이블 const string 클래스 파일을 최신화한다.
 * - 출력 폴더 · 네임스페이스 · 클래스 이름은 프로젝트별 설정이라 AddressComposerSettingsSO 에 둔다 (사용자 결정 2026-12-10). 코드에 프로젝트 고유 상수가 없다.
 *
 * # 결정
 * - 입력은 설정의 그룹 · 엔트리 · 레이블뿐이다. 프로젝트 폴더나 코드는 읽지 않는다. 그래서 변경 보고에 "영향 받는 코드 위치"는 넣지 않고, 검색하지 않는다는 사실을 보고문에 적는다.
 * - 클래스와 멤버는 이름 순으로 정렬한다 (그룹 창 순서 대신 diff 안정을 우선). 같은 이름 겹침은 생성 중단 대신 GUID 접미사로 풀고 경고한다. 접미사는 겹친 항목 전체에 붙여 다른 항목이 추가돼도 기존 이름이 바뀌지 않는다.
 * - 중첩 클래스 이름이 바깥 클래스 이름 또는 Label 과 같으면 Group 접미사를 붙인다. 멤버 이름이 자기 클래스 이름과 같으면 Key 접미사를 붙인다 (CS0542 방지).
 * - 변경 분류는 GUID 기준이다. 같은 GUID 가 여러 번 나오면 (클래스, 멤버) 순서 번호로 구분한다.
 * - 폴더 엔트리는 GatherAllAssets(includeSelf=false, recurseAll=true, includeSubObjects=false) 로 파생 엔트리를 얻는다. 서브 에셋은 IsSubAsset 으로 제외한다.
 * - 출력 검증 · UTF-8(BOM) 저장 · 임포트는 EnumGeneratorCore, 겹침 해소 해시는 StableHash 를 재사용한다.
 *
 * # 주의
 * - 그룹 공통 폴더 마디를 뺀 이름이라 그룹에 다른 폴더의 항목이 추가되면 그 그룹 전체 이름이 바뀔 수 있다. 변경 보고의 "Renamed" 로 드러난다.
 * - 클래스 이름 설정을 바꾸면 이전 이름의 파일은 그대로 남고 새 파일이 "전부 신규" 로 보고된다.
 *
 * =============================================================================
 */
#endif
