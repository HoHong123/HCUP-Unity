#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 디렉토리 목록과 Extra Clips 로 카탈로그 하나를 만들거나 고치는 Search 탭 패널입니다.
 *
 * 특징 / 지원기능 ::
 * + Catalog 칸: 비어 있으면 새로 만들고, Search 에 성공하면 만든 카탈로그로 채워집니다. 기존 카탈로그를 넣으면 내용을 보여 주고 폴더 · Extra Clips 를 더해 고칩니다.
 * + Search: Source Folders (각각 하위 포함) 의 모든 AudioClip 과 Extra Clips 를 카탈로그에 씁니다. uid = 파일 이름의 해시.
 * + Extra Clips: 디렉토리 밖의 특정 파일. 폴더 없이 이 목록만으로도 카탈로그를 만들 수 있고, 여러 카탈로그가 같은 클립을 쓸 수 있습니다.
 * + 다시 Search 하면 최신 상태로 덮어쓰고, 추가 · 제거 · 경로 변경을 로그에 남깁니다.
 * + 엔트리에는 클립 참조 (GUID) 와 Resources 경로를 씁니다. 이름은 저장하지 않고 참조가 가리키는 파일 이름을 보여 줍니다.
 * + 결과 표: UID, 미리 듣기 (▶ ■), 클립, Name, Path, Ref (GUID). 참조가 빈 엔트리 수를 경고합니다.
 *
 * 렌더 구성 ::
 * + SoundToolsWindow 의 "Catalog Generator" 탭이 Draw(owner) 를 부릅니다.
 *
 * 주의사항 ::
 * + 디렉토리를 쓰면 범위 겹침을 막습니다. 이름 규칙 위반, 해시 겹침, GUID 키를 카탈로그에 넣지 않는 Addressables 그룹도 Search 가 멈춥니다. 다른 카탈로그에도 있는 이름은 경고만 합니다.
 * + 이름이 곧 식별자입니다. 파일 이름을 바꾸면 다른 클립이 됩니다. Addressables 주소는 파일 이름과 같지 않아도 됩니다.
 * + 계산은 AudioCatalogSearch 가 합니다. 이 패널은 AssetDatabase 조회, 로드 참조 검사, 카탈로그 쓰기, 화면만 맡습니다.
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
using HUtil.Editor.EnumGenerator;
#if HCUP_ADDRESSABLES
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
#endif

namespace HAudio.Editor {
    [Serializable]
    public sealed class AudioCatalogGeneratorPanel {
        #region Const
        const string TITLE = "Audio Catalog Search";
        const string HELP_TEXT =
            "디렉토리 (선택) 하위의 모든 오디오 클립과 Extra Clips 를 카탈로그 하나로 만듭니다. 파일 이름이 식별자이고 uid 는 이름의 해시입니다.\n" +
            "다시 Search 하면 최신 상태로 덮어쓰고 바뀐 점을 로그에 남깁니다. 파일 이름을 바꾸면 다른 클립이 됩니다.";
        const string AUDIO_CLIP_FILTER = "t:AudioClip";
        const string CATALOG_FILTER = "t:AudioCatalogSO";
        const string CATALOG_SEARCH_ROOT = "Assets";
        const string DEFAULT_CATALOG_SUFFIX = "ACSO";
        const string REMOVAL_DIALOG_TITLE = "Audio Catalog - 엔트리 제거 확인";
        const int REMOVAL_LIST_LIMIT = 15;
        const string ASSET_EXTENSION = ".asset";
        const float REMOVE_BUTTON_WIDTH = 22f;
        const float LIST_BUTTON_WIDTH = 110f;
        const string RESOURCES_ROOT = "Assets/Resources/";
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
        // 편집 중인 값만 창 상태로 남긴다. Search 하면 카탈로그 에셋에 기록된다.
        [SerializeField]
        AudioCatalogSO catalog;
        [SerializeField]
        List<DefaultAsset> sourceFolders = new();
        [SerializeField]
        List<AudioClip> extraClips = new();
        [SerializeField]
        DefaultAsset outputFolder;
        [SerializeField]
        string newCatalogName = string.Empty;
        #endregion

