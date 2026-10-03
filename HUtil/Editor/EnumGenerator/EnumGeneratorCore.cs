#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 열거형 생성기의 공통 규칙입니다. 대상 SO 의 종류를 모릅니다.
 *
 * 특징 / 지원기능 ::
 * + 출력 검증: 열거형 이름 식별자, 출력 폴더 존재, HCUP 패키지 밖.
 * + 병합: 같은 값 + 같은 원본은 공유 엔트리로 한 번만, 같은 값 + 다른 원본은 값 충돌, 같은 원소 이름은 이름 충돌.
 * + 열거형 본문 생성과 UTF-8(BOM) 저장 · 임포트.
 *
 * 주의사항 ::
 * + 충돌은 자동 개명하지 않고 실패로 끝냅니다. 원본 이름을 고치는 것이 유일한 해소 경로입니다.
 * =========================================================
 */
#endif

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;

namespace HUtil.Editor.EnumGenerator {
    public static class EnumGeneratorCore {
        #region Const
        const string HCUP_FOLDER_MARKER = "HCUP-Unity";
        const string FILE_SUFFIX = ".g.cs";
        const char IDENTIFIER_FILL = '_';
        const string RULE_LINE = "// =============================================================================";
        #endregion

        #region Public - Validate
        public static bool TryValidateOutput(string outputFolder, string enumTypeName, List<string> errors) {
            int before = errors.Count;
            if (!IsValidIdentifier(enumTypeName)) {
                errors.Add($"Enum type name is not a valid C# identifier. name={enumTypeName}. Use letters, digits and '_' only.");
            }

            if (string.IsNullOrWhiteSpace(outputFolder)) {
                errors.Add("Output folder is empty. Point it at the game assembly folder, not HCUP.");
            }
            else if (!AssetDatabase.IsValidFolder(outputFolder)) {
                errors.Add($"Output folder is not a valid folder. path={outputFolder}");
            }
            else if (outputFolder.Replace('\\', '/').Contains(HCUP_FOLDER_MARKER)) {
                errors.Add($"Output folder is inside the HCUP package. path={outputFolder}. Generate into the game code folder instead.");
            }
            return errors.Count == before;
        }
        #endregion

        #region Public - Merge
        /// <summary> 원본 목록을 원소 목록으로 합친다. 충돌이 있으면 false. 결과는 정렬하지 않는다. </summary>
        public static bool TryMerge(IReadOnlyList<EnumGeneratorMember> sources, List<EnumGeneratorMember> members, List<string> errors) {
            int before = errors.Count;
            var sourceByValue = new Dictionary<long, string>();
            var sourceByName = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (EnumGeneratorMember source in sources) {
                string name = ToIdentifier(source.RawName);
                if (!IsValidIdentifier(name)) {
                    errors.Add($"Member name is not a valid identifier. source=\"{source.Source}\", name=\"{name}\"");
                    continue;
                }

                if (sourceByValue.TryGetValue(source.Value, out string valueOwner)) {
                    // 같은 원본이 두 대상에 들어 있는 것은 정상(공유 엔트리)이다.
                    if (!string.Equals(valueOwner, source.Source, StringComparison.Ordinal)) {
                        errors.Add($"Value collision. value={source.Value}, sources=\"{valueOwner}\" vs \"{source.Source}\"");
                    }
                    continue;
                }

                if (sourceByName.TryGetValue(name, out string nameOwner)) {
                    errors.Add(
                        $"Name collision. member=\"{name}\", sources=\"{nameOwner}\" vs \"{source.Source}\". " +
                        "Rename one of the source files - generation is aborted by design.");
                    continue;
                }

                sourceByValue.Add(source.Value, source.Source);
                sourceByName.Add(name, source.Source);
                members.Add(new EnumGeneratorMember(name, source.Value, source.Source));
            }

            if (errors.Count == before && members.Count < 1) errors.Add("No valid entry found.");
            return errors.Count == before;
        }
        #endregion

        #region Public - Source
        public static void AppendHeader(StringBuilder sb, string title, IReadOnlyList<string> descriptionLines) {
            sb.AppendLine(RULE_LINE);
            sb.AppendLine($"//  {title} - 자동 생성 파일입니다. 직접 수정하지 마세요.");
            foreach (string line in descriptionLines) sb.AppendLine($"//  {line}");
            sb.AppendLine(RULE_LINE);
            sb.AppendLine();
        }

