#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Address Composer 의 이름 규칙 계산입니다. 경로 문자열만 다루는 순수 함수입니다. 에디터 전용입니다.
 *
 * 특징 / 지원기능 ::
 * + 파일 · 폴더 엔트리 주소, 그룹 이름, 엔트리 공통 상위 폴더, 대표 레이블 접두 검사, 규칙 검증.
 *
 * 주의사항 ::
 * + 경로 구분은 '/' 입니다 (AssetDatabase 경로 형식). 비교는 대소문자를 구분합니다.
 * + 기준 폴더 밖 경로는 null 을 돌려줍니다. 호출자가 문제로 표시합니다.
 *
 * 사용법 ::
 * + Assets/Characters/Eliza/Sounds/Eliza_hit.mp3, 기준 Assets, 깊이 0, '/' -> Characters/Eliza/Sounds/Eliza_hit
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
        static readonly char[] FORBIDDEN_ADDRESS_SEPARATOR_CHARS = { '[', ']' };
        static readonly char[] FORBIDDEN_GROUP_SEPARATOR_CHARS = { '/', '\\' };
        #endregion

        #region Public - Address
        /// <summary> 파일 엔트리 주소. 기준 폴더 밖이면 null. </summary>
        public static string BuildFileAddress(string assetPath, AddressComposerGroupRule rule) {
            if (!TryGetRelativePath(assetPath, rule.BaseFolder, out string relative)) return null;

            List<string> parts = _Split(relative);
            if (rule.StripExtension) {
                int last = parts.Count - 1;
                parts[last] = Path.GetFileNameWithoutExtension(parts[last]);
            }

            return _JoinTail(parts, rule.AddressDepth, rule.AddressSeparator);
        }

        /// <summary> 폴더 엔트리 주소. 확장자 제거를 하지 않는다. 기준 폴더 밖이면 null. </summary>
        public static string BuildFolderAddress(string assetPath, AddressComposerGroupRule rule) {
            if (!TryGetRelativePath(assetPath, rule.BaseFolder, out string relative)) return null;

            return _JoinTail(_Split(relative), rule.AddressDepth, rule.AddressSeparator);
        }
        #endregion

        #region Public - Group Name
        /// <summary> 공통 상위 폴더로 만든 그룹 이름. 기준 폴더 밖이거나 기준 폴더 자신이면 null. </summary>
        public static string BuildGroupName(string commonFolder, AddressComposerGroupRule rule) {
            if (!TryGetRelativePath(commonFolder, rule.BaseFolder, out string relative)) return null;

            return _JoinTail(_Split(relative), rule.GroupNameDepth, rule.GroupNameSeparator);
        }

        /// <summary> 폴더 경로들의 공통 상위 폴더. 공통 마디가 없으면 빈 문자열. </summary>
        public static string FindCommonFolder(IReadOnlyList<string> folders) {
            if (folders == null || folders.Count < 1) return string.Empty;

            List<string> common = _Split(folders[0]);
            for (int k = 1; k < folders.Count; k++) {
                List<string> parts = _Split(folders[k]);
                int shared = 0;

                while (shared < common.Count && shared < parts.Count &&
                       string.Equals(common[shared], parts[shared], StringComparison.Ordinal)) {
                    shared++;
                }

                common.RemoveRange(shared, common.Count - shared);
            }

            return string.Join(PATH_SEPARATOR.ToString(), common);
        }
        #endregion

        #region Public - Checks
        /// <summary> 기준 폴더 아래 상대 경로. 기준 폴더 자신이거나 밖이면 false. </summary>
        public static bool TryGetRelativePath(string path, string baseFolder, out string relative) {
            relative = string.Empty;
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(baseFolder)) return false;

            string prefix = baseFolder.TrimEnd(PATH_SEPARATOR) + PATH_SEPARATOR;
            if (!path.StartsWith(prefix, StringComparison.Ordinal)) return false;
            if (path.Length == prefix.Length) return false;

            relative = path.Substring(prefix.Length);
            return true;
        }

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

        /// <summary> 구분 문자 규칙 검사. 폴더 존재 여부는 호출자가 AssetDatabase 로 본다. </summary>
        public static bool TryValidateSeparators(AddressComposerGroupRule rule, out string error) {
            error = string.Empty;

            if (string.IsNullOrEmpty(rule.AddressSeparator) || rule.AddressSeparator.IndexOfAny(FORBIDDEN_ADDRESS_SEPARATOR_CHARS) >= 0) {
                error = $"Address separator '{rule.AddressSeparator}' is empty or contains '[' or ']'. Addressables rejects those in addresses. Pick another separator.";
                return false;
            }

            if (string.IsNullOrEmpty(rule.GroupNameSeparator) || rule.GroupNameSeparator.IndexOfAny(FORBIDDEN_GROUP_SEPARATOR_CHARS) >= 0) {
                error = $"Group name separator '{rule.GroupNameSeparator}' is empty or contains '/' or '\\'. Addressables replaces those with '-'. Pick another separator.";
                return false;
            }

            return true;
        }
        #endregion

        #region Private
        static List<string> _Split(string path) =>
            new List<string>(path.Split(new[] { PATH_SEPARATOR }, StringSplitOptions.RemoveEmptyEntries));

        /// <summary> 끝에서 depth 마디를 separator 로 잇는다. depth 0 이거나 마디 수 이상이면 전체. </summary>
        static string _JoinTail(List<string> parts, int depth, string separator) {
            int start = depth <= 0 || depth >= parts.Count ? 0 : parts.Count - depth;
            return string.Join(separator, parts.GetRange(start, parts.Count - start));
        }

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
