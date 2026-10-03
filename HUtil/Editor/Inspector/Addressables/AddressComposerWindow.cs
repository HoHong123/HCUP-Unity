#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Addressables 엔트리 주소 · 레이블 · 그룹 이름을 그룹별 규칙으로 맞추는 창입니다. 에디터 전용입니다.
 *
 * 렌더 구성 ::
 * + 위: 사용법(접기), 설정 에셋 슬롯, Undo 불가 경고.
 * + 1. Groups: 그룹 이름 클릭 = 포커스 + 기본 규칙 생성 + Apply 대상 포함. 체크로 대상에서 빼고 넣는다.
 * + 2. Rule: 포커스 그룹의 규칙. 빠른 선택 버튼과 예시 한 줄(첫 에셋 → 새 주소, 새 그룹 이름).
 * + 3. Preview: 그룹별 머리줄 + 바뀌는 행만(기본). 4. Apply: 변경 수가 적힌 버튼.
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

        const string HOW_TO_USE =
            "1. Click a group name. A default rule is created and the group is included in Apply.\n" +
            "2. Pick an address style or edit the rule. The example line shows the result for the first asset.\n" +
            "3. Check the preview. Red rows (collision, outside base folder) block Apply.\n" +
            "4. Press Apply. Uncheck a group to leave it out.";
        const string UNDO_WARNING = "Addressables settings are not undoable. Commit or stash your changes before Apply.";
        const string GROUP_RENAME_NOTE = "Group renames also move the group and schema asset files.";
        const string GROUPS_HINT = "Click a name to edit. Checked groups are applied.";
        const string READ_ONLY_SUFFIX = " (read-only)";
        const string NO_RULE_SUFFIX = " (no rule)";
        const string NO_ADDRESS_TEXT = "-";
        const string OUTSIDE_BASE_TEXT = "(outside base folder)";
        const string NO_GROUP_NAME_TEXT = "(cannot build: common folder is outside or equal to the base folder)";
        const string ISSUE_COLLISION_TEXT = "collision";
        const string ISSUE_OUTSIDE_TEXT = "outside base / missing";
        const string ISSUE_PREFIX_TEXT = "prefix";
        const string ROW_CHANGE_TEXT = "change";
        const string ROW_SAME_TEXT = "-";
        const string LABEL_CHANGE_MARK = "*";
        const string ARROW = "  →  ";
        const string EMPTY_GROUP_HINT = "has no entries. Add assets to it in Window > Asset Management > Addressables > Groups, then come back.";

        const int FULL_PATH_DEPTH = 0;
        const int NAME_ONLY_DEPTH = 1;
        const int FOLDER_AND_NAME_DEPTH = 2;

        const float GROUP_LIST_WIDTH = 260f;
        const float TOP_PANE_HEIGHT = 330f;
        const float TOGGLE_WIDTH = 18f;
        const float ASSET_COLUMN_WIDTH = 220f;
        const float ADDRESS_COLUMN_MIN_WIDTH = 160f;
        const float LABEL_COLUMN_WIDTH = 200f;
        const float LABEL_TOGGLE_WIDTH = 96f;
        const float ISSUE_COLUMN_WIDTH = 150f;
        const float REFRESH_BUTTON_WIDTH = 64f;
        const float CHANGES_ONLY_WIDTH = 100f;
        const float APPLY_BUTTON_HEIGHT = 30f;
        const float CREATE_BUTTON_HEIGHT = 24f;
        const float SECTION_SPACE = 6f;

        static readonly Color BLOCKING_TINT = new Color(1f, 0.55f, 0.55f);
        static readonly Color WARNING_TINT = new Color(1f, 0.85f, 0.45f);
        static readonly Color MUTED_TINT = new Color(1f, 1f, 1f, 0.55f);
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
        [SerializeField]
        bool showChangesOnly = true;
        [SerializeField]
        bool showHowToUse = true;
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

            _DrawHowToUse();
            if (!_DrawSettingsSlot()) return;

            _RefreshPlanOnLayout(settings);
            EditorGUILayout.HelpBox(UNDO_WARNING, MessageType.None);

            using (new EditorGUILayout.HorizontalScope(GUILayout.Height(TOP_PANE_HEIGHT))) {
                _DrawGroupList(settings);
                _DrawRulePanel(settings);
            }

            _DrawPreview(settings);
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

        #region Private - Header
        void _DrawHowToUse() {
            showHowToUse = EditorGUILayout.Foldout(showHowToUse, "How to use", true);
            if (!showHowToUse) return;

            EditorGUILayout.HelpBox(HOW_TO_USE, MessageType.Info);
        }

        /// <summary> 설정 에셋 슬롯. 편집할 대상이 없으면 false 를 돌려 이후 영역을 그리지 않는다. </summary>
        bool _DrawSettingsSlot() {
            if (composerSettings == null) composerSettings = AddressComposerSettingsSO.Find();

            EditorGUI.BeginChangeCheck();
            composerSettings = (AddressComposerSettingsSO)EditorGUILayout.ObjectField(
                new GUIContent("Composer Settings", "Project asset that stores the rule of each group. Keep one per project."),
                composerSettings, typeof(AddressComposerSettingsSO), false);
            if (EditorGUI.EndChangeCheck()) {
                serializedSettings = null;
                isPlanDirty = true;
            }

            if (composerSettings != null) return true;

            EditorGUILayout.HelpBox("First run: create the settings asset that stores the group rules (one per project).", MessageType.Warning);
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
                EditorGUILayout.LabelField("1. Groups", EditorStyles.boldLabel);
                EditorGUILayout.LabelField(GROUPS_HINT, EditorStyles.miniLabel);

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

                Color previous = GUI.color;
                if (group.ReadOnly) GUI.color = MUTED_TINT;
                bool clicked = GUILayout.Button(_BuildGroupLabel(group), style);
                GUI.color = previous;

                if (clicked) _FocusGroup(group);
            }
        }

        string _BuildGroupLabel(AddressableAssetGroup group) {
            if (group.ReadOnly) return group.Name + READ_ONLY_SUFFIX;

            string text = composerSettings.IndexOfRule(group.Guid) == AddressComposerSettingsSO.NOT_FOUND ? group.Name + NO_RULE_SUFFIX : group.Name;
            int blocking = plan == null ? 0 : plan.CountBlocking(group.Guid);
            return blocking > 0 ? $"{text} [{blocking}]" : text;
        }

        /// <summary> 그룹 이름 클릭. 포커스하고, 규칙이 없으면 기본 규칙을 만들고, Apply 대상에 넣는다. 읽기 전용 그룹은 포커스만 한다. </summary>
        void _FocusGroup(AddressableAssetGroup group) {
            focusedGroupGuid = group.Guid;
            GUI.FocusControl(null);
            if (group.ReadOnly) return;

            if (composerSettings.IndexOfRule(group.Guid) == AddressComposerSettingsSO.NOT_FOUND) _AddRule(group.Guid);
            _SelectGroup(group.Guid);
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
                    EditorGUILayout.LabelField("2. Rule", EditorStyles.boldLabel);
                    EditorGUILayout.HelpBox("Click a group name on the left.", MessageType.Info);
                    return;
                }

                EditorGUILayout.LabelField($"2. Rule :: {group.Name}", EditorStyles.boldLabel);

                if (group.ReadOnly) {
                    EditorGUILayout.HelpBox("Read-only group. Its owner package (for example Localization) manages these addresses.", MessageType.Info);
                    return;
                }

                int index = composerSettings.IndexOfRule(group.Guid);
                if (index == AddressComposerSettingsSO.NOT_FOUND) {
                    if (GUILayout.Button("Create Rule", GUILayout.Height(CREATE_BUTTON_HEIGHT))) _AddRule(group.Guid);
                    return;
                }

                using (var scroll = new EditorGUILayout.ScrollViewScope(ruleScroll)) {
                    ruleScroll = scroll.scrollPosition;
                    _DrawRuleFields(index);
                    _DrawRuleSample(group, composerSettings.GroupRules[index]);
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

            EditorGUILayout.LabelField("Address", EditorStyles.miniBoldLabel);
            _DrawBaseFolderField(rule.FindPropertyRelative(AddressComposerGroupRule.BASE_FOLDER_FIELD));
            _DrawAddressStyleButtons(rule.FindPropertyRelative(AddressComposerGroupRule.ADDRESS_DEPTH_FIELD));
            _DrawField(rule, AddressComposerGroupRule.ADDRESS_DEPTH_FIELD, "Depth", "Segments kept from the end of the path under the base folder. 0 = all.");
            _DrawField(rule, AddressComposerGroupRule.ADDRESS_SEPARATOR_FIELD, "Separator", "Joins address segments. '[' and ']' are not allowed.");
            _DrawField(rule, AddressComposerGroupRule.STRIP_EXTENSION_FIELD, "Strip Extension", "Removes the file extension from file addresses.");

            EditorGUILayout.Space(SECTION_SPACE);
            EditorGUILayout.LabelField("Group Name", EditorStyles.miniBoldLabel);
            _DrawField(rule, AddressComposerGroupRule.APPLY_GROUP_NAME_FIELD, "Rename Group", "Renames the group on Apply. " + GROUP_RENAME_NOTE);
            _DrawField(rule, AddressComposerGroupRule.GROUP_NAME_DEPTH_FIELD, "Depth", "Segments kept from the end of the entries' common folder. 0 = all.");
            _DrawField(rule, AddressComposerGroupRule.GROUP_NAME_SEPARATOR_FIELD, "Separator", "Joins group name segments. '/' and '\\' are not allowed.");

            EditorGUILayout.Space(SECTION_SPACE);
            EditorGUILayout.LabelField("Labels", EditorStyles.miniBoldLabel);
            _DrawField(rule, AddressComposerGroupRule.REPRESENTATIVE_LABEL_FIELD, "Representative", "Expected file name prefix of this group. Also applied as a label.");
            _DrawField(rule, AddressComposerGroupRule.GROUP_LABELS_FIELD, "Group Labels", "Applied to every entry. Turn one off per entry in the preview.");

            if (!EditorGUI.EndChangeCheck()) return;

            serializedSettings.ApplyModifiedProperties();
            isPlanDirty = true;
        }

        static void _DrawAddressStyleButtons(SerializedProperty depth) {
            using (new EditorGUILayout.HorizontalScope()) {
                EditorGUILayout.PrefixLabel(new GUIContent("Style", "Quick presets for Depth."));
                if (GUILayout.Toggle(depth.intValue == FULL_PATH_DEPTH, new GUIContent("Full path", "Whole path under the base folder"), EditorStyles.miniButtonLeft)) depth.intValue = FULL_PATH_DEPTH;
                if (GUILayout.Toggle(depth.intValue == FOLDER_AND_NAME_DEPTH, new GUIContent("Folder + name", "Parent folder and file name"), EditorStyles.miniButtonMid)) depth.intValue = FOLDER_AND_NAME_DEPTH;
                if (GUILayout.Toggle(depth.intValue == NAME_ONLY_DEPTH, new GUIContent("Name only", "File name only"), EditorStyles.miniButtonRight)) depth.intValue = NAME_ONLY_DEPTH;
            }
        }

        /// <summary> 규칙 바로 아래 예시 줄. 첫 에셋의 새 주소와 새 그룹 이름을 보인다. </summary>
        static void _DrawRuleSample(AddressableAssetGroup group, AddressComposerGroupRule rule) {
            EditorGUILayout.Space(SECTION_SPACE);
            EditorGUILayout.LabelField("Example", EditorStyles.miniBoldLabel);

            if (!AddressComposerNaming.TryValidateSeparators(rule, out string error)) {
                EditorGUILayout.HelpBox(error, MessageType.Error);
                return;
            }

            if (!AddressComposerPlanner.TryBuildSample(group, rule, out string assetPath, out string address)) {
                EditorGUILayout.LabelField("This group has no entries.", EditorStyles.miniLabel);
                return;
            }

            EditorGUILayout.SelectableLabel(assetPath, EditorStyles.miniLabel, GUILayout.Height(EditorGUIUtility.singleLineHeight));
            EditorGUILayout.SelectableLabel(ARROW + (address ?? OUTSIDE_BASE_TEXT), EditorStyles.boldLabel, GUILayout.Height(EditorGUIUtility.singleLineHeight));

            string groupName = AddressComposerPlanner.BuildGroupName(group, rule);
            string groupText = rule.ApplyGroupName ? $"Group: {group.Name}{ARROW}{groupName ?? NO_GROUP_NAME_TEXT}" : $"Group: {group.Name} (Rename Group is off)";
            EditorGUILayout.LabelField(groupText, EditorStyles.miniLabel);
        }

        static void _DrawField(SerializedProperty rule, string fieldName, string label, string tooltip) {
            EditorGUILayout.PropertyField(rule.FindPropertyRelative(fieldName), new GUIContent(label, tooltip), true);
        }

        static void _DrawBaseFolderField(SerializedProperty baseFolder) {
            DefaultAsset current = AssetDatabase.LoadAssetAtPath<DefaultAsset>(baseFolder.stringValue);

            EditorGUI.BeginChangeCheck();
            var picked = (DefaultAsset)EditorGUILayout.ObjectField(
                new GUIContent("Base Folder", "Addresses and group names are built from the path under this folder. Drop a folder from the Project window."),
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
        void _DrawPreview(AddressableAssetSettings settings) {
            EditorGUILayout.Space(SECTION_SPACE);

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar)) {
                GUILayout.Label("3. Preview", EditorStyles.boldLabel);

                EditorGUI.BeginChangeCheck();
                showChangesOnly = GUILayout.Toggle(showChangesOnly, new GUIContent("Changes only", "Hide rows that stay the same"), EditorStyles.toolbarButton, GUILayout.Width(CHANGES_ONLY_WIDTH));
                if (EditorGUI.EndChangeCheck()) previewScroll = Vector2.zero;

                previewFilter = EditorGUILayout.TextField(previewFilter, EditorStyles.toolbarSearchField);
                if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(REFRESH_BUTTON_WIDTH))) isPlanDirty = true;
            }

            if (plan == null) {
                EditorGUILayout.HelpBox("Building the preview...", MessageType.Info);
                return;
            }

            if (selectedGroupGuids.Count < 1) {
                EditorGUILayout.HelpBox("No group is checked. Click a group name in 1. Groups.", MessageType.Info);
                return;
            }

            EditorGUILayout.LabelField(
                $"Addresses {plan.AddressChangeCount} · Labels {plan.LabelChangeCount} · Group names {plan.GroupNameChangeCount} · " +
                $"Blocking {plan.BlockingCount} · Warnings {plan.WarningCount}",
                EditorStyles.miniLabel);

            using (var scroll = new EditorGUILayout.ScrollViewScope(previewScroll)) {
                previewScroll = scroll.scrollPosition;
                _DrawEmptyGroupHints(settings);
                _DrawRuleErrors();
                _DrawCollisions();
                _DrawEntryTable(settings);
            }
        }

        /// <summary> 체크된 그룹 중 엔트리가 없는 그룹을 알린다. 행이 없으면 Apply 가 꺼진 이유가 화면에 안 보이기 때문이다. </summary>
        void _DrawEmptyGroupHints(AddressableAssetSettings settings) {
            for (int k = 0; k < selectedGroupGuids.Count; k++) {
                AddressableAssetGroup group = _FindGroup(settings, selectedGroupGuids[k]);
                if (group == null || group.entries.Count > 0) continue;

                EditorGUILayout.HelpBox($"'{group.Name}' {EMPTY_GROUP_HINT}", MessageType.Info);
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

        void _DrawEntryTable(AddressableAssetSettings settings) {
            using (new EditorGUILayout.HorizontalScope()) {
                GUILayout.Label("Asset", EditorStyles.boldLabel, GUILayout.Width(ASSET_COLUMN_WIDTH));
                GUILayout.Label("Current", EditorStyles.boldLabel, GUILayout.MinWidth(ADDRESS_COLUMN_MIN_WIDTH), GUILayout.ExpandWidth(true));
                GUILayout.Label("New", EditorStyles.boldLabel, GUILayout.MinWidth(ADDRESS_COLUMN_MIN_WIDTH), GUILayout.ExpandWidth(true));
                GUILayout.Label("Labels", EditorStyles.boldLabel, GUILayout.Width(LABEL_COLUMN_WIDTH));
                GUILayout.Label("Issues", EditorStyles.boldLabel, GUILayout.Width(ISSUE_COLUMN_WIDTH));
            }

            string currentGroupGuid = null;
            int shown = 0;
            IReadOnlyList<AddressComposerEntryRow> rows = plan.Rows;
            for (int k = 0; k < rows.Count; k++) {
                AddressComposerEntryRow row = rows[k];
                if (!string.Equals(currentGroupGuid, row.GroupGuid, StringComparison.Ordinal)) {
                    currentGroupGuid = row.GroupGuid;
                    _DrawGroupHeader(row);
                }

                if (!_IsVisible(row)) continue;

                _DrawEntryRow(row);
                shown++;
            }

            if (shown == 0 && rows.Count > 0) EditorGUILayout.LabelField("Nothing to change. Turn off Changes only to see every row.", EditorStyles.miniLabel);
        }

        void _DrawGroupHeader(AddressComposerEntryRow row) {
            EditorGUILayout.Space(SECTION_SPACE);
            EditorGUILayout.LabelField(row.GroupName, EditorStyles.boldLabel);

            AddressComposerGroupRename rename = _FindRename(row.GroupGuid);
            if (rename == null || !rename.IsEnabled) return;

            string newName = rename.IsComputable ? rename.NewName : NO_GROUP_NAME_TEXT;
            string state = rename.HasConflict ? " [conflict]" : rename.HasChange ? string.Empty : " [no change]";

            Color previous = GUI.color;
            if (rename.IsBlocking) GUI.color = BLOCKING_TINT;
            EditorGUILayout.LabelField($"Group name: {rename.CurrentName}{ARROW}{newName}{state}", EditorStyles.miniLabel);
            GUI.color = previous;
        }

        AddressComposerGroupRename _FindRename(string groupGuid) {
            IReadOnlyList<AddressComposerGroupRename> renames = plan.GroupRenames;
            for (int k = 0; k < renames.Count; k++) {
                if (string.Equals(renames[k].GroupGuid, groupGuid, StringComparison.Ordinal)) return renames[k];
            }

            return null;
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

        bool _IsVisible(AddressComposerEntryRow row) {
            bool hasSomething = row.HasAddressChange || row.HasLabelChange || row.Issues != AddressComposerIssueType.None;
            if (showChangesOnly && !hasSomething) return false;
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

            string label = plan == null
                ? "4. Apply"
                : $"4. Apply ({plan.AddressChangeCount} addresses, {plan.LabelChangeCount} labels, {plan.GroupNameChangeCount} group names)";

            using (new EditorGUI.DisabledScope(plan == null || !plan.CanApply)) {
                if (GUILayout.Button(label, GUILayout.Height(APPLY_BUTTON_HEIGHT))) _Apply(settings);
            }

            if (plan != null && plan.BlockingCount > 0) {
                EditorGUILayout.HelpBox($"Apply is blocked by {plan.BlockingCount} issue(s). Fix the red rows or uncheck their groups.", MessageType.Warning);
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
 * @Jason - PKH 2026.10.04 빈 그룹 안내
 *
 * # 변경
 * - 체크된 그룹에 엔트리가 없으면 미리보기 맨 위에 이유와 할 일을 보인다.
 *
 * # 이유
 * - 사용자와 함께 확인하던 중 빈 테스트 그룹을 체크했을 때 행도 안내도 없이 Apply 만 꺼져 있었다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.04 사용 흐름 단순화
 *
 * # 변경
 * - 그룹 이름 클릭 한 번이 포커스 + 기본 규칙 생성 + Apply 대상 포함을 한다. "Add Rule" 단계를 없앴다.
 * - 규칙 아래에 예시 한 줄(첫 에셋 → 새 주소)과 새 그룹 이름을 보인다 (AddressComposerPlanner.TryBuildSample, BuildGroupName).
 * - 주소 깊이 빠른 선택(Full path / Folder + name / Name only), 규칙 필드를 Address / Group Name / Labels 로 묶었다.
 * - 미리보기: 바뀌는 행만 보기(기본), 그룹별 머리줄에 그룹 이름 변경을 합쳤다. Apply 버튼에 변경 수, 차단 시 이유.
 * - 1~4 단계 머리말과 접는 사용법 도움말.
 *
 * # 이유
 * - 사용자 피드백: 사용법이 복잡하고 직관적이지 않다. 체크 / 클릭 / Add Rule 세 동작과 추상적인 깊이 값이 원인이었다.
 *
 * # 주의
 * - 이름 클릭이 규칙을 만들므로 설정 에셋이 바뀐다 (Undo 가능).
 *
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
