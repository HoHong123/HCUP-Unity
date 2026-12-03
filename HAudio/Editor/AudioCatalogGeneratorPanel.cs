#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 디렉토리 하나를 카탈로그 하나로 만드는 Search 탭 패널입니다.
 *
 * 특징 / 지원기능 ::
 * + Search: 디렉토리와 하위의 모든 AudioClip 을 모아 번호를 주고 카탈로그에 씁니다. 카탈로그가 없으면 출력 폴더에 만듭니다.
 * + 다시 Search 하면 최신 상태로 덮어쓰고, 추가 · 퇴역 · 이동 (이름 변경) 을 로그에 남깁니다.
 * + 결과 표: UID, 미리 듣기 (▶ ■), 클립, Token, Path, ResKey.
 *
 * 렌더 구성 ::
 * + SoundToolsWindow 의 "Catalog Generator" 탭이 Draw(owner) 를 부릅니다.
 *
 * 주의사항 ::
 * + 디렉토리 = 카탈로그입니다. 범위 겹침과 옛 번호 카탈로그는 Search 가 멈춥니다. 다른 카탈로그에도 있는 클립은 경고만 합니다.
 * + 참조가 끊긴 엔트리는 같은 이름의 클립에 다시 이어 번호를 유지합니다.
 * + 계산은 AudioCatalogSearch 가 합니다. 이 패널은 AssetDatabase 조회, 주소 검사, 카탈로그 쓰기, 화면만 맡습니다.
 * =========================================================
 */
#endif

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using HData.Formattable;
using HDiagnosis.Logger;
using HAudio.Core;
#if HCUP_ADDRESSABLES
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
#endif

namespace HAudio.Editor {
    [Serializable]
    public sealed class AudioCatalogGeneratorPanel {
        #region Const
        const string TITLE = "Audio Catalog Search";
        const string HELP_TEXT =
            "디렉토리와 하위의 모든 오디오 클립을 카탈로그 하나로 만듭니다. UID = [카탈로그 6자리][클립 3자리].\n" +
            "다시 Search 하면 기존 번호를 유지하고 새 클립에만 번호를 줍니다. 지운 번호는 다시 쓰지 않습니다.";
        const string AUDIO_CLIP_FILTER = "t:AudioClip";
        const string CATALOG_FILTER = "t:AudioCatalogSO";
        const string CATALOG_SEARCH_ROOT = "Assets";
        const string CATALOG_FILE_SUFFIX = "ACSO.asset";
        const string RESOURCES_ROOT = "Assets/Resources/";
        const string MISSING_FILE_LABEL = "(missing file)";
        const string UNDO_LABEL = "Search Audio Catalog";
        const string LOG_TAG = "[AudioCatalog]";
        const char PATH_SEPARATOR = '/';
        const char TSV_SEPARATOR = '\t';
        const float TABLE_HEIGHT = 320f;
        const float LOG_HEIGHT = 160f;
        const float SEARCH_BUTTON_HEIGHT = 28f;
        const float PLAY_BUTTON_WIDTH = 28f;
        const float UID_WIDTH = 90f;
        const float FIELD_LABEL_WIDTH = 48f;
        const float COPY_BUTTON_WIDTH = 110f;
        const float FIND_LABEL_WIDTH = 32f;
        const float SECTION_SPACE = 6f;
        #endregion

        #region Serialized
        // 조작 편의값만 창 상태로 남긴다. 결과는 카탈로그 에셋이 소유한다.
        [SerializeField]
        DefaultAsset sourceFolder;
        [SerializeField]
        DefaultAsset outputFolder;
        #endregion

        #region Runtime
        readonly List<string> logs = new();
        Vector2 panelScroll;
        Vector2 tableScroll;
        Vector2 logsScroll;
        string logsFind = string.Empty;
        [NonSerialized]
        EditorWindow host;
        [NonSerialized]
        AudioCatalogSO catalog;
        [NonSerialized]
        DefaultAsset catalogFolder;
        #endregion

        #region Public - Panel
        public void Draw(EditorWindow owner) {
            host = owner;
            using (var sv = new EditorGUILayout.ScrollViewScope(panelScroll)) {
                panelScroll = sv.scrollPosition;
                _DrawHeader();
                _DrawSettings();
                _DrawActions();
                _DrawTable();
                _DrawLogs();
            }
        }
        #endregion

