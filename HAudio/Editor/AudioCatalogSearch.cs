#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 카탈로그 Search 의 계산부입니다. AssetDatabase 를 쓰지 않는 순수 C# 입니다.
 *
 * 특징 / 지원기능 ::
 * + 카탈로그 UID: 디렉토리 GUID 해시로 6자리를 만들고, 이미 쓰는 번호면 다음 빈 번호를 씁니다.
 * + 클립 번호: 클립 GUID 로 기존 번호를 유지하고, 새 클립은 마지막으로 준 번호 + 1 을 받습니다.
 * + 재연결: 참조가 끊긴 엔트리와 같은 이름의 새 클립은 같은 파일로 보고 번호를 유지합니다.
 * + 검사: 파일 이름 (식별자 · 예약어 · 대소문자 중복), 디렉토리 범위 겹침, 옛 번호 카탈로그. 다른 카탈로그 소속은 경고만 합니다.
 *
 * 주의사항 ::
 * + 클립 UID = 카탈로그 UID * 1000 + 클립 번호. 9자리라 옛 6자리 UID 와 범위가 겹치지 않습니다.
 * + 에러가 하나라도 있으면 결과를 쓰지 않습니다. 호출하는 쪽은 false 를 받으면 카탈로그를 고치지 않습니다.
 *
 * 사용 ::
 * + AudioCatalogGeneratorPanel 이 스캔 결과와 기존 카탈로그 정보를 넘겨 부릅니다.
 * =========================================================
 */
#endif

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HUtil.Editor.EnumGenerator;

namespace HAudio.Editor {
    public static class AudioCatalogSearch {
        #region Const
        public const int MIN_CATALOG_UID = 100000;
        public const int MAX_CATALOG_UID = 999999;
        public const int MAX_CLIP_NUMBER = 999;
        public const int CLIP_UNIT = 1000;

        const uint FNV_OFFSET_BASIS = 2166136261;
        const uint FNV_PRIME = 16777619;
        const char PATH_SEPARATOR = '/';
        const string LOG_TAG = "[AudioCatalog]";
        #endregion

        #region Public - Uid
        public static int ComposeUid(int catalogUid, int clipNumber) => catalogUid * CLIP_UNIT + clipNumber;

        public static int ToCatalogUid(int uid) => uid / CLIP_UNIT;

        public static int ToClipNumber(int uid) => uid % CLIP_UNIT;

        /// <summary> 디렉토리 GUID 로 카탈로그 UID 를 만든다. usedCatalogUids 에 있으면 다음 빈 번호를 쓴다. </summary>
        public static int CreateCatalogUid(string folderGuid, ISet<int> usedCatalogUids) {
            const int range = MAX_CATALOG_UID - MIN_CATALOG_UID + 1;
            int candidate = MIN_CATALOG_UID + (int)(_HashFnv1a(folderGuid) % range);
            for (int tried = 0; tried < range; tried++) {
                if (!usedCatalogUids.Contains(candidate)) return candidate;

                candidate = candidate == MAX_CATALOG_UID ? MIN_CATALOG_UID : candidate + 1;
            }

            throw new InvalidOperationException(
                $"{LOG_TAG} Every catalog uid between {MIN_CATALOG_UID} and {MAX_CATALOG_UID} is in use. Remove unused catalogs.");
        }
        #endregion

        #region Public - Validate
        /// <summary> 파일 이름이 열거형 멤버가 될 수 있는지 본다. 식별자 · 예약어 · 대소문자만 다른 중복. </summary>
        public static void ValidateNames(IReadOnlyList<(string AssetPath, string FileName)> clips, List<string> errors) {
            var firstPathByName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach ((string assetPath, string fileName) in clips) {
                if (!EnumGeneratorCore.IsValidIdentifier(fileName)) {
                    errors.Add($"{LOG_TAG} File name is not a valid C# identifier. path={assetPath}, name={fileName}. " +
                               $"Rename the file so it starts with a letter or '_' and uses only letters, digits and '_' (for example {EnumGeneratorCore.ToIdentifier(fileName)}).");
                    continue;
                }

                if (EnumGeneratorCore.IsCSharpKeyword(fileName)) {
                    errors.Add($"{LOG_TAG} File name is a C# keyword. path={assetPath}, name={fileName}. Rename the file (for example {fileName}_sfx).");
                    continue;
                }

                if (firstPathByName.TryGetValue(fileName, out string firstPath)) {
                    errors.Add($"{LOG_TAG} Duplicate audio file name (case-insensitive). name={fileName}, first={firstPath}, second={assetPath}. Rename one of the files.");
                    continue;
                }

                firstPathByName.Add(fileName, assetPath);
            }
        }

