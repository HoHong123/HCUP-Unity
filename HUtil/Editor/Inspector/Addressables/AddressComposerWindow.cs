#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Addressables 엔트리 주소 · 레이블 · 그룹 이름을 그룹별 규칙으로 맞추는 창입니다. 에디터 전용입니다.
 *
 * 렌더 구성 ::
 * + 위: 설정 에셋 슬롯, Undo 불가 경고.
 * + 가운데: 왼쪽 그룹 목록(다중 선택, RO 비활성, 차단 수 배지), 오른쪽 포커스 그룹의 규칙.
 * + 아래: 미리보기(규칙 오류, 주소 충돌, 그룹 이름, 엔트리 표, 레이블 토글)와 Apply.
 *
 * 주의사항 ::
 * + 계획은 Layout 이벤트에서만 다시 만듭니다. Layout 과 Repaint 의 컨트롤 구성이 같아야 합니다.
 * + Apply 직전에 계획을 다시 만들고, 확인 대화상자를 거칩니다. Addressables 설정은 Undo 되지 않습니다.
 *
 * 사용법 ::
 * + 메뉴 HCUP/Addressables/Address Composer
 * =========================================================
 */
#endif

#if HCUP_ADDRESSABLES
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using HDiagnosis.Logger;

namespace HUtil.Editor.Addressables {
    public sealed class AddressComposerWindow : EditorWindow {
        #region Const
        const string MENU_PATH = "HCUP/Addressables/Address Composer";
        const string WINDOW_TITLE = "Address Composer";
        const string LOG_TAG = "[AddressComposerWindow]";
        const string SETTINGS_DEFAULT_FILE_NAME = "AddressComposerSettings";
        const string SETTINGS_EXTENSION = "asset";

        const string UNDO_WARNING = "Addressables settings are not undoable. Commit or stash your changes before Apply.";
        const string GROUP_RENAME_NOTE = "Group renames also move the group and schema asset files.";
        const string READ_ONLY_SUFFIX = " (RO)";
        const string NO_ADDRESS_TEXT = "-";
        const string ISSUE_COLLISION_TEXT = "collision";
        const string ISSUE_OUTSIDE_TEXT = "outside base / missing";
        const string ISSUE_PREFIX_TEXT = "prefix";
        const string ROW_CHANGE_TEXT = "change";
        const string ROW_SAME_TEXT = "-";
        const string LABEL_CHANGE_MARK = "*";

        const float GROUP_LIST_WIDTH = 240f;
        const float TOP_PANE_HEIGHT = 280f;
        const float TOGGLE_WIDTH = 18f;
        const float ASSET_COLUMN_WIDTH = 220f;
        const float ADDRESS_COLUMN_MIN_WIDTH = 160f;
        const float LABEL_COLUMN_WIDTH = 200f;
        const float LABEL_TOGGLE_WIDTH = 96f;
        const float ISSUE_COLUMN_WIDTH = 150f;
        const float REFRESH_BUTTON_WIDTH = 64f;
        const float APPLY_BUTTON_HEIGHT = 28f;
        const float CREATE_BUTTON_HEIGHT = 24f;
        const float SECTION_SPACE = 6f;

        static readonly Color BLOCKING_TINT = new Color(1f, 0.55f, 0.55f);
        static readonly Color WARNING_TINT = new Color(1f, 0.85f, 0.45f);
        #endregion

        #region Serialized
        [SerializeField]
        AddressComposerSettingsSO composerSettings;
        [SerializeField]
        List<string> selectedGroupGuids = new();
        [SerializeField]
        string focusedGroupGuid = string.Empty;
        [SerializeField]
        string previewFilter = string.Empty;
        #endregion

        #region Fields
        Vector2 groupScroll;
        Vector2 ruleScroll;
        Vector2 previewScroll;
        SerializedObject serializedSettings;
        AddressComposerPlan plan;
        bool isPlanDirty = true;
        string lastApplyMessage = string.Empty;
        #endregion

        #region Menu
        [MenuItem(MENU_PATH)]
        static void _Open() => GetWindow<AddressComposerWindow>(WINDOW_TITLE);
        #endregion

        #region Unity Life Cycle
        void OnEnable() {
            AddressableAssetSettings.OnModificationGlobal += _HandleSettingsModified;
            isPlanDirty = true;
        }

        void OnDisable() {
            AddressableAssetSettings.OnModificationGlobal -= _HandleSettingsModified;
        }

