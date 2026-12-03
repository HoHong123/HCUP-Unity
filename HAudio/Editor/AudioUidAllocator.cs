#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 오디오 UID 8자리 [루트 4][디렉토리 2][클립 2] 를 발급하는 순수 C# 발급기입니다. 에디터 전용입니다.
 *
 * 특징 / 지원기능 ::
 * + 접두 검사와 자동 배정, 파일 이름 검사 (식별자, 예약어, 대소문자 무시 중복), 디렉토리 번호, 클립 번호를 맡습니다.
 * + 접두 변경, 다른 루트로 옮겨진 클립, 이관 전 uid 를 변환표 줄로 남깁니다.
 * + AssetDatabase 를 쓰지 않습니다. 입력 목록만 받아 EditMode 테스트로 검증합니다.
 *
 * 주의사항 ::
 * + 에러가 하나라도 있으면 기록을 하나도 바꾸지 않습니다. 전부 성공하거나 아무것도 쓰지 않습니다.
 * + 루트 폴더 존재, 루트 포함 관계, Addressables 주소 검사는 AssetDatabase 가 필요해 호출하는 패널이 맡습니다.
 * + 디렉토리 번호와 최대 번호는 저장하지 않고 클립 기록의 UID 에서 계산합니다. 삭제 표시 기록도 계산에 넣어 지운 번호를 다시 쓰지 않습니다.
 * =========================================================
 */
#endif

using System;
using System.Collections.Generic;
using System.Linq;
using HUtil.Editor.EnumGenerator;

namespace HAudio.Editor {
    public static class AudioUidAllocator {
        #region Const
        public const int MIN_PREFIX = 1000;
        public const int MAX_PREFIX = 9999;
        public const int MAX_DIRECTORY_NUMBER = 99;
        public const int MAX_CLIP_NUMBER = 99;
        public const string REASON_LEGACY = "legacy";
        public const string REASON_PREFIX = "prefix";
        public const string REASON_ROOT_CHANGED = "root-changed";

        const int PREFIX_UNIT = 10000;
        const int DIRECTORY_UNIT = 100;
        const int ROOT_DIRECTORY_NUMBER = 0;
        const int NO_NUMBER = 0;
        const char PATH_SEPARATOR = '/';
        const string LOG_TAG = "[AudioUid]";
        const string NO_FOLDER_LABEL = "(no folder)";

        // C# 예약어. HUtil 의 EnumGeneratorCore.IsCSharpKeyword 로 옮길 예정 (HCUP 미커밋 정리 뒤).
        static readonly HashSet<string> csharpKeywords = new HashSet<string>(StringComparer.Ordinal) {
            "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked",
            "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else", "enum",
            "event", "explicit", "extern", "false", "finally", "fixed", "float", "for", "foreach", "goto",
            "if", "implicit", "in", "int", "interface", "internal", "is", "lock", "long", "namespace",
            "new", "null", "object", "operator", "out", "override", "params", "private", "protected", "public",
            "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string",
            "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked",
            "unsafe", "ushort", "using", "virtual", "void", "volatile", "while",
        };

        static readonly Random prefixRandom = new Random();
        #endregion

        #region Public
        /// <summary>
        /// 스캔 결과로 루트 기록의 UID 를 갱신한다. 에러가 있으면 false 이고 roots 는 그대로다.
        /// scansByRoot[i] 는 roots[i] 아래에서 찾은 클립 목록이다.
        /// </summary>
        public static bool TryAllocate(
            IReadOnlyList<AudioUidRootRecord> roots,
            IReadOnlyList<IReadOnlyList<AudioUidScanItem>> scansByRoot,
            List<string> errors, List<string> warnings, List<AudioUidConversionRow> conversions) {
            if (roots.Count != scansByRoot.Count) {
                throw new ArgumentException(
                    $"{LOG_TAG} roots ({roots.Count}) and scansByRoot ({scansByRoot.Count}) differ in count. Pass one scan list per root.",
                    nameof(scansByRoot));
            }

            int errorCountBefore = errors.Count;
            int[] prefixes = _ResolvePrefixes(roots, errors);
            _ValidateNames(roots, scansByRoot, errors);
            if (errors.Count > errorCountBefore) return false;

            List<List<AudioUidClipRecord>> working = roots.Select(root => root.Clips.Select(clip => clip.Clone()).ToList()).ToList();
            var pendingWarnings = new List<string>();
            var pendingConversions = new List<AudioUidConversionRow>();

            _ApplyPrefixChanges(prefixes, scansByRoot, working, pendingWarnings, pendingConversions);
            Dictionary<string, int> movedOldUids = _ReleaseCrossRootClips(scansByRoot, working);
            for (int k = 0; k < roots.Count; k++) {
                _AllocateRoot(prefixes[k], scansByRoot[k], working[k], movedOldUids, errors, pendingWarnings, pendingConversions);
            }
            if (errors.Count > errorCountBefore) return false;

            _Commit(roots, prefixes, working);
            warnings.AddRange(pendingWarnings);
            conversions.AddRange(pendingConversions);
            return true;
        }

