#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using HUtil.Editor.EnumGenerator;

/* =========================================================
 * @Jason - PKH
 * 오디오 열거형 생성의 오디오 규칙입니다. 공통 규칙은 HUtil.Editor 의 EnumGeneratorCore 가 맡습니다.
 *
 * 주요 기능 ::
 * CollectSources(settings, sources) - UID 원장에서 (파일 이름, uid, 경로, 루트|디렉토리 그룹) 원본을 만든다.
 * BuildPlayExtensions(ns, enumTypeName, typeName, headerLines) - AudioManager uid 오버로드로 잇는 확장 메서드 파일.
 *
 * 사용법 ::
 * AudioClipEnumPanel(BaseEnumGeneratorPanel 파생)이 호출합니다.
 *
 * 주의 ::
 * 1. 원장을 그대로 읽는다. 원장 갱신 (AudioUidUpdater) 은 호출하는 쪽이 먼저 한다.
 * 2. 확장 메서드는 enum 과 같은 생성 호출에서 나오므로 시그니처가 어긋날 수 없습니다.
 * =========================================================
 */

namespace HAudio.Editor {
    public static class AudioClipEnumGenerator {
        #region Const
        const char PATH_SEPARATOR = '/';
        const string ROOT_FOLDER_LABEL = "(root)";
        const string MISSING_FOLDER_LABEL = "(missing folder)";
        #endregion

        #region Public - Collect
        /// <summary> 원장의 살아 있는 클립마다 원본 하나. 그룹은 "{접두} {루트 경로}|{접두}{디렉토리 2자리} {디렉토리}" 다. </summary>
        public static void CollectSources(AudioAuthoringSettingsSO settings, List<EnumGeneratorMember> sources) {
            foreach (AudioUidRootRecord root in settings.UidRoots) {
                string rootPath = AssetDatabase.GetAssetPath(root.Folder);
                string rootGroup = $"{root.Prefix} {rootPath}";
                var directoryGroups = new Dictionary<int, string>();
                foreach (AudioUidClipRecord clip in root.Clips) {
                    // 갱신 직후라 지워진 파일은 모두 IsRemoved 로 표시돼 있다.
                    if (clip.IsRemoved) continue;

                    string clipPath = AssetDatabase.GUIDToAssetPath(clip.ClipGuid);
                    string group = _GetDirectoryGroup(rootGroup, root.Prefix, rootPath, clip, directoryGroups);
                    sources.Add(new EnumGeneratorMember(Path.GetFileNameWithoutExtension(clipPath), clip.Uid, clipPath, group));
                }
            }
        }
        #endregion

        #region Private - Collect
        // 같은 디렉토리 번호는 발급 당시 폴더가 같다. 그 폴더 이름을 라벨로 쓴다.
        private static string _GetDirectoryGroup(
            string rootGroup, int prefix, string rootPath, AudioUidClipRecord clip, Dictionary<int, string> directoryGroups) {
            int directoryNumber = AudioUidAllocator.ToDirectoryNumber(clip.Uid);
            if (directoryGroups.TryGetValue(directoryNumber, out string group)) return group;

            string label = $"{prefix}{directoryNumber:00} {_ToDirectoryLabel(rootPath, clip.IssuedFolderGuid)}";
            group = rootGroup + EnumGeneratorMember.GROUP_SEPARATOR + label;
            directoryGroups.Add(directoryNumber, group);
            return group;
        }

        private static string _ToDirectoryLabel(string rootPath, string folderGuid) {
            string folderPath = AssetDatabase.GUIDToAssetPath(folderGuid);
            if (string.IsNullOrEmpty(folderPath)) return MISSING_FOLDER_LABEL;
            if (folderPath == rootPath) return ROOT_FOLDER_LABEL;

            return folderPath.StartsWith(rootPath + PATH_SEPARATOR) ? folderPath.Substring(rootPath.Length + 1) : folderPath;
        }
        #endregion

