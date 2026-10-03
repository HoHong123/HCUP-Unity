#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Addressables 엔트리 주소 · 레이블 · 그룹 이름을 그룹별 규칙으로 맞추는 창입니다. 에디터 전용입니다.
 *
 * 렌더 구성 ::
 * + 본문(스크롤): 사용법(접기), 설정 에셋, 1. Groups(접기 · 정렬) | 2. Rule(고정 높이), 3. Preview(드래그로 높이 조절).
 * + Footer(창 맨 아래 고정): 로그 스택 + Apply. 본문 레이아웃의 영향을 받지 않습니다.
 *
 * 주의사항 ::
 * + 계획은 Layout 이벤트에서만 다시 만듭니다. Layout 과 Repaint 의 컨트롤 구성이 같아야 합니다.
 * + Apply 직전에 계획을 다시 만들고, 확인 대화상자를 거칩니다. Addressables 설정은 Undo 되지 않습니다.
 * + 레이블은 프로젝트에 이미 있는 Addressables 레이블 중에서 고릅니다. 이 창은 레이블을 만들지 않습니다.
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
using HInspector.Editor;

namespace HUtil.Editor.Addressables {
    public sealed class AddressComposerWindow : EditorWindow {
        #region Const
        const string MENU_PATH = "HCUP/Addressables/Address Composer";
        const string WINDOW_TITLE = "Address Composer";
        const string LOG_TAG = "[AddressComposerWindow]";
        const string SETTINGS_DEFAULT_FILE_NAME = "AddressComposerSettings";
        const string SETTINGS_EXTENSION = "asset";
        const string PLACEHOLDER_GROUP_GUID = "";

        const string HOW_TO_USE =
            "1. Groups 에서 그룹 이름을 클릭합니다. 규칙이 만들어지고 Apply 대상으로 체크됩니다 (체크를 풀면 빠집니다).\n" +
            "2. Rule 에서 주소 · 그룹 이름 · 레이블 규칙을 고칩니다. 각 섹션의 예시 줄로 결과를 바로 봅니다.\n" +
            "3. Preview 에서 바뀌는 행을 확인합니다. 빨간 행(collision, outside root)이 있으면 Apply 가 막힙니다.\n" +
            "4. 아래 Apply 를 누릅니다. Addressables 설정은 Undo 되지 않으니 먼저 커밋하세요.";
        const string ADDRESS_CAPTION =
            "주소 = Address Root 아래 경로입니다. Root 까지의 앞부분은 주소에서 빠집니다. " +
            "Depth 는 그 경로 끝에서 남길 마디 수입니다 (0 = 전부).";
        const string GROUP_RENAME_CAPTION =
            "켜면 Apply 때 Addressables 그룹 이름을 엔트리들의 공통 폴더(Address Root 아래)로 바꿉니다. " +
            "예) 공통 폴더 Characters/Eliza, Depth 2, '_' → Characters_Eliza. 끄면 그룹 이름은 그대로입니다.";
        const string LABELS_CAPTION =
            "체크한 레이블이 이 그룹 엔트리들의 레이블이 됩니다. Apply 하면 체크 안 된 레이블은 엔트리에서 빠집니다. " +
            "새 레이블은 Addressables Groups 창에서 만든 뒤 돌아와 체크하세요.";
        const string PREFIX_CAPTION =
            "Prefix Label: 파일 이름이 이 레이블로 시작하는지 검사합니다 (예: Eliza_Attack.wav). " +
            "다르면 미리보기에 prefix 경고만 띄우고 Apply 는 막지 않습니다. 고른 레이블은 엔트리에도 붙습니다.";
        const string UNDO_WARNING = "Addressables settings are not undoable. Commit or stash your changes before Apply.";
        const string GROUP_RENAME_NOTE = "Group renames also move the group and schema asset files.";
        const string GROUPS_HINT = "Click a name to edit. Checked groups are applied.";
        const string EMPTY_GROUP_HINT = "has no entries. Add assets to it in Window > Asset Management > Addressables > Groups, then come back.";
        const string NO_PROJECT_LABELS = "프로젝트에 Addressables 레이블이 없습니다. Addressables Groups 창에서 레이블을 만든 뒤 돌아오세요.";
        const string READ_ONLY_SUFFIX = " (read-only)";
        const string NO_RULE_SUFFIX = " (no rule)";
        const string MISSING_LABEL_SUFFIX = " (missing)";
        const string NONE_OPTION = "(none)";
        const string NO_ADDRESS_TEXT = "-";
        const string OUTSIDE_ROOT_TEXT = "(outside Address Root)";
        const string NO_GROUP_NAME_TEXT = "(cannot build: common folder is outside or equal to Address Root)";
        const string ISSUE_COLLISION_TEXT = "collision";
        const string ISSUE_OUTSIDE_TEXT = "outside root / missing";
        const string ISSUE_PREFIX_TEXT = "prefix";
        const string ROW_CHANGE_TEXT = "change";
        const string ROW_SAME_TEXT = "-";
        const string LABEL_CHANGE_MARK = "*";
        const string LABEL_REMOVE_MARK = "-";
        const string ARROW = "  →  ";
        const string LOG_TIME_FORMAT = "HH:mm:ss";
        const int MAX_LOG_COUNT = 100;
        const int LABELS_PER_ROW = 3;
        const int NOT_FOUND = -1;