        public static int ComposeUid(int prefix, int directoryNumber, int clipNumber) =>
            prefix * PREFIX_UNIT + directoryNumber * DIRECTORY_UNIT + clipNumber;

        public static int ToPrefix(int uid) => uid / PREFIX_UNIT;
        public static int ToDirectoryNumber(int uid) => uid % PREFIX_UNIT / DIRECTORY_UNIT;
        public static int ToClipNumber(int uid) => uid % DIRECTORY_UNIT;
        #endregion

        #region Private - Prefix
        // 접두 0 인 루트에 쓰지 않은 값을 무작위로 주고, 범위와 중복을 검사한다.
        private static int[] _ResolvePrefixes(IReadOnlyList<AudioUidRootRecord> roots, List<string> errors) {
            int[] prefixes = roots.Select(root => root.Prefix).ToArray();
            var used = new HashSet<int>(prefixes.Where(prefix => prefix != NO_NUMBER));
            for (int k = 0; k < prefixes.Length; k++) {
                if (prefixes[k] == NO_NUMBER) prefixes[k] = _DrawUnusedPrefix(used);
            }

            var seen = new HashSet<int>();
            for (int k = 0; k < prefixes.Length; k++) {
                bool isInRange = prefixes[k] >= MIN_PREFIX && prefixes[k] <= MAX_PREFIX;
                if (isInRange && seen.Add(prefixes[k])) continue;

                errors.Add($"{LOG_TAG} Root prefix is out of range or duplicated. root={_RootLabel(roots[k], k)}, prefix={prefixes[k]}. " +
                           $"Set a unique value between {MIN_PREFIX} and {MAX_PREFIX} in AudioAuthoringSettings.");
            }
            return prefixes;
        }

        private static int _DrawUnusedPrefix(HashSet<int> used) {
            int prefix;
            do {
                prefix = prefixRandom.Next(MIN_PREFIX, MAX_PREFIX + 1);
            } while (used.Contains(prefix));

            used.Add(prefix);
            return prefix;
        }

        // 기록의 접두가 현재 접두와 다르면 UID 를 새 접두로 바꾸고 변환표에 남긴다.
        private static void _ApplyPrefixChanges(
            int[] prefixes, IReadOnlyList<IReadOnlyList<AudioUidScanItem>> scansByRoot, List<List<AudioUidClipRecord>> working,
            List<string> warnings, List<AudioUidConversionRow> conversions) {
            for (int k = 0; k < working.Count; k++) {
                int changed = _RewritePrefix(prefixes[k], scansByRoot[k], working[k], conversions);
                if (changed == 0) continue;

                warnings.Add($"{LOG_TAG} Uid changed for {changed} clip(s). reason={REASON_PREFIX}. Run the reference rewrite tool before committing.");
            }
        }

        private static int _RewritePrefix(int prefix, IReadOnlyList<AudioUidScanItem> scan, List<AudioUidClipRecord> records, List<AudioUidConversionRow> conversions) {
            Dictionary<string, AudioUidScanItem> scanByGuid = _ToScanMap(scan);
            int changed = 0;
            foreach (AudioUidClipRecord record in records) {
                if (ToPrefix(record.Uid) == prefix) continue;

                int newUid = prefix * PREFIX_UNIT + record.Uid % PREFIX_UNIT;
                scanByGuid.TryGetValue(record.ClipGuid, out AudioUidScanItem item);
                conversions.Add(new AudioUidConversionRow(record.Uid, newUid, item.FileName, _ItemPath(item), REASON_PREFIX));
                record.Uid = newUid;
                changed++;
            }
            return changed;
        }
        #endregion