        /// <summary> 다른 카탈로그의 디렉토리가 이 디렉토리의 조상 · 자손 · 같은 폴더면 에러. </summary>
        public static void ValidateOverlap(
            string folderPath, IReadOnlyList<(string CatalogName, string FolderPath)> otherFolders, List<string> errors) {
            foreach ((string catalogName, string otherPath) in otherFolders) {
                if (!_IsSameOrInside(folderPath, otherPath) && !_IsSameOrInside(otherPath, folderPath)) continue;

                errors.Add($"{LOG_TAG} Catalog folders overlap. folder={folderPath}, other={otherPath} ({catalogName}). " +
                           "A catalog collects its folder and every subfolder, so one clip would get two uids. Pick folders that do not contain each other.");
            }
        }

        /// <summary> 스캔한 클립이 다른 카탈로그에도 있으면 경고한다. 의도한 이동인지는 Generate 가 사람에게 묻는다. </summary>
        public static void FindForeignClips(
            IReadOnlyList<(string ClipGuid, string AssetPath)> clips,
            IReadOnlyDictionary<string, (string CatalogName, int Uid)> otherEntriesByGuid,
            List<string> warnings) {
            foreach ((string clipGuid, string assetPath) in clips) {
                if (!otherEntriesByGuid.TryGetValue(clipGuid, out var owner)) continue;

                warnings.Add($"{LOG_TAG} Clip is also listed in another catalog. path={assetPath}, catalog={owner.CatalogName}, uid={owner.Uid}. " +
                             "If the move is intended, Generate will ask whether to move its enum member. Search that catalog again to retire the old uid.");
            }
        }
        #endregion

        #region Public - Number
        /// <summary>
        /// 클립 번호를 정한다. 기존 클립은 번호 유지, 참조가 끊긴 엔트리는 같은 이름의 새 클립에 다시 잇고,
        /// 나머지 새 클립은 lastClipNumber + 1, 빠진 클립은 퇴역. 결과는 UID 순. 에러가 있으면 false 이고 result 는 비어 있다.
        /// existing 의 ClipGuid 가 빈 문자열이면 참조가 끊긴 엔트리다.
        /// </summary>
        public static bool TryNumber(
            int catalogUid,
            int lastClipNumber,
            IReadOnlyList<(string ClipGuid, int Uid, string AssetPath, string Token)> existing,
            IReadOnlyList<(string ClipGuid, string AssetPath)> scanned,
            List<(string ClipGuid, int Uid, string AssetPath)> result,
            out int newLastClipNumber,
            List<string> errors,
            List<string> changes) {
            int errorCountBefore = errors.Count;
            newLastClipNumber = lastClipNumber;
            _ValidateExistingNumbers(catalogUid, existing, errors);
            if (errors.Count > errorCountBefore) return false;

            Dictionary<string, (int Uid, string AssetPath)> existingByGuid = existing
                .Where(item => !string.IsNullOrEmpty(item.ClipGuid))
                .ToDictionary(item => item.ClipGuid, item => (item.Uid, item.AssetPath));
            var brokenByToken = new Dictionary<string, (int Uid, string Token)>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in existing.Where(item => string.IsNullOrEmpty(item.ClipGuid))) brokenByToken[item.Token] = (item.Uid, item.Token);

            int last = Math.Max(lastClipNumber, existing.Select(item => ToClipNumber(item.Uid)).DefaultIfEmpty(0).Max());
            var numbered = new List<(string ClipGuid, int Uid, string AssetPath)>();
            var keptUids = new HashSet<int>();
            var pendingChanges = new List<string>();