        const float GROUP_LIST_WIDTH = 260f;
        const float GROUP_COLLAPSED_WIDTH = 120f;
        const float SORT_POPUP_WIDTH = 80f;
        const float TOP_PANE_HEIGHT = 360f;
        const float TOGGLE_WIDTH = 18f;
        const float ASSET_COLUMN_WIDTH = 220f;
        const float ADDRESS_COLUMN_MIN_WIDTH = 160f;
        const float LABEL_COLUMN_WIDTH = 220f;
        const float LABEL_TOGGLE_WIDTH = 96f;
        const float ISSUE_COLUMN_WIDTH = 150f;
        const float REFRESH_BUTTON_WIDTH = 64f;
        const float CHANGES_ONLY_WIDTH = 100f;
        const float CLEAR_BUTTON_WIDTH = 48f;
        const float DEFAULT_PREVIEW_HEIGHT = 260f;
        const float MIN_PREVIEW_HEIGHT = 120f;
        const float MAX_PREVIEW_HEIGHT = 1600f;
        const float SPLITTER_HEIGHT = 8f;
        const float SPLITTER_LINE_THICKNESS = 2f;
        const float LOG_HEIGHT = 84f;
        const float APPLY_BUTTON_HEIGHT = 30f;
        const float FOOTER_PADDING = 6f;
        const float CREATE_BUTTON_HEIGHT = 24f;
        const float SECTION_SPACE = 6f;

        static readonly Color BLOCKING_TINT = new Color(1f, 0.55f, 0.55f);
        static readonly Color WARNING_TINT = new Color(1f, 0.85f, 0.45f);
        static readonly Color MUTED_TINT = new Color(1f, 1f, 1f, 0.55f);
        static readonly Color SPLITTER_COLOR = new Color(0.5f, 0.5f, 0.5f, 0.6f);
        static readonly int SPLITTER_CONTROL_HINT = "AddressComposerPreviewSplitter".GetHashCode();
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
        [SerializeField]
        bool showGroups = true;
        [SerializeField]
        bool showLabelToggles = true;
        [SerializeField]
        AddressComposerGroupSortType groupSort = AddressComposerGroupSortType.Order;
        [SerializeField]
        float previewHeight = DEFAULT_PREVIEW_HEIGHT;
        [SerializeField]
        List<string> logs = new();
        #endregion

        #region Fields
        Vector2 contentScroll;
        Vector2 groupScroll;
        Vector2 ruleScroll;
        Vector2 previewScroll;
        Vector2 logScroll;
        int drawnLogCount;
        SerializedObject serializedSettings;
        AddressComposerSettingsSO placeholderSettings;
        SerializedObject serializedPlaceholder;
        AddressComposerPlan plan;
        bool isPlanDirty = true;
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
            if (placeholderSettings != null) DestroyImmediate(placeholderSettings);
        }

        void OnFocus() => isPlanDirty = true;

        void OnProjectChange() => isPlanDirty = true;

        void OnGUI() {
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null) {
                EditorGUILayout.HelpBox("Addressables settings not found. Create them from Window > Asset Management > Addressables > Groups.", MessageType.Warning);
                return;
            }

            float footerHeight = LOG_HEIGHT + APPLY_BUTTON_HEIGHT + EditorGUIUtility.singleLineHeight + FOOTER_PADDING * 3f;
            float contentHeight = Mathf.Max(0f, position.height - footerHeight);

