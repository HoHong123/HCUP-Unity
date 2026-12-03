#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 카탈로그 SO 에서 열거형을 생성하는 에디터 패널의 슈퍼클래스입니다.
 *
 * 특징 / 지원기능 ::
 * + 골조: 설정 슬롯(찾기 · 생성) / 대상 목록(슬롯 · 폴더 스캔) / 출력 / Generate / 로그.
 * + 생성: 파생이 넘긴 원본 -> EnumGeneratorCore 병합 · 정렬 -> 열거형 + 파생 부가 파일 저장.
 * + 원본 수집: 기본은 카탈로그마다 CollectSources. 다른 원천을 쓰는 파생은 CollectAllSources 를 바꿉니다.
 *
 * 렌더 구성 ::
 * + 창이 아니라 패널입니다. 호스트 EditorWindow 가 Draw(owner) 를 부릅니다 (예: SoundToolsWindow 의 탭).
 *
 * 주의사항 ::
 * + 파생은 [Serializable] 구체 클래스로 선언해야 호스트 창이 패널 상태를 직렬화합니다.
 *
 * 사용법 ::
 * + [Serializable] public sealed class AudioClipEnumPanel : BaseEnumGeneratorPanel<AudioCatalogSO, AudioAuthoringSettingsSO> { 훅 구현 }
 * =========================================================
 */
#endif