        #region Private - Draw
        private void _DrawHeader() {
            EditorGUILayout.LabelField(TITLE, EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(HELP_TEXT, MessageType.Info);
            EditorGUILayout.Space(SECTION_SPACE);
        }

        private void _DrawSettings() {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox)) {
                sourceFolder = (DefaultAsset)EditorGUILayout.ObjectField("Source Folder", sourceFolder, typeof(DefaultAsset), false);
                outputFolder = (DefaultAsset)EditorGUILayout.ObjectField("Output Folder (new)", outputFolder, typeof(DefaultAsset), false);

                _SyncCatalog();
                using (new EditorGUI.DisabledScope(true)) {
                    EditorGUILayout.ObjectField("Catalog", catalog, typeof(AudioCatalogSO), false);
                }
                if (_IsFolder(sourceFolder) && catalog == null) {
                    EditorGUILayout.HelpBox($"이 디렉토리의 카탈로그가 없습니다. Search 하면 출력 폴더에 {_ToCatalogFileName(sourceFolder)} 를 만듭니다.", MessageType.None);
                }
            }
            EditorGUILayout.Space(SECTION_SPACE);
        }

        private void _DrawActions() {
            using (new EditorGUI.DisabledScope(!_IsFolder(sourceFolder))) {
                if (GUILayout.Button("Search", GUILayout.Height(SEARCH_BUTTON_HEIGHT))) _Search();
            }
            EditorGUILayout.Space(SECTION_SPACE);
        }

        private void _DrawTable() {
            using (new EditorGUILayout.HorizontalScope()) {
                EditorGUILayout.LabelField(catalog ? $"Entries ({catalog.Entries.Count}) uid={catalog.CatalogUid}" : "Entries", EditorStyles.boldLabel);
                using (new EditorGUI.DisabledScope(catalog == null)) {
                    if (GUILayout.Button("Copy TSV", GUILayout.Width(COPY_BUTTON_WIDTH))) EditorGUIUtility.systemCopyBuffer = _BuildTsv();
                }
            }

            if (catalog == null) return;

            using (var sv = new EditorGUILayout.ScrollViewScope(tableScroll, GUILayout.Height(TABLE_HEIGHT))) {
                tableScroll = sv.scrollPosition;
                foreach (AudioCatalogSO.Entry entry in catalog.Entries) {
                    if (entry != null) _DrawEntry(entry);
                }
            }
        }