        #region Private - Name
        // 모든 루트를 합쳐 파일 이름을 검사한다. 대소문자만 다른 이름도 중복이다.
        private static void _ValidateNames(
            IReadOnlyList<AudioUidRootRecord> roots, IReadOnlyList<IReadOnlyList<AudioUidScanItem>> scansByRoot, List<string> errors) {
            var firstPathByName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int k = 0; k < scansByRoot.Count; k++) {
                foreach (AudioUidScanItem item in scansByRoot[k]) {
                    string path = $"{_RootLabel(roots[k], k)}{PATH_SEPARATOR}{_ItemPath(item)}";
                    _ValidateName(item.FileName, path, firstPathByName, errors);
                }
            }
        }

        private static void _ValidateName(string name, string path, Dictionary<string, string> firstPathByName, List<string> errors) {
            if (!EnumGeneratorCore.IsValidIdentifier(name)) {
                errors.Add($"{LOG_TAG} File name is not a valid C# identifier. path={path}, name={name}. " +
                           $"Rename the file so it starts with a letter or '_' and uses only letters, digits and '_' (for example {EnumGeneratorCore.ToIdentifier(name)}).");
                return;
            }

            if (csharpKeywords.Contains(name)) {
                errors.Add($"{LOG_TAG} File name is a C# keyword. path={path}, name={name}. Rename the file (for example {name}_sfx).");
                return;
            }

            if (firstPathByName.TryGetValue(name, out string firstPath)) {
                errors.Add($"{LOG_TAG} Duplicate audio file name (case-insensitive). name={name}, first={firstPath}, second={path}. " +
                           "Rename one of the files; audio file names must be unique across all roots.");
                return;
            }

            firstPathByName.Add(name, path);
        }
        #endregion