using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HUtil.Editor.EnumGenerator {
    [Serializable]
    public abstract class BaseEnumGeneratorPanel<TCatalog, TSettings>
        where TCatalog : ScriptableObject
        where TSettings : BaseEnumGeneratorSettingsSO<TCatalog> {
        #region Const
        const float LOG_HEIGHT = 160f;
        const float REMOVE_BUTTON_WIDTH = 24f;
        const float SCAN_BUTTON_WIDTH = 140f;
        const float CREATE_BUTTON_HEIGHT = 24f;
        const float GENERATE_BUTTON_HEIGHT = 28f;
        const float SECTION_SPACE = 8f;
        const float HEADER_SPACE = 6f;
        const float ROW_SPACE = 4f;
        const string SETTINGS_EXTENSION = "asset";
        #endregion

        #region Serialized
        // 스캔 대상 폴더만 창 상태로 남긴다. 저작 결과가 아니라 조작 편의값이다.
        [SerializeField]
        DefaultAsset scanFolder;
        #endregion

        #region Runtime
        readonly List<string> logs = new();
        Vector2 panelScroll;
        Vector2 logsScroll;

        [NonSerialized]
        EditorWindow host;
        [NonSerialized]
        TSettings settings;
        #endregion

        #region Protected - Hooks
        protected abstract string Title { get; }
        protected abstract string HelpText { get; }
        protected abstract string GenerateButtonLabel { get; }
        protected abstract string MissingSettingsMessage { get; }
        protected abstract string SettingsDefaultFileName { get; }
        /// <summary> 생성 파일 상단 주석 줄 (생성기 · 원본 규칙 · 재생성 안내). </summary>
        protected abstract IReadOnlyList<string> HeaderLines { get; }
        /// <summary> 열거형 타입 위 summary 문구. </summary>
        protected abstract string EnumSummary { get; }

        protected abstract TSettings FindSettings();
        /// <summary> 대상 하나에서 원소 원본을 꺼낸다. 규칙 위반은 errors 에 원인과 조치를 담는다. </summary>
        protected abstract void CollectSources(TCatalog catalog, List<EnumGeneratorMember> sources, List<string> errors);

        /// <summary> 원소 원본을 모두 모은다. 기본은 설정의 카탈로그마다 CollectSources. 카탈로그가 아닌 원천을 쓰는 파생이 바꾼다. </summary>
        protected virtual void CollectAllSources(TSettings settings, List<EnumGeneratorMember> sources, List<string> errors) {
            int validCount = 0;
            foreach (TCatalog catalog in settings.Catalogs) {
                if (!catalog) continue;

                validCount++;
                CollectSources(catalog, sources, errors);
            }

            if (validCount < 1) errors.Add("No valid catalog in the list.");
        }

        /// <summary> 열거형 외의 생성 파일 (예: 확장 메서드). 기본은 없음. </summary>
        protected virtual void AddExtraFiles(string namespaceName, string enumTypeName, List<EnumGeneratorFile> files) { }
        protected virtual void OnSettingsChanged() { }
        protected virtual void OnGenerated() { }
        /// <summary> 열거형 바탕 타입 (예: "long"). null 이면 기본 int. </summary>
        protected virtual string EnumUnderlyingType => null;
        protected virtual int CompareMembers(EnumGeneratorMember a, EnumGeneratorMember b) => a.Value.CompareTo(b.Value);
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

                _DrawSources();
                _DrawOutput();
                _DrawActions();
                _DrawLogs();
            }
        }
        #endregion

        #region Private - Draw
        private void _DrawHeader() {
            EditorGUILayout.LabelField(Title, EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(HelpText, MessageType.Info);
            EditorGUILayout.Space(HEADER_SPACE);
        }

        /// <summary> 설정 에셋 슬롯. 편집할 대상이 없으면 false 를 돌려 이후 섹션을 그리지 않는다. </summary>
        private bool _DrawSettingsSlot() {
            if (settings == null) settings = FindSettings();

            settings = (TSettings)EditorGUILayout.ObjectField("Authoring Settings", settings, typeof(TSettings), false);
            if (settings != null) {
                EditorGUILayout.Space(SECTION_SPACE);
                return true;
            }

            EditorGUILayout.HelpBox(MissingSettingsMessage, MessageType.Warning);
            if (GUILayout.Button("Create Settings Asset...", GUILayout.Height(CREATE_BUTTON_HEIGHT))) _CreateSettings();
            EditorGUILayout.Space(SECTION_SPACE);
            return false;
        }

        private void _DrawSources() {
            EditorGUILayout.LabelField("Source Catalogs", EditorStyles.boldLabel);

            IReadOnlyList<TCatalog> catalogs = settings.Catalogs;
            for (int k = 0; k < catalogs.Count; k++) {
                using (new EditorGUILayout.HorizontalScope()) {
                    EditorGUI.BeginChangeCheck();
                    var next = (TCatalog)EditorGUILayout.ObjectField(catalogs[k], typeof(TCatalog), false);
                    if (EditorGUI.EndChangeCheck()) {
                        settings.SetCatalogAt(k, next);
                        _MarkSettingsDirty();
                    }

                    if (GUILayout.Button("−", GUILayout.Width(REMOVE_BUTTON_WIDTH))) {
                        settings.RemoveCatalogAt(k);
                        _MarkSettingsDirty();
                        k--;
                    }
                }
            }

            using (new EditorGUILayout.HorizontalScope()) {
                if (GUILayout.Button("+ Add Slot")) {
                    settings.AddCatalogSlot();
                    _MarkSettingsDirty();
                }
                if (GUILayout.Button("Clear")) {
                    settings.ClearCatalogs();
                    _MarkSettingsDirty();
                }
            }

            EditorGUILayout.Space(ROW_SPACE);
            using (new EditorGUILayout.HorizontalScope()) {
                scanFolder = (DefaultAsset)EditorGUILayout.ObjectField("Scan Folder", scanFolder, typeof(DefaultAsset), false);
                using (new EditorGUI.DisabledScope(scanFolder == null)) {
                    if (GUILayout.Button("Add All In Folder", GUILayout.Width(SCAN_BUTTON_WIDTH))) _AddAllInFolder();
                }
            }
            EditorGUILayout.Space(SECTION_SPACE);
        }

        private void _DrawOutput() {
            EditorGUILayout.LabelField("Output", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            var folder = (DefaultAsset)EditorGUILayout.ObjectField("Script Output Folder", settings.OutputFolder, typeof(DefaultAsset), false);
            string ns = EditorGUILayout.TextField("Namespace (optional)", settings.NamespaceName);
            string typeName = EditorGUILayout.TextField("Enum Type Name", settings.EnumTypeName);
            if (EditorGUI.EndChangeCheck()) {
                settings.SetOutputFolder(folder);
                settings.SetNamespaceName(ns);
                settings.SetEnumTypeName(typeName);
                _MarkSettingsDirty();
            }
            EditorGUILayout.Space(HEADER_SPACE);
        }

        private void _DrawActions() {
            string outputPath = settings.OutputFolderPath;
            bool canGenerate =
                settings.Catalogs.Count > 0 &&
                !string.IsNullOrWhiteSpace(outputPath) &&
                !string.IsNullOrWhiteSpace(settings.EnumTypeName);

            using (new EditorGUI.DisabledScope(!canGenerate)) {
                if (GUILayout.Button(GenerateButtonLabel, GUILayout.Height(GENERATE_BUTTON_HEIGHT))) _Generate(outputPath);
            }
            EditorGUILayout.Space(SECTION_SPACE);
        }

        private void _DrawLogs() {
            EditorGUILayout.LabelField("Logs", EditorStyles.boldLabel);
            using (var sv = new EditorGUILayout.ScrollViewScope(logsScroll, GUILayout.Height(LOG_HEIGHT))) {
                logsScroll = sv.scrollPosition;
                for (int k = 0; k < logs.Count; k++) {
                    EditorGUILayout.LabelField(logs[k], EditorStyles.wordWrappedMiniLabel);
                }
            }

            if (GUILayout.Button("Clear Logs")) {
                logs.Clear();
                _Repaint();
            }
        }
        #endregion

        #region Private - Operations
        private void _CreateSettings() {
            string path = EditorUtility.SaveFilePanelInProject(
                $"Create {typeof(TSettings).Name}",
                SettingsDefaultFileName,
                SETTINGS_EXTENSION,
                "설정 에셋을 만들 위치를 고르세요. 프로젝트당 1개만 두세요.");
            if (string.IsNullOrEmpty(path)) return;

            var created = ScriptableObject.CreateInstance<TSettings>();
            AssetDatabase.CreateAsset(created, path);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            settings = created;
            logs.Add($"[Settings] Created :: {path}");
            _Repaint();
        }

        private void _AddAllInFolder() {
            string folderPath = AssetDatabase.GetAssetPath(scanFolder);
            if (!AssetDatabase.IsValidFolder(folderPath)) {
                logs.Add($"[Scan] Failed :: not a folder. path={folderPath}");
                _Repaint();
                return;
            }

            string[] guids = AssetDatabase.FindAssets($"t:{typeof(TCatalog).Name}", new[] { folderPath });
            int added = 0;
            foreach (string guid in guids) {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                var catalog = AssetDatabase.LoadAssetAtPath<TCatalog>(assetPath);
                if (!settings.TryAddCatalog(catalog)) continue;

                added++;
                logs.Add($"[Scan] Added :: {assetPath}");
            }

            if (added > 0) _MarkSettingsDirty();
            logs.Add($"[Scan] Done :: added={added}, total={settings.Catalogs.Count}");
            _Repaint();
        }

        private void _Generate(string outputPath) {
            var errors = new List<string>();
            EnumGeneratorCore.TryValidateOutput(outputPath, settings.EnumTypeName, errors);

            var sources = new List<EnumGeneratorMember>();
            CollectAllSources(settings, sources, errors);

            var members = new List<EnumGeneratorMember>();
            if (errors.Count == 0) EnumGeneratorCore.TryMerge(sources, members, errors);
            if (errors.Count > 0) {
                _ReportFailure(errors);
                return;
            }

            members.Sort(CompareMembers);
            var files = new List<EnumGeneratorFile> {
                new(settings.EnumTypeName, EnumGeneratorCore.BuildEnumSource(members, settings.NamespaceName, settings.EnumTypeName, EnumSummary, HeaderLines, EnumUnderlyingType)),
            };
            AddExtraFiles(settings.NamespaceName, settings.EnumTypeName, files);
            List<string> paths = EnumGeneratorCore.Write(outputPath, files);

            // 생성 직후 드롭다운이 옛 목록을 보이면 방금 만든 항목을 못 고른다.
            OnGenerated();
            logs.Add($"[Enum] Done :: sources={sources.Count}, members={members.Count}");
            foreach (string path in paths) logs.Add($"[Enum]   {path}");
            _Repaint();
        }

        private void _ReportFailure(List<string> errors) {
            logs.Add($"[Enum] Failed :: {errors.Count} error(s)");
            foreach (string error in errors) logs.Add($"[Enum]   {error}");
            _Repaint();
        }

        private void _MarkSettingsDirty() {
            if (settings == null) return;

            EditorUtility.SetDirty(settings);
            OnSettingsChanged();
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
 * @Jason - PKH 2026.12.03 원본 수집 훅 추가
 *
 * # 변경
 * - CollectAllSources 를 virtual 로 추가했다. 기본 구현은 이전 _Generate 의 카탈로그 순회와 같다.
 * - _Generate 는 출력 검증 뒤 CollectAllSources 를 부른다. 완료 로그는 catalogs 대신 sources 수를 쓴다.
 *
 * # 이유
 * - 오디오 열거형은 카탈로그 token 대신 UID 원장에서 원본을 모은다. 로컬라이즈 파생은 그대로 카탈로그를 쓴다.
 *
 * # 주의
 * - 출력 검증 에러가 있어도 CollectAllSources 는 불린다. 원천을 고치는 파생은 들어온 errors 를 먼저 본다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 열거형 바탕 타입 훅 추가
 *
 * # 변경
 * - EnumUnderlyingType 훅을 추가했다. 기본 null(int). 로컬라이즈 파생은 "long".
 *
 * # 이유
 * - 로컬라이즈 열거형 값 = 패키지 키 Id(long). 공용 생성기 확장 (사용자 결정: 오디오 구조로 로컬라이즈 열거형 구축).
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 BaseEnumGeneratorPanel.cs 베이스 코드 생성
 *
 * # 목적
 * - 열거형 생성기 슈퍼클래스 (사용자 결정). 오디오 AudioClipEnumPanel 의 골조를 제네릭으로 올렸다. 오디오가 첫 파생 예제다.
 *
 * # 설계 메모
 * - 제네릭은 대상 SO(TCatalog) 와 설정 SO(TSettings) 두 개. 엔트리 타입은 받지 않는다. 파생이 (이름, 값, 원본) 만 넘긴다.
 * - 창이 아니라 패널이다. 오디오는 SoundToolsWindow 탭에 그대로 남는다.
 * - 화면 구성 · 로그 문구는 기존 오디오 패널과 같다.
 *
 * =============================================================================
 */
#endif