        private void _DrawEntry(AudioCatalogSO.Entry entry) {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox)) {
                using (new EditorGUILayout.HorizontalScope()) {
                    EditorGUILayout.SelectableLabel(entry.Uid.ToString(), GUILayout.Width(UID_WIDTH), GUILayout.Height(EditorGUIUtility.singleLineHeight));
                    if (GUILayout.Button("▶", GUILayout.Width(PLAY_BUTTON_WIDTH))) _PlayPreview(entry.EditorClip);
                    if (GUILayout.Button("■", GUILayout.Width(PLAY_BUTTON_WIDTH))) _StopPreview();
                    using (new EditorGUI.DisabledScope(true)) {
                        EditorGUILayout.ObjectField(entry.EditorClip, typeof(AudioClip), false);
                    }
                }

                _DrawField("Token", entry.Token);
                _DrawField("Path", entry.Path);
                _DrawField("ResKey", AudioCatalogSO.BuildResourcesLoadKey(entry.Path, entry.Token));
            }
        }

        private void _DrawField(string label, string value) {
            using (new EditorGUILayout.HorizontalScope()) {
                EditorGUILayout.LabelField(label, GUILayout.Width(FIELD_LABEL_WIDTH));
                EditorGUILayout.SelectableLabel(value ?? string.Empty, EditorStyles.textField, GUILayout.Height(EditorGUIUtility.singleLineHeight));
            }
        }

        private void _DrawLogs() {
            EditorGUILayout.Space(SECTION_SPACE);
            EditorGUILayout.LabelField("Logs", EditorStyles.boldLabel);
            string text = string.Join(Environment.NewLine, logs);
            using (new EditorGUILayout.HorizontalScope()) {
                EditorGUILayout.LabelField("Find", GUILayout.Width(FIND_LABEL_WIDTH));
                logsFind = EditorGUILayout.TextField(logsFind);
                if (GUILayout.Button("Copy All", GUILayout.Width(COPY_BUTTON_WIDTH))) EditorGUIUtility.systemCopyBuffer = text;
                if (GUILayout.Button("Clear", GUILayout.Width(COPY_BUTTON_WIDTH))) logs.Clear();
            }

            using (var sv = new EditorGUILayout.ScrollViewScope(logsScroll, GUILayout.Height(LOG_HEIGHT))) {
                logsScroll = sv.scrollPosition;
                EditorGUILayout.TextArea(text.FilterText(logsFind), GUILayout.ExpandHeight(true));
            }
        }
        #endregion

        #region Private - Search
        private void _Search() {
            string folderPath = AssetDatabase.GetAssetPath(sourceFolder);
            var errors = new List<string>();
            var warnings = new List<string>();
            var changes = new List<string>();
            logs.Add($"[Search] Start :: {folderPath}");

            List<AudioCatalogSO> catalogs = _LoadAllCatalogs();
            AudioCatalogSO target = catalogs.FirstOrDefault(item => item.SourceFolder == sourceFolder);
            List<AudioCatalogSO> others = catalogs.Where(item => item != target).ToList();
            List<(string ClipGuid, string AssetPath, string FileName)> scanned = _ScanClips(folderPath);

            AudioCatalogSearch.ValidateOverlap(folderPath, _ToFolderList(others), errors);
            AudioCatalogSearch.ValidateNames(scanned.Select(item => (item.AssetPath, item.FileName)).ToList(), errors);
            AudioCatalogSearch.FindForeignClips(scanned.Select(item => (item.ClipGuid, item.AssetPath)).ToList(), _ToEntryOwners(others), warnings);
            _ValidateAddresses(scanned, errors);
            if (target == null && !_IsFolder(outputFolder)) {
                errors.Add($"{LOG_TAG} Output folder is empty. Set 'Output Folder (new)' to create the catalog for {folderPath}.");
            }
            if (errors.Count > 0) {
                _ReportFailure(errors);
                return;
            }

            int catalogUid = target && target.CatalogUid != 0
                ? target.CatalogUid
                : AudioCatalogSearch.CreateCatalogUid(AssetDatabase.AssetPathToGUID(folderPath), _ToUsedCatalogUids(others));
            var numbered = new List<(string ClipGuid, int Uid, string AssetPath)>();
            bool isNumbered = AudioCatalogSearch.TryNumber(
                catalogUid,
                target ? target.LastClipNumber : 0,
                _ToExistingEntries(target),
                scanned.Select(item => (item.ClipGuid, item.AssetPath)).ToList(),
                numbered,
                out int lastClipNumber,
                errors,
                changes);
            if (!isNumbered) {
                _ReportFailure(errors);
                return;
            }

            if (target == null && !_TryCreateCatalog(out target, errors)) {
                _ReportFailure(errors);
                return;
            }

            _WriteCatalog(target, catalogUid, lastClipNumber, numbered);
            catalog = target;
            catalogFolder = sourceFolder;
            AudioClipDropdownSource.Invalidate();

            logs.Add($"[Search] Done :: catalog={target.name}, catalogUid={catalogUid}, clips={numbered.Count}, changes={changes.Count}");
            logs.AddRange(changes.Count > 0 ? changes : new List<string> { "[Search] No changes." });
            logs.AddRange(warnings);
            _Repaint();
        }

        private List<(string ClipGuid, string AssetPath, string FileName)> _ScanClips(string folderPath) {
            var scanned = new List<(string ClipGuid, string AssetPath, string FileName)>();
            foreach (string clipGuid in AssetDatabase.FindAssets(AUDIO_CLIP_FILTER, new[] { folderPath })) {
                string assetPath = AssetDatabase.GUIDToAssetPath(clipGuid);
                scanned.Add((clipGuid, assetPath, Path.GetFileNameWithoutExtension(assetPath)));
            }
            return scanned;
        }

        // 클립은 파일 이름으로 로드한다. 명시 등록된 주소만 본다 (폴더 등록의 암시 항목은 경로 주소라 제외).
        private void _ValidateAddresses(IReadOnlyList<(string ClipGuid, string AssetPath, string FileName)> scanned, List<string> errors) {
#if HCUP_ADDRESSABLES
            AddressableAssetSettings addressables = AddressableAssetSettingsDefaultObject.Settings;
            if (addressables == null) return;

            foreach ((string clipGuid, string assetPath, string fileName) in scanned) {
                AddressableAssetEntry entry = addressables.FindAssetEntry(clipGuid);
                if (entry == null || entry.address == fileName) continue;

                errors.Add($"{LOG_TAG} Addressable address differs from the file name. path={assetPath}, address={entry.address}, expected={fileName}. " +
                           "Set the address to the file name; the clip loads by file name.");
            }
#endif
        }

        private bool _TryCreateCatalog(out AudioCatalogSO created, List<string> errors) {
            string assetPath = AssetDatabase.GetAssetPath(outputFolder) + PATH_SEPARATOR + _ToCatalogFileName(sourceFolder);
            created = null;
            if (AssetDatabase.LoadMainAssetAtPath(assetPath) != null) {
                errors.Add($"{LOG_TAG} An asset already exists at {assetPath} but is not bound to this folder. Rename or move it, or pick another output folder.");
                return false;
            }

            created = ScriptableObject.CreateInstance<AudioCatalogSO>();
            AssetDatabase.CreateAsset(created, assetPath);
            logs.Add($"[Search] Created :: {assetPath}");
            return true;
        }

        private void _WriteCatalog(
            AudioCatalogSO target, int catalogUid, int lastClipNumber, IReadOnlyList<(string ClipGuid, int Uid, string AssetPath)> numbered) {
            Undo.RecordObject(target, UNDO_LABEL);
            target.EditorClearEntries();
            foreach ((string _, int uid, string assetPath) in numbered) {
                target.EditorAddEntry(
                    _InferMajor(assetPath),
                    Path.GetFileNameWithoutExtension(assetPath),
                    _ToResourceFolderPath(assetPath),
                    AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath),
                    uid);
            }
            target.EditorSetIdentity(sourceFolder, catalogUid, lastClipNumber);
            EditorUtility.SetDirty(target);
            AssetDatabase.SaveAssetIfDirty(target);
        }

        private void _ReportFailure(List<string> errors) {
            logs.Add($"[Search] Failed :: {errors.Count} error(s). The catalog was not changed.");
            logs.AddRange(errors);
            _Repaint();
        }
        #endregion

        #region Private - Catalog Lookup
        private static List<AudioCatalogSO> _LoadAllCatalogs() =>
            AssetDatabase.FindAssets(CATALOG_FILTER, new[] { CATALOG_SEARCH_ROOT })
                .Select(guid => AssetDatabase.LoadAssetAtPath<AudioCatalogSO>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(item => item != null)
                .ToList();

        private static List<(string CatalogName, string FolderPath)> _ToFolderList(IEnumerable<AudioCatalogSO> catalogs) =>
            catalogs.Where(item => item.SourceFolder)
                .Select(item => (item.name, AssetDatabase.GetAssetPath(item.SourceFolder)))
                .ToList();

        private static HashSet<int> _ToUsedCatalogUids(IEnumerable<AudioCatalogSO> catalogs) =>
            new HashSet<int>(catalogs.Where(item => item.CatalogUid != 0).Select(item => item.CatalogUid));

        // 새 방식 카탈로그 (카탈로그 UID 있음) 의 클립만 본다. 옛 카탈로그는 이관에서 처리한다.
        private static Dictionary<string, (string CatalogName, int Uid)> _ToEntryOwners(IEnumerable<AudioCatalogSO> catalogs) {
            var owners = new Dictionary<string, (string CatalogName, int Uid)>();
            foreach (AudioCatalogSO other in catalogs.Where(item => item.CatalogUid != 0)) {
                foreach (AudioCatalogSO.Entry entry in other.Entries) {
                    string clipGuid = _ToClipGuid(entry);
                    if (!string.IsNullOrEmpty(clipGuid)) owners.TryAdd(clipGuid, (other.name, entry.Uid));
                }
            }
            return owners;
        }

        // 클립 참조가 끊긴 엔트리는 GUID 를 빈 문자열로 넘긴다. 같은 이름의 클립이 있으면 다시 이어지고, 없으면 퇴역한다.
        private static List<(string ClipGuid, int Uid, string AssetPath, string Token)> _ToExistingEntries(AudioCatalogSO target) {
            var existing = new List<(string ClipGuid, int Uid, string AssetPath, string Token)>();
            if (target == null) return existing;

            foreach (AudioCatalogSO.Entry entry in target.Entries) {
                if (entry == null) continue;

                string clipGuid = _ToClipGuid(entry);
                string assetPath = string.IsNullOrEmpty(clipGuid) ? $"{MISSING_FILE_LABEL} {entry.Token}" : AssetDatabase.GetAssetPath(entry.EditorClip);
                existing.Add((clipGuid, entry.Uid, assetPath, entry.Token));
            }
            return existing;
        }

        private static string _ToClipGuid(AudioCatalogSO.Entry entry) =>
            entry != null && entry.EditorClip ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(entry.EditorClip)) : string.Empty;

        private void _SyncCatalog() {
            if (catalogFolder == sourceFolder) return;

            catalogFolder = sourceFolder;
            catalog = sourceFolder ? _LoadAllCatalogs().FirstOrDefault(item => item.SourceFolder == sourceFolder) : null;
        }
        #endregion

        #region Private - Helpers
        private static bool _IsFolder(DefaultAsset folder) => folder && AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(folder));

        private static string _ToCatalogFileName(DefaultAsset folder) => folder.name + CATALOG_FILE_SUFFIX;

        private static string _ToResourceFolderPath(string assetPath) {
            if (!assetPath.StartsWith(RESOURCES_ROOT, StringComparison.OrdinalIgnoreCase)) return string.Empty;

            string relative = assetPath.Substring(RESOURCES_ROOT.Length);
            int separator = relative.LastIndexOf(PATH_SEPARATOR);
            return separator < 0 ? string.Empty : relative.Substring(0, separator);
        }

        // major 는 3단계에서 지운다 (사용자 결정 2026-12-03). 그때까지 경로로 추정한다.
        private static AudioMajorCategory _InferMajor(string assetPath) {
            string path = assetPath.ToLowerInvariant();
            if (path.Contains("/ui/")) return AudioMajorCategory.UI;
            if (path.Contains("/bgm/")) return AudioMajorCategory.BGM;
            if (path.Contains("/voice/")) return AudioMajorCategory.Voice;
            return AudioMajorCategory.SFX;
        }

        private string _BuildTsv() {
            var sb = new StringBuilder();
            sb.Append("Uid").Append(TSV_SEPARATOR).Append("Token").Append(TSV_SEPARATOR).Append("Path").Append(TSV_SEPARATOR).AppendLine("AssetPath");
            foreach (AudioCatalogSO.Entry entry in catalog.Entries) {
                if (entry == null) continue;

                string assetPath = entry.EditorClip ? AssetDatabase.GetAssetPath(entry.EditorClip) : string.Empty;
                sb.Append(entry.Uid).Append(TSV_SEPARATOR).Append(entry.Token).Append(TSV_SEPARATOR)
                    .Append(entry.Path).Append(TSV_SEPARATOR).AppendLine(assetPath);
            }
            return sb.ToString();
        }

        private static void _PlayPreview(AudioClip clip) {
            if (!clip) return;
            if (!EditorAudioPreview.CanUse) {
                HLogger.Warning($"{LOG_TAG} EditorAudioPreview is not available on this Unity version.");
                return;
            }
            EditorAudioPreview.Play(clip, loop: false, single: true);
        }

        private static void _StopPreview() {
            if (EditorAudioPreview.CanUse) EditorAudioPreview.StopAll();
        }

        private void _Repaint() {
            if (host != null) host.Repaint();
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.03 다른 카탈로그 소속은 경고, 끊긴 참조는 재연결
 *
 * # 변경
 * - 다른 카탈로그에도 있는 클립은 Search 를 멈추지 않고 로그에 경고한다 (AudioCatalogSearch.FindForeignClips).
 * - 기존 엔트리를 token 과 함께 넘기고, 참조가 끊긴 엔트리는 GUID 를 빈 문자열로 넘긴다. 재연결은 AudioCatalogSearch 가 한다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-03): 이미 만든 번호는 바꾸지 않는다. 카탈로그 사이 이동은 Generate 에서 사람이 정한다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 디렉토리 = 카탈로그 Search 패널로 재작성
 *
 * # 변경
 * - Root Folder · File Name · Policy · Extra Clips · Scan · Generate 를 지우고 Source Folder + Search 하나로 바꿨다.
 * - 카탈로그는 디렉토리로 찾는다 (SourceFolder). 없으면 출력 폴더에 {폴더이름}ACSO.asset 을 만든다.
 * - 결과 표는 Catalogs 탭과 같은 형태 (▶ ■, Token, Path, ResKey) 에 UID 를 더했다.
 *
 * # 이유
 * - 사용자 설계 (2026-12-03): 카탈로그 SO 가 UID 의 정본이다. Extra Clips 와 Policy 칸은 지운다 (사용자 결정).
 *
 * # 주의
 * - 옛 카탈로그 (카탈로그 UID 없음, 6자리 uid) 를 Search 하면 번호가 바뀌어 멈춘다. 일회성 이관에서 처리한다.
 * - major 는 경로로 추정한다. 3단계에서 지운다.
 *
 * =============================================================================
 */
#endif
