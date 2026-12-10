#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * AddressKey 생성기가 쓰는 이름 계산 함수 모음입니다. Unity API 에 의존하지 않는 순수 함수입니다.
 *
 * 특징 / 지원기능 ::
 * + 주소 문자열에서 멤버 이름을 만듭니다 (그룹 공통 폴더 마디 제외, 확장자 제거, Pascal 결합).
 * + 임의 문자열을 유효한 C# 식별자로 바꿉니다 (괄호 · 공백 · 슬래시 제거, 숫자 시작 보호).
 * + 생성 파일에 넣는 문자열 리터럴의 이스케이프와 역변환을 제공합니다.
 *
 * 주의사항 ::
 * + 같은 입력은 항상 같은 출력을 냅니다 (재생성 diff 안정). 이름 겹침 해소는 호출자(AddressKeyGenerator)가 합니다.
 * + 겹침 해소용 해시는 기존 StableHash 를 씁니다 (이 파일에 두지 않습니다).
 * + 영문 · 숫자 · 한글 등 문자(char.IsLetterOrDigit)만 이름에 남기고 나머지는 마디 구분자로 봅니다.
 * =========================================================
 */
#endif

#if HCUP_ADDRESSABLES
using System;
using System.Collections.Generic;
using System.Text;

namespace HUtil.Editor.Addressables {
    public static class AddressKeyNaming {
        public const char ADDRESS_SEPARATOR = '/';
        public const string EMPTY_NAME_FALLBACK = "_";

        const char EXTENSION_SEPARATOR = '.';
        const int EXTENSION_MAX_LENGTH = 5;
        const char IDENTIFIER_GUARD = '_';

        // 문자열을 Pascal 마디로 이어 붙이고 식별자로 만든다. ("Scroll_Horizontal" -> "ScrollHorizontal")
        public static string ToIdentifier(string text) {
            return _GuardIdentifier(_JoinPascal(text));
        }

        // 주소 마지막 마디의 확장자를 떼고, 그룹 공통 폴더 마디(commonDirectoryCount)를 뺀 나머지를 식별자로 만든다.
        // 모든 마디가 공통 폴더여도 마지막 마디는 남긴다.
        public static string BuildMemberName(string address, int commonDirectoryCount) {
            string[] segments = address.Split(ADDRESS_SEPARATOR);
            int lastIndex = segments.Length - 1;
            int start = Math.Min(commonDirectoryCount, lastIndex);

            StringBuilder builder = new StringBuilder();
            for (int i = start; i <= lastIndex; i++) {
                string segment = i == lastIndex ? StripExtension(segments[i]) : segments[i];
                builder.Append(_JoinPascal(segment));
            }

            return _GuardIdentifier(builder.ToString());
        }

        // 주소들이 공통으로 갖는 앞쪽 폴더 마디 수 (마지막 마디는 폴더가 아니므로 세지 않는다).
        public static int CommonDirectoryCount(IReadOnlyList<string> addresses) {
            if (addresses.Count == 0) return 0;

            string[] first = addresses[0].Split(ADDRESS_SEPARATOR);
            int common = first.Length - 1;

            for (int i = 1; i < addresses.Count; i++) {
                string[] other = addresses[i].Split(ADDRESS_SEPARATOR);
                int limit = Math.Min(common, other.Length - 1);
                int match = 0;
                while (match < limit && string.Equals(first[match], other[match], StringComparison.Ordinal)) match++;
                common = match;
            }

            return common;
        }

        // ".prefab" 같은 짧은 영문 · 숫자 확장자만 뗀다. 그 밖의 점은 마디 구분자로 처리된다.
        public static string StripExtension(string segment) {
            int dot = segment.LastIndexOf(EXTENSION_SEPARATOR);
            if (dot <= 0) return segment;

            int length = segment.Length - dot - 1;
            if (length < 1 || length > EXTENSION_MAX_LENGTH) return segment;

            for (int i = dot + 1; i < segment.Length; i++) {
                char c = segment[i];
                bool isAsciiAlnum = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
                if (!isAsciiAlnum) return segment;
            }

            return segment.Substring(0, dot);
        }

        // 생성 파일의 string 리터럴 본문으로 쓸 수 있게 이스케이프한다.
        public static string EscapeLiteral(string value) {
            StringBuilder builder = new StringBuilder(value.Length + 8);
            foreach (char c in value) {
                switch (c) {
                    case '\\': builder.Append("\\\\"); break;
                    case '"': builder.Append("\\\""); break;
                    case '\n': builder.Append("\\n"); break;
                    case '\r': builder.Append("\\r"); break;
                    case '\t': builder.Append("\\t"); break;
                    default:
                        if (char.IsControl(c)) builder.Append("\\u").Append(((int)c).ToString("x4"));
                        else builder.Append(c);
                        break;
                }
            }

            return builder.ToString();
        }

        // EscapeLiteral 의 역변환. 생성 파일을 다시 읽을 때 쓴다.
        public static string UnescapeLiteral(string literal) {
            StringBuilder builder = new StringBuilder(literal.Length);
            for (int i = 0; i < literal.Length; i++) {
                char c = literal[i];
                if (c != '\\' || i + 1 >= literal.Length) {
                    builder.Append(c);
                    continue;
                }

                char next = literal[++i];
                switch (next) {
                    case 'n': builder.Append('\n'); break;
                    case 'r': builder.Append('\r'); break;
                    case 't': builder.Append('\t'); break;
                    case 'u':
                        builder.Append((char)Convert.ToInt32(literal.Substring(i + 1, 4), 16));
                        i += 4;
                        break;
                    default: builder.Append(next); break;
                }
            }

            return builder.ToString();
        }

        // 문자 · 숫자가 아닌 글자로 나눠 각 마디의 첫 글자를 대문자로 바꿔 이어 붙인다. 이름 보호는 하지 않는다.
        static string _JoinPascal(string text) {
            StringBuilder builder = new StringBuilder(text.Length);
            bool atTokenStart = true;

            foreach (char c in text) {
                if (!char.IsLetterOrDigit(c)) {
                    atTokenStart = true;
                    continue;
                }

                builder.Append(atTokenStart ? char.ToUpperInvariant(c) : c);
                atTokenStart = false;
            }

            return builder.ToString();
        }

        static string _GuardIdentifier(string joined) {
            if (joined.Length == 0) return EMPTY_NAME_FALLBACK;
            if (char.IsDigit(joined[0])) return IDENTIFIER_GUARD + joined;
            return joined;
        }
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.10 AddressKeyNaming.cs 베이스 코드 생성
 *
 * # 목적
 * - AddressKeyGenerator 의 이름 계산을 Unity 없이 검증할 수 있도록 순수 함수로 분리했다.
 *
 * # 결정
 * - 겹침 해소용 해시는 기존 StableHash.Fnv1a32 를 쓴다 (중복 구현 없음).
 * - 멤버 이름은 그룹 공통 폴더 마디를 뺀 나머지 마디를 Pascal 로 이어 붙인다 (사용자 지시). 그룹에 폴더가 다른 항목이 추가되면 공통 마디가 줄어 이름이 바뀔 수 있고, 생성기가 이름 변경으로 보고한다.
 * - 확장자는 마지막 마디의 영문 · 숫자 1~5자만 뗀다. 폴더 엔트리 하위 파일의 파생 주소(확장자 포함)를 위한 처리다.
 * - 한글 등 char.IsLetterOrDigit 문자는 유지한다 (한글 멤버 허용).
 *
 * =============================================================================
 */
#endif
