#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Addressables 엔트리 주소 · 레이블 · 그룹 이름을 그룹별 규칙으로 맞추는 창입니다. 에디터 전용입니다.
 *
 * 렌더 구성 ::
 * + 본문(스크롤): 사용법(접기), 설정 에셋, 1. Groups(접기 · 정렬) | 2. Rule(고정 높이), 3. Preview(고정 머리줄 + 스크롤 행, 드래그로 높이 조절).
 * + Footer(창 맨 아래 고정): 로그 스택 + Apply. 본문 레이아웃의 영향을 받지 않습니다.
 *
 * 주의사항 ::
 * + 계획은 Layout 이벤트에서만 다시 만듭니다. Layout 과 Repaint 의 컨트롤 구성이 같아야 합니다.
 * + Apply 직전에 계획을 다시 만들고, 확인 대화상자를 거칩니다. Addressables 설정은 Undo 되지 않습니다.
 * + 레이블은 프로젝트에 이미 있는 Addressables 레이블 중에서 고릅니다. 이 창은 레이블을 만들지 않습니다.
 * + Preview 맨 앞 토글을 끈 엔트리는 Apply 에서 빠집니다. 설정 에셋에 저장되어 다음 Apply 에서도 빠집니다.
 * + Preview 행 선택은 탐색기와 같습니다 (AddressComposerRowSelection). Preview 가 키보드 포커스를 잃거나 빈 곳을 누르면 선택이 풀립니다.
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
            "2. Rule 에서 주소 · 레이블 규칙을 고칩니다. Address 섹션의 예시 줄로 결과를 바로 봅니다.\n" +
            "3. Preview 에서 바뀌는 행을 확인합니다. 빨간 행(collision, missing asset)이 있으면 Apply 가 막힙니다.\n" +
            "   맨 앞 토글을 끄면 그 파일은 Apply 에서 빠집니다 (주소 · 레이블 유지, 설정에 저장).\n" +
            "   행을 클릭해 선택합니다 (Shift 범위 · Ctrl 개별 · Ctrl+A 또는 Select All 전체 · 방향키 · Esc 해제). Space 는 선택 행의 토글을 한 번에 바꿉니다.\n" +
            "   Labels 칸을 누르면 레이블 선택 창이 열립니다. 그룹 레이블 밖 레이블도 이 파일에만 붙일 수 있습니다.\n" +
            "4. 아래 Apply 를 누릅니다. Addressables 설정은 Undo 되지 않으니 먼저 커밋하세요.";
        const string ADDRESS_CAPTION =
            "주소 = 에셋 경로에서 앞쪽 Skip 마디를 버린 나머지입니다 (Skip 1 = 'Assets/' 만 버림). " +
            "파일 이름까지 지울 만큼 큰 Skip 은 무시하고 파일 이름은 남깁니다. File Name Only 를 켜면 파일 이름만 씁니다.";
        const string LABELS_CAPTION =
            "체크한 레이블이 이 그룹 엔트리들의 레이블이 됩니다. Apply 하면 체크 안 된 레이블은 엔트리에서 빠집니다. " +
            "새 레이블은 Addressables Groups 창에서 만든 뒤 돌아와 체크하세요.";
        const string PREFIX_CAPTION =
            "Prefix Label: 파일 이름이 이 레이블로 시작하는지 검사합니다 (예: Eliza_Attack.wav). " +
            "다르면 미리보기에 prefix 경고만 띄우고 Apply 는 막지 않습니다. 고른 레이블은 엔트리에도 붙습니다.";
        const string UNDO_WARNING = "Addressables settings are not undoable. Commit or stash your changes before Apply.";
        const string GROUPS_HINT = "Click a name to edit. Checked groups are applied.";
        const string EMPTY_GROUP_HINT = "has no entries. Add assets to it in Window > Asset Management > Addressables > Groups, then come back.";
        const string NO_PROJECT_LABELS = "프로젝트에 Addressables 레이블이 없습니다. Addressables Groups 창에서 레이블을 만든 뒤 돌아오세요.";
        const string READ_ONLY_SUFFIX = " (read-only)";
        const string NO_RULE_SUFFIX = " (no rule)";
        const string MISSING_LABEL_SUFFIX = " (missing)";
        const string NONE_OPTION = "(none)";
        const string NO_ADDRESS_TEXT = "-";
        const string MISSING_ASSET_TEXT = "(missing asset)";
        const string SKIP_IGNORED_FORMAT = "Skip {0} goes past the file name. The extra part is ignored.";
        const string ISSUE_COLLISION_TEXT = "collision";
        const string ISSUE_MISSING_TEXT = "missing asset";
        const string ISSUE_PREFIX_TEXT = "prefix";
        const string ROW_CHANGE_TEXT = "change";
        const string ROW_SAME_TEXT = "-";
        const string ROW_EXCLUDED_TEXT = "excluded";
        const string LABEL_ADD_MARK = "+";
        const string LABEL_REMOVE_MARK = "-";
        const string LABEL_SEPARATOR = ", ";
        const string NO_LABEL_TEXT = "-";
        const string LABEL_ADD_COLOR = "#7CDB7C";
        const string LABEL_REMOVE_COLOR = "#FF7A7A";
        const string SELECT_ALL_COMMAND = "SelectAll";
        const string SELECT_ALL_TOOLTIP = "Select every visible row. Click again to clear. Space toggles Apply of the selected rows.";
        const string NOTHING_TO_CHANGE_TEXT = "Nothing to change. Turn off Changes only to see every row.";
        const string ARROW = "  →  ";
        const string LOG_TIME_FORMAT = "HH:mm:ss";
        const int MAX_LOG_COUNT = 100;
        const int NOT_FOUND = -1;
        const int MOVE_UP = -1;
        const int MOVE_DOWN = 1;
        const int DOUBLE_CLICK = 2;

        const float GROUP_LIST_WIDTH = 260f;
        const float GROUP_COLLAPSED_WIDTH = 120f;
        const float SORT_POPUP_WIDTH = 80f;
        const float TOP_PANE_HEIGHT = 360f;
        const float TOGGLE_WIDTH = 18f;
        const float ASSET_COLUMN_WIDTH = 220f;
        const float ADDRESS_COLUMN_MIN_WIDTH = 160f;
        const float CURRENT_LABEL_COLUMN_WIDTH = 180f;
        const float LABEL_COLUMN_WIDTH = 200f;
        const float FOCUS_BORDER_THICKNESS = 1f;
        const float ISSUE_COLUMN_WIDTH = 150f;
        const float REFRESH_BUTTON_WIDTH = 64f;
        const float CHANGES_ONLY_WIDTH = 100f;
        const float SELECT_ALL_WIDTH = 72f;
        const float CLEAR_BUTTON_WIDTH = 48f;
        const float MIN_TOP_PANE_HEIGHT = 160f;
        const float MIN_PREVIEW_HEIGHT = 120f;
        const float PREVIEW_BOTTOM_PADDING = 4f;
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
        static readonly int PREVIEW_CONTROL_HINT = "AddressComposerPreview".GetHashCode();
        static readonly Color SELECTED_ROW_COLOR = new Color(0.24f, 0.49f, 0.91f, 0.35f);
        static readonly Color FOCUS_BORDER_COLOR = new Color(0.24f, 0.49f, 0.91f, 0.9f);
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
        AddressComposerGroupSortType groupSort = AddressComposerGroupSortType.Order;
        [SerializeField]
        float topPaneHeight = TOP_PANE_HEIGHT;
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
        Rect splitterScreenRect;
        bool isDraggingSplitter;
        float contentHeight;
        float previewTop;
        float previewHeight = MIN_PREVIEW_HEIGHT;
        readonly AddressComposerRowSelection rowSelection = new();
        readonly List<AddressComposerEntryRow> visibleRows = new();
        readonly List<string> visibleGuids = new();
        // 행의 스크롤 안 영역 (Repaint 에서 기록). 방향키 이동 때 화면을 따라 스크롤한다.
        readonly Dictionary<string, Rect> rowRects = new(StringComparer.Ordinal);
        int previewControlId;
        Rect previewScreenRect;
        bool isLabelPopupOpen;
        GUIStyle headerStyle;
        GUIStyle labelButtonStyle;
        #endregion

        #region Menu
        /// <summary> 창을 연다. 메뉴 외에 다른 에디터 창 버튼에서도 열 수 있게 공개한다. </summary>
        [MenuItem(MENU_PATH)]
        public static void Open() => GetWindow<AddressComposerWindow>(WINDOW_TITLE);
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

        // 다른 창으로 포커스가 넘어가면 선택을 푼다. 레이블 선택 창이 열릴 때는 유지한다.
        void OnLostFocus() {
            if (isLabelPopupOpen) return;
            rowSelection.Clear();
            Repaint();
        }

        void OnProjectChange() => isPlanDirty = true;

        void OnGUI() {
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null) {
                EditorGUILayout.HelpBox("Addressables settings not found. Create them from Window > Asset Management > Addressables > Groups.", MessageType.Warning);
                return;
            }

            _ReleasePreviewFocusOnOutsideClick();
            _HandleSplitterDrag();

            float footerHeight = LOG_HEIGHT + APPLY_BUTTON_HEIGHT + EditorGUIUtility.singleLineHeight + FOOTER_PADDING * 3f;
            contentHeight = Mathf.Max(0f, position.height - footerHeight);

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

            using (new EditorGUILayout.HorizontalScope(GUILayout.Height(topPaneHeight))) {
                _DrawGroupList(settings);
                _DrawRulePanel(settings);
            }

            _DrawPreviewSplitter();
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
            // File Name Only 면 마디를 버리거나 잇지 않으므로 Skip · Separator 를 비활성으로 둔다 (자리는 유지).
            bool isFileNameOnly = rule.FindPropertyRelative(AddressComposerGroupRule.FILE_NAME_ONLY_FIELD).boolValue;
            using (new EditorGUI.DisabledScope(isFileNameOnly)) {
                _DrawField(rule, AddressComposerGroupRule.SKIP_SEGMENTS_FIELD, "Skip", "Leading path segments removed from the address. 1 = 'Assets/'. Values past the file name are ignored.");
                _DrawField(rule, AddressComposerGroupRule.ADDRESS_SEPARATOR_FIELD, "Separator", "Joins address segments. '[' and ']' are not allowed.");
            }
            _DrawField(rule, AddressComposerGroupRule.FILE_NAME_ONLY_FIELD, "File Name Only", "Use only the file (or folder) name. Skip and Separator are not used.");
            _DrawField(rule, AddressComposerGroupRule.STRIP_EXTENSION_FIELD, "Strip Extension", "Removes the file extension from file addresses.");
            if (group != null) _DrawAddressSample(group, ruleObject);

            HTitleDrawer.Draw("Labels");
            _DrawCaption(LABELS_CAPTION);
            List<string> projectLabels = settings.GetLabels();
            _DrawGroupLabelDropdown(rule.FindPropertyRelative(AddressComposerGroupRule.GROUP_LABELS_FIELD), projectLabels, group);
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
            EditorGUILayout.LabelField("Cut", AddressComposerNaming.BuildCutPrefix(assetPath, rule), EditorStyles.miniLabel);
            EditorGUILayout.LabelField(" ", ARROW + (address ?? MISSING_ASSET_TEXT), EditorStyles.boldLabel);

            int segmentCount = AddressComposerNaming.CountSegments(assetPath);
            if (!rule.FileNameOnly && AddressComposerNaming.IsSkipIgnored(rule.SkipSegments, segmentCount)) {
                EditorGUILayout.LabelField(string.Format(SKIP_IGNORED_FORMAT, rule.SkipSegments), EditorStyles.wordWrappedMiniLabel);
            }
        }

        /// <summary>
        /// 그룹 레이블을 버튼 한 줄로 보이고, 누르면 레이블 선택 창을 연다. 프로젝트에서 지워진 레이블이 목록에 남아 있으면 (missing) 으로 보인다.
        /// </summary>
        void _DrawGroupLabelDropdown(SerializedProperty groupLabels, List<string> projectLabels, AddressableAssetGroup group) {
            List<string> selected = _ReadStrings(groupLabels);

            using (new EditorGUILayout.HorizontalScope()) {
                EditorGUILayout.PrefixLabel(new GUIContent($"Group Labels ({selected.Count})", "Labels every entry of this group gets on Apply"));

                var content = new GUIContent(_BuildGroupLabelsText(selected, projectLabels, true), _BuildGroupLabelsText(selected, projectLabels, false));
                Rect rect = GUILayoutUtility.GetRect(content, _LabelButtonStyle, GUILayout.ExpandWidth(true));
                if (GUI.Button(rect, content, _LabelButtonStyle) && group != null) _OpenGroupLabelPopup(group, selected, projectLabels, rect);

                if (group != null && GUILayout.Button(new GUIContent("Use current", "Check exactly the labels the entries have now"), EditorStyles.miniButton, GUILayout.ExpandWidth(false))) {
                    _WriteStrings(groupLabels, AddressComposerPlanner.CollectCurrentLabels(group));
                    _AddLog($"Labels set from current entries :: {group.Name}");
                }
            }

            if (projectLabels.Count < 1) _DrawCaption(NO_PROJECT_LABELS);
        }

        static string _BuildGroupLabelsText(List<string> selected, List<string> projectLabels, bool isRichText) {
            if (selected.Count < 1) return NO_LABEL_TEXT;

            var parts = new List<string>(selected.Count);
            for (int k = 0; k < selected.Count; k++) {
                string label = selected[k];
                parts.Add(projectLabels.Contains(label) ? label : _Mark(label + MISSING_LABEL_SUFFIX, LABEL_REMOVE_COLOR, isRichText));
            }

            return string.Join(LABEL_SEPARATOR, parts);
        }

        // 창의 목록 = 프로젝트 레이블 + 지워졌지만 규칙에 남은 레이블 (체크를 풀어 정리할 수 있게).
        void _OpenGroupLabelPopup(AddressableAssetGroup group, List<string> selected, List<string> projectLabels, Rect activatorRect) {
            var all = new List<string>(projectLabels);
            for (int k = 0; k < selected.Count; k++) {
                if (!all.Contains(selected[k])) all.Add(selected[k]);
            }

            string groupGuid = group.Guid;
            isLabelPopupOpen = true;
            PopupWindow.Show(activatorRect, new AddressComposerLabelPopup(
                all,
                label => _IsGroupLabel(groupGuid, label),
                (label, isOn) => _HandleGroupLabelToggled(groupGuid, label, isOn),
                _HandleLabelPopupClosed));
        }

        bool _IsGroupLabel(string groupGuid, string label) {
            if (!composerSettings.TryGetRule(groupGuid, out AddressComposerGroupRule rule)) return false;

            IReadOnlyList<string> groupLabels = rule.GroupLabels;
            for (int k = 0; k < groupLabels.Count; k++) {
                if (string.Equals(groupLabels[k], label, StringComparison.Ordinal)) return true;
            }

            return false;
        }

        // 규칙 필드와 같은 SerializedProperty 경로로 고친다. Undo 와 저장 표시가 필드 편집과 같아진다.
        void _HandleGroupLabelToggled(string groupGuid, string label, bool isOn) {
            int ruleIndex = composerSettings.IndexOfRule(groupGuid);
            if (ruleIndex == NOT_FOUND) {
                HLogger.Error($"{LOG_TAG} No rule for group {groupGuid}. Refresh the preview and try again.");
                _AddLog($"Error :: no rule for group {groupGuid}. Refresh the preview and try again.");
                return;
            }

            SerializedObject target = _GetSerializedSettings();
            target.Update();
            SerializedProperty groupLabels = target
                .FindProperty(AddressComposerSettingsSO.GROUP_RULES_FIELD)
                .GetArrayElementAtIndex(ruleIndex)
                .FindPropertyRelative(AddressComposerGroupRule.GROUP_LABELS_FIELD);

            if (isOn) _AddString(groupLabels, label);
            else _RemoveString(groupLabels, label);

            target.ApplyModifiedProperties();
            isPlanDirty = true;
            Repaint();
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
            // 키보드 포커스 판정용 id. 매 이벤트 같은 순서로 받아야 같은 값이 나온다.
            previewControlId = GUIUtility.GetControlID(PREVIEW_CONTROL_HINT, FocusType.Keyboard);
            _CollectVisibleRows();
            _ReleaseSelectionWhenUnfocused();
            _HandlePreviewKeys();

            EditorGUILayout.Space(SECTION_SPACE);

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar)) {
                GUILayout.Label("3. Preview", EditorStyles.boldLabel);

                EditorGUI.BeginChangeCheck();
                showChangesOnly = GUILayout.Toggle(showChangesOnly, new GUIContent("Changes only", "Hide rows that stay the same"), EditorStyles.toolbarButton, GUILayout.Width(CHANGES_ONLY_WIDTH));
                if (EditorGUI.EndChangeCheck()) previewScroll = Vector2.zero;

                _DrawSelectAllButton();

                previewFilter = EditorGUILayout.TextField(previewFilter, EditorStyles.toolbarSearchField);
                if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(REFRESH_BUTTON_WIDTH))) isPlanDirty = true;
            }

            Rect toolbarRect = GUILayoutUtility.GetLastRect();
            Rect headerRect = _DrawFixedHeader();
            if (Event.current.type == EventType.Repaint) _MeasurePreviewTop();

            using (var scroll = new EditorGUILayout.ScrollViewScope(previewScroll, EditorStyles.helpBox, GUILayout.Height(previewHeight))) {
                previewScroll = scroll.scrollPosition;
                _DrawPreviewBody(settings);
            }

            Rect scrollRect = GUILayoutUtility.GetLastRect();
            _HandlePreviewBackgroundClick(scrollRect);
            if (Event.current.type == EventType.Repaint) _RecordPreviewArea(toolbarRect, scrollRect);
        }

        /// <summary>
        /// 미리보기가 Footer 위까지 남은 높이를 채우도록 높이를 정한다. 값은 Repaint 에서 재고 다음 Layout 에 쓴다.
        /// </summary>
        void _MeasurePreviewTop() {
            previewTop = GUILayoutUtility.GetLastRect().yMax - contentScroll.y;
            float fitted = Mathf.Max(MIN_PREVIEW_HEIGHT, contentHeight - previewTop - PREVIEW_BOTTOM_PADDING);
            if (Mathf.Approximately(fitted, previewHeight)) return;

            previewHeight = fitted;
            Repaint();
        }

        /// <summary> 스크롤 밖에 고정된 요약 줄과 열 이름 줄. 표를 보일 수 없으면 그리지 않고 빈 영역을 돌려준다. </summary>
        Rect _DrawFixedHeader() {
            if (!_CanShowTable()) return Rect.zero;

            EditorGUILayout.LabelField(
                $"Addresses {plan.AddressChangeCount} · Labels {plan.LabelChangeCount} · " +
                $"Blocking {plan.BlockingCount} · Warnings {plan.WarningCount} · Excluded {plan.ExcludedCount} · Selected {rowSelection.Count}",
                EditorStyles.miniLabel);

            using (new EditorGUILayout.HorizontalScope(_HeaderStyle)) {
                // 행의 Apply 토글과 열을 맞추려고 같은 스타일 · 폭의 빈 자리를 둔다.
                GUILayoutUtility.GetRect(GUIContent.none, GUI.skin.toggle, GUILayout.Width(TOGGLE_WIDTH));
                GUILayout.Label("Asset", EditorStyles.boldLabel, GUILayout.Width(ASSET_COLUMN_WIDTH));
                GUILayout.Label("Current", EditorStyles.boldLabel, GUILayout.MinWidth(ADDRESS_COLUMN_MIN_WIDTH), GUILayout.ExpandWidth(true));
                GUILayout.Label("New", EditorStyles.boldLabel, GUILayout.MinWidth(ADDRESS_COLUMN_MIN_WIDTH), GUILayout.ExpandWidth(true));
                GUILayout.Label("Current Labels", EditorStyles.boldLabel, GUILayout.Width(CURRENT_LABEL_COLUMN_WIDTH));
                GUILayout.Label("Labels", EditorStyles.boldLabel, GUILayout.Width(LABEL_COLUMN_WIDTH));
                GUILayout.Label("Issues", EditorStyles.boldLabel, GUILayout.Width(ISSUE_COLUMN_WIDTH));
                // 아래 스크롤 행과 열을 맞추려고 세로 스크롤바 폭만큼 비운다.
                GUILayout.Space(GUI.skin.verticalScrollbar.fixedWidth);
            }

            return GUILayoutUtility.GetLastRect();
        }

        bool _CanShowTable() => plan != null && selectedGroupGuids.Count > 0;

        GUIStyle _HeaderStyle {
            get {
                // 스크롤 영역 (helpBox) 과 같은 좌우 여백이라야 열이 맞는다.
                if (headerStyle != null) return headerStyle;

                RectOffset padding = EditorStyles.helpBox.padding;
                headerStyle = new GUIStyle { padding = new RectOffset(padding.left, padding.right, 0, 0) };
                return headerStyle;
            }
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

            _DrawEmptyGroupHints(settings);
            _DrawRuleErrors();
            _DrawCollisions();
            _DrawEntryRows();
        }

        /// <summary>
        /// 규칙 패널과 미리보기 사이 손잡이를 그린다. 입력은 _HandleSplitterDrag 가 받으므로 여기서는 화면 좌표만 기록한다.
        /// </summary>
        void _DrawPreviewSplitter() {
            Rect handle = GUILayoutUtility.GetRect(0f, SPLITTER_HEIGHT, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(new Rect(handle.x, handle.center.y - SPLITTER_LINE_THICKNESS * 0.5f, handle.width, SPLITTER_LINE_THICKNESS), SPLITTER_COLOR);
            EditorGUIUtility.AddCursorRect(handle, MouseCursor.ResizeVertical);

            if (Event.current.type == EventType.Repaint) splitterScreenRect = GUIUtility.GUIToScreenRect(handle);
        }

        /// <summary>
        /// 손잡이 드래그. OnGUI 맨 앞(창 좌표)에서 화면 좌표로 판정한다. 본문 영역 밖(Footer)을 누른 것은 무시한다.
        /// 끌면 위 패널(Groups · Rule) 높이가 바뀌고, 미리보기는 남은 높이를 채운다.
        /// </summary>
        void _HandleSplitterDrag() {
            Event e = Event.current;
            int id = GUIUtility.GetControlID(SPLITTER_CONTROL_HINT, FocusType.Passive);

            switch (e.type) {
            case EventType.MouseDown:
                if (e.button != 0 || e.mousePosition.y >= contentHeight) break;
                if (!splitterScreenRect.Contains(GUIUtility.GUIToScreenPoint(e.mousePosition))) break;
                isDraggingSplitter = true;
                GUIUtility.hotControl = id;
                e.Use();
                break;
            case EventType.MouseDrag:
                if (!isDraggingSplitter) break;
                // 아래로 끌면 위 패널이 커지고 미리보기가 줄어든다. 미리보기는 최소 높이를 지킨다.
                float maxTop = topPaneHeight + Mathf.Max(0f, previewHeight - MIN_PREVIEW_HEIGHT);
                topPaneHeight = Mathf.Clamp(topPaneHeight + e.delta.y, MIN_TOP_PANE_HEIGHT, maxTop);
                e.Use();
                Repaint();
                break;
            case EventType.MouseUp:
                if (!isDraggingSplitter) break;
                isDraggingSplitter = false;
                if (GUIUtility.hotControl == id) GUIUtility.hotControl = 0;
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

        void _DrawEntryRows() {
            string currentGroupGuid = null;
            IReadOnlyList<AddressComposerEntryRow> rows = plan.Rows;
            for (int k = 0; k < rows.Count; k++) {
                AddressComposerEntryRow row = rows[k];
                if (!string.Equals(currentGroupGuid, row.GroupGuid, StringComparison.Ordinal)) {
                    currentGroupGuid = row.GroupGuid;
                    _DrawGroupHeader(row);
                }

                if (!_IsVisible(row)) continue;

                _DrawEntryRow(row);
            }

            if (visibleRows.Count == 0 && rows.Count > 0) EditorGUILayout.LabelField(NOTHING_TO_CHANGE_TEXT, EditorStyles.miniLabel);
        }

        void _DrawGroupHeader(AddressComposerEntryRow row) {
            EditorGUILayout.Space(SECTION_SPACE);
            EditorGUILayout.LabelField(row.GroupName, EditorStyles.boldLabel);
        }

        void _DrawEntryRow(AddressComposerEntryRow row) {
            Rect rowRect = EditorGUILayout.BeginHorizontal();
            if (Event.current.type == EventType.Repaint) {
                rowRects[row.EntryGuid] = rowRect;
                if (rowSelection.IsSelected(row.EntryGuid)) EditorGUI.DrawRect(rowRect, SELECTED_ROW_COLOR);
            }

            // GUILayout 토글은 키보드 포커스를 가져가지 않는다. 눌러도 Preview 포커스와 선택이 남는다.
            bool isApplied = GUILayout.Toggle(!row.IsExcluded, GUIContent.none, GUILayout.Width(TOGGLE_WIDTH));
            if (isApplied == row.IsExcluded) _SetEntryApplied(row, isApplied);

            GUILayout.Label(new GUIContent(_BuildAssetText(row), row.AssetPath + "\nDouble-click to ping."), GUILayout.Width(ASSET_COLUMN_WIDTH));

            // 제외 행은 바뀌지 않으므로 나머지 칸을 흐리게 그리고 레이블 선택도 막는다.
            using (new EditorGUI.DisabledScope(row.IsExcluded)) {
                GUILayout.Label(new GUIContent(row.CurrentAddress, row.CurrentAddress), GUILayout.MinWidth(ADDRESS_COLUMN_MIN_WIDTH), GUILayout.ExpandWidth(true));

                string newText = row.NewAddress ?? NO_ADDRESS_TEXT;
                GUIStyle newStyle = row.HasAddressChange ? EditorStyles.boldLabel : EditorStyles.label;
                GUILayout.Label(new GUIContent(newText, newText), newStyle, GUILayout.MinWidth(ADDRESS_COLUMN_MIN_WIDTH), GUILayout.ExpandWidth(true));

                string currentLabels = _BuildCurrentLabelsText(row);
                GUILayout.Label(new GUIContent(currentLabels, currentLabels), GUILayout.Width(CURRENT_LABEL_COLUMN_WIDTH));

                _DrawLabelDropdown(row);
                _DrawIssues(row);
            }

            EditorGUILayout.EndHorizontal();
            _HandleRowClick(row, rowRect);
        }

        /// <summary> 행 안 컨트롤 (토글 · 레이블 칸) 이 먼저 쓴 클릭은 건너뛴다. 남은 클릭만 선택으로 처리한다. </summary>
        void _HandleRowClick(AddressComposerEntryRow row, Rect rowRect) {
            Event e = Event.current;
            if (e.type != EventType.MouseDown || e.button != 0 || !rowRect.Contains(e.mousePosition)) return;

            _FocusPreview();
            if (e.clickCount == DOUBLE_CLICK) {
                EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(row.AssetPath));
                e.Use();
                return;
            }

            rowSelection.Click(visibleGuids, row.EntryGuid, e.shift, EditorGUI.actionKey);
            e.Use();
        }

        /// <summary> 목표 레이블을 현재와 비교해 보인다 (+ 추가, - 제거). 누르면 레이블 선택 창이 열린다. </summary>
        void _DrawLabelDropdown(AddressComposerEntryRow row) {
            var content = new GUIContent(_BuildTargetLabelsText(row, true), _BuildTargetLabelsText(row, false));
            Rect rect = GUILayoutUtility.GetRect(content, _LabelButtonStyle, GUILayout.Width(LABEL_COLUMN_WIDTH));
            if (!GUI.Button(rect, content, _LabelButtonStyle)) return;

            _OpenLabelPopup(row, rect);
        }

        GUIStyle _LabelButtonStyle {
            get {
                if (labelButtonStyle != null) return labelButtonStyle;

                labelButtonStyle = new GUIStyle(EditorStyles.popup) { richText = true, clipping = TextClipping.Clip };
                return labelButtonStyle;
            }
        }

        static string _BuildCurrentLabelsText(AddressComposerEntryRow row) {
            var parts = new List<string>();
            IReadOnlyList<AddressComposerLabelState> labels = row.Labels;
            for (int k = 0; k < labels.Count; k++) {
                if (labels[k].IsCurrentlyOn) parts.Add(labels[k].Label);
            }

            return parts.Count > 0 ? string.Join(LABEL_SEPARATOR, parts) : NO_LABEL_TEXT;
        }

        /// <summary> 제외 행은 바뀌지 않으므로 현재 레이블을 그대로 보인다. </summary>
        static string _BuildTargetLabelsText(AddressComposerEntryRow row, bool isRichText) {
            if (row.IsExcluded) return _BuildCurrentLabelsText(row);

            var parts = new List<string>();
            IReadOnlyList<AddressComposerLabelState> labels = row.Labels;
            for (int k = 0; k < labels.Count; k++) {
                AddressComposerLabelState state = labels[k];
                if (state.IsEnabled && state.IsCurrentlyOn) parts.Add(state.Label);
                else if (state.IsEnabled) parts.Add(_Mark(LABEL_ADD_MARK + state.Label, LABEL_ADD_COLOR, isRichText));
                else if (state.IsCurrentlyOn) parts.Add(_Mark(LABEL_REMOVE_MARK + state.Label, LABEL_REMOVE_COLOR, isRichText));
            }

            return parts.Count > 0 ? string.Join(LABEL_SEPARATOR, parts) : NO_LABEL_TEXT;
        }

        static string _Mark(string text, string color, bool isRichText) => isRichText ? $"<color={color}>{text}</color>" : text;

        void _DrawIssues(AddressComposerEntryRow row) {
            Color previous = GUI.color;
            if (row.IsBlocking) GUI.color = BLOCKING_TINT;
            else if (row.HasWarning) GUI.color = WARNING_TINT;

            GUILayout.Label(_BuildIssueText(row), GUILayout.Width(ISSUE_COLUMN_WIDTH));
            GUI.color = previous;
        }

        bool _IsVisible(AddressComposerEntryRow row) {
            // 제외 행은 바뀌는 것이 없어도 보여 준다. 숨기면 토글을 다시 켤 곳이 없다.
            bool hasSomething = row.IsExcluded || row.HasAddressChange || row.HasLabelChange || row.Issues != AddressComposerIssueType.None;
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
            if (row.IsExcluded) return ROW_EXCLUDED_TEXT;

            var parts = new List<string>();
            if ((row.Issues & AddressComposerIssueType.AddressCollision) != 0) parts.Add(ISSUE_COLLISION_TEXT);
            if ((row.Issues & AddressComposerIssueType.MissingAsset) != 0) parts.Add(ISSUE_MISSING_TEXT);
            if ((row.Issues & AddressComposerIssueType.PrefixMismatch) != 0) parts.Add(ISSUE_PREFIX_TEXT);

            if (parts.Count > 0) return string.Join(", ", parts);
            return row.HasAddressChange || row.HasLabelChange ? ROW_CHANGE_TEXT : ROW_SAME_TEXT;
        }
        #endregion

        #region Private - Selection
        // 이번 이벤트에 보이는 행. 범위 선택 · 방향키 · 전체 선택이 이 순서를 쓴다.
        void _CollectVisibleRows() {
            visibleRows.Clear();
            visibleGuids.Clear();
            if (plan == null) return;

            IReadOnlyList<AddressComposerEntryRow> rows = plan.Rows;
            for (int k = 0; k < rows.Count; k++) {
                if (!_IsVisible(rows[k])) continue;

                visibleRows.Add(rows[k]);
                visibleGuids.Add(rows[k].EntryGuid);
            }

            rowSelection.RemoveHidden(visibleGuids);
        }

        // 검색창 · Rule 칸 등 다른 컨트롤이 키보드 포커스를 가져가면 선택을 푼다.
        void _ReleaseSelectionWhenUnfocused() {
            if (rowSelection.Count < 1 || isLabelPopupOpen) return;
            if (GUIUtility.keyboardControl == previewControlId) return;

            rowSelection.Clear();
        }

        // Preview 밖 (Groups · Rule · Footer) 을 누르면 포커스와 선택을 푼다. 버튼은 키보드 포커스를 바꾸지 않아 따로 본다.
        void _ReleasePreviewFocusOnOutsideClick() {
            Event e = Event.current;
            if (e.type != EventType.MouseDown) return;
            if (previewScreenRect.Contains(GUIUtility.GUIToScreenPoint(e.mousePosition))) return;

            if (GUIUtility.keyboardControl == previewControlId) GUIUtility.keyboardControl = 0;
            rowSelection.Clear();
        }

        void _HandlePreviewBackgroundClick(Rect scrollRect) {
            Event e = Event.current;
            if (e.type != EventType.MouseDown || !scrollRect.Contains(e.mousePosition)) return;

            _FocusPreview();
            rowSelection.Clear();
            e.Use();
        }

        void _HandlePreviewKeys() {
            if (GUIUtility.keyboardControl != previewControlId) return;

            Event e = Event.current;
            bool isSelectAllCommand = e.commandName == SELECT_ALL_COMMAND;
            if (e.type == EventType.ValidateCommand && isSelectAllCommand) {
                e.Use();
                return;
            }

            if (e.type == EventType.ExecuteCommand && isSelectAllCommand) {
                rowSelection.SelectAll(visibleGuids);
                e.Use();
                return;
            }

            if (e.type != EventType.KeyDown) return;

            switch (e.keyCode) {
            case KeyCode.Space: _ToggleSelectedApply(); break;
            case KeyCode.Escape: rowSelection.Clear(); break;
            case KeyCode.UpArrow: _MoveSelection(MOVE_UP, e.shift); break;
            case KeyCode.DownArrow: _MoveSelection(MOVE_DOWN, e.shift); break;
            case KeyCode.A when EditorGUI.actionKey: rowSelection.SelectAll(visibleGuids); break;
            default: return;
            }

            e.Use();
            Repaint();
        }

        /// <summary> 선택 행 중 하나라도 꺼져 있으면 모두 켜고, 모두 켜져 있으면 모두 끈다. </summary>
        void _ToggleSelectedApply() {
            if (rowSelection.Count < 1) return;

            bool hasExcluded = false;
            for (int k = 0; k < visibleRows.Count; k++) {
                if (rowSelection.IsSelected(visibleRows[k].EntryGuid) && visibleRows[k].IsExcluded) {
                    hasExcluded = true;
                    break;
                }
            }

            Undo.RecordObject(composerSettings, hasExcluded ? "Include Address Composer Entries" : "Exclude Address Composer Entries");
            for (int k = 0; k < visibleRows.Count; k++) {
                AddressComposerEntryRow row = visibleRows[k];
                if (!rowSelection.IsSelected(row.EntryGuid)) continue;
                if (!composerSettings.TryGetRule(row.GroupGuid, out AddressComposerGroupRule rule)) continue;

                if (hasExcluded) rule.IncludeEntry(row.EntryGuid);
                else rule.ExcludeEntry(row.EntryGuid);
            }

            _MarkRuleChanged();
        }

        void _MoveSelection(int step, bool isRange) {
            rowSelection.Move(visibleGuids, step, isRange);
            _ScrollTo(rowSelection.Cursor);
        }

        // 행이 스크롤 영역 밖이면 보이도록 스크롤을 옮긴다. 행 영역은 마지막 Repaint 에서 기록한 값이다.
        void _ScrollTo(string entryGuid) {
            if (entryGuid == null || !rowRects.TryGetValue(entryGuid, out Rect rect)) return;

            if (rect.yMin < previewScroll.y) previewScroll.y = rect.yMin;
            else if (rect.yMax > previewScroll.y + previewHeight) previewScroll.y = rect.yMax - previewHeight;
        }

        void _FocusPreview() => GUIUtility.keyboardControl = previewControlId;

        /// <summary> 툴바 Select All. 보이는 행이 모두 선택이면 눌린 모양이고, 누르면 전체 해제. 아니면 전체 선택. </summary>
        void _DrawSelectAllButton() {
            bool isAllSelected = rowSelection.AreAllSelected(visibleGuids);
            bool next = GUILayout.Toggle(isAllSelected, new GUIContent("Select All", SELECT_ALL_TOOLTIP), EditorStyles.toolbarButton, GUILayout.Width(SELECT_ALL_WIDTH));
            if (next == isAllSelected) return;

            if (isAllSelected) rowSelection.Clear();
            else rowSelection.SelectAll(visibleGuids);
            _FocusPreview();
        }

        // Preview 영역 = 툴바부터 스크롤 끝까지. 툴바 버튼 (Select All 등) 을 눌러도 "Preview 밖 클릭" 으로 선택이 풀리지 않게 한다.
        void _RecordPreviewArea(Rect toolbarRect, Rect scrollRect) {
            Rect area = Rect.MinMaxRect(Mathf.Min(toolbarRect.xMin, scrollRect.xMin), toolbarRect.yMin, Mathf.Max(toolbarRect.xMax, scrollRect.xMax), scrollRect.yMax);
            previewScreenRect = GUIUtility.GUIToScreenRect(area);

            if (GUIUtility.keyboardControl == previewControlId) _DrawFocusBorder(scrollRect);
        }

        static void _DrawFocusBorder(Rect rect) {
            float t = FOCUS_BORDER_THICKNESS;
            EditorGUI.DrawRect(new Rect(rect.xMin, rect.yMin, rect.width, t), FOCUS_BORDER_COLOR);
            EditorGUI.DrawRect(new Rect(rect.xMin, rect.yMax - t, rect.width, t), FOCUS_BORDER_COLOR);
            EditorGUI.DrawRect(new Rect(rect.xMin, rect.yMin, t, rect.height), FOCUS_BORDER_COLOR);
            EditorGUI.DrawRect(new Rect(rect.xMax - t, rect.yMin, t, rect.height), FOCUS_BORDER_COLOR);
        }
        #endregion

        #region Private - Entry Toggle
        void _SetEntryApplied(AddressComposerEntryRow row, bool isApplied) {
            string undoName = isApplied ? "Include Address Composer Entry" : "Exclude Address Composer Entry";
            if (!_TryRecordRule(row.GroupGuid, undoName, out AddressComposerGroupRule rule)) return;

            if (isApplied) rule.IncludeEntry(row.EntryGuid);
            else rule.ExcludeEntry(row.EntryGuid);
            _MarkRuleChanged();
        }
        #endregion

        #region Private - Entry Labels
        void _OpenLabelPopup(AddressComposerEntryRow row, Rect activatorRect) {
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
            string groupGuid = row.GroupGuid;
            string entryGuid = row.EntryGuid;

            isLabelPopupOpen = true;
            PopupWindow.Show(activatorRect, new AddressComposerLabelPopup(
                settings.GetLabels(),
                label => _IsTargetLabel(groupGuid, entryGuid, label),
                (label, isOn) => _HandleLabelToggled(groupGuid, entryGuid, label, isOn),
                _HandleLabelPopupClosed));
        }

        // 규칙에서 바로 읽는다. 계획은 Layout 에서만 다시 만들어지므로 열린 창에는 늦게 반영된다.
        bool _IsTargetLabel(string groupGuid, string entryGuid, string label) {
            if (!composerSettings.TryGetRule(groupGuid, out AddressComposerGroupRule rule)) return false;

            return rule.GetManagedLabels().Contains(label)
                ? !rule.IsLabelDisabled(entryGuid, label)
                : rule.IsLabelAdded(entryGuid, label);
        }

        void _HandleLabelToggled(string groupGuid, string entryGuid, string label, bool isOn) {
            if (!_TryRecordRule(groupGuid, "Change Address Composer Entry Label", out AddressComposerGroupRule rule)) return;

            if (isOn) rule.AddEntryLabel(entryGuid, label);
            else rule.RemoveEntryLabel(entryGuid, label);
            _MarkRuleChanged();
            Repaint();
        }

        void _HandleLabelPopupClosed() {
            isLabelPopupOpen = false;
            Repaint();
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
            return $"Apply ({plan.AddressChangeCount} addresses, {plan.LabelChangeCount} labels)";
        }

        void _Apply(AddressableAssetSettings settings) {
            AddressComposerPlan fresh = AddressComposerPlanner.Build(settings, composerSettings, selectedGroupGuids);
            if (!fresh.CanApply) {
                isPlanDirty = true;
                _AddLog("Apply skipped :: the preview changed since it was drawn. Review it and press Apply again.");
                return;
            }

            string message =
                $"Addresses: {fresh.AddressChangeCount}\nLabels: {fresh.LabelChangeCount}\n\n{UNDO_WARNING}";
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
 * @Jason - PKH 2026.12.07 전체 선택 토글을 툴바 Select All 버튼으로
 *
 * # 변경
 * - 머리줄 Asset 왼쪽 전체 선택 토글을 지우고 같은 폭의 빈 자리를 둔다 (행 Apply 토글과 열 정렬 유지).
 * - 툴바 Changes only 옆에 Select All 버튼 (토글 모양). 모두 선택이면 눌린 모양, 누르면 해제. 아니면 전체 선택. 누른 뒤 Preview 에 포커스.
 * - Preview 영역 (밖 클릭 판정) 을 머리줄부터에서 툴바부터로 넓혔다. 툴바 버튼을 눌러도 선택이 먼저 풀리지 않게 한다.
 * - 혼합 표시용 ToggleMixed 스타일 조회를 지웠다.
 *
 * # 이유
 * - 사용자 요청 (2026-12-07): 전체 선택 토글 대신 Changes only 옆 Select All 버튼으로 기능을 옮긴다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.07 Rule 패널 필드 순서, File Name Only 비활성, Group Labels 드롭다운
 *
 * # 변경
 * - Address 필드 순서를 Skip · Separator · File Name Only · Strip Extension 으로 바꿨다.
 * - File Name Only 가 켜지면 Skip · Separator 를 비활성으로 그린다 (자리는 유지해 레이아웃이 흔들리지 않게).
 * - Group Labels 를 접기 + 3열 토글에서 버튼 + 레이블 선택 창 (AddressComposerLabelPopup) 으로 바꿨다. 지워진 레이블은 빨강 (missing).
 * - 창에서 고친 값은 필드와 같은 SerializedProperty 경로로 써서 Undo 를 받는다. showLabelToggles · LABELS_PER_ROW 를 지웠다.
 *
 * # 이유
 * - 사용자 요청 (2026-12-07): Group Labels 도 Flag 형태로, File Name Only 와 Strip Extension 을 Separator 아래로, File Name Only 면 Skip · Separator 를 제거 또는 비활성.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.07 Preview 고정 머리줄, 탐색기식 행 선택, 레이블 드롭다운
 *
 * # 변경
 * - 열 이름 줄과 요약 줄을 스크롤 밖에 고정했다. 맨 앞 토글은 보이는 행 전체 선택 (일부 선택이면 혼합 표시).
 * - 행 클릭 선택 (AddressComposerRowSelection). 선택 행 강조, Preview 포커스 테두리. Shift 범위 · Ctrl 개별 · 방향키 · Shift 방향키 · Ctrl+A (SelectAll 명령) · Esc.
 * - Space: 선택 행 중 하나라도 꺼져 있으면 모두 켜고, 모두 켜져 있으면 모두 끈다.
 * - 선택 해제: 선택 행 재클릭 (그 행만), 빈 곳 클릭, 다른 컨트롤이 키보드 포커스를 가져감, Preview 밖 클릭, 창 포커스 잃음 (레이블 창이 열릴 때는 유지).
 * - 자산 이름 클릭은 행 선택이 되어 Ping 은 더블클릭으로 옮겼다.
 * - Labels 칸을 드롭다운 (AddressComposerLabelPopup) 으로 바꿨다. 목표 레이블을 현재와 비교해 +추가 (초록) · -제거 (빨강) 로 보인다. 왼쪽에 Current Labels 열을 더했다.
 * - 레이블 토글 방식 (_DrawRowLabels, _EnableLabel, _DisableLabel) 과 LABEL_TOGGLE_WIDTH · LABEL_CHANGE_MARK 를 지웠다.
 *
 * # 이유
 * - 사용자 요청 (2026-12-07): Preview 고정 머리줄과 전체 선택 토글, 탐색기식 행 선택 (Shift · Ctrl · 방향키 · Ctrl+A · Esc), Space 로 선택 행 Apply 토글 통일, Labels 칸을 드롭다운으로, Current Labels 열 추가. 같은 그룹 안에서 파일마다 다른 레이블을 두기 위해서다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.07 Preview 엔트리별 Apply 토글
 *
 * # 변경
 * - Preview 표 맨 앞에 엔트리마다 Apply 토글을 넣었다. 끄면 규칙의 제외 목록에 저장되고 (Undo 가능) 그 엔트리는 Apply 에서 빠진다.
 * - 제외 행은 나머지 칸을 흐리게 그리고, Issues 칸에 excluded 를 보인다. Changes only 가 켜져 있어도 보인다.
 * - 요약 줄에 Excluded 수, 사용법에 토글 설명을 넣었다.
 *
 * # 이유
 * - 사용자 요청 (2026-12-07): 그룹 전체를 한 번에 바꾸므로 같은 그룹 안에서 특정 파일만 바꾸거나 다른 레이블을 둘 수 없다. Preview 맨 앞에 파일마다 토글을 넣어 정할 수 있게 한다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.02 창 열기 함수 공개
 *
 * # 변경
 * - _Open 을 public Open 으로 바꾼다. [MenuItem] 은 그대로 둔다.
 *
 * # 이유
 * - 메뉴 진입은 유지하면서, 소비 프로젝트의 통합 에디터 창에서도 이 창을 열 수 있게 한다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.04 손잡이를 규칙 패널과 미리보기 사이로, 미리보기는 남은 높이 채움
 *
 * # 변경
 * - 손잡이를 미리보기 아래에서 위로 옮겼다. 끌면 위 패널 높이가 바뀌고 미리보기는 Footer 위까지 남은 높이를 채운다.
 * - 본문 영역 밖을 누른 것은 손잡이로 보지 않는다.
 *
 * # 이유
 * - 측정: 창 높이 795 에서 본문 보이는 영역은 약 645 까지인데 손잡이가 y 742 에 있었다. 기본 높이 합이 본문보다 커서
 *   손잡이가 Footer 뒤로 밀려 보이지도 잡히지도 않았다. 이것이 "높이 조절이 안 된다" 의 원인이었다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.04 미리보기 높이 손잡이 입력을 창 좌표에서 처리
 *
 * # 변경
 * - 손잡이는 그릴 때 화면 좌표만 기록하고, 누름 · 드래그 · 뗌은 OnGUI 맨 앞에서 화면 좌표로 판정한다.
 *
 * # 이유
 * - 사용자 보고: 미리보기 높이 조절이 안 된다. 기존에는 바깥 스크롤 영역 안에서 이벤트를 받았다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.04 Group Rename 제거
 *
 * # 변경
 * - Group Rename 섹션, 예시, 미리보기 그룹 이름 줄, Apply 문구의 그룹 이름 수를 지웠다.
 *
 * # 이유
 * - 사용자 결정: Group Rename 제거 (설계 v1.7 D38). 그룹 이름은 로드에 쓰이지 않는 이름표인데, 바꾸면 그룹 · 스키마 파일 이동과 번들 이름 변경이 따르고, 파일이 흩어진 그룹은 공통 폴더가 너무 위로 올라가 이름이 뜻을 잃는다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.04 Address Root · Depth 를 Skip · File Name Only 로 교체
 *
 * # 변경
 * - Address 섹션을 Skip · File Name Only 로 바꾸고 _DrawAddressRootField 를 지웠다. 예시에 버려지는 앞부분(Cut)과 무시된 Skip 안내를 보인다. Group Rename 도 Skip 이다.
 *
 * # 이유
 * - 사용자 지적: 뒤에서 세는 깊이는 한 그룹 안에서 깊이가 다른 파일의 주소 시작점을 제각각으로 만든다. 앞에서 버릴 마디 수 하나로 통일한다 (설계 v1.6 D35).
 *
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
