#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * AudioClips 열거형 Generate 의 병합부입니다. 순수 C# 입니다.
 *
 * 특징 / 지원기능 ::
 * + Parse: 이미 생성된 열거형 파일에서 멤버 (이름, 값, summary, #region) 를 되살립니다. summary 에 클립 GUID 가 있습니다.
 * + 충돌 찾기: 기존 열거형에 같은 이름이 있을 때 GUID 가 다르면 "다른 파일", GUID 가 같고 region 이 다르면 "이동" 입니다.
 * + Merge: 고른 카탈로그 region 만 새로 쓰고 나머지는 둡니다. 사람이 승인한 이름은 새 멤버로, 거절한 이름은 기존 멤버로 둡니다.
 *
 * 주의사항 ::
 * + 이름은 대소문자를 구분합니다. 값은 이름의 해시라 갱신 · 이동해도 같습니다 (저장된 참조 유지).
 * + region 이 없는 멤버는 옛 생성기의 멤버 (옛 6자리 값) 입니다. 이관 전까지 바꾸지 않습니다.
 * + 다른 이름이 같은 값을 가지면 해시 겹침이라 에러입니다.
 *
 * 사용 ::
 * + AudioClipEnumPanel 이 생성 직전에 부릅니다. AudioClipEnumGenerator 는 FormatSource 로 summary 를 만듭니다.
 * =========================================================
 */
#endif

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using HUtil.Editor.EnumGenerator;

namespace HAudio.Editor {
    public static class AudioClipsMerge {
        #region Const
        const string LOG_TAG = "[AudioClips]";
        const string REGION_START = "#region ";
        const string REGION_END = "#endregion";
        const string GUID_SEPARATOR = " | guid=";

        static readonly Regex memberPattern = new Regex(@"^\s*(?<name>[^\s=/]+)\s*=\s*(?<value>-?\d+)\s*,\s*$", RegexOptions.Compiled);
        static readonly Regex summaryPattern = new Regex(@"^\s*///\s*<summary>\s*(?<text>.*?)\s*</summary>\s*$", RegexOptions.Compiled);
        #endregion

        #region Public - Source Format
        /// <summary> 생성 파일 summary 문구. "경로 | guid=클립GUID". </summary>
        public static string FormatSource(string assetPath, string clipGuid) => assetPath + GUID_SEPARATOR + clipGuid;

        /// <summary> summary 의 클립 GUID. 없으면 빈 문자열 (옛 형식). </summary>
        public static string ToGuid(EnumGeneratorMember member) {
            int separator = member.Source.LastIndexOf(GUID_SEPARATOR, StringComparison.Ordinal);
            return separator < 0 ? string.Empty : member.Source.Substring(separator + GUID_SEPARATOR.Length);
        }

        /// <summary> summary 의 경로 부분. GUID 가 없으면 summary 전체. </summary>
        public static string ToPath(EnumGeneratorMember member) {
            int separator = member.Source.LastIndexOf(GUID_SEPARATOR, StringComparison.Ordinal);
            return separator < 0 ? member.Source : member.Source.Substring(0, separator);
        }

        /// <summary> 멤버가 속한 카탈로그 region 이름. region 이 없으면 빈 문자열 (옛 멤버). </summary>
        public static string ToRegion(EnumGeneratorMember member) {
            int separator = member.Group.IndexOf(EnumGeneratorMember.GROUP_SEPARATOR);
            return separator < 0 ? member.Group : member.Group.Substring(0, separator);
        }
        #endregion

        #region Public - Parse
        /// <summary> 생성된 열거형 소스에서 멤버를 되살린다. 파일이 없으면 빈 문자열을 넘긴다. </summary>
        public static List<EnumGeneratorMember> Parse(string source) {
            var members = new List<EnumGeneratorMember>();
            var openGroups = new List<string>();
            string pendingSummary = string.Empty;

            foreach (string rawLine in source.Split('\n')) {
                string line = rawLine.Trim();
                if (line.StartsWith(REGION_START, StringComparison.Ordinal)) {
                    openGroups.Add(line.Substring(REGION_START.Length).Trim());
                    continue;
                }

                if (line.StartsWith(REGION_END, StringComparison.Ordinal)) {
                    if (openGroups.Count > 0) openGroups.RemoveAt(openGroups.Count - 1);
                    continue;
                }

                Match summary = summaryPattern.Match(line);
                if (summary.Success) {
                    pendingSummary = summary.Groups["text"].Value;
                    continue;
                }

                Match member = memberPattern.Match(line);
                if (!member.Success) continue;

                string group = string.Join(EnumGeneratorMember.GROUP_SEPARATOR.ToString(), openGroups);
                members.Add(new EnumGeneratorMember(member.Groups["name"].Value, long.Parse(member.Groups["value"].Value), pendingSummary, group));
                pendingSummary = string.Empty;
            }

            return members;
        }
        #endregion

        #region Public - Validate
        /// <summary> 이번에 고른 카탈로그들 안에서 같은 이름이 2개 이상이면 에러. 모든 경로를 남긴다. </summary>
        public static void ValidateIncomingNames(IReadOnlyList<EnumGeneratorMember> incoming, List<string> errors) {
            foreach (IGrouping<string, EnumGeneratorMember> group in incoming.GroupBy(member => member.RawName, StringComparer.Ordinal)) {
                if (group.Count() < 2) continue;

                string places = string.Join(", ", group.Select(member => $"{ToRegion(member)}:{member.Source}"));
                errors.Add($"{LOG_TAG} Same name in more than one listed catalog. name={group.Key}, places={places}. Rename the files or remove one catalog from the list.");
            }
        }
        #endregion

        #region Public - Conflict
        /// <summary>
        /// 기존 열거형에 같은 이름 (대소문자 구분) 이 있는 incoming 을 찾는다. 옛 멤버 (region 없음) 는 제외한다.
        /// IsDifferentFile = GUID 가 다름 (다른 파일 또는 GUID 재발급). 아니면 GUID 같고 다른 카탈로그 region (이동).
        /// </summary>
        public static List<(EnumGeneratorMember Existing, EnumGeneratorMember Incoming, bool IsDifferentFile)> FindConflicts(
            IReadOnlyList<EnumGeneratorMember> existing, ISet<string> replacedRegions, IReadOnlyList<EnumGeneratorMember> incoming) {
            var existingByName = new Dictionary<string, EnumGeneratorMember>(StringComparer.Ordinal);
            foreach (EnumGeneratorMember member in existing) {
                if (ToRegion(member).Length > 0) existingByName[member.RawName] = member;
            }

            var conflicts = new List<(EnumGeneratorMember Existing, EnumGeneratorMember Incoming, bool IsDifferentFile)>();
            foreach (EnumGeneratorMember member in incoming) {
                if (!existingByName.TryGetValue(member.RawName, out EnumGeneratorMember old)) continue;

                if (ToGuid(old) != ToGuid(member)) {
                    conflicts.Add((old, member, true));
                    continue;
                }

                string oldRegion = ToRegion(old);
                if (oldRegion != ToRegion(member) && !replacedRegions.Contains(oldRegion)) conflicts.Add((old, member, false));
            }
            return conflicts;
        }
        #endregion

        #region Public - Merge
        /// <summary>
        /// 고른 region 의 기존 멤버를 버리고 incoming 을 넣는다. approvedNames 는 새 멤버로, declinedNames 는 기존 멤버로 남긴다.
        /// 그 밖에 이름이 겹치는 incoming 은 skipped 에, 다른 이름이 같은 값이면 errors 에 남긴다.
        /// </summary>
        public static void Merge(
            IReadOnlyList<EnumGeneratorMember> existing,
            ISet<string> replacedRegions,
            IReadOnlyList<EnumGeneratorMember> incoming,
            ISet<string> approvedNames,
            ISet<string> declinedNames,
            List<EnumGeneratorMember> result,
            List<string> skipped,
            List<string> errors) {
            var nameOwners = new Dictionary<string, EnumGeneratorMember>(StringComparer.Ordinal);
            var valueOwners = new Dictionary<long, EnumGeneratorMember>();

            foreach (EnumGeneratorMember member in existing) {
                bool isDeclined = declinedNames.Contains(member.RawName);
                if (replacedRegions.Contains(ToRegion(member)) && !isDeclined) continue;
                if (approvedNames.Contains(member.RawName)) continue;

                result.Add(member);
                nameOwners[member.RawName] = member;
                valueOwners[member.Value] = member;
            }

            foreach (EnumGeneratorMember member in incoming) {
                if (nameOwners.TryGetValue(member.RawName, out EnumGeneratorMember nameOwner)) {
                    skipped.Add(_ToSkipMessage(member, nameOwner, declinedNames.Contains(member.RawName)));
                    continue;
                }

                if (valueOwners.TryGetValue(member.Value, out EnumGeneratorMember valueOwner)) {
                    errors.Add($"{LOG_TAG} Two names have the same value. value={member.Value}, first={valueOwner.RawName}, second={member.RawName}. Rename one of the files.");
                    continue;
                }

                result.Add(member);
                nameOwners.Add(member.RawName, member);
                valueOwners.Add(member.Value, member);
            }
        }
        #endregion

        #region Private
        private static string _ToSkipMessage(EnumGeneratorMember incoming, EnumGeneratorMember kept, bool isDeclined) {
            if (isDeclined) return $"{LOG_TAG} Kept the existing member (declined). name={incoming.RawName}, kept={kept.Source}, skipped={incoming.Source}.";
            if (ToRegion(kept).Length == 0) return $"{LOG_TAG} Legacy member kept. name={incoming.RawName}, legacy value={kept.Value}, skipped={incoming.Source}. It changes during the one-time migration.";
            return $"{LOG_TAG} Duplicate name skipped. name={incoming.RawName}, kept={kept.Source}, skipped={incoming.Source}.";
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.03 GUID 판별 · 대소문자 구분
 *
 * # 변경
 * - summary 를 "경로 | guid=클립GUID" 로 쓰고 읽는다 (FormatSource, ToGuid).
 * - FindMoveCandidates 를 FindConflicts 로 바꿨다. GUID 가 다르면 다른 파일, GUID 같고 region 이 다르면 이동.
 * - Merge 가 approvedNames (새 멤버로) 와 declinedNames (기존 멤버 유지) 를 받는다. 거절하면 고른 region 안이라도 기존 멤버가 남는다.
 * - ValidateIncomingNames 추가: 고른 카탈로그들 안 같은 이름 2개 이상은 에러.
 * - 이름 비교를 대소문자 구분 (Ordinal) 으로 바꿨다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-03): 대소문자가 다르면 다른 키. 같은 이름 다른 파일은 GUID 로 판별해 갱신할지 묻는다. 숫자는 이름의 해시로 유지한다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 region 이름 기준 병합, 옛 멤버 보호
 *
 * # 변경
 * - 카탈로그 소속을 최상위 #region 이름으로 판단한다. region 이 없는 옛 멤버는 옮기지 않는다. 값 겹침은 에러.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 AudioClipsMerge.cs 베이스 코드 생성
 *
 * # 목적
 * - Generate 를 덧붙이기로 만든다 (사용자 설계 2026-12-03). A, B, C 로 만든 뒤 B, C, D 로 다시 만들어도 A 는 남는다.
 *
 * =============================================================================
 */
#endif
