#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Address Composer 의 이름 규칙 계산입니다. 경로 문자열만 다루는 순수 함수입니다. 에디터 전용입니다.
 *
 * 특징 / 지원기능 ::
 * + 주소 = 에셋 경로에서 앞쪽 Skip 마디를 버린 나머지. File Name Only 면 마지막 마디만.
 * + 파일 이름 앞 대괄호 태그 제거 ('[View] Popup_X' -> 'Popup_X'). 그룹 규칙 Strip Name Tag.
 * + 대표 레이블 접두 검사, 구분 문자 검증.
 *
 * 주의사항 ::
 * + 경로 구분은 '/' 입니다 (AssetDatabase 경로 형식). 비교는 대소문자를 구분합니다.
 * + Skip 이 파일 이름(마지막 마디)까지 지울 만큼 크면 넘치는 만큼 무시합니다. 마지막 마디는 항상 남습니다.
 *
 * 사용법 ::
 * + Assets/Characters/Eliza/Sounds/Eliza_hit.mp3, Skip 2, '/' -> Eliza/Sounds/Eliza_hit
 * =========================================================
 */
#endif

#if HCUP_ADDRESSABLES
using System;
using System.Collections.Generic;
using System.IO;

namespace HUtil.Editor.Addressables {
    public static class AddressComposerNaming {
        #region Const
        const char PATH_SEPARATOR = '/';
        const char NAME_PART_SEPARATOR = '_';
        const char TAG_OPEN = '[';
        const char TAG_CLOSE = ']';
        static readonly char[] FORBIDDEN_ADDRESS_SEPARATOR_CHARS = { '[', ']' };
        #endregion

        #region Public - Address
        /// <summary> 파일 엔트리 주소. 경로가 비었으면(에셋 없음) null. </summary>
        public static string BuildFileAddress(string assetPath, AddressComposerGroupRule rule) {
            List<string> parts = _Split(assetPath);
            if (parts.Count < 1) return null;

            if (rule.StripExtension) {
                int last = parts.Count - 1;
                parts[last] = Path.GetFileNameWithoutExtension(parts[last]);
            }

            if (rule.StripNameTag) {
                int last = parts.Count - 1;
                parts[last] = StripNameTag(parts[last]);
            }

            return _JoinFrom(parts, GetAddressSkip(rule, parts.Count), rule.AddressSeparator);
        }

        /// <summary> 폴더 엔트리 주소. 확장자 제거를 하지 않는다. 경로가 비었으면 null. </summary>
        public static string BuildFolderAddress(string assetPath, AddressComposerGroupRule rule) {
            List<string> parts = _Split(assetPath);
            if (parts.Count < 1) return null;

            return _JoinFrom(parts, GetAddressSkip(rule, parts.Count), rule.AddressSeparator);
        }

        /// <summary> 주소에서 실제로 버리는 앞 마디 수. File Name Only 면 마지막 하나만 남긴다. 파일 이름을 넘는 Skip 은 무시한다. </summary>
        /// <summary> 앞쪽 대괄호 태그와 뒤 공백을 뗀다 ('[View] Popup_X' -> 'Popup_X'). 떼고 나면 빈 이름이 되는 경우는 원래 이름을 돌려준다. </summary>
        public static string StripNameTag(string name) {
            string rest = name;
            while (rest.Length > 0 && rest[0] == TAG_OPEN) {
                int close = rest.IndexOf(TAG_CLOSE);
                if (close < 0) break;

                rest = rest.Substring(close + 1).TrimStart();
            }

            return rest.Length > 0 ? rest : name;
        }

        public static int GetAddressSkip(AddressComposerGroupRule rule, int segmentCount) =>
            rule.FileNameOnly ? Math.Max(0, segmentCount - 1) : ClampSkip(rule.SkipSegments, segmentCount);

        /// <summary> 주소에서 버려지는 앞부분 ("Assets/Characters/"). 예시 표시용. </summary>
        public static string BuildCutPrefix(string assetPath, AddressComposerGroupRule rule) {
            List<string> parts = _Split(assetPath);
            int skip = GetAddressSkip(rule, parts.Count);
            return skip < 1 ? string.Empty : string.Join(PATH_SEPARATOR.ToString(), parts.GetRange(0, skip)) + PATH_SEPARATOR;
        }
        #endregion

        #region Public - Checks
        /// <summary> 마지막 마디는 항상 남도록 Skip 을 자른다. 0 미만은 0. </summary>
        public static int ClampSkip(int skip, int segmentCount) => Math.Max(0, Math.Min(skip, segmentCount - 1));

