#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 오디오 UID 원장을 갱신합니다. 에디터 전용입니다.
 *
 * 특징 / 지원기능 ::
 * + 루트 존재 · 포함 관계 검사, 루트 폴더 스캔, Addressables 주소 검사를 합니다.
 * + 번호 발급은 AudioUidAllocator 에 맡깁니다. 이전 uid 는 설정의 카탈로그에서 읽습니다.
 *
 * 주의사항 ::
 * + 기존 UID 가 바뀌는 변환 줄이 생기면 원장을 고치지 않고 멈춥니다. 변환표 저장 도구가 생기면 풀립니다.
 * + 실패하면 원장은 그대로입니다. 성공하면 설정 에셋을 저장합니다.
 *
 * 사용 ::
 * + UID 탭의 갱신 버튼과 열거형 생성 직전에 TryUpdate 를 부릅니다.
 * =========================================================
 */
#endif

using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using HAudio.Core;
#if HCUP_ADDRESSABLES
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
#endif

namespace HAudio.Editor {
    public static class AudioUidUpdater {
        #region Const
        const string LOG_TAG = "[AudioUid]";
        const string AUDIO_CLIP_FILTER = "t:AudioClip";
        const char PATH_SEPARATOR = '/';
        const string ROOT_FOLDER_PATH = "";
        #endregion

        #region Public
        /// <summary> 루트를 스캔해 원장을 갱신한다. 에러가 있거나 기존 UID 가 바뀌면 원장을 바꾸지 않고 false. </summary>
        public static bool TryUpdate(AudioAuthoringSettingsSO settings, List<string> errors, List<string> warnings) {
            int errorCountBefore = errors.Count;
            List<AudioUidRootRecord> roots = settings.UidRoots;
            string[] rootPaths = _ResolveRootPaths(roots, errors);
            _ValidateOverlap(rootPaths, errors);
            if (errors.Count > errorCountBefore) return false;

            Dictionary<string, int> legacyUidByGuid = _CollectLegacyUids(settings.Catalogs);
            var scansByRoot = new List<IReadOnlyList<AudioUidScanItem>>();
            foreach (string rootPath in rootPaths) scansByRoot.Add(_ScanRoot(rootPath, legacyUidByGuid, errors));
            if (errors.Count > errorCountBefore) return false;

            List<AudioUidRootRecord> trialRoots = roots.Select(_CloneRoot).ToList();
            var trialWarnings = new List<string>();
            var conversions = new List<AudioUidConversionRow>();
            if (!AudioUidAllocator.TryAllocate(trialRoots, scansByRoot, errors, trialWarnings, conversions)) return false;
            if (conversions.Count > 0) {
                _ReportBlockedConversions(conversions, errors);
                return false;
            }

            _CopyRoots(trialRoots, roots);
            warnings.AddRange(trialWarnings);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
            return true;
        }
        #endregion

        #region Private - Roots
        private static string[] _ResolveRootPaths(IReadOnlyList<AudioUidRootRecord> roots, List<string> errors) {
            var paths = new string[roots.Count];
            for (int k = 0; k < roots.Count; k++) {
                DefaultAsset folder = roots[k].Folder;
                string path = folder ? AssetDatabase.GetAssetPath(folder) : string.Empty;
                if (string.IsNullOrEmpty(path) || !AssetDatabase.IsValidFolder(path)) {
                    errors.Add($"{LOG_TAG} Root folder not found. index={k}, prefix={roots[k].Prefix}. " +
                               "Restore the folder or remove the root from AudioAuthoringSettings.");
                }
                paths[k] = path;
            }
            return paths;
        }

        private static void _ValidateOverlap(string[] rootPaths, List<string> errors) {
            for (int outer = 0; outer < rootPaths.Length; outer++) {
                for (int inner = 0; inner < rootPaths.Length; inner++) {
                    if (outer == inner || !_Contains(rootPaths[outer], rootPaths[inner])) continue;
                    // 같은 폴더가 두 번이면 한 번만 보고한다.
                    if (rootPaths[outer] == rootPaths[inner] && inner < outer) continue;

                    errors.Add($"{LOG_TAG} Roots overlap. outer={rootPaths[outer]}, inner={rootPaths[inner]}. " +
                               "Remove the inner root; the outer root already scans it.");
                }
            }
        }

        private static bool _Contains(string outerPath, string innerPath) {
            if (string.IsNullOrEmpty(outerPath) || string.IsNullOrEmpty(innerPath)) return false;

            return innerPath == outerPath || innerPath.StartsWith(outerPath + PATH_SEPARATOR, System.StringComparison.Ordinal);
        }
        #endregion

