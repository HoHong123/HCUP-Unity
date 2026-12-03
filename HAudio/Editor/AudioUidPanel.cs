#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 오디오 UID 원장의 루트를 등록하고 갱신하는 탭 패널입니다. 에디터 전용입니다.
 *
 * 특징 / 지원기능 ::
 * + 루트 목록 (폴더, 접두, 살아 있는 클립 수), 루트 추가 · 제거, 접두 수정.
 * + UID 갱신 버튼은 AudioUidUpdater.TryUpdate 를 부르고 결과를 로그에 남깁니다.
 *
 * 렌더 구성 ::
 * + 창이 아니라 패널입니다. SoundToolsWindow 의 "UID Ledger" 탭이 Draw(owner) 를 부릅니다.
 *
 * 주의사항 ::
 * + 루트를 지우면 그 루트의 발급 기록도 지워집니다. 확인 창을 거칩니다.
 * + 접두 0 은 다음 갱신 때 무작위로 정해집니다. 설정 에셋 생성은 Enum 탭에서 합니다.
 * =========================================================
 */
#endif

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HAudio.Editor {
    [Serializable]
    public sealed class AudioUidPanel {
        #region Const
        const float LOG_HEIGHT = 160f;
        const float REMOVE_BUTTON_WIDTH = 24f;
        const float PREFIX_FIELD_WIDTH = 64f;
        const float CLIP_COUNT_WIDTH = 72f;
        const float ADD_BUTTON_WIDTH = 100f;
        const float UPDATE_BUTTON_HEIGHT = 28f;
        const float SECTION_SPACE = 8f;
        const float HEADER_SPACE = 6f;
        const int UNASSIGNED_PREFIX = 0;
        const string TITLE = "Audio UID Ledger";
        const string HELP_TEXT =
            "루트 폴더 아래 오디오 클립에 [루트 4자리][디렉토리 2자리][클립 2자리] UID 를 발급합니다.\n" +
            "번호는 기록에 남아 유지되고, 지운 번호는 다시 쓰지 않습니다. 접두를 0 으로 두면 갱신 때 무작위로 정해집니다.";
        const string MISSING_SETTINGS_MESSAGE = "저작 설정 에셋이 없습니다. Enum 탭에서 만드세요.";
        const string REMOVE_DIALOG_TITLE = "Remove UID Root";
        const string UNDO_LABEL = "Edit Audio UID Roots";
        #endregion

        #region Serialized
        // 추가할 폴더만 창 상태로 남긴다. 원장은 설정 에셋이 소유한다.
        [SerializeField]
        DefaultAsset newRootFolder;
        #endregion

        #region Runtime
        readonly List<string> logs = new();
        Vector2 panelScroll;
        Vector2 logsScroll;
        [NonSerialized]
        EditorWindow host;
        [NonSerialized]
        AudioAuthoringSettingsSO settings;
        #endregion

        #region Public - Panel
        public void Draw(EditorWindow owner) {
            host = owner;
            using (var sv = new EditorGUILayout.ScrollViewScope(panelScroll)) {
                panelScroll = sv.scrollPosition;
                _DrawHeader();
                if (!_DrawSettingsSlot()) {
                    _DrawLogs();
                    return;
                }

                _DrawRoots();
                _DrawAddRoot();
                _DrawActions();
                _DrawLogs();
            }
        }
        #endregion

        #region Private - Draw
        private void _DrawHeader() {
            EditorGUILayout.LabelField(TITLE, EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(HELP_TEXT, MessageType.Info);
            EditorGUILayout.Space(HEADER_SPACE);
        }

        private bool _DrawSettingsSlot() {
            if (settings == null) settings = AudioAuthoringSettingsSO.Find();
            settings = (AudioAuthoringSettingsSO)EditorGUILayout.ObjectField("Authoring Settings", settings, typeof(AudioAuthoringSettingsSO), false);
            EditorGUILayout.Space(SECTION_SPACE);
            if (settings != null) return true;

            EditorGUILayout.HelpBox(MISSING_SETTINGS_MESSAGE, MessageType.Warning);
            return false;
        }

        private void _DrawRoots() {
            EditorGUILayout.LabelField("Roots", EditorStyles.boldLabel);
            List<AudioUidRootRecord> roots = settings.UidRoots;
            for (int k = 0; k < roots.Count; k++) {
                if (_DrawRootRow(roots[k])) {
                    _RemoveRootAt(k);
                    k--;
                }
            }
            EditorGUILayout.Space(SECTION_SPACE);
        }

        /// <summary> 한 줄을 그린다. 제거를 확정하면 true. </summary>
        private bool _DrawRootRow(AudioUidRootRecord root) {
            using (new EditorGUILayout.HorizontalScope()) {
                // 등록 뒤 폴더를 바꾸면 기록과 스캔 대상이 어긋난다. 바꾸려면 지우고 다시 등록한다.
                using (new EditorGUI.DisabledScope(true)) {
                    EditorGUILayout.ObjectField(root.Folder, typeof(DefaultAsset), false);
                }

                EditorGUI.BeginChangeCheck();
                int prefix = EditorGUILayout.IntField(root.Prefix, GUILayout.Width(PREFIX_FIELD_WIDTH));
                if (EditorGUI.EndChangeCheck()) {
                    Undo.RecordObject(settings, UNDO_LABEL);
                    root.Prefix = prefix;
                    EditorUtility.SetDirty(settings);
                }

                int liveCount = root.Clips.Count(clip => !clip.IsRemoved);
                EditorGUILayout.LabelField($"clips={liveCount}", GUILayout.Width(CLIP_COUNT_WIDTH));
                return GUILayout.Button("−", GUILayout.Width(REMOVE_BUTTON_WIDTH)) && _ConfirmRemove(root, liveCount);
            }
        }

        private void _DrawAddRoot() {
            using (new EditorGUILayout.HorizontalScope()) {
                newRootFolder = (DefaultAsset)EditorGUILayout.ObjectField("New Root", newRootFolder, typeof(DefaultAsset), false);
                bool isFolder = newRootFolder && AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(newRootFolder));
                using (new EditorGUI.DisabledScope(!isFolder)) {
                    if (GUILayout.Button("Add Root", GUILayout.Width(ADD_BUTTON_WIDTH))) _AddRoot();
                }
            }
            EditorGUILayout.Space(SECTION_SPACE);
        }

        private void _DrawActions() {
            using (new EditorGUI.DisabledScope(settings.UidRoots.Count < 1)) {
                if (GUILayout.Button("Update UIDs", GUILayout.Height(UPDATE_BUTTON_HEIGHT))) _Update();
            }
            EditorGUILayout.Space(SECTION_SPACE);
        }

        private void _DrawLogs() {
            EditorGUILayout.LabelField("Logs", EditorStyles.boldLabel);
            using (var sv = new EditorGUILayout.ScrollViewScope(logsScroll, GUILayout.Height(LOG_HEIGHT))) {
                logsScroll = sv.scrollPosition;
                foreach (string log in logs) EditorGUILayout.LabelField(log, EditorStyles.wordWrappedMiniLabel);
            }

            if (GUILayout.Button("Clear Logs")) {
                logs.Clear();
                _Repaint();
            }
        }
        #endregion

        #region Private - Operations
        private bool _ConfirmRemove(AudioUidRootRecord root, int liveCount) {
            string message =
                $"{AssetDatabase.GetAssetPath(root.Folder)} 루트와 발급 기록 {root.Clips.Count}건 (살아 있는 클립 {liveCount}개) 을 지웁니다.\n" +
                "다시 등록하면 새 번호가 발급되어 저장된 UID 참조가 끊어질 수 있습니다.";
            return EditorUtility.DisplayDialog(REMOVE_DIALOG_TITLE, message, "Remove", "Cancel");
        }

        private void _RemoveRootAt(int index) {
            string path = AssetDatabase.GetAssetPath(settings.UidRoots[index].Folder);
            Undo.RecordObject(settings, UNDO_LABEL);
            settings.UidRoots.RemoveAt(index);
            EditorUtility.SetDirty(settings);
            logs.Add($"[Uid] Root removed :: {path}");
            _Repaint();
        }

        private void _AddRoot() {
            string path = AssetDatabase.GetAssetPath(newRootFolder);
            if (settings.UidRoots.Any(root => root.Folder == newRootFolder)) {
                logs.Add($"[Uid] Root already registered :: {path}");
                _Repaint();
                return;
            }

            Undo.RecordObject(settings, UNDO_LABEL);
            settings.UidRoots.Add(new AudioUidRootRecord(newRootFolder, UNASSIGNED_PREFIX));
            EditorUtility.SetDirty(settings);
            logs.Add($"[Uid] Root added :: {path} (prefix is drawn on the next update)");
            newRootFolder = null;
            _Repaint();
        }

        private void _Update() {
            var errors = new List<string>();
            var warnings = new List<string>();
            if (!AudioUidUpdater.TryUpdate(settings, errors, warnings)) {
                logs.Add($"[Uid] Failed :: {errors.Count} line(s). The ledger was not changed.");
                logs.AddRange(errors.Select(error => $"[Uid]   {error}"));
                _Repaint();
                return;
            }

            int liveCount = settings.UidRoots.Sum(root => root.Clips.Count(clip => !clip.IsRemoved));
            logs.Add($"[Uid] Done :: roots={settings.UidRoots.Count}, clips={liveCount}, warnings={warnings.Count}");
            logs.AddRange(warnings.Select(warning => $"[Uid]   {warning}"));
            _Repaint();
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
 * @Jason - PKH 2026.12.03 AudioUidPanel.cs 베이스 코드 생성
 *
 * # 목적
 * - 오디오 UID 개편 2단계. 원장 루트를 등록하고 갱신 결과를 보는 SoundToolsWindow 탭 (설계 문서 33 의 4.2, 승인 12-02).
 *
 * # 설계 결정
 * - 등록된 루트의 폴더는 바꾸지 못하게 한다. 바꾸면 기록의 발급 폴더와 스캔 대상이 어긋난다.
 * - 루트 제거는 확인 창을 거친다. 기록이 사라지면 같은 클립에 새 번호가 발급된다.
 * - 설정 에셋 생성은 Enum 탭 한 곳에 둔다. 같은 생성 코드를 두 번 두지 않는다.
 *
 * =============================================================================
 */
#endif