        /// <summary> Skip 이 마지막 마디까지 지울 만큼 커서 일부가 무시되는가. </summary>
        public static bool IsSkipIgnored(int skip, int segmentCount) => segmentCount > 0 && skip > segmentCount - 1;

        public static int CountSegments(string path) => _Split(path).Count;

        /// <summary>
        /// 파일 이름을 '_' 로 나눠 앞쪽 숫자 마디를 건너뛰고, 첫 마디가 대표 레이블인지 본다 (설계 v1.1).
        /// </summary>
        public static bool HasLabelPrefix(string assetPath, string label) {
            string[] parts = Path.GetFileNameWithoutExtension(assetPath).Split(NAME_PART_SEPARATOR);

            for (int k = 0; k < parts.Length; k++) {
                if (_IsDigits(parts[k])) continue;
                return string.Equals(parts[k], label, StringComparison.Ordinal);
            }

            return false;
        }

        /// <summary> 구분 문자 규칙 검사. </summary>
        public static bool TryValidateSeparators(AddressComposerGroupRule rule, out string error) {
            error = string.Empty;

            if (string.IsNullOrEmpty(rule.AddressSeparator) || rule.AddressSeparator.IndexOfAny(FORBIDDEN_ADDRESS_SEPARATOR_CHARS) >= 0) {
                error = $"Address separator '{rule.AddressSeparator}' is empty or contains '[' or ']'. Addressables rejects those in addresses. Pick another separator.";
                return false;
            }

            return true;
        }
        #endregion

        #region Private
        static List<string> _Split(string path) =>
            string.IsNullOrEmpty(path)
                ? new List<string>()
                : new List<string>(path.Split(new[] { PATH_SEPARATOR }, StringSplitOptions.RemoveEmptyEntries));

        static string _JoinFrom(List<string> parts, int skip, string separator) =>
            string.Join(separator, parts.GetRange(skip, parts.Count - skip));

        static bool _IsDigits(string part) {
            if (part.Length < 1) return false;

            for (int k = 0; k < part.Length; k++) {
                if (!char.IsDigit(part[k])) return false;
            }

            return true;
        }
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.11 파일 이름 앞 태그 제거
 *
 * # 변경
 * - StripNameTag 를 추가하고 BuildFileAddress 가 규칙의 Strip Name Tag 를 따르게 했다. 확장자 제거 뒤에 적용한다.
 *
 * # 이유
 * - 씬 오브젝트 명명 ('[View] ') 을 따른 프리팹 이름이 주소에 그대로 들어가 Addressables 빌드가 실패했다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.04 Group Rename 제거
 *
 * # 변경
 * - BuildGroupName, FindCommonFolder, 그룹 구분 문자 검사를 지웠다.
 *
 * # 이유
 * - 사용자 결정: Group Rename 제거 (설계 v1.7 D38). 그룹 이름은 로드에 쓰이지 않는 이름표인데, 바꾸면 그룹 · 스키마 파일 이동과 번들 이름 변경이 따르고, 파일이 흩어진 그룹은 공통 폴더가 너무 위로 올라가 이름이 뜻을 잃는다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.04 앞에서 버릴 마디 수(Skip) 하나로 통일
 *
 * # 변경
 * - 기준 폴더(앞에서 자름) + 깊이(뒤에서 남김)를 Skip(앞에서 버릴 마디 수) 하나로 바꿨다. File Name Only 는 마지막 마디만 쓴다.
 * - Skip 이 파일 이름까지 지울 만큼 크면 넘치는 만큼 무시한다 (ClampSkip). 그룹 이름도 같은 방식이다.
 * - TryGetRelativePath, _JoinTail 을 지웠다. 기준 폴더 밖이라는 상태가 없어져 주소가 null 인 경우는 에셋 경로가 빈 경우뿐이다.
 *
 * # 이유
 * - 사용자 지적: 깊이를 뒤에서 세면 한 그룹 안에서 깊이가 다른 파일들의 주소 시작점이 제각각이 된다. 앞에서 세야 그룹 전체가 같은 위치에서 시작한다.
 * - 사용자 지시: 파일 이름 이상의 숫자는 무시한다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 AddressComposerNaming.cs 베이스 코드 생성
 *
 * # 목적
 * - 엔트리 주소와 그룹 이름을 같은 규칙(기준 폴더 + 끝 N 마디 + 구분 문자)으로 만든다 (설계 v1.2 D20, v1.4).
 *
 * # 설계 메모
 * - AssetDatabase 를 부르지 않는 순수 계산만 둔다. 폴더 판정과 존재 확인은 계획기가 한다.
 * - 파일 이름 중복 검사는 두지 않는다. 경로 + 이름이 토큰이라 경로가 다르면 문제가 없다 (설계 v1.4 D27).
 *
 * =============================================================================
 */
#endif