            GUILayout.BeginArea(new Rect(0f, 0f, position.width, contentHeight));
            contentScroll = EditorGUILayout.BeginScrollView(contentScroll);
            _DrawContent(settings);
            EditorGUILayout.EndScrollView();
            GUILayout.EndArea();

            GUILayout.BeginArea(new Rect(FOOTER_PADDING, contentHeight + FOOTER_PADDING, position.width - FOOTER_PADDING * 2f, footerHeight - FOOTER_PADDING));
            _DrawFooter(settings);
            GUILayout.EndArea();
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

        #region Private - Content
        void _DrawContent(AddressableAssetSettings settings) {
            _DrawHowToUse();
            if (!_DrawSettingsSlot()) return;

            _RefreshPlanOnLayout(settings);
            EditorGUILayout.HelpBox(UNDO_WARNING, MessageType.None);

            using (new EditorGUILayout.HorizontalScope(GUILayout.Height(TOP_PANE_HEIGHT))) {
                _DrawGroupList(settings);
                _DrawRulePanel(settings);
            }

            _DrawPreview(settings);
        }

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
            _AddLog($"Settings asset created :: {path}");
        }
        #endregion

        #region Private - Groups
        void _DrawGroupList(AddressableAssetSettings settings) {
            float width = showGroups ? GROUP_LIST_WIDTH : GROUP_COLLAPSED_WIDTH;

            using (new EditorGUILayout.VerticalScope(GUILayout.Width(width))) {
                using (new EditorGUILayout.HorizontalScope()) {
                    showGroups = EditorGUILayout.Foldout(showGroups, "1. Groups", true, EditorStyles.foldoutHeader);
                    if (showGroups) {
                        groupSort = (AddressComposerGroupSortType)EditorGUILayout.EnumPopup(groupSort, GUILayout.Width(SORT_POPUP_WIDTH));
                    }
                }

                if (!showGroups) {
                    EditorGUILayout.LabelField($"{selectedGroupGuids.Count} checked", EditorStyles.miniLabel);
                    return;
                }

                EditorGUILayout.LabelField(GROUPS_HINT, EditorStyles.miniLabel);

                using (var scroll = new EditorGUILayout.ScrollViewScope(groupScroll, EditorStyles.helpBox)) {
                    groupScroll = scroll.scrollPosition;

                    List<AddressableAssetGroup> groups = _GetSortedGroups(settings);
                    for (int k = 0; k < groups.Count; k++) {
                        _DrawGroupRow(groups[k]);
                    }
                }
            }
        }

        List<AddressableAssetGroup> _GetSortedGroups(AddressableAssetSettings settings) {
            var groups = new List<AddressableAssetGroup>();
            List<AddressableAssetGroup> source = settings.groups;
            for (int k = 0; k < source.Count; k++) {
                if (source[k] != null) groups.Add(source[k]);
            }

            switch (groupSort) {
            case AddressComposerGroupSortType.Name:
                groups.Sort(_CompareByName);
                break;
            case AddressComposerGroupSortType.Checked:
                groups.Sort((a, b) => _CompareFlagFirst(selectedGroupGuids.Contains(a.Guid), selectedGroupGuids.Contains(b.Guid), a, b));
                break;
            case AddressComposerGroupSortType.HasRule:
                groups.Sort((a, b) => _CompareFlagFirst(_HasRule(a), _HasRule(b), a, b));
                break;
            }

            return groups;
        }

        static int _CompareByName(AddressableAssetGroup a, AddressableAssetGroup b) =>
            string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);

        static int _CompareFlagFirst(bool aFlag, bool bFlag, AddressableAssetGroup a, AddressableAssetGroup b) =>
            aFlag == bFlag ? _CompareByName(a, b) : (aFlag ? -1 : 1);

        bool _HasRule(AddressableAssetGroup group) => composerSettings.IndexOfRule(group.Guid) != AddressComposerSettingsSO.NOT_FOUND;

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

            string text = _HasRule(group) ? group.Name : group.Name + NO_RULE_SUFFIX;
            int blocking = plan == null ? 0 : plan.CountBlocking(group.Guid);
            return blocking > 0 ? $"{text} [{blocking}]" : text;
        }

        /// <summary> 그룹 이름 클릭. 포커스하고, 규칙이 없으면 만들고, Apply 대상에 넣는다. 읽기 전용 그룹은 포커스만 한다. </summary>
        void _FocusGroup(AddressableAssetGroup group) {
            focusedGroupGuid = group.Guid;
            GUI.FocusControl(null);
            if (group.ReadOnly) return;

            if (!_HasRule(group)) _AddRule(group);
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

        void _AddRule(AddressableAssetGroup group) {
            List<string> currentLabels = AddressComposerPlanner.CollectCurrentLabels(group);

            Undo.RecordObject(composerSettings, "Add Address Composer Rule");
            composerSettings.GetOrAddRule(group.Guid, currentLabels);
            EditorUtility.SetDirty(composerSettings);
            isPlanDirty = true;
            _AddLog($"Rule created :: {group.Name} (labels checked from entries: {currentLabels.Count})");
        }
        #endregion

        #region Private - Rule
        /// <summary>
        /// 고정 높이 규칙 패널. 포커스 그룹의 규칙을 그린다. 그릴 규칙이 없으면 기본값 규칙을 비활성으로 보인다.
        /// </summary>
        void _DrawRulePanel(AddressableAssetSettings settings) {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.ExpandHeight(true))) {
                AddressableAssetGroup group = _FindGroup(settings, focusedGroupGuid);
                EditorGUILayout.LabelField(group == null ? "2. Rule : (click a group)" : $"2. Rule : {group.Name}", EditorStyles.boldLabel);

                int index = group == null || group.ReadOnly ? NOT_FOUND : composerSettings.IndexOfRule(group.Guid);
                bool isEditable = index != NOT_FOUND;

                if (group != null && group.ReadOnly) {
                    EditorGUILayout.LabelField("Read-only group. Its owner package (for example Localization) manages these addresses.", EditorStyles.wordWrappedMiniLabel);
                }
                else if (group != null && !isEditable && GUILayout.Button("Create Rule", GUILayout.Height(CREATE_BUTTON_HEIGHT))) {
                    _AddRule(group);
                    GUIUtility.ExitGUI();
                }

                SerializedObject target = isEditable ? _GetSerializedSettings() : _GetSerializedPlaceholder();
                int ruleIndex = isEditable ? index : 0;

                using (var scroll = new EditorGUILayout.ScrollViewScope(ruleScroll))
                using (new EditorGUI.DisabledScope(!isEditable)) {
                    ruleScroll = scroll.scrollPosition;
                    _DrawRuleFields(settings, target, ruleIndex, isEditable ? group : null);
                }
            }
        }

        SerializedObject _GetSerializedSettings() {
            if (serializedSettings == null || serializedSettings.targetObject != composerSettings) {
                serializedSettings = new SerializedObject(composerSettings);
            }

            return serializedSettings;
        }

        /// <summary> 선택된 규칙이 없을 때 그릴 기본값 규칙. 저장하지 않는 메모리 에셋이다. </summary>
        SerializedObject _GetSerializedPlaceholder() {
            if (placeholderSettings == null) {
                placeholderSettings = CreateInstance<AddressComposerSettingsSO>();
                placeholderSettings.hideFlags = HideFlags.HideAndDontSave;
                placeholderSettings.GetOrAddRule(PLACEHOLDER_GROUP_GUID, Array.Empty<string>());
                serializedPlaceholder = null;
            }

            if (serializedPlaceholder == null) serializedPlaceholder = new SerializedObject(placeholderSettings);
            return serializedPlaceholder;
        }

        /// <summary> group 이 null 이면 예시 줄 없이 필드만 그린다 (기본값 표시용). </summary>
        void _DrawRuleFields(AddressableAssetSettings settings, SerializedObject target, int ruleIndex, AddressableAssetGroup group) {
            target.Update();
            SerializedProperty rule = target
                .FindProperty(AddressComposerSettingsSO.GROUP_RULES_FIELD)
                .GetArrayElementAtIndex(ruleIndex);
            AddressComposerGroupRule ruleObject = ((AddressComposerSettingsSO)target.targetObject).GroupRules[ruleIndex];

            EditorGUI.BeginChangeCheck();

            HTitleDrawer.Draw("Address");
            _DrawCaption(ADDRESS_CAPTION);
            _DrawAddressRootField(rule.FindPropertyRelative(AddressComposerGroupRule.BASE_FOLDER_FIELD));
            _DrawField(rule, AddressComposerGroupRule.ADDRESS_DEPTH_FIELD, "Depth", "Segments kept from the end of the path under Address Root. 0 = all.");
            _DrawField(rule, AddressComposerGroupRule.ADDRESS_SEPARATOR_FIELD, "Separator", "Joins address segments. '[' and ']' are not allowed.");
            _DrawField(rule, AddressComposerGroupRule.STRIP_EXTENSION_FIELD, "Strip Extension", "Removes the file extension from file addresses.");
            if (group != null) _DrawAddressSample(group, ruleObject);

            HTitleDrawer.Draw("Group Rename");
            _DrawCaption(GROUP_RENAME_CAPTION);
            _DrawField(rule, AddressComposerGroupRule.APPLY_GROUP_NAME_FIELD, "Rename Group", "Renames the group on Apply. " + GROUP_RENAME_NOTE);
            _DrawField(rule, AddressComposerGroupRule.GROUP_NAME_DEPTH_FIELD, "Depth", "Segments kept from the end of the entries' common folder. 0 = all.");
            _DrawField(rule, AddressComposerGroupRule.GROUP_NAME_SEPARATOR_FIELD, "Separator", "Joins group name segments. '/' and '\\' are not allowed.");
            if (group != null) _DrawGroupNameSample(group, ruleObject);

            HTitleDrawer.Draw("Labels");
            _DrawCaption(LABELS_CAPTION);
            List<string> projectLabels = settings.GetLabels();
            _DrawGroupLabelToggles(rule.FindPropertyRelative(AddressComposerGroupRule.GROUP_LABELS_FIELD), projectLabels, group);
            _DrawCaption(PREFIX_CAPTION);
            _DrawPrefixLabelPopup(rule.FindPropertyRelative(AddressComposerGroupRule.REPRESENTATIVE_LABEL_FIELD), projectLabels);

            if (!EditorGUI.EndChangeCheck()) return;

            target.ApplyModifiedProperties();
            if (target == serializedSettings) isPlanDirty = true;
        }

        static void _DrawCaption(string text) => EditorGUILayout.LabelField(text, EditorStyles.wordWrappedMiniLabel);

        static void _DrawField(SerializedProperty rule, string fieldName, string label, string tooltip) {
            EditorGUILayout.PropertyField(rule.FindPropertyRelative(fieldName), new GUIContent(label, tooltip), true);
        }

        void _DrawAddressRootField(SerializedProperty addressRoot) {
            DefaultAsset current = AssetDatabase.LoadAssetAtPath<DefaultAsset>(addressRoot.stringValue);

            EditorGUI.BeginChangeCheck();
            var picked = (DefaultAsset)EditorGUILayout.ObjectField(
                new GUIContent("Address Root", "The path up to this folder is cut from addresses. Drop a folder from the Project window."),
                current, typeof(DefaultAsset), false);

            if (EditorGUI.EndChangeCheck()) {
                string path = picked == null ? string.Empty : AssetDatabase.GetAssetPath(picked);

                if (picked != null && !AssetDatabase.IsValidFolder(path)) {
                    HLogger.Warning($"{LOG_TAG} '{path}' is not a folder. Drop a folder from the Project window.");
                    _AddLog($"Address Root ignored :: '{path}' is not a folder");
                }
                else {
                    addressRoot.stringValue = path;
                }
            }

            EditorGUILayout.LabelField(" ", addressRoot.stringValue, EditorStyles.miniLabel);
        }

        static void _DrawAddressSample(AddressableAssetGroup group, AddressComposerGroupRule rule) {
            if (!AddressComposerNaming.TryValidateSeparators(rule, out string error)) {
                EditorGUILayout.HelpBox(error, MessageType.Error);
                return;
            }

            if (!AddressComposerPlanner.TryBuildSample(group, rule, out string assetPath, out string address)) {
                EditorGUILayout.LabelField("Example: this group has no entries.", EditorStyles.miniLabel);
                return;
            }

            EditorGUILayout.LabelField("Example", assetPath, EditorStyles.miniLabel);
            EditorGUILayout.LabelField(" ", ARROW + (address ?? OUTSIDE_ROOT_TEXT), EditorStyles.boldLabel);
        }

        static void _DrawGroupNameSample(AddressableAssetGroup group, AddressComposerGroupRule rule) {
            string groupName = AddressComposerPlanner.BuildGroupName(group, rule);
            string text = rule.ApplyGroupName ? group.Name + ARROW + (groupName ?? NO_GROUP_NAME_TEXT) : group.Name + " (Rename Group is off)";
            EditorGUILayout.LabelField("Example", text, EditorStyles.miniLabel);
        }

        /// <summary>
        /// 프로젝트 레이블 토글 목록. 체크 = 이 그룹 레이블 목록에 포함. 프로젝트에서 지워진 레이블이 목록에 남아 있으면 (missing) 으로 보인다.
        /// </summary>
        void _DrawGroupLabelToggles(SerializedProperty groupLabels, List<string> projectLabels, AddressableAssetGroup group) {
            List<string> selected = _ReadStrings(groupLabels);
            var all = new List<string>(projectLabels);
            for (int k = 0; k < selected.Count; k++) {
                if (!all.Contains(selected[k])) all.Add(selected[k]);
            }

            using (new EditorGUILayout.HorizontalScope()) {
                showLabelToggles = EditorGUILayout.Foldout(showLabelToggles, $"Group Labels ({selected.Count}/{all.Count})", true);
                GUILayout.FlexibleSpace();
                if (group != null && GUILayout.Button(new GUIContent("Use current", "Check exactly the labels the entries have now"), EditorStyles.miniButton)) {
                    _WriteStrings(groupLabels, AddressComposerPlanner.CollectCurrentLabels(group));
                    _AddLog($"Labels set from current entries :: {group.Name}");
                }
            }

            if (!showLabelToggles) return;

            if (all.Count < 1) {
                _DrawCaption(NO_PROJECT_LABELS);
                return;
            }

            for (int start = 0; start < all.Count; start += LABELS_PER_ROW) {
                using (new EditorGUILayout.HorizontalScope()) {
                    for (int k = start; k < start + LABELS_PER_ROW && k < all.Count; k++) {
                        string label = all[k];
                        bool isSelected = selected.Contains(label);
                        string text = projectLabels.Contains(label) ? label : label + MISSING_LABEL_SUFFIX;
                        bool next = EditorGUILayout.ToggleLeft(new GUIContent(text, label), isSelected);

                        if (next == isSelected) continue;

                        if (next) _AddString(groupLabels, label);
                        else _RemoveString(groupLabels, label);
                    }
                }
            }
        }

        static void _DrawPrefixLabelPopup(SerializedProperty prefixLabel, List<string> projectLabels) {
            var options = new List<string> { NONE_OPTION };
            options.AddRange(projectLabels);

            string current = prefixLabel.stringValue;
            int index = string.IsNullOrEmpty(current) ? 0 : options.IndexOf(current);
            if (index == NOT_FOUND) {
                options.Add(current + MISSING_LABEL_SUFFIX);
                index = options.Count - 1;
            }

            int next = EditorGUILayout.Popup(new GUIContent("Prefix Label", "Expected file name prefix. Warning only."), index, options.ToArray());
            if (next == index) return;

            prefixLabel.stringValue = next == 0 ? string.Empty : options[next];
        }

        static List<string> _ReadStrings(SerializedProperty list) {
            var values = new List<string>(list.arraySize);
            for (int k = 0; k < list.arraySize; k++) {
                values.Add(list.GetArrayElementAtIndex(k).stringValue);
            }

            return values;
        }

        static void _WriteStrings(SerializedProperty list, List<string> values) {
            list.ClearArray();
            for (int k = 0; k < values.Count; k++) {
                _AddString(list, values[k]);
            }
        }

        static void _AddString(SerializedProperty list, string value) {
            int last = list.arraySize;
            list.InsertArrayElementAtIndex(last);
            list.GetArrayElementAtIndex(last).stringValue = value;
        }

        static void _RemoveString(SerializedProperty list, string value) {
            for (int k = list.arraySize - 1; k >= 0; k--) {
                if (string.Equals(list.GetArrayElementAtIndex(k).stringValue, value, StringComparison.Ordinal)) list.DeleteArrayElementAtIndex(k);
            }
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

            using (var scroll = new EditorGUILayout.ScrollViewScope(previewScroll, EditorStyles.helpBox, GUILayout.Height(previewHeight))) {
                previewScroll = scroll.scrollPosition;
                _DrawPreviewBody(settings);
            }

            _DrawPreviewSplitter();
        }

        void _DrawPreviewBody(AddressableAssetSettings settings) {
            if (plan == null) {
                EditorGUILayout.LabelField("Building the preview...", EditorStyles.miniLabel);
                return;
            }

            if (selectedGroupGuids.Count < 1) {
                EditorGUILayout.LabelField("No group is checked. Click a group name in 1. Groups.", EditorStyles.miniLabel);
                return;
            }

            EditorGUILayout.LabelField(
                $"Addresses {plan.AddressChangeCount} · Labels {plan.LabelChangeCount} · Group names {plan.GroupNameChangeCount} · " +
                $"Blocking {plan.BlockingCount} · Warnings {plan.WarningCount}",
                EditorStyles.miniLabel);

            _DrawEmptyGroupHints(settings);
            _DrawRuleErrors();
            _DrawCollisions();
            _DrawEntryTable();
        }

        /// <summary> 미리보기 아래 손잡이. 위아래로 끌어 미리보기 높이를 바꾼다. </summary>
        void _DrawPreviewSplitter() {
            Rect handle = GUILayoutUtility.GetRect(0f, SPLITTER_HEIGHT, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(new Rect(handle.x, handle.center.y - SPLITTER_LINE_THICKNESS * 0.5f, handle.width, SPLITTER_LINE_THICKNESS), SPLITTER_COLOR);
            EditorGUIUtility.AddCursorRect(handle, MouseCursor.ResizeVertical);

            int id = GUIUtility.GetControlID(SPLITTER_CONTROL_HINT, FocusType.Passive, handle);
            Event e = Event.current;

            switch (e.GetTypeForControl(id)) {
            case EventType.MouseDown:
                if (e.button != 0 || !handle.Contains(e.mousePosition)) break;
                GUIUtility.hotControl = id;
                e.Use();
                break;
            case EventType.MouseDrag:
                if (GUIUtility.hotControl != id) break;
                previewHeight = Mathf.Clamp(previewHeight + e.delta.y, MIN_PREVIEW_HEIGHT, MAX_PREVIEW_HEIGHT);
                e.Use();
                Repaint();
                break;
            case EventType.MouseUp:
                if (GUIUtility.hotControl != id) break;
                GUIUtility.hotControl = 0;
                e.Use();
                break;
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

        void _DrawEntryTable() {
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

                _DrawRowLabels(row);
                _DrawIssues(row);
            }
        }

        /// <summary> 규칙 레이블은 엔트리별 토글, 규칙 밖 레이블은 "-이름" (Apply 때 제거) 으로 보인다. </summary>
        void _DrawRowLabels(AddressComposerEntryRow row) {
            using (new EditorGUILayout.HorizontalScope(GUILayout.Width(LABEL_COLUMN_WIDTH))) {
                IReadOnlyList<AddressComposerLabelState> labels = row.Labels;

                for (int k = 0; k < labels.Count; k++) {
                    AddressComposerLabelState state = labels[k];

                    if (!state.IsInRule) {
                        Color previous = GUI.color;
                        GUI.color = BLOCKING_TINT;
                        GUILayout.Label(new GUIContent(LABEL_REMOVE_MARK + state.Label, "Not checked in Group Labels. Removed on Apply."), GUILayout.Width(LABEL_TOGGLE_WIDTH));
                        GUI.color = previous;
                        continue;
                    }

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
                _AddLog($"Error :: no rule for group {groupGuid}. Refresh the preview and try again.");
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

        #region Private - Footer
        /// <summary> 창 맨 아래 고정 영역. 로그 스택(최신이 아래) + Apply. </summary>
        void _DrawFooter(AddressableAssetSettings settings) {
            using (new EditorGUILayout.HorizontalScope()) {
                GUILayout.Label("Log", EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Clear", EditorStyles.miniButton, GUILayout.Width(CLEAR_BUTTON_WIDTH))) logs.Clear();
            }

            if (drawnLogCount != logs.Count) {
                logScroll.y = float.MaxValue;
                drawnLogCount = logs.Count;
            }

            using (var scroll = new EditorGUILayout.ScrollViewScope(logScroll, EditorStyles.helpBox, GUILayout.Height(LOG_HEIGHT))) {
                logScroll = scroll.scrollPosition;
                for (int k = 0; k < logs.Count; k++) {
                    EditorGUILayout.LabelField(logs[k], EditorStyles.wordWrappedMiniLabel);
                }
            }

            bool canApply = composerSettings != null && plan != null && plan.CanApply;
            using (new EditorGUI.DisabledScope(!canApply)) {
                if (GUILayout.Button(_BuildApplyLabel(), GUILayout.Height(APPLY_BUTTON_HEIGHT))) _Apply(settings);
            }
        }

        string _BuildApplyLabel() {
            if (composerSettings == null || plan == null) return "Apply";
            if (plan.BlockingCount > 0) return $"Apply (blocked by {plan.BlockingCount} issue(s): fix red rows or uncheck their groups)";
            if (!plan.HasChanges) return "Apply (nothing to change)";
            return $"Apply ({plan.AddressChangeCount} addresses, {plan.LabelChangeCount} labels, {plan.GroupNameChangeCount} group names)";
        }

        void _Apply(AddressableAssetSettings settings) {
            AddressComposerPlan fresh = AddressComposerPlanner.Build(settings, composerSettings, selectedGroupGuids);
            if (!fresh.CanApply) {
                isPlanDirty = true;
                _AddLog("Apply skipped :: the preview changed since it was drawn. Review it and press Apply again.");
                return;
            }

            string message =
                $"Addresses: {fresh.AddressChangeCount}\nLabels: {fresh.LabelChangeCount}\nGroup names: {fresh.GroupNameChangeCount}\n\n" +
                $"{UNDO_WARNING}\n{GROUP_RENAME_NOTE}";
            if (!EditorUtility.DisplayDialog(WINDOW_TITLE, message, "Apply", "Cancel")) {
                _AddLog("Apply cancelled");
                return;
            }

            AddressComposerApplyResult result = AddressComposerApplier.Apply(settings, fresh);
            HLogger.Log($"{LOG_TAG} Applied :: {result}");
            _AddLog($"Applied :: {result}");

            isPlanDirty = true;
            GUIUtility.ExitGUI();
        }

        void _AddLog(string message) {
            logs.Add($"[{DateTime.Now.ToString(LOG_TIME_FORMAT)}] {message}");
            if (logs.Count > MAX_LOG_COUNT) logs.RemoveAt(0);
            Repaint();
        }
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.04 레이아웃 재구성, 레이블 토글 선택
 *
 * # 변경
 * - Footer(로그 스택 + Apply)를 창 맨 아래에 고정했다. 본문은 위쪽 영역에서 따로 스크롤한다.
 * - 1. Groups: 접기, 정렬(Order / Name / Checked / HasRule).
 * - 2. Rule: 고정 높이. 선택이 없으면 기본값 규칙을 비활성으로 보인다. 제목에 그룹 이름. 섹션은 HTitleDrawer 구분선.
 * - Base Folder 를 Address Root 로 바꾸고 섹션마다 한 줄 설명을 붙였다. Style 버튼을 지웠다.
 * - 레이블: 문자열 리스트 입력 대신 프로젝트 레이블 토글(Foldout). Representative 는 Prefix Label 팝업.
 * - 3. Preview: 아래 손잡이를 끌어 높이를 바꾼다. 규칙 밖 레이블은 "-이름" 으로 제거 예정을 보인다.
 *
 * # 이유
 * - 사용자 UX 피드백 (2026-10-04). 레이블은 목록과 1:1 로 맞춘다 (설계 v1.5 D31). 문자열 입력은 오타와 제거 누락을 만든다.
 *
 * # 주의
 * - HUtil.Editor 가 HCUP.HInspector.Editor 를 참조한다 (HTitleDrawer). HInspector.Editor 는 HUtil 을 참조하지 않아 순환은 없다.
 * - 이 창은 레이블을 만들지 않는다. 새 레이블은 Addressables Groups 창에서 만든다.
 *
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
 * - 미리보기: 바뀌는 행만 보기(기본), 그룹별 머리줄에 그룹 이름 변경을 합쳤다. Apply 버튼에 변경 수, 차단 시 이유.
 *
 * # 이유
 * - 사용자 피드백: 사용법이 복잡하고 직관적이지 않다. 체크 / 클릭 / Add Rule 세 동작과 추상적인 깊이 값이 원인이었다.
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
