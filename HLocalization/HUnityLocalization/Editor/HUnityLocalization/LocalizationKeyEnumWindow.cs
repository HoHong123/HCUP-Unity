#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 로컬라이즈 키 열거형 생성 창입니다. 메뉴 HCUP/Localization/Enum Generator.
 *
 * 특징 / 지원기능 ::
 * + 테이블 컬렉션, 출력 폴더, 네임스페이스, 열거형 이름을 입력하고 Generate 로 .g.cs 를 만듭니다.
 * + 생성 뒤 에셋을 새로 고치고 [HDropdown] 키 목록 캐시를 비웁니다.
 *
 * 주의사항 ::
 * + 출력 폴더는 게임 코드 쪽(Assets 아래, HCUP 밖)으로 지정합니다.
 * =========================================================
 */
#endif

using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using HDiagnosis.Logger;

namespace HUnityLocalization.Editor {
    public sealed class LocalizationKeyEnumWindow : EditorWindow {
        #region Const
        const string MENU_PATH = "HCUP/Localization/Enum Generator";
        const string WINDOW_TITLE = "Localization Enum";
        const string ASSETS_ROOT = "Assets";
        const float BROWSE_BUTTON_WIDTH = 64f;
        #endregion

        #region Fields
        string message = string.Empty;
        MessageType messageType = MessageType.None;
        #endregion

        #region Menu
        [MenuItem(MENU_PATH)]
        private static void _Open() => GetWindow<LocalizationKeyEnumWindow>(WINDOW_TITLE);
        #endregion

        #region Unity Life Cycle
        private void OnGUI() {
            EditorGUILayout.LabelField("Source", EditorStyles.boldLabel);
            LocalizationKeyEnumSettings.CollectionName = EditorGUILayout.TextField("Table Collection", LocalizationKeyEnumSettings.CollectionName);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Output", EditorStyles.boldLabel);
            _DrawOutputFolder();
            LocalizationKeyEnumSettings.NamespaceName = EditorGUILayout.TextField("Namespace", LocalizationKeyEnumSettings.NamespaceName);
            LocalizationKeyEnumSettings.EnumTypeName = EditorGUILayout.TextField("Enum Type", LocalizationKeyEnumSettings.EnumTypeName);

            EditorGUILayout.Space();
            if (GUILayout.Button("Generate")) _Generate();
            if (!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message, messageType);
        }
        #endregion

        #region Private - Draw
        private void _DrawOutputFolder() {
            using (new EditorGUILayout.HorizontalScope()) {
                LocalizationKeyEnumSettings.OutputFolder = EditorGUILayout.TextField("Folder", LocalizationKeyEnumSettings.OutputFolder);
                if (!GUILayout.Button("Browse", GUILayout.Width(BROWSE_BUTTON_WIDTH))) return;

                string picked = EditorUtility.OpenFolderPanel("Output Folder", ASSETS_ROOT, string.Empty);
                if (string.IsNullOrEmpty(picked)) return;

                LocalizationKeyEnumSettings.OutputFolder = _ToProjectPath(picked);
            }
        }

        // 절대 경로를 Assets/... 로 바꾼다. 프로젝트 밖이면 그대로 두어 생성기가 거부하게 한다.
        private static string _ToProjectPath(string absolute) {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace('\\', '/');
            string normalized = absolute.Replace('\\', '/');
            return normalized.StartsWith(projectRoot + "/") ? normalized.Substring(projectRoot.Length + 1) : normalized;
        }
        #endregion

        #region Private - Generate
        private void _Generate() {
            if (!LocalizationKeyReader.TryReadKeys(LocalizationKeyEnumSettings.CollectionName, out List<string> keys, out string error)) {
                _Report(error, MessageType.Error);
                return;
            }

            LocalizationKeyEnumGenerator.Result result = LocalizationKeyEnumGenerator.Generate(
                keys,
                LocalizationKeyEnumSettings.OutputFolder,
                LocalizationKeyEnumSettings.NamespaceName,
                LocalizationKeyEnumSettings.EnumTypeName);
            if (!result.Success) {
                _Report("[LocalizationKeyEnumWindow] Generation failed. Fix the following and generate again.\n- " + string.Join("\n- ", result.Errors), MessageType.Error);
                return;
            }

            AssetDatabase.Refresh();
            LocalizationKeyDropdownSource.Invalidate();
            _Report($"Generated {result.MemberCount} keys into {result.FilePath}.", MessageType.Info);
        }

        private void _Report(string text, MessageType type) {
            message = text;
            messageType = type;
            if (type == MessageType.Error) HLogger.Error(text);
            else HLogger.Log(text);
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.02 LocalizationKeyEnumWindow.cs 베이스 코드 생성
 *
 * # 목적
 * - 로컬라이즈 키 열거형을 메뉴 하나로 생성한다 (사용자 요청: HCUP/Localization/Enum Generator).
 *
 * =============================================================================
 */
#endif
