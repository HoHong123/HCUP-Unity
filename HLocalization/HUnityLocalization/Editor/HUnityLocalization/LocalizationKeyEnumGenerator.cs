#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 로컬라이즈 키 목록으로 키 ID 열거형 소스(.g.cs)를 생성합니다.
 *
 * 특징 / 지원기능 ::
 * + 원소 이름은 키를 식별자로 바꾼 것(auth.checking -> auth_checking), 값은 LocalizationKeyId.FromKey(키) 입니다.
 * + 원소마다 원래 키를 summary 로 남깁니다. 키 서수 정렬입니다.
 *
 * 주의사항 ::
 * + 출력 폴더는 Assets 아래여야 하고 HCUP 패키지 안은 허용하지 않습니다 (생성물은 게임 코드).
 * + ID 0, ID 충돌, 이름 충돌이 하나라도 있으면 파일을 쓰지 않고 실패합니다. 자동으로 이름을 바꾸지 않습니다.
 * =========================================================
 */
#endif

using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HUnityLocalization.Editor {
    public static class LocalizationKeyEnumGenerator {
        #region Types
        public sealed class Result {
            public bool Success;
            public string FilePath;
            public int MemberCount;
            public readonly List<string> Errors = new();
        }

        readonly struct Member {
            public readonly string Key;
            public readonly string Name;
            public readonly int Id;

            public Member(string key, string name, int id) {
                Key = key;
                Name = name;
                Id = id;
            }
        }
        #endregion

        #region Const
        const string ASSETS_ROOT = "Assets";
        const string HCUP_FOLDER_MARKER = "HCUP-Unity";
        const string FILE_SUFFIX = ".g.cs";
        const char IDENTIFIER_FILL = '_';
        const string KEYWORD_ESCAPE = "@";
        const string NONE_MEMBER_NAME = "None";
        const string NONE_MEMBER_SOURCE = "(none)";

        static readonly HashSet<string> CSHARP_KEYWORDS = new() {
            "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const",
            "continue", "decimal", "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern",
            "false", "finally", "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface",
            "internal", "is", "lock", "long", "namespace", "new", "null", "object", "operator", "out", "override",
            "params", "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed", "short",
            "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw", "true", "try", "typeof",
            "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "virtual", "void", "volatile", "while",
        };
        #endregion

        #region Public - Generate
        public static Result Generate(IReadOnlyList<string> keys, string outputFolder, string namespaceName, string enumTypeName) {
            var result = new Result();
            _ValidateSettings(outputFolder, enumTypeName, result);
            List<Member> members = _BuildMembers(keys, result);
            if (result.Errors.Count > 0) return result;

            Directory.CreateDirectory(outputFolder);
            result.FilePath = Path.Combine(outputFolder, enumTypeName + FILE_SUFFIX).Replace('\\', '/');
            File.WriteAllText(result.FilePath, _BuildSource(members, namespaceName, enumTypeName), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            result.MemberCount = members.Count;
            result.Success = true;
            return result;
        }
        #endregion

        #region Private - Validate
        private static void _ValidateSettings(string outputFolder, string enumTypeName, Result result) {
            string normalized = (outputFolder ?? string.Empty).Replace('\\', '/');
            if (normalized != ASSETS_ROOT && !normalized.StartsWith(ASSETS_ROOT + "/")) {
                result.Errors.Add($"Output folder '{outputFolder}' is not under Assets. Pick a folder inside the project's Assets.");
            }
            if (normalized.Contains(HCUP_FOLDER_MARKER)) {
                result.Errors.Add($"Output folder '{outputFolder}' is inside the HCUP package. Generate into the game code folder instead.");
            }
            if (string.IsNullOrWhiteSpace(enumTypeName) || _ToIdentifier(enumTypeName) != enumTypeName) {
                result.Errors.Add($"Enum type name '{enumTypeName}' is not a valid C# identifier. Use letters, digits and '_' only.");
            }
        }

        private static List<Member> _BuildMembers(IReadOnlyList<string> keys, Result result) {
            var members = new List<Member>(keys.Count);
            var keyById = new Dictionary<int, string>(keys.Count);
            var keyByName = new Dictionary<string, string>(keys.Count) { { NONE_MEMBER_NAME, NONE_MEMBER_SOURCE } };
            foreach (string key in keys) {
                int id = LocalizationKeyId.FromKey(key);
                string name = _ToIdentifier(key);
                if (id == LocalizationKeyId.NONE) {
                    result.Errors.Add($"Key '{key}' hashes to 0 (reserved for none). Rename the key.");
                }
                else if (keyById.TryGetValue(id, out string sameId)) {
                    result.Errors.Add($"Keys '{sameId}' and '{key}' share key id {id}. Rename one of them.");
                }
                else if (keyByName.TryGetValue(name, out string sameName)) {
                    result.Errors.Add($"Keys '{sameName}' and '{key}' both become member '{name}'. Rename one of them.");
                }
                else {
                    keyById.Add(id, key);
                    keyByName.Add(name, key);
                    members.Add(new Member(key, name, id));
                }
            }
            return members;
        }
        #endregion

        #region Private - Source
        private static string _BuildSource(List<Member> members, string namespaceName, string enumTypeName) {
            var sb = new StringBuilder(1024 + members.Count * 96);
            sb.AppendLine("// =============================================================================");
            sb.AppendLine($"//  {enumTypeName} - 자동 생성 파일입니다. 직접 수정하지 마세요.");
            sb.AppendLine("//  생성기 : HUnityLocalization.Editor.LocalizationKeyEnumGenerator (HCUP/Localization/Enum Generator)");
            sb.AppendLine("//  원본   : 문자열 테이블 컬렉션의 공유 키. 값은 LocalizationKeyId.FromKey(키)");
            sb.AppendLine("//  키를 추가 / 변경했으면 로컬라이즈 Import 후 다시 생성하세요.");
            sb.AppendLine("// =============================================================================");
            sb.AppendLine();

            bool hasNamespace = !string.IsNullOrWhiteSpace(namespaceName);
            string indent = hasNamespace ? "    " : string.Empty;
            if (hasNamespace) sb.AppendLine($"namespace {namespaceName} {{");

            sb.AppendLine($"{indent}/// <summary> 로컬라이즈 키 ID. UnityLocalizationManager.GetText((int)값) 으로 조회한다. </summary>");
            sb.AppendLine($"{indent}public enum {enumTypeName} {{");
            sb.AppendLine($"{indent}    {NONE_MEMBER_NAME} = {LocalizationKeyId.NONE},");
            foreach (Member member in members) {
                sb.AppendLine($"{indent}    /// <summary> {member.Key} </summary>");
                sb.AppendLine($"{indent}    {member.Name} = {member.Id},");
            }
            sb.AppendLine($"{indent}}}");
            if (hasNamespace) sb.AppendLine("}");
            return sb.ToString();
        }

        private static string _ToIdentifier(string source) {
            var sb = new StringBuilder(source.Length + 1);
            foreach (char letter in source) {
                sb.Append(char.IsLetterOrDigit(letter) || letter == IDENTIFIER_FILL ? letter : IDENTIFIER_FILL);
            }
            if (sb.Length == 0 || char.IsDigit(sb[0])) sb.Insert(0, IDENTIFIER_FILL);

            string identifier = sb.ToString();
            return CSHARP_KEYWORDS.Contains(identifier) ? KEYWORD_ESCAPE + identifier : identifier;
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.02 LocalizationKeyEnumGenerator.cs 베이스 코드 생성
 *
 * # 목적
 * - 코드에서 로컬라이즈 키를 문자열 대신 열거형으로 지정한다. 값은 [HDropdown] int 필드와 같은 규칙이다.
 *
 * # 설계 메모
 * - 오디오 열거형 생성기와 같은 규칙: 충돌은 자동 개명하지 않고 실패, 출력은 HCUP 밖, UTF-8 BOM, 자동 생성 머리말.
 * - None = 0 원소를 항상 둔다. [HDropdown] 의 "(None)" 과 같은 값이다.
 *
 * =============================================================================
 */
#endif