            foreach ((string clipGuid, string assetPath) in scanned.OrderBy(item => item.AssetPath, StringComparer.Ordinal)) {
                if (existingByGuid.TryGetValue(clipGuid, out var kept)) {
                    numbered.Add((clipGuid, kept.Uid, assetPath));
                    keptUids.Add(kept.Uid);
                    if (kept.AssetPath != assetPath) pendingChanges.Add($"{LOG_TAG} Moved or renamed :: uid={kept.Uid}, {kept.AssetPath} -> {assetPath}");
                    continue;
                }

                if (brokenByToken.TryGetValue(Path.GetFileNameWithoutExtension(assetPath), out var broken) && keptUids.Add(broken.Uid)) {
                    numbered.Add((clipGuid, broken.Uid, assetPath));
                    pendingChanges.Add($"{LOG_TAG} Relinked :: uid={broken.Uid}, {broken.Token} -> {assetPath} (the clip reference was broken; same name, same number)");
                    continue;
                }

                last++;
                if (last > MAX_CLIP_NUMBER) {
                    errors.Add($"{LOG_TAG} Clip number exceeds {MAX_CLIP_NUMBER}. catalogUid={catalogUid}, clip={assetPath}. Split the folder into smaller catalogs.");
                    return false;
                }

                int uid = ComposeUid(catalogUid, last);
                numbered.Add((clipGuid, uid, assetPath));
                pendingChanges.Add($"{LOG_TAG} Added :: uid={uid}, {assetPath}");
            }

            foreach (var item in existing.OrderBy(item => item.Uid)) {
                if (!keptUids.Contains(item.Uid)) pendingChanges.Add($"{LOG_TAG} Retired :: uid={item.Uid}, {item.AssetPath} (the number is not reused)");
            }

            result.AddRange(numbered.OrderBy(item => item.Uid));
            changes.AddRange(pendingChanges);
            newLastClipNumber = last;
            return true;
        }
        #endregion

        #region Private
        // 옛 번호 (파일 이름 접두에서 온 6자리) 를 가진 카탈로그는 Search 하면 번호가 바뀐다. 이관에서 처리한다.
        private static void _ValidateExistingNumbers(
            int catalogUid, IReadOnlyList<(string ClipGuid, int Uid, string AssetPath, string Token)> existing, List<string> errors) {
            int legacyCount = existing.Count(item => ToCatalogUid(item.Uid) != catalogUid);
            if (legacyCount == 0) return;

            errors.Add($"{LOG_TAG} Catalog has {legacyCount} entry(s) with legacy uids (not {catalogUid}xxx). " +
                       "Searching would change stored uids and break references. Migrate this catalog with the one-time migration step instead.");
        }

        private static bool _IsSameOrInside(string path, string container) =>
            path == container || path.StartsWith(container + PATH_SEPARATOR, StringComparison.Ordinal);

        private static uint _HashFnv1a(string value) {
            uint hash = FNV_OFFSET_BASIS;
            foreach (char character in value) {
                hash ^= character;
                hash *= FNV_PRIME;
            }
            return hash;
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.03 끊긴 참조 재연결, 다른 카탈로그 소속은 경고로
 *
 * # 변경
 * - 참조가 끊긴 엔트리 (ClipGuid 빈 문자열) 와 같은 이름 (대소문자 무시) 의 새 클립은 번호를 유지하고 Relinked 로 남긴다.
 * - ValidateForeignClips 를 FindForeignClips 로 바꿨다. 에러가 아니라 경고다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-03): GUID 는 처음 번호를 정할 때 겹치지 않게 하는 도구다. 이미 만든 번호는 바꾸지 않는다.
 * - 클립을 다른 카탈로그로 옮기는 것은 의도일 수 있다. 바꿀지는 Generate 가 사람에게 묻는다.
 *
 * # 주의
 * - 재연결은 참조가 끊긴 엔트리에만 한다. 옛 클립이 살아 있는데 같은 이름의 다른 파일이 오면 새 번호를 준다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 AudioCatalogSearch.cs 베이스 코드 생성
 *
 * # 목적
 * - 오디오 UID 를 원장 없이 카탈로그 SO 가 직접 가지게 한다 (사용자 설계 2026-12-03). 이 클래스는 Search 의 계산부다.
 *
 * # 설계 결정
 * - 카탈로그 UID 는 디렉토리 GUID 해시 (FNV-1a) 로 처음 한 번 고르고 SO 에 저장한다. 폴더를 다시 만들어도 UID 는 그대로다.
 * - 클립 번호는 lastClipNumber + 1. 지운 번호를 다시 쓰지 않는다. 첫 번호는 경로 Ordinal 순.
 * - 범위 겹침, 다른 카탈로그 소속, 옛 번호 카탈로그는 멈춘다. 이 셋은 모두 저장된 UID 를 조용히 바꾸는 경우다.
 * - 에러 문구는 이전 원장 발급기 (AudioUidAllocator) 의 이름 검사 문구를 그대로 옮겼다.
 *
 * =============================================================================
 */
#endif