        #region Private - Scan
        // 이전 uid 는 카탈로그 엔트리에 있다. 같은 클립이 여러 카탈로그에 있으면 먼저 만난 값을 쓴다.
        private static Dictionary<string, int> _CollectLegacyUids(IReadOnlyList<AudioCatalogSO> catalogs) {
            var legacyUidByGuid = new Dictionary<string, int>();
            foreach (AudioCatalogSO catalog in catalogs) {
                if (!catalog) continue;

                foreach (AudioCatalogSO.Entry entry in catalog.Entries) {
                    if (entry == null || !entry.EditorClip) continue;

                    int uid = entry.Uid;
                    if (uid == 0 && !AudioCatalogSO.TryParseUid(entry.Token, out uid)) continue;
                    if (uid == 0) continue;

                    string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(entry.EditorClip));
                    if (!string.IsNullOrEmpty(guid)) legacyUidByGuid.TryAdd(guid, uid);
                }
            }
            return legacyUidByGuid;
        }

        private static List<AudioUidScanItem> _ScanRoot(string rootPath, Dictionary<string, int> legacyUidByGuid, List<string> errors) {
            var items = new List<AudioUidScanItem>();
            foreach (string clipGuid in AssetDatabase.FindAssets(AUDIO_CLIP_FILTER, new[] { rootPath })) {
                string clipPath = AssetDatabase.GUIDToAssetPath(clipGuid);
                string folderPath = clipPath.Substring(0, clipPath.LastIndexOf(PATH_SEPARATOR));
                string fileName = Path.GetFileNameWithoutExtension(clipPath);
                legacyUidByGuid.TryGetValue(clipGuid, out int legacyUid);

                _ValidateAddress(clipGuid, clipPath, fileName, errors);
                items.Add(new AudioUidScanItem(
                    clipGuid,
                    AssetDatabase.AssetPathToGUID(folderPath),
                    _ToRelativeFolder(rootPath, folderPath),
                    fileName,
                    legacyUid));
            }
            return items;
        }

        private static string _ToRelativeFolder(string rootPath, string folderPath) =>
            folderPath == rootPath ? ROOT_FOLDER_PATH : folderPath.Substring(rootPath.Length + 1);

        // 클립은 파일 이름으로 로드한다. 명시 등록된 주소만 본다 (폴더 등록의 암시 항목은 경로 주소라 제외).
        private static void _ValidateAddress(string clipGuid, string clipPath, string fileName, List<string> errors) {
#if HCUP_ADDRESSABLES
            AddressableAssetSettings addressables = AddressableAssetSettingsDefaultObject.Settings;
            if (addressables == null) return;

            AddressableAssetEntry entry = addressables.FindAssetEntry(clipGuid);
            if (entry == null || entry.address == fileName) return;

            errors.Add($"{LOG_TAG} Addressable address differs from the file name. path={clipPath}, address={entry.address}, expected={fileName}. " +
                       "Set the address to the file name; the clip loads by file name.");
#endif
        }
        #endregion

        #region Private - Commit
        private static AudioUidRootRecord _CloneRoot(AudioUidRootRecord root) {
            var clone = new AudioUidRootRecord(root.Folder, root.Prefix);
            clone.Clips.AddRange(root.Clips.Select(clip => clip.Clone()));
            return clone;
        }

        private static void _CopyRoots(IReadOnlyList<AudioUidRootRecord> sources, IReadOnlyList<AudioUidRootRecord> targets) {
            for (int k = 0; k < targets.Count; k++) {
                targets[k].Prefix = sources[k].Prefix;
                targets[k].Clips.Clear();
                targets[k].Clips.AddRange(sources[k].Clips);
            }
        }

        private static void _ReportBlockedConversions(IReadOnlyList<AudioUidConversionRow> conversions, List<string> errors) {
            errors.Add($"{LOG_TAG} Update would change {conversions.Count} stored uid(s), so the ledger was not changed. " +
                       "There is no uid conversion table yet to rewrite prefabs, scenes and assets. " +
                       "Revert the prefix change, or wait for the conversion table tool before migrating existing uids.");
            foreach (AudioUidConversionRow row in conversions) {
                errors.Add($"{LOG_TAG}   {row.OldUid} -> {row.NewUid} reason={row.Reason}, path={row.Path}");
            }
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.03 AudioUidUpdater.cs 베이스 코드 생성
 *
 * # 목적
 * - UID 탭과 열거형 생성이 같은 갱신 절차 (검사, 스캔, 발급, 저장) 를 쓰게 한다.
 *
 * # 설계 결정
 * - 발급은 원장 사본에 먼저 하고, 변환 줄이 없을 때만 실제 원장에 옮긴다. 발급기는 성공하면 바로 반영하기 때문이다.
 * - 변환 줄이 있으면 멈춘다 (사용자 결정 2026-12-03). 첫 발급 때만 나오는 이전 uid 변환 줄을 잃지 않기 위해서다.
 * - 주소 불일치는 생성 중단 (설계 Q13). Addressables 패키지는 HResource 를 거쳐 이미 필수라 Editor 참조만 더했다.
 *
 * =============================================================================
 */
#endif