        void OnFocus() => isPlanDirty = true;

        void OnProjectChange() => isPlanDirty = true;

        void OnGUI() {
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null) {
                EditorGUILayout.HelpBox("Addressables settings not found. Create them from Window > Asset Management > Addressables > Groups.", MessageType.Warning);
                return;
            }

            if (!_DrawSettingsSlot()) return;

            _RefreshPlanOnLayout(settings);
            EditorGUILayout.HelpBox(UNDO_WARNING, MessageType.Warning);

            using (new EditorGUILayout.HorizontalScope(GUILayout.Height(TOP_PANE_HEIGHT))) {
                _DrawGroupList(settings);
                _DrawRulePanel(settings);
            }

            _DrawPreview();
            _DrawApply(settings);
        }
        #endregion

        #region Private - Plan
        void _RefreshPlanOnLayout(AddressableAssetSettings settings) {
            if (Event.current.type != EventType.Layout) return;
            if (!isPlanDirty && plan != null) return;

            plan = AddressComposerPlanner.Build(settings, composerSettings, selectedGroupGuids);
            isPlanDirty = false;
        }

        void _HandleSettingsModified(AddressableAssetSettings settings, AddressableAssetSettings.ModificationEvent modificationEvent, object eventData) {
            isPlanDirty = true;
            Repaint();
        }
        #endregion

        #region Private - Settings Slot
        /// <summary> 설정 에셋 슬롯. 편집할 대상이 없으면 false 를 돌려 이후 영역을 그리지 않는다. </summary>
        bool _DrawSettingsSlot() {
            if (composerSettings == null) composerSettings = AddressComposerSettingsSO.Find();

            EditorGUI.BeginChangeCheck();
            composerSettings = (AddressComposerSettingsSO)EditorGUILayout.ObjectField(
                "Composer Settings", composerSettings, typeof(AddressComposerSettingsSO), false);
            if (EditorGUI.EndChangeCheck()) {
                serializedSettings = null;
                isPlanDirty = true;
            }

            if (composerSettings != null) return true;

            EditorGUILayout.HelpBox("No Address Composer settings asset in the project. Create one (keep one per project).", MessageType.Warning);
            if (GUILayout.Button("Create Settings Asset...", GUILayout.Height(CREATE_BUTTON_HEIGHT))) _CreateSettings();
            return false;
        }

        void _CreateSettings() {
            string path = EditorUtility.SaveFilePanelInProject(
                $"Create {nameof(AddressComposerSettingsSO)}",
                SETTINGS_DEFAULT_FILE_NAME,
                SETTINGS_EXTENSION,
                "Pick where to save the settings asset. Keep one per project.");
            if (string.IsNullOrEmpty(path)) return;

            var created = CreateInstance<AddressComposerSettingsSO>();
            AssetDatabase.CreateAsset(created, path);
            AssetDatabase.SaveAssets();

            composerSettings = created;
            serializedSettings = null;
            isPlanDirty = true;
        }
        #endregion

