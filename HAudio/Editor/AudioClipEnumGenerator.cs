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
 * BuildAudioPlay(ns, enumTypeName, typeName, headerLines) - AudioManager.Instance 호출을 한곳에 모은 정적 재생 클래스 파일.
 *
 * 사용법 ::
 * AudioClipEnumPanel(BaseEnumGeneratorPanel 파생)이 호출합니다.
 *
 * 주의 ::
 * 1. 원장을 그대로 읽는다. 원장 갱신 (AudioUidUpdater) 은 호출하는 쪽이 먼저 한다.
 * 2. 재생 클래스는 enum 과 같은 생성 호출에서 나오므로 시그니처가 어긋날 수 없습니다.
 * 3. 생성 코드는 매니저를 global::HAudio.AudioManager 로 적는다. 게임이 같은 이름의 파생 클래스를 같은 네임스페이스에 두어도 모호해지지 않는다.
 * =========================================================
 */

namespace HAudio.Editor {
    public static class AudioClipEnumGenerator {
        #region Const
        const char PATH_SEPARATOR = '/';
        const string ROOT_FOLDER_LABEL = "(root)";
        const string MISSING_FOLDER_LABEL = "(missing folder)";
        const string MANAGER_TYPE = "global::HAudio.AudioManager";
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

        #region Public - AudioPlay
        /// <summary> AudioManager.Instance 호출을 한곳에 모은 정적 재생 클래스 본문. 매니저 이름은 완전한 이름으로 쓴다. </summary>
        public static string BuildAudioPlay(string namespaceName, string enumTypeName, string typeName, IReadOnlyList<string> headerLines) {
            var sb = new StringBuilder(2048);
            EnumGeneratorCore.AppendHeader(sb, typeName, headerLines);
            sb.AppendLine("using Cysharp.Threading.Tasks;");
            sb.AppendLine("using UnityEngine;");
            sb.AppendLine();

            bool hasNamespace = !string.IsNullOrWhiteSpace(namespaceName);
            string indent = hasNamespace ? "    " : string.Empty;
            if (hasNamespace) sb.AppendLine($"namespace {namespaceName} {{");

            sb.AppendLine($"{indent}/// <summary>");
            sb.AppendLine($"{indent}/// AudioManager.Instance 호출을 이 클래스 한곳에 모으고 {enumTypeName} 로 짧게 재생한다.");
            sb.AppendLine($"{indent}/// 사용 : if ({typeName}.HasInstance) {typeName}.PlayUI({enumTypeName}.X);");
            sb.AppendLine($"{indent}/// 매개변수를 {enumTypeName} 로 고정해 다른 열거형이나 숫자를 넘기지 못하게 한다. (int) 캐스팅은 런타임 비용이 0 이다.");
            sb.AppendLine($"{indent}/// </summary>");
            sb.AppendLine($"{indent}public static class {typeName} {{");
            sb.AppendLine($"{indent}    public static bool HasInstance => {MANAGER_TYPE}.HasInstance;");
            sb.AppendLine();

            void Method(string signature, string call) {
                sb.AppendLine($"{indent}    public static {signature} => {MANAGER_TYPE}.{call};");
            }

            Method($"void Play({enumTypeName} id)", "Instance.Play((int)id)");
            Method($"void PlayUI({enumTypeName} id)", "Instance.PlayUI((int)id)");
            Method($"void PlayVoice({enumTypeName} id)", "Instance.PlayVoice((int)id)");
            Method($"void Play3D({enumTypeName} id, Transform parent)", "Instance.Play3D((int)id, parent)");
            Method($"void Play3D({enumTypeName} id, Vector3 worldPos)", "Instance.Play3D((int)id, worldPos)");
            Method($"void PlayBGM({enumTypeName} id, bool ignoreSameClip = true)", "Instance.PlayBGM((int)id, ignoreSameClip)");
            Method($"UniTask PrewarmToken({enumTypeName} id)", "Instance.PrewarmToken((int)id)");
            Method($"bool ReleaseToken({enumTypeName} id)", "Instance.ReleaseToken((int)id)");
            // 전역 기본 클릭음도 uid 축이다. 여기에 없으면 게임 코드가 다시 숫자를 쓰게 된다.
            Method($"void SetGlobalClick({enumTypeName} id)", "SetGlobalClickUid((int)id)");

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
 * @Jason - PKH 2026.12.03 AudioPlay 의 Manager 프로퍼티 제거
 *
 * # 변경
 * - 생성 코드의 private Manager 프로퍼티를 지우고 각 함수가 global::HAudio.AudioManager.Instance 를 직접 부른다.
 *
 * # 이유
 * - 사용자 결정. 실행 비용은 같고 (둘 다 호출마다 Instance 를 한 번 읽음) 중간 단계가 없어 읽기 쉽다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 재생 확장 메서드를 정적 재생 클래스로 변경
 *
 * # 변경
 * - BuildPlayExtensions 를 BuildAudioPlay 로 바꿨다. 확장 메서드 대신 AudioPlay.PlayUI(AudioClips.X) 형태의 정적 함수를 만든다.
 * - HasInstance 와 PlayVoice 를 더했다. 매니저는 global::HAudio.AudioManager 로 적는다.
 *
 * # 이유
 * - 사용자 지시: AudioManager.Instance 사용을 한곳으로 모으고 호출 코드를 줄인다.
 * - 게임 쪽 파생 AudioManager 가 JQK.RD.Audio 에 있어, using 으로 이름을 가져오면 HAudio.AudioManager 와 모호해진다.
 *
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
