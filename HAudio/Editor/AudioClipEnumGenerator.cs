#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using HAudio.Core;
using HUtil.Editor.EnumGenerator;

/* =========================================================
 * @Jason - PKH
 * 오디오 열거형 생성의 오디오 규칙입니다. 공통 규칙은 HUtil.Editor 의 EnumGeneratorCore 가 맡습니다.
 *
 * 주요 기능 ::
 * CollectSources(catalog, sources, errors) - 엔트리 token "{uid}_{name}" 을 파싱해 (name, uid, token) 원본을 만든다.
 * BuildPlayExtensions(ns, enumTypeName, typeName, headerLines) - AudioManager uid 오버로드로 잇는 확장 메서드 파일.
 *
 * 사용법 ::
 * AudioClipEnumPanel(BaseEnumGeneratorPanel 파생)이 호출합니다.
 *
 * 주의 ::
 * 1. 원소 값과 이름 모두 token 을 파싱해 얻는다. Entry.Uid 필드는 읽지 않는다.
 * 2. 확장 메서드는 enum 과 같은 생성 호출에서 나오므로 시그니처가 어긋날 수 없습니다.
 * =========================================================
 */

namespace HAudio.Editor {
    public static class AudioClipEnumGenerator {
        #region Public - Collect
        public static void CollectSources(AudioCatalogSO catalog, List<EnumGeneratorMember> sources, List<string> errors) {
            foreach (AudioCatalogSO.Entry entry in catalog.Entries) {
                if (entry == null) continue;

                string token = entry.Token;
                if (string.IsNullOrWhiteSpace(token)) {
                    errors.Add($"[{catalog.name}] Entry has an empty token.");
                    continue;
                }

                if (!AudioCatalogSO.TryParseUid(token, out int uid) ||
                    !AudioCatalogSO.TryParseName(token, out string rawName)) {
                    errors.Add($"[{catalog.name}] Token does not follow \"{{uid}}_{{name}}\". token={token}");
                    continue;
                }

                sources.Add(new EnumGeneratorMember(rawName, uid, token));
            }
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