        #region Private - Cross Root
        // 다른 루트의 살아 있는 기록이 이번 스캔에 있으면 그 기록을 삭제 표시하고 이전 UID 를 돌려준다.
        private static Dictionary<string, int> _ReleaseCrossRootClips(
            IReadOnlyList<IReadOnlyList<AudioUidScanItem>> scansByRoot, List<List<AudioUidClipRecord>> working) {
            var movedOldUids = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int k = 0; k < scansByRoot.Count; k++) {
                foreach (AudioUidScanItem item in scansByRoot[k]) {
                    AudioUidClipRecord other = _FindActiveInOtherRoot(item.ClipGuid, k, working);
                    if (other == null) continue;

                    other.IsRemoved = true;
                    movedOldUids[item.ClipGuid] = other.Uid;
                }
            }
            return movedOldUids;
        }

        private static AudioUidClipRecord _FindActiveInOtherRoot(string clipGuid, int rootIndex, List<List<AudioUidClipRecord>> working) {
            for (int k = 0; k < working.Count; k++) {
                if (k == rootIndex) continue;

                AudioUidClipRecord record = working[k].Find(clip => clip.ClipGuid == clipGuid && !clip.IsRemoved);
                if (record != null) return record;
            }
            return null;
        }
        #endregion

        #region Private - Allocate
        private static void _AllocateRoot(
            int prefix, IReadOnlyList<AudioUidScanItem> scan, List<AudioUidClipRecord> records, Dictionary<string, int> movedOldUids,
            List<string> errors, List<string> warnings, List<AudioUidConversionRow> conversions) {
            Dictionary<string, int> folderNumbers = _ResolveDirectoryNumbers(prefix, scan, records, errors);
            if (folderNumbers == null) return;

            var recordByGuid = records.ToDictionary(record => record.ClipGuid, StringComparer.Ordinal);
            var newItemsByFolder = new Dictionary<string, List<AudioUidScanItem>>(StringComparer.Ordinal);
            foreach (AudioUidScanItem item in scan) {
                if (recordByGuid.TryGetValue(item.ClipGuid, out AudioUidClipRecord record)) {
                    _KeepExisting(record, item, movedOldUids, warnings, conversions);
                    continue;
                }

                if (!newItemsByFolder.TryGetValue(item.FolderGuid, out List<AudioUidScanItem> items)) {
                    items = new List<AudioUidScanItem>();
                    newItemsByFolder.Add(item.FolderGuid, items);
                }
                items.Add(item);
            }

            foreach (KeyValuePair<string, List<AudioUidScanItem>> pair in newItemsByFolder) {
                _IssueNewClips(prefix, folderNumbers[pair.Key], pair.Value, records, movedOldUids, errors, warnings, conversions);
            }
            _MarkRemoved(scan, records);
        }

        // 기록에 있는 폴더는 그 번호를, 없는 폴더는 트리 순서로 "최대 디렉토리 번호 + 1" 부터 준다. 넘치면 null.
        private static Dictionary<string, int> _ResolveDirectoryNumbers(
            int prefix, IReadOnlyList<AudioUidScanItem> scan, List<AudioUidClipRecord> records, List<string> errors) {
            var folderNumbers = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (AudioUidClipRecord record in records) {
                if (!folderNumbers.ContainsKey(record.IssuedFolderGuid)) folderNumbers.Add(record.IssuedFolderGuid, ToDirectoryNumber(record.Uid));
            }

            int next = records.Select(record => ToDirectoryNumber(record.Uid)).DefaultIfEmpty(ROOT_DIRECTORY_NUMBER).Max() + 1;
            List<AudioUidScanItem> newFolders = scan
                .Where(item => !folderNumbers.ContainsKey(item.FolderGuid))
                .GroupBy(item => item.FolderGuid, StringComparer.Ordinal)
                .Select(group => group.First())
                .OrderBy(item => item.FolderPath, Comparer<string>.Create(_CompareFolderPath))
                .ToList();

            foreach (AudioUidScanItem folder in newFolders) {
                bool isRoot = folder.FolderPath.Length == 0;
                int number = isRoot ? ROOT_DIRECTORY_NUMBER : next++;
                if (number > MAX_DIRECTORY_NUMBER) {
                    errors.Add($"{LOG_TAG} Directory number exceeds {MAX_DIRECTORY_NUMBER}. prefix={prefix}, directory={folder.FolderPath}. " +
                               "Split the root into smaller roots or move clips into fewer folders.");
                    return null;
                }
                folderNumbers.Add(folder.FolderGuid, number);
            }
            return folderNumbers;
        }

        // 이미 번호가 있는 클립은 UID 를 그대로 쓴다. 돌아온 클립은 삭제 표시를 풀고, 옮겨진 클립은 경고만 낸다.
        // 다른 루트에 갔다가 돌아온 클립은 그 루트에서 쓰던 UID 를 변환표에 남긴다.
        private static void _KeepExisting(
            AudioUidClipRecord record, AudioUidScanItem item, Dictionary<string, int> movedOldUids,
            List<string> warnings, List<AudioUidConversionRow> conversions) {
            record.IsRemoved = false;
            if (movedOldUids.TryGetValue(item.ClipGuid, out int oldUid)) {
                conversions.Add(new AudioUidConversionRow(oldUid, record.Uid, item.FileName, _ItemPath(item), REASON_ROOT_CHANGED));
            }
            if (record.IssuedFolderGuid == item.FolderGuid) return;

            warnings.Add($"{LOG_TAG} Clip moved to another directory and kept its uid. path={_ItemPath(item)}, uid={record.Uid}. " +
                         "The directory digits of this uid no longer match its folder.");
        }

        // 새 클립은 이전 uid 오름차순, 그다음 파일 이름 순으로 "디렉토리의 최대 클립 번호 + 1" 부터 받는다.
        private static void _IssueNewClips(
            int prefix, int directoryNumber, List<AudioUidScanItem> items, List<AudioUidClipRecord> records, Dictionary<string, int> movedOldUids,
            List<string> errors, List<string> warnings, List<AudioUidConversionRow> conversions) {
            int next = records
                .Where(record => ToDirectoryNumber(record.Uid) == directoryNumber)
                .Select(record => ToClipNumber(record.Uid))
                .DefaultIfEmpty(NO_NUMBER)
                .Max() + 1;

            IEnumerable<AudioUidScanItem> ordered = items
                .OrderBy(item => item.LegacyUid == NO_NUMBER)
                .ThenBy(item => item.LegacyUid)
                .ThenBy(item => item.FileName, StringComparer.Ordinal);

            foreach (AudioUidScanItem item in ordered) {
                if (next > MAX_CLIP_NUMBER) {
                    errors.Add($"{LOG_TAG} Clip number exceeds {MAX_CLIP_NUMBER}. directory={item.FolderPath}, clip={item.FileName}. Move some clips into a new subfolder.");
                    return;
                }

                int uid = ComposeUid(prefix, directoryNumber, next++);
                records.Add(new AudioUidClipRecord(item.ClipGuid, uid, item.FolderGuid));
                _RecordIssueConversion(item, uid, movedOldUids, warnings, conversions);
            }
        }

        private static void _RecordIssueConversion(
            AudioUidScanItem item, int uid, Dictionary<string, int> movedOldUids, List<string> warnings, List<AudioUidConversionRow> conversions) {
            if (movedOldUids.TryGetValue(item.ClipGuid, out int oldUid)) {
                conversions.Add(new AudioUidConversionRow(oldUid, uid, item.FileName, _ItemPath(item), REASON_ROOT_CHANGED));
                warnings.Add($"{LOG_TAG} Clip moved to another root and got a new uid. path={_ItemPath(item)}, old={oldUid}, new={uid}. " +
                             "Run the reference rewrite tool before committing.");
                return;
            }

            if (item.LegacyUid == NO_NUMBER) return;
            conversions.Add(new AudioUidConversionRow(item.LegacyUid, uid, item.FileName, _ItemPath(item), REASON_LEGACY));
        }

        // 스캔에 없는 기록은 지우지 않고 삭제 표시만 한다. 번호를 막아 두기 위해서다.
        private static void _MarkRemoved(IReadOnlyList<AudioUidScanItem> scan, List<AudioUidClipRecord> records) {
            var scanned = new HashSet<string>(scan.Select(item => item.ClipGuid), StringComparer.Ordinal);
            foreach (AudioUidClipRecord record in records) {
                if (!scanned.Contains(record.ClipGuid)) record.IsRemoved = true;
            }
        }
        #endregion

        #region Private - Commit
        private static void _Commit(IReadOnlyList<AudioUidRootRecord> roots, int[] prefixes, List<List<AudioUidClipRecord>> working) {
            for (int k = 0; k < roots.Count; k++) {
                roots[k].Prefix = prefixes[k];
                roots[k].Clips.Clear();
                roots[k].Clips.AddRange(working[k]);
            }
        }
        #endregion

        #region Private - Util
        // 부모 폴더가 자식보다 먼저, 형제는 폴더 이름 Ordinal 순 (깊이 우선 트리 순서).
        private static int _CompareFolderPath(string left, string right) {
            string[] leftSegments = left.Length == 0 ? Array.Empty<string>() : left.Split(PATH_SEPARATOR);
            string[] rightSegments = right.Length == 0 ? Array.Empty<string>() : right.Split(PATH_SEPARATOR);
            int shared = Math.Min(leftSegments.Length, rightSegments.Length);
            for (int k = 0; k < shared; k++) {
                int compared = string.CompareOrdinal(leftSegments[k], rightSegments[k]);
                if (compared != 0) return compared;
            }
            return leftSegments.Length.CompareTo(rightSegments.Length);
        }

        private static Dictionary<string, AudioUidScanItem> _ToScanMap(IReadOnlyList<AudioUidScanItem> scan) {
            var map = new Dictionary<string, AudioUidScanItem>(StringComparer.Ordinal);
            foreach (AudioUidScanItem item in scan) map[item.ClipGuid] = item;
            return map;
        }

        private static string _ItemPath(AudioUidScanItem item) {
            if (string.IsNullOrEmpty(item.FolderPath)) return item.FileName;
            return $"{item.FolderPath}{PATH_SEPARATOR}{item.FileName}";
        }

        private static string _RootLabel(AudioUidRootRecord root, int index) =>
            root.Folder != null ? root.Folder.name : $"{NO_FOLDER_LABEL}#{index}";
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.03 AudioUidAllocator.cs 베이스 코드 생성
 *
 * # 목적
 * - 오디오 파일 이름에서 번호를 떼고, 루트 4 + 디렉토리 2 + 클립 2 자리 UID 를 기록 기반으로 발급한다.
 *
 * # 설계 결정
 * - 디렉토리 번호 = 그 폴더를 발급 당시 폴더로 가진 기록의 UID 가운데 2자리. 기록이 없는 폴더는 트리 순서로 최대 + 1.
 * - 클립 번호 = 같은 디렉토리 번호를 가진 기록 (삭제 포함) 의 끝 2자리 최대 + 1. 지운 번호를 다시 쓰지 않는다.
 * - 첫 발급 순서는 이전 uid 오름차순, 그다음 파일 이름 Ordinal. 지금 끝 두 자리와 비슷하게 남긴다.
 * - 옮겨진 클립은 UID 를 유지하고 경고한다. 다른 루트로 옮겨진 클립만 새로 발급하고 변환표에 남긴다.
 * - 작업 사본에서 모두 계산한 뒤 에러가 없을 때만 기록에 반영한다.
 *
 * # 주의
 * - 예약어 목록은 임시로 이 클래스에 둔다. HUtil 쪽 파일이 HCUP 레포에서 미커밋 상태라, 정리 뒤 EnumGeneratorCore.IsCSharpKeyword 로 옮긴다.
 *
 * =============================================================================
 */
#endif