        /// <summary> members 는 TryMerge 결과 (RawName 자리에 식별자). </summary>
        public static string BuildEnumSource(
            IReadOnlyList<EnumGeneratorMember> members,
            string namespaceName,
            string enumTypeName,
            string enumSummary,
            IReadOnlyList<string> headerLines,
            string underlyingType = null) {
            var sb = new StringBuilder(1024 + members.Count * 64);
            AppendHeader(sb, enumTypeName, headerLines);

            bool hasNamespace = !string.IsNullOrWhiteSpace(namespaceName);
            string indent = hasNamespace ? "    " : string.Empty;
            if (hasNamespace) sb.AppendLine($"namespace {namespaceName} {{");

            sb.AppendLine($"{indent}/// <summary> {enumSummary} </summary>");
            string baseType = string.IsNullOrWhiteSpace(underlyingType) ? string.Empty : $" : {underlyingType}";
            sb.AppendLine($"{indent}public enum {enumTypeName}{baseType} {{");
            foreach (EnumGeneratorMember member in members) {
                sb.AppendLine($"{indent}    /// <summary> {member.Source} </summary>");
                sb.AppendLine($"{indent}    {member.RawName} = {member.Value},");
            }
            sb.AppendLine($"{indent}}}");
            if (hasNamespace) sb.AppendLine("}");
            return sb.ToString();
        }
        #endregion

        #region Public - Write
        /// <summary> 파일을 UTF-8(BOM) 으로 쓰고 임포트한다. 쓴 경로 목록을 돌려준다. </summary>
        public static List<string> Write(string outputFolder, IReadOnlyList<EnumGeneratorFile> files) {
            var paths = new List<string>(files.Count);
            var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
            foreach (EnumGeneratorFile file in files) {
                string path = $"{outputFolder}/{file.FileStem}{FILE_SUFFIX}";
                File.WriteAllText(path, file.Content, encoding);
                AssetDatabase.ImportAsset(path);
                paths.Add(path);
            }
            return paths;
        }
        #endregion

        #region Public - Identifier
        // 식별자로 못 쓰는 문자는 '_' 로, 숫자로 시작하면 '_' 를 앞에 붙인다.
        public static string ToIdentifier(string raw) {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;

            var sb = new StringBuilder(raw.Length + 1);
            foreach (char c in raw.Trim()) {
                sb.Append(char.IsLetterOrDigit(c) || c == IDENTIFIER_FILL ? c : IDENTIFIER_FILL);
            }

            string identifier = sb.ToString();
            if (identifier.Length > 0 && char.IsDigit(identifier[0])) identifier = IDENTIFIER_FILL + identifier;
            return identifier;
        }

        public static bool IsValidIdentifier(string value) {
            if (string.IsNullOrWhiteSpace(value)) return false;
            if (!char.IsLetter(value[0]) && value[0] != IDENTIFIER_FILL) return false;

            for (int k = 1; k < value.Length; k++) {
                if (!char.IsLetterOrDigit(value[k]) && value[k] != IDENTIFIER_FILL) return false;
            }
            return true;
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.03 long 값과 열거형 바탕 타입 지원
 *
 * # 변경
 * - TryMerge 의 값 표를 long 으로 바꿨다.
 * - BuildEnumSource 에 underlyingType 인자(선택)를 추가했다. 비우면 지금처럼 바탕 타입 없이 쓴다 (오디오 생성물 불변).
 *
 * # 이유
 * - 로컬라이즈 파생이 패키지 키 Id(long)를 값으로 쓴다. enum 은 기본이 int 라 ": long" 이 필요하다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 EnumGeneratorCore.cs 베이스 코드 생성
 *
 * # 목적
 * - 열거형 생성기 슈퍼클래스의 공통 규칙. 오디오 AudioClipEnumGenerator 에 있던 검증 · 충돌 · 식별자 · 본문 · 저장을 옮겼다.
 *
 * # 설계 메모
 * - 출력 폴더 HCUP 밖 검사를 추가했다. 오디오 헤더 주의사항("HCUP 안에 생성하면 다른 프로젝트의 enum 을 덮어쓴다")을 코드로 강제한다.
 *
 * =============================================================================
 */
#endif