        #region Private - Groups
        void _DrawGroupList(AddressableAssetSettings settings) {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(GROUP_LIST_WIDTH))) {
                EditorGUILayout.LabelField("Groups", EditorStyles.boldLabel);

                using (var scroll = new EditorGUILayout.ScrollViewScope(groupScroll, EditorStyles.helpBox)) {
                    groupScroll = scroll.scrollPosition;

                    List<AddressableAssetGroup> groups = settings.groups;
                    for (int k = 0; k < groups.Count; k++) {
                        if (groups[k] == null) continue;
                        _DrawGroupRow(groups[k]);
                    }
                }
            }
        }

        void _DrawGroupRow(AddressableAssetGroup group) {
            using (new EditorGUILayout.HorizontalScope()) {
                using (new EditorGUI.DisabledScope(group.ReadOnly)) {
                    bool isSelected = selectedGroupGuids.Contains(group.Guid);
                    bool next = EditorGUILayout.Toggle(isSelected, GUILayout.Width(TOGGLE_WIDTH));

                    if (next != isSelected) {
                        if (next) _SelectGroup(group.Guid);
                        else _DeselectGroup(group.Guid);
                    }
                }

                bool isFocused = string.Equals(focusedGroupGuid, group.Guid, StringComparison.Ordinal);
                GUIStyle style = isFocused ? EditorStyles.boldLabel : EditorStyles.label;

                if (GUILayout.Button(_BuildGroupLabel(group), style)) {
                    focusedGroupGuid = group.Guid;
                    GUI.FocusControl(null);
                }
            }
        }

        string _BuildGroupLabel(AddressableAssetGroup group) {
            string text = group.ReadOnly ? group.Name + READ_ONLY_SUFFIX : group.Name;
            int blocking = plan == null ? 0 : plan.CountBlocking(group.Guid);
            return blocking > 0 ? $"{text} [{blocking}]" : text;
        }

        void _SelectGroup(string groupGuid) {
            if (selectedGroupGuids.Contains(groupGuid)) return;
            selectedGroupGuids.Add(groupGuid);
            isPlanDirty = true;
        }

        void _DeselectGroup(string groupGuid) {
            if (!selectedGroupGuids.Remove(groupGuid)) return;
            isPlanDirty = true;
        }
        #endregion

        #region Private - Rule
        void _DrawRulePanel(AddressableAssetSettings settings) {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox)) {
                AddressableAssetGroup group = _FindGroup(settings, focusedGroupGuid);
                if (group == null) {
                    EditorGUILayout.HelpBox("Click a group name to edit its rule.", MessageType.Info);
                    return;
                }

                EditorGUILayout.LabelField($"Rule :: {group.Name}", EditorStyles.boldLabel);

                if (group.ReadOnly) {
                    EditorGUILayout.HelpBox("Read-only group. Its owner package manages the addresses.", MessageType.Info);
                    return;
                }

                int index = composerSettings.IndexOfRule(group.Guid);
                if (index == AddressComposerSettingsSO.NOT_FOUND) {
                    if (GUILayout.Button("Add Rule", GUILayout.Height(CREATE_BUTTON_HEIGHT))) _AddRule(group.Guid);
                    return;
                }

                using (var scroll = new EditorGUILayout.ScrollViewScope(ruleScroll)) {
                    ruleScroll = scroll.scrollPosition;
                    _DrawRuleFields(index);
                }
            }
        }

        void _DrawRuleFields(int ruleIndex) {
            if (serializedSettings == null || serializedSettings.targetObject != composerSettings) {
                serializedSettings = new SerializedObject(composerSettings);
            }

            serializedSettings.Update();
            SerializedProperty rule = serializedSettings
                .FindProperty(AddressComposerSettingsSO.GROUP_RULES_FIELD)
                .GetArrayElementAtIndex(ruleIndex);

            EditorGUI.BeginChangeCheck();

            _DrawBaseFolderField(rule.FindPropertyRelative(AddressComposerGroupRule.BASE_FOLDER_FIELD));
            _DrawField(rule, AddressComposerGroupRule.ADDRESS_DEPTH_FIELD, "Address Depth", "Segments taken from the end of the path under the base folder. 0 = all.");
            _DrawField(rule, AddressComposerGroupRule.ADDRESS_SEPARATOR_FIELD, "Address Separator", "Joins address segments. '[' and ']' are not allowed.");
            _DrawField(rule, AddressComposerGroupRule.STRIP_EXTENSION_FIELD, "Strip Extension", "Removes the file extension from file entry addresses.");

            EditorGUILayout.Space(SECTION_SPACE);
            _DrawField(rule, AddressComposerGroupRule.APPLY_GROUP_NAME_FIELD, "Apply Group Name", "Renames the group on Apply. " + GROUP_RENAME_NOTE);
            _DrawField(rule, AddressComposerGroupRule.GROUP_NAME_DEPTH_FIELD, "Group Name Depth", "Segments taken from the end of the entries' common folder. 0 = all.");
            _DrawField(rule, AddressComposerGroupRule.GROUP_NAME_SEPARATOR_FIELD, "Group Name Separator", "Joins group name segments. '/' and '\\' are not allowed.");

            EditorGUILayout.Space(SECTION_SPACE);
            _DrawField(rule, AddressComposerGroupRule.REPRESENTATIVE_LABEL_FIELD, "Representative Label", "Name prefix label of this group. Also applied as a label.");
            _DrawField(rule, AddressComposerGroupRule.GROUP_LABELS_FIELD, "Group Labels", "Labels this tool turns on for every entry unless excluded per entry.");

            if (!EditorGUI.EndChangeCheck()) return;

            serializedSettings.ApplyModifiedProperties();
            isPlanDirty = true;
        }

        static void _DrawField(SerializedProperty rule, string fieldName, string label, string tooltip) {
            EditorGUILayout.PropertyField(rule.FindPropertyRelative(fieldName), new GUIContent(label, tooltip), true);
        }

        static void _DrawBaseFolderField(SerializedProperty baseFolder) {
            DefaultAsset current = AssetDatabase.LoadAssetAtPath<DefaultAsset>(baseFolder.stringValue);

            EditorGUI.BeginChangeCheck();
            var picked = (DefaultAsset)EditorGUILayout.ObjectField(
                new GUIContent("Base Folder", "Addresses and group names are built from the path under this folder."),
                current, typeof(DefaultAsset), false);

            if (EditorGUI.EndChangeCheck()) {
                string path = picked == null ? string.Empty : AssetDatabase.GetAssetPath(picked);

                if (picked != null && !AssetDatabase.IsValidFolder(path)) {
                    HLogger.Warning($"{LOG_TAG} '{path}' is not a folder. Drop a folder from the Project window.");
                }
                else {
                    baseFolder.stringValue = path;
                }
            }

            EditorGUILayout.LabelField(" ", baseFolder.stringValue, EditorStyles.miniLabel);
        }

        void _AddRule(string groupGuid) {
            Undo.RecordObject(composerSettings, "Add Address Composer Rule");
            composerSettings.GetOrAddRule(groupGuid);
            EditorUtility.SetDirty(composerSettings);
            isPlanDirty = true;
        }

        static AddressableAssetGroup _FindGroup(AddressableAssetSettings settings, string groupGuid) {
            if (string.IsNullOrEmpty(groupGuid)) return null;
            return settings.FindGroup(g => g != null && string.Equals(g.Guid, groupGuid, StringComparison.Ordinal));
        }
        #endregion

        #region Private - Preview
        void _DrawPreview() {
            EditorGUILayout.Space(SECTION_SPACE);

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar)) {
                GUILayout.Label("Preview", EditorStyles.boldLabel);
                previewFilter = EditorGUILayout.TextField(previewFilter, EditorStyles.toolbarSearchField);
                if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(REFRESH_BUTTON_WIDTH))) isPlanDirty = true;
            }

            if (plan == null) {
                EditorGUILayout.HelpBox("Building the preview...", MessageType.Info);
                return;
            }

            EditorGUILayout.LabelField(
                $"Rows {plan.Rows.Count} · Addresses {plan.AddressChangeCount} · Labels {plan.LabelChangeCount} · " +
                $"Group names {plan.GroupNameChangeCount} · Blocking {plan.BlockingCount} · Warnings {plan.WarningCount}",
                EditorStyles.miniLabel);

            using (var scroll = new EditorGUILayout.ScrollViewScope(previewScroll)) {
                previewScroll = scroll.scrollPosition;
                _DrawRuleErrors();
                _DrawCollisions();
                _DrawGroupRenames();
                _DrawEntryTable();
            }
        }

        void _DrawRuleErrors() {
            IReadOnlyList<string> errors = plan.RuleErrors;
            for (int k = 0; k < errors.Count; k++) {
                EditorGUILayout.HelpBox(errors[k], MessageType.Error);
            }
        }

        void _DrawCollisions() {
            IReadOnlyList<AddressComposerCollision> collisions = plan.Collisions;
            for (int k = 0; k < collisions.Count; k++) {
                AddressComposerCollision collision = collisions[k];
                string paths = string.Join("\n", collision.AssetPaths);
                EditorGUILayout.HelpBox($"Address collision '{collision.Address}' ({collision.AssetPaths.Count} assets)\n{paths}", MessageType.Error);
            }
        }

        void _DrawGroupRenames() {
            IReadOnlyList<AddressComposerGroupRename> renames = plan.GroupRenames;
            if (renames.Count < 1) return;

            EditorGUILayout.LabelField("Group Names", EditorStyles.boldLabel);
            for (int k = 0; k < renames.Count; k++) {
                AddressComposerGroupRename rename = renames[k];
                string newName = rename.IsComputable ? rename.NewName : "(cannot build: common folder is outside or equal to the base folder)";
                string state = rename.IsEnabled ? (rename.HasConflict ? "conflict" : "apply") : "off";

                Color previous = GUI.color;
                if (rename.IsBlocking) GUI.color = BLOCKING_TINT;
                EditorGUILayout.LabelField($"{rename.CurrentName}  ->  {newName}   [{state}]");
                GUI.color = previous;
            }

            EditorGUILayout.Space(SECTION_SPACE);
        }

        void _DrawEntryTable() {
            using (new EditorGUILayout.HorizontalScope()) {
                GUILayout.Label("Asset", EditorStyles.boldLabel, GUILayout.Width(ASSET_COLUMN_WIDTH));
                GUILayout.Label("Current", EditorStyles.boldLabel, GUILayout.MinWidth(ADDRESS_COLUMN_MIN_WIDTH), GUILayout.ExpandWidth(true));
                GUILayout.Label("New", EditorStyles.boldLabel, GUILayout.MinWidth(ADDRESS_COLUMN_MIN_WIDTH), GUILayout.ExpandWidth(true));
                GUILayout.Label("Labels", EditorStyles.boldLabel, GUILayout.Width(LABEL_COLUMN_WIDTH));
                GUILayout.Label("Issues", EditorStyles.boldLabel, GUILayout.Width(ISSUE_COLUMN_WIDTH));
            }

            IReadOnlyList<AddressComposerEntryRow> rows = plan.Rows;
            for (int k = 0; k < rows.Count; k++) {
                if (!_MatchesFilter(rows[k])) continue;
                _DrawEntryRow(rows[k]);
            }
        }

        void _DrawEntryRow(AddressComposerEntryRow row) {
            using (new EditorGUILayout.HorizontalScope()) {
                if (GUILayout.Button(new GUIContent(_BuildAssetText(row), row.AssetPath), EditorStyles.label, GUILayout.Width(ASSET_COLUMN_WIDTH))) {
                    EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(row.AssetPath));
                }

                GUILayout.Label(new GUIContent(row.CurrentAddress, row.CurrentAddress), GUILayout.MinWidth(ADDRESS_COLUMN_MIN_WIDTH), GUILayout.ExpandWidth(true));

                string newText = row.NewAddress ?? NO_ADDRESS_TEXT;
                GUIStyle newStyle = row.HasAddressChange ? EditorStyles.boldLabel : EditorStyles.label;
                GUILayout.Label(new GUIContent(newText, newText), newStyle, GUILayout.MinWidth(ADDRESS_COLUMN_MIN_WIDTH), GUILayout.ExpandWidth(true));

                _DrawLabelToggles(row);
                _DrawIssues(row);
            }
        }

        void _DrawLabelToggles(AddressComposerEntryRow row) {
            using (new EditorGUILayout.HorizontalScope(GUILayout.Width(LABEL_COLUMN_WIDTH))) {
                IReadOnlyList<AddressComposerLabelState> labels = row.Labels;

                for (int k = 0; k < labels.Count; k++) {
                    AddressComposerLabelState state = labels[k];
                    string text = state.HasChange ? state.Label + LABEL_CHANGE_MARK : state.Label;
                    bool next = GUILayout.Toggle(state.IsEnabled, new GUIContent(text, state.Label), GUILayout.Width(LABEL_TOGGLE_WIDTH));

                    if (next == state.IsEnabled) continue;

                    if (next) _EnableLabel(row, state.Label);
                    else _DisableLabel(row, state.Label);
                }

                GUILayout.FlexibleSpace();
            }
        }

        void _DrawIssues(AddressComposerEntryRow row) {
            Color previous = GUI.color;
            if (row.IsBlocking) GUI.color = BLOCKING_TINT;
            else if (row.HasWarning) GUI.color = WARNING_TINT;

            GUILayout.Label(_BuildIssueText(row), GUILayout.Width(ISSUE_COLUMN_WIDTH));
            GUI.color = previous;
        }

        bool _MatchesFilter(AddressComposerEntryRow row) {
            if (string.IsNullOrWhiteSpace(previewFilter)) return true;

            string key = previewFilter.Trim();
            return _Contains(row.AssetPath, key) || _Contains(row.CurrentAddress, key) || _Contains(row.NewAddress, key);
        }

        static bool _Contains(string text, string key) =>
            !string.IsNullOrEmpty(text) && text.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0;

        static string _BuildAssetText(AddressComposerEntryRow row) {
            string name = Path.GetFileName(row.AssetPath);
            return row.IsFolder ? $"{name}/ (+{row.DerivedCount} derived)" : name;
        }

        static string _BuildIssueText(AddressComposerEntryRow row) {
            var parts = new List<string>();
            if ((row.Issues & AddressComposerIssueType.AddressCollision) != 0) parts.Add(ISSUE_COLLISION_TEXT);
            if ((row.Issues & AddressComposerIssueType.OutsideBaseFolder) != 0) parts.Add(ISSUE_OUTSIDE_TEXT);
            if ((row.Issues & AddressComposerIssueType.PrefixMismatch) != 0) parts.Add(ISSUE_PREFIX_TEXT);

            if (parts.Count > 0) return string.Join(", ", parts);
            return row.HasAddressChange || row.HasLabelChange ? ROW_CHANGE_TEXT : ROW_SAME_TEXT;
        }
        #endregion

        #region Private - Label Exceptions
        void _EnableLabel(AddressComposerEntryRow row, string label) {
            if (!_TryRecordRule(row.GroupGuid, "Enable Address Composer Label", out AddressComposerGroupRule rule)) return;

            rule.EnableLabel(row.EntryGuid, label);
            _MarkRuleChanged();
        }

        void _DisableLabel(AddressComposerEntryRow row, string label) {
            if (!_TryRecordRule(row.GroupGuid, "Disable Address Composer Label", out AddressComposerGroupRule rule)) return;

            rule.DisableLabel(row.EntryGuid, label);
            _MarkRuleChanged();
        }

        bool _TryRecordRule(string groupGuid, string undoName, out AddressComposerGroupRule rule) {
            if (!composerSettings.TryGetRule(groupGuid, out rule)) {
                HLogger.Error($"{LOG_TAG} No rule for group {groupGuid}. Refresh the preview and try again.");
                return false;
            }

            Undo.RecordObject(composerSettings, undoName);
            return true;
        }

        void _MarkRuleChanged() {
            EditorUtility.SetDirty(composerSettings);
            isPlanDirty = true;
        }
        #endregion

        #region Private - Apply
        void _DrawApply(AddressableAssetSettings settings) {
            EditorGUILayout.Space(SECTION_SPACE);

            using (new EditorGUI.DisabledScope(plan == null || !plan.CanApply)) {
                if (GUILayout.Button("Apply", GUILayout.Height(APPLY_BUTTON_HEIGHT))) _Apply(settings);
            }

            if (!string.IsNullOrEmpty(lastApplyMessage)) EditorGUILayout.HelpBox(lastApplyMessage, MessageType.Info);
        }

        void _Apply(AddressableAssetSettings settings) {
            AddressComposerPlan fresh = AddressComposerPlanner.Build(settings, composerSettings, selectedGroupGuids);
            if (!fresh.CanApply) {
                isPlanDirty = true;
                lastApplyMessage = "The preview changed since it was drawn. Review it and press Apply again.";
                return;
            }

            string message =
                $"Addresses: {fresh.AddressChangeCount}\nLabels: {fresh.LabelChangeCount}\nGroup names: {fresh.GroupNameChangeCount}\n\n" +
                $"{UNDO_WARNING}\n{GROUP_RENAME_NOTE}";
            if (!EditorUtility.DisplayDialog(WINDOW_TITLE, message, "Apply", "Cancel")) return;

            AddressComposerApplyResult result = AddressComposerApplier.Apply(settings, fresh);
            lastApplyMessage = $"Applied :: {result}";
            HLogger.Log($"{LOG_TAG} Applied :: {result}");

            isPlanDirty = true;
            GUIUtility.ExitGUI();
        }
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.03 AddressComposerWindow.cs 베이스 코드 생성
 *
 * # 목적
 * - 일괄 메뉴(AddressableBatchRenameTool)를 그룹 선택 · 규칙 · 미리보기 · 레이블 토글을 가진 창으로 승급한다 (설계 v1.0 D1, v1.4).
 *
 * # 설계 메모
 * - 창은 그리기와 입력만 한다. 계산은 AddressComposerPlanner, 쓰기는 AddressComposerApplier.
 * - 규칙 필드는 SerializedProperty 로 그려 Undo 를 받는다. 레이블 예외 토글은 Undo.RecordObject 로 기록한다.
 * - 그룹 선택은 창 상태로만 둔다. 팀 공유 대상이 아니다.
 * - 계획은 Layout 이벤트에서만 다시 만든다. Repaint 중에 행 수가 바뀌면 IMGUI 컨트롤 구성이 어긋난다.
 *
 * # 주의
 * - Apply 뒤 GUIUtility.ExitGUI 로 이번 OnGUI 를 끝낸다. 그룹 이름 변경이 에셋을 옮겨 레이아웃이 바뀐다.
 *
 * =============================================================================
 */
#endif