        #region Runtime
        readonly List<string> logs = new();
        Vector2 panelScroll;
        Vector2 tableScroll;
        Vector2 logsScroll;
        string logsFind = string.Empty;
        [NonSerialized]
        EditorWindow host;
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
                EditorGUI.BeginChangeCheck();
                var pickedCatalog = (AudioCatalogSO)EditorGUILayout.ObjectField("Catalog", catalog, typeof(AudioCatalogSO), false);
                if (EditorGUI.EndChangeCheck()) _SelectCatalog(pickedCatalog);

                if (catalog == null) {
                    outputFolder = (DefaultAsset)EditorGUILayout.ObjectField("Output Folder (new)", outputFolder, typeof(DefaultAsset), false);
                    newCatalogName = EditorGUILayout.TextField("New Catalog Name", newCatalogName);
                    EditorGUILayout.HelpBox("비어 있으면 Search 할 때 출력 폴더에 새 카탈로그를 만들고 이 칸을 채웁니다. 기존 카탈로그를 넣으면 그 카탈로그를 고칩니다.", MessageType.None);
                }
            }
            EditorGUILayout.Space(SECTION_SPACE);
            _DrawSourceFolders();
            _DrawExtraClips();
        }

        private void _DrawSourceFolders() {
            EditorGUILayout.LabelField("Source Folders (각각 하위 포함)", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox)) {
                using (new EditorGUILayout.HorizontalScope()) {
                    if (GUILayout.Button("+ Add", GUILayout.Width(LIST_BUTTON_WIDTH))) sourceFolders.Add(null);
                    if (GUILayout.Button("Clear", GUILayout.Width(LIST_BUTTON_WIDTH))) sourceFolders.Clear();
                }

                int removeIndex = -1;
                for (int k = 0; k < sourceFolders.Count; k++) {
                    using (new EditorGUILayout.HorizontalScope()) {
                        EditorGUI.BeginChangeCheck();
                        sourceFolders[k] = (DefaultAsset)EditorGUILayout.ObjectField(sourceFolders[k], typeof(DefaultAsset), false);
                        if (EditorGUI.EndChangeCheck()) _FillDefaultName(sourceFolders[k]);
                        if (GUILayout.Button("-", GUILayout.Width(REMOVE_BUTTON_WIDTH))) removeIndex = k;
                    }
                }
                if (removeIndex >= 0) sourceFolders.RemoveAt(removeIndex);
            }
            EditorGUILayout.Space(SECTION_SPACE);
        }

        private void _DrawExtraClips() {
            EditorGUILayout.LabelField("Extra Clips (디렉토리 밖 클립)", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox)) {
                using (new EditorGUILayout.HorizontalScope()) {
                    if (GUILayout.Button("+ Add", GUILayout.Width(LIST_BUTTON_WIDTH))) extraClips.Add(null);
                    if (GUILayout.Button("Clear", GUILayout.Width(LIST_BUTTON_WIDTH))) extraClips.Clear();
                }

                int removeIndex = -1;
                for (int k = 0; k < extraClips.Count; k++) {
                    using (new EditorGUILayout.HorizontalScope()) {
                        extraClips[k] = (AudioClip)EditorGUILayout.ObjectField(extraClips[k], typeof(AudioClip), false);
                        if (GUILayout.Button("-", GUILayout.Width(REMOVE_BUTTON_WIDTH))) removeIndex = k;
                    }
                }
                if (removeIndex >= 0) extraClips.RemoveAt(removeIndex);
            }
            EditorGUILayout.Space(SECTION_SPACE);
        }

        private void _DrawActions() {
            bool hasSource = sourceFolders.Any(_IsFolder) || extraClips.Any(clip => clip);
            bool hasTarget = catalog != null || (_IsFolder(outputFolder) && !string.IsNullOrWhiteSpace(newCatalogName));
            using (new EditorGUI.DisabledScope(!hasSource || !hasTarget)) {
                if (GUILayout.Button("Search", GUILayout.Height(SEARCH_BUTTON_HEIGHT))) _Search();
            }
            EditorGUILayout.Space(SECTION_SPACE);
        }

        private void _DrawTable() {
            using (new EditorGUILayout.HorizontalScope()) {
                EditorGUILayout.LabelField(catalog ? $"Entries ({catalog.Entries.Count})" : "Entries", EditorStyles.boldLabel);
                using (new EditorGUI.DisabledScope(catalog == null)) {
                    if (GUILayout.Button("Copy TSV", GUILayout.Width(COPY_BUTTON_WIDTH))) EditorGUIUtility.systemCopyBuffer = _BuildTsv();
                }
            }

            if (catalog == null) return;

            int emptyReferenceCount = catalog.Entries.Count(entry => entry != null && entry.EditorClipAssetPath.Length == 0);
            if (emptyReferenceCount > 0) {
                EditorGUILayout.HelpBox($"{emptyReferenceCount}개 엔트리의 클립 참조가 비었거나 에셋이 없습니다. Addressable 모드에서 로드되지 않습니다. Search 를 다시 하세요.", MessageType.Warning);
            }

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

                _DrawField("Name", entry.EditorClipName);
                _DrawField("Path", entry.Path);
                _DrawField("Ref", entry.EditorClipGuid);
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
            List<string> folderPaths = sourceFolders.Where(_IsFolder).Select(AssetDatabase.GetAssetPath).Distinct(StringComparer.Ordinal).ToList();
            var errors = new List<string>();
            var warnings = new List<string>();
            var changes = new List<string>();
            logs.Add($"[Search] Start :: catalog={(catalog ? catalog.name : newCatalogName)}, folders={(folderPaths.Count > 0 ? string.Join(", ", folderPaths) : "(none)")}, extras={extraClips.Count(clip => clip)}");

            AudioCatalogSO target = catalog;
            List<AudioCatalogSO> others = _LoadAllCatalogs().Where(item => item != target).ToList();
            List<(string ClipGuid, string AssetPath, string FileName)> scanned = _CollectClips(folderPaths);

            List<(string CatalogName, string FolderPath)> otherFolders = _ToFolderList(others);
            foreach (string folderPath in folderPaths) AudioCatalogSearch.ValidateOverlap(folderPath, otherFolders, errors);
            AudioCatalogSearch.ValidateNames(scanned.Select(item => (item.AssetPath, item.FileName)).ToList(), errors);
            AudioCatalogSearch.ValidateUids(scanned.Select(item => (item.FileName, AudioCatalogSearch.ToUid(item.FileName))).ToList(), errors);
            AudioCatalogSearch.FindForeignNames(scanned.Select(item => (item.FileName, item.AssetPath)).ToList(), _ToCatalogByName(others), warnings);
            _ValidateLoadReferences(scanned, errors, warnings);
            _ValidateCatalogName(target != null ? target.name : newCatalogName.Trim(), others, errors);
            if (target == null) _ValidateNewCatalog(errors);
            if (errors.Count > 0) {
                _ReportFailure(errors);
                return;
            }

            List<(string Name, string AssetPath)> previous = _ToPreviousEntries(target);
            List<string> staleEntries = _ToStaleEntries(target);
            List<(string Name, string AssetPath)> current = scanned.Select(item => (item.FileName, item.AssetPath)).ToList();
            List<string> removedNames = AudioCatalogSearch.FindRemovedNames(previous, current);
            removedNames.AddRange(staleEntries);
            if (!_ConfirmRemovals(removedNames)) {
                logs.Add("[Search] Cancelled :: the catalog was not changed.");
                _Repaint();
                return;
            }

            AudioCatalogSearch.Diff(previous, current, changes);
            changes.AddRange(staleEntries.Select(stale => $"{LOG_TAG} Removed :: {stale}"));
            if (target == null && !_TryCreateCatalog(out target, errors)) {
                _ReportFailure(errors);
                return;
            }

            _WriteCatalog(target, scanned);
            catalog = target;
            AudioClipDropdownSource.Invalidate();

            logs.Add($"[Search] Done :: catalog={target.name}, clips={scanned.Count}, changes={changes.Count}");
            logs.AddRange(changes.Count > 0 ? changes : new List<string> { "[Search] No changes." });
            logs.AddRange(warnings);
            _Repaint();
        }

        // 폴더 스캔 + Extra Clips. 같은 클립 (GUID) 은 한 번만 넣는다 (폴더끼리 겹쳐도 한 번).
        private List<(string ClipGuid, string AssetPath, string FileName)> _CollectClips(IReadOnlyList<string> folderPaths) {
            var clipGuids = new List<string>();
            if (folderPaths.Count > 0) clipGuids.AddRange(AssetDatabase.FindAssets(AUDIO_CLIP_FILTER, folderPaths.ToArray()));
            foreach (AudioClip clip in extraClips) {
                if (clip) clipGuids.Add(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(clip)));
            }

            var collected = new List<(string ClipGuid, string AssetPath, string FileName)>();
            foreach (string clipGuid in clipGuids.Distinct(StringComparer.Ordinal)) {
                string assetPath = AssetDatabase.GUIDToAssetPath(clipGuid);
                collected.Add((clipGuid, assetPath, Path.GetFileNameWithoutExtension(assetPath)));
            }
            return collected;
        }

        // Addressable 모드는 클립 참조의 GUID 로 로드한다. 주소는 무엇이든 된다.
        // 참조 GUID 가 비면 에러. Addressables 에 없거나 번들 그룹이 아니면 경고 (Resources 모드는 로드된다).
        // 번들 그룹이 GUID 를 카탈로그에 넣지 않으면 GUID 키가 없어 로드가 실패하므로 에러.
        private void _ValidateLoadReferences(
            IReadOnlyList<(string ClipGuid, string AssetPath, string FileName)> scanned, List<string> errors, List<string> warnings) {
            foreach ((string clipGuid, string assetPath, string _) in scanned) {
                if (!string.IsNullOrEmpty(clipGuid)) continue;

                errors.Add($"{LOG_TAG} Clip has no asset GUID, so the clip reference would be empty. path={assetPath}. Reimport the clip and search again.");
            }
#if HCUP_ADDRESSABLES
            AddressableAssetSettings addressables = AddressableAssetSettingsDefaultObject.Settings;
            if (addressables == null) {
                warnings.Add($"{LOG_TAG} Addressables settings were not found, so Addressables entries were not checked. Create the settings before using Addressable load mode.");
                return;
            }

            foreach ((string clipGuid, string assetPath, string _) in scanned) {
                if (string.IsNullOrEmpty(clipGuid)) continue;

                AddressableAssetEntry entry = addressables.FindAssetEntry(clipGuid, true);
                if (entry == null) {
                    warnings.Add($"{LOG_TAG} Clip is not in Addressables. path={assetPath}. " +
                                 "Addressable load mode loads it by its GUID, so add it to a bundled group (any address).");
                    continue;
                }

                BundledAssetGroupSchema schema = entry.parentGroup != null ? entry.parentGroup.GetSchema<BundledAssetGroupSchema>() : null;
                if (schema == null) {
                    warnings.Add($"{LOG_TAG} Clip's Addressables group does not build bundles. path={assetPath}, group={entry.parentGroup?.Name}. " +
                                 "Addressable load mode cannot load it by GUID; move it to a bundled group.");
                    continue;
                }
                if (schema.IncludeGUIDInCatalog) continue;

                errors.Add($"{LOG_TAG} Clip's Addressables group does not include GUIDs in the catalog. path={assetPath}, group={entry.parentGroup.Name}. " +
                           "Turn on 'Include GUIDs in Catalog' for the group; the clip loads by its GUID.");
            }
#endif
        }

        // 새 카탈로그 이름은 #region 이름이 된다. region 단계 구분 문자는 쓸 수 없다.
        private void _ValidateNewCatalog(List<string> errors) {
            if (!_IsFolder(outputFolder)) errors.Add($"{LOG_TAG} Output folder is empty. Set 'Output Folder (new)' to create a catalog.");
            if (string.IsNullOrWhiteSpace(newCatalogName)) {
                errors.Add($"{LOG_TAG} New catalog name is empty. Set 'New Catalog Name'.");
                return;
            }
            if (newCatalogName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) {
                errors.Add($"{LOG_TAG} New catalog name has characters a file name cannot use. name={newCatalogName}. Use letters, digits and '_'.");
            }
        }

        // 카탈로그 이름은 열거형 #region 키다. 프로젝트에서 유일해야 하고, 앞뒤 공백과 region 구분 문자를 쓸 수 없다.
        private static void _ValidateCatalogName(string name, IEnumerable<AudioCatalogSO> others, List<string> errors) {
            if (string.IsNullOrEmpty(name)) return;

            if (others.Any(item => item.name == name)) {
                errors.Add($"{LOG_TAG} Another catalog already uses this name. name={name}. The name is the enum #region key; pick a unique name.");
            }
            if (name.IndexOf(EnumGeneratorMember.GROUP_SEPARATOR) >= 0) {
                errors.Add($"{LOG_TAG} Catalog name contains '{EnumGeneratorMember.GROUP_SEPARATOR}'. name={name}. Remove it; the name becomes the enum #region label.");
            }
        }

        // 기존 엔트리가 빠지면 쓰기 전에 묻는다. 오래된 목록이나 빠뜨린 폴더로 덮어쓰는 실수를 막는다.
        private static bool _ConfirmRemovals(List<string> removedNames) {
            if (removedNames.Count == 0) return true;

            var message = new StringBuilder();
            message.AppendLine($"이번 Search 로 카탈로그에서 {removedNames.Count}개 엔트리가 빠집니다. 열거형을 다시 생성하면 그 멤버도 빠집니다.");
            message.AppendLine();
            foreach (string name in removedNames.Take(REMOVAL_LIST_LIMIT)) message.AppendLine(name);
            if (removedNames.Count > REMOVAL_LIST_LIMIT) message.AppendLine($"... 외 {removedNames.Count - REMOVAL_LIST_LIMIT}개");
            return EditorUtility.DisplayDialog(REMOVAL_DIALOG_TITLE, message.ToString(), "진행", "취소");
        }

        private bool _TryCreateCatalog(out AudioCatalogSO created, List<string> errors) {
            string assetPath = AssetDatabase.GetAssetPath(outputFolder) + PATH_SEPARATOR + newCatalogName.Trim() + ASSET_EXTENSION;
            created = null;
            if (AssetDatabase.LoadMainAssetAtPath(assetPath) != null) {
                errors.Add($"{LOG_TAG} An asset already exists at {assetPath}. Pick it in the Catalog field, or use another name.");
                return false;
            }

            created = ScriptableObject.CreateInstance<AudioCatalogSO>();
            AssetDatabase.CreateAsset(created, assetPath);
            if (!AssetDatabase.Contains(created)) {
                errors.Add($"{LOG_TAG} Could not create the catalog asset. path={assetPath}. Check the name and the output folder.");
                UnityEngine.Object.DestroyImmediate(created);
                created = null;
                return false;
            }

            logs.Add($"[Search] Created :: {assetPath}");
            return true;
        }

        // 경로 순으로 쓴다. uid 는 파일 이름의 해시, 클립 참조는 스캔한 GUID, path 는 Resources 로드 경로다.
        private void _WriteCatalog(AudioCatalogSO target, IReadOnlyList<(string ClipGuid, string AssetPath, string FileName)> scanned) {
            Undo.RecordObject(target, UNDO_LABEL);
            target.EditorClearEntries();
            foreach ((string clipGuid, string assetPath, string fileName) in scanned.OrderBy(item => item.AssetPath, StringComparer.Ordinal)) {
                target.EditorAddEntry(
                    _InferMajor(assetPath),
                    _ToResourcesLoadPath(assetPath),
                    clipGuid,
                    AudioCatalogSearch.ToUid(fileName));
            }
            target.EditorSetSourceFolders(sourceFolders.Where(_IsFolder));
            target.EditorSetExtraClips(extraClips);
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
            catalogs.SelectMany(item => item.SourceFolders.Where(folder => folder).Select(folder => (item.name, AssetDatabase.GetAssetPath(folder))))
                .ToList();

        // 다른 카탈로그 엔트리의 이름 -> 카탈로그 이름. 먼저 만난 쪽을 남긴다.
        private static Dictionary<string, string> _ToCatalogByName(IEnumerable<AudioCatalogSO> catalogs) {
            var owners = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (AudioCatalogSO other in catalogs) {
                foreach (AudioCatalogSO.Entry entry in other.Entries) {
                    if (entry == null) continue;

                    string name = entry.EditorClipName;
                    if (!string.IsNullOrEmpty(name)) owners.TryAdd(name, other.name);
                }
            }
            return owners;
        }

        // 이름은 저장하지 않으므로 참조가 가리키는 파일 이름을 쓴다. uid 가 그 이름의 해시인 엔트리만 넣는다.
        private static List<(string Name, string AssetPath)> _ToPreviousEntries(AudioCatalogSO target) {
            var previous = new List<(string Name, string AssetPath)>();
            if (target == null) return previous;

            foreach (AudioCatalogSO.Entry entry in target.Entries) {
                if (entry == null || _IsStale(entry)) continue;

                previous.Add((entry.EditorClipName, entry.EditorClipAssetPath));
            }
            return previous;
        }

        // 참조가 비었거나 파일 이름이 바뀌어 uid 가 이름의 해시와 다른 엔트리. Search 가 덮어쓰면 그 uid 가 빠진다.
        private static List<string> _ToStaleEntries(AudioCatalogSO target) {
            var stale = new List<string>();
            if (target == null) return stale;

            foreach (AudioCatalogSO.Entry entry in target.Entries) {
                if (entry == null || !_IsStale(entry)) continue;

                string name = entry.EditorClipName;
                stale.Add(string.IsNullOrEmpty(name)
                    ? $"uid={entry.Uid} (clip reference empty or asset missing)"
                    : $"uid={entry.Uid} (file renamed, now {name} uid={AudioCatalogSearch.ToUid(name)})");
            }
            return stale;
        }

        private static bool _IsStale(AudioCatalogSO.Entry entry) {
            string name = entry.EditorClipName;
            return string.IsNullOrEmpty(name) || entry.Uid != AudioCatalogSearch.ToUid(name);
        }

        // 카탈로그를 고르면 그 카탈로그의 폴더와 Extra Clips 를 불러온다.
        private void _SelectCatalog(AudioCatalogSO picked) {
            catalog = picked;
            if (picked == null) return;

            sourceFolders = new List<DefaultAsset>(picked.SourceFolders);
            extraClips = new List<AudioClip>(picked.ExtraClips);
        }

        // 새 카탈로그 이름이 비어 있으면 처음 고른 폴더 이름으로 채운다. 카탈로그를 고치는 중이면 건드리지 않는다.
        private void _FillDefaultName(DefaultAsset folder) {
            if (catalog != null || folder == null || !string.IsNullOrWhiteSpace(newCatalogName)) return;

            newCatalogName = folder.name + DEFAULT_CATALOG_SUFFIX;
        }
        #endregion

        #region Private - Helpers
        private static bool _IsFolder(DefaultAsset folder) => folder && AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(folder));

        // Resources 모드 로드 경로 (Resources 기준, 확장자 없음). "Assets/Resources/UI/Click.wav" -> "UI/Click". Resources 밖이면 빈 문자열.
        private static string _ToResourcesLoadPath(string assetPath) {
            if (!assetPath.StartsWith(RESOURCES_ROOT, StringComparison.OrdinalIgnoreCase)) return string.Empty;

            string relative = assetPath.Substring(RESOURCES_ROOT.Length);
            string directory = Path.GetDirectoryName(relative)?.Replace('\\', PATH_SEPARATOR) ?? string.Empty;
            string fileName = Path.GetFileNameWithoutExtension(relative);
            return directory.Length > 0 ? directory + PATH_SEPARATOR + fileName : fileName;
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
            sb.Append("Uid").Append(TSV_SEPARATOR).Append("Name").Append(TSV_SEPARATOR).Append("Path").Append(TSV_SEPARATOR)
                .Append("Guid").Append(TSV_SEPARATOR).AppendLine("AssetPath");
            foreach (AudioCatalogSO.Entry entry in catalog.Entries) {
                if (entry == null) continue;

                sb.Append(entry.Uid).Append(TSV_SEPARATOR).Append(entry.EditorClipName).Append(TSV_SEPARATOR)
                    .Append(entry.Path).Append(TSV_SEPARATOR).Append(entry.EditorClipGuid).Append(TSV_SEPARATOR)
                    .AppendLine(entry.EditorClipAssetPath);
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
 * @Jason - PKH 2026.12.10 클립 참조 (GUID) 쓰기, 주소 = 파일 이름 검사 제거
 *
 * # 변경
 * - _WriteCatalog 가 스캔한 클립 GUID 로 엔트리 참조를 채운다. token 은 쓰지 않는다. path 는 Resources 전체 로드 경로 (_ToResourcesLoadPath) 다.
 * - _ValidateAddresses (주소 = 파일 이름 에러) 를 _ValidateLoadReferences 로 바꿨다. GUID 없음 · GUID 미포함 번들 그룹은 에러, Addressables 미등록 · 비번들 그룹은 경고.
 * - 결과 표 Token · ResKey 열을 Name (참조 파일 이름) · Ref (GUID) 로 바꿨다. 참조가 빈 엔트리 수를 경고한다. TSV 에 Guid 열을 더했다.
 * - 이전 엔트리 이름은 참조 파일 이름이다. 참조가 비었거나 이름이 바뀌어 uid 가 맞지 않는 엔트리는 제거 확인 창과 변경 로그에 uid 로 보인다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-10): 카탈로그는 AssetReference 로 클립을 가리키고 token 을 저장하지 않는다. Addressables 주소를 파일 이름과 맞출 필요가 없다.
 *
 * # 주의
 * - Addressables 미등록 클립은 경고만 한다 (2026-12-04 V8 결정 유지). Addressable 모드에서는 그 클립이 로드되지 않는다.
 * - FindAssetEntry(guid, true) 로 폴더 등록의 암시 항목도 본다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.04 검증 반영
 *
 * # 변경
 * - 기존 엔트리가 빠지면 쓰기 전에 확인 창 (진행 / 취소).
 * - 카탈로그 이름은 프로젝트에서 유일해야 하고 '|' 를 쓸 수 없다. 새 이름의 파일 이름 금지 문자도 막는다.
 * - Addressables 에 명시 등록되지 않은 클립은 경고. 새 카탈로그 생성 실패 (AssetDatabase.Contains) 를 확인한다.
 *
 * # 이유
 * - 리뷰어 3명 검증 (2026-12-04) 의 V2 · V4 · V8 · V9. 사용자 승인.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 Source Folders 목록, 편집 중 카탈로그 고정
 *
 * # 변경
 * - Source Folder (하나) 를 Source Folders (목록, + Add / Clear / -) 로 바꿨다. 폴더마다 다른 카탈로그 폴더와 겹침을 검사한다.
 * - 폴더를 골라도 Catalog 칸이 다른 카탈로그로 바뀌지 않는다 (_SelectFolder 삭제). 다른 카탈로그와 겹치면 Search 가 알린다.
 * - Catalog 칸 안내 문구: 비어 있으면 새로 만들고 채움, 기존 카탈로그를 넣으면 그것을 고침.
 *
 * # 이유
 * - 사용자 결정 (2026-12-03): 결과 SO 칸은 기본 비어 있고, 생성하면 채워지며, 기존 SO 를 넣어 폴더 · Extra Clips 를 더해 고친다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 Extra Clips 와 카탈로그 직접 선택
 *
 * # 변경
 * - Catalog 칸을 직접 고른다. 고르면 그 카탈로그의 Source Folder 와 Extra Clips 를 불러온다. 폴더를 고르면 묶인 카탈로그로 바뀐다.
 * - Source Folder 는 선택이다. Extra Clips (디렉토리 밖 특정 파일) 만으로도 카탈로그를 만든다. 새 카탈로그는 출력 폴더 + 이름.
 * - Search 는 폴더 스캔과 Extra Clips 를 합치고 같은 GUID 는 한 번만 넣는다. Extra Clips 는 카탈로그에 기록한다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-03): 여러 카탈로그가 같은 클립을 쓸 수 있다 (몬스터 공통 공격음). 폴더 전체가 아닌 특정 파일만 필요할 수 있다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 uid 를 이름의 해시로
 *
 * # 변경
 * - 카탈로그 UID · 클립 번호 · 재연결을 지웠다. 엔트리 uid = AudioCatalogSearch.ToUid(파일 이름). 해시 겹침은 Search 가 멈춘다.
 * - 다른 카탈로그 소속은 GUID 대신 이름으로 찾아 경고한다. 변경 로그는 이름 기준 (Added / Moved / Removed).
 *
 * # 이유
 * - 사용자 결정 (2026-12-03): 열거형 이름이 UID 다. 카탈로그 SO 의 신원은 token 이 맡는다.
 *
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