        #region Public - Extensions
        public static string BuildPlayExtensions(string namespaceName, string enumTypeName, string typeName, IReadOnlyList<string> headerLines) {
            var sb = new StringBuilder(2048);
            EnumGeneratorCore.AppendHeader(sb, typeName, headerLines);
            sb.AppendLine("using Cysharp.Threading.Tasks;");
            sb.AppendLine("using UnityEngine;");
            sb.AppendLine("using HAudio;");
            sb.AppendLine();

            bool hasNamespace = !string.IsNullOrWhiteSpace(namespaceName);
            string indent = hasNamespace ? "    " : string.Empty;
            if (hasNamespace) sb.AppendLine($"namespace {namespaceName} {{");

            sb.AppendLine($"{indent}/// <summary>");
            sb.AppendLine($"{indent}/// {enumTypeName} 를 AudioManager 의 uid 오버로드로 잇는다.");
            sb.AppendLine($"{indent}/// (int) 캐스팅은 IL 명령어를 생성하지 않으므로 런타임 비용이 0 이다.");
            sb.AppendLine($"{indent}/// 확장 메서드로 두는 이유 : 제네릭(where T : Enum)으로 받으면 아무 enum 이나");
            sb.AppendLine($"{indent}/// 통과해 오타 방지라는 도입 목적이 무너진다. 이 방식은 {enumTypeName} 만 받는다.");
            sb.AppendLine($"{indent}/// </summary>");
            sb.AppendLine($"{indent}public static class {typeName} {{");

            void Method(string signature, string body) {
                sb.AppendLine($"{indent}    public static {signature} => {body};");
            }

            Method($"void Play(this AudioManager manager, {enumTypeName} id)", "manager.Play((int)id)");
            Method($"void PlayUI(this AudioManager manager, {enumTypeName} id)", "manager.PlayUI((int)id)");
            Method($"void Play3D(this AudioManager manager, {enumTypeName} id, Transform parent)", "manager.Play3D((int)id, parent)");
            Method($"void Play3D(this AudioManager manager, {enumTypeName} id, Vector3 worldPos)", "manager.Play3D((int)id, worldPos)");
            Method($"void PlayBGM(this AudioManager manager, {enumTypeName} id, bool ignoreSameClip = true)", "manager.PlayBGM((int)id, ignoreSameClip)");
            Method($"UniTask PrewarmToken(this AudioManager manager, {enumTypeName} id)", "manager.PrewarmToken((int)id)");
            Method($"bool ReleaseToken(this AudioManager manager, {enumTypeName} id)", "manager.ReleaseToken((int)id)");
            // 전역 기본 클릭음도 uid 축이다. 여기에 없으면 게임 코드가 다시 숫자를 쓰게 된다.
            sb.AppendLine($"{indent}    public static void SetGlobalClick({enumTypeName} id) => AudioManager.SetGlobalClickUid((int)id);");

            sb.AppendLine($"{indent}}}");
            if (hasNamespace) sb.AppendLine("}");
            return sb.ToString();
        }
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.03 원본을 UID 원장으로 전환
 *
 * # 변경
 * - CollectSources 가 카탈로그 token 파싱 대신 AudioAuthoringSettingsSO 의 UID 원장을 읽는다.
 * - 원소마다 루트와 디렉토리 그룹을 붙여 #region 으로 묶는다. summary 는 클립 전체 경로다.
 *
 * # 이유
 * - 파일 이름에서 번호를 뗀다 (오디오 UID 개편). 값은 원장에 저장된 UID 이고 파일 이름에서 계산하지 않는다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 공통 규칙을 EnumGeneratorCore 로 이관
 *
 * # 변경
 * - Generate · 출력 검증 · 충돌 판정 · 식별자 · enum 본문 · BOM 저장을 HUtil.Editor 의 EnumGeneratorCore / BaseEnumGeneratorPanel 로 옮겼다.
 * - 남은 것: 엔트리 -> 원본 수집(CollectSources), PlayExtensions 본문(BuildPlayExtensions).
 *
 * # 이유
 * - 열거형 생성기 슈퍼클래스 도입 (사용자 결정). 오디오가 첫 파생 예제다.
 *
 * =============================================================================
 */
#endif
