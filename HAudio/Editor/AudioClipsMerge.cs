#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * AudioClips 열거형 Generate 의 병합부입니다. 순수 C# 입니다.
 *
 * 특징 / 지원기능 ::
 * + Parse: 이미 생성된 열거형 파일에서 멤버 (이름, 값, summary, #region 묶음) 를 되살립니다.
 * + Merge: 이번에 고른 카탈로그의 region 만 새로 쓰고, 고르지 않은 카탈로그의 region 은 그대로 둡니다.
 * + 이동 후보: 다른 카탈로그 region 에 같은 이름이 있으면 찾아 줍니다. 승인된 이름은 기존 멤버를 빼고 새 region 에 넣습니다.
 *
 * 주의사항 ::
 * + 카탈로그 소속은 최상위 #region 이름 (카탈로그 이름) 으로 판단합니다.
 * + region 이 없는 멤버는 옛 생성기의 멤버 (옛 6자리 값) 입니다. 이관 전까지 옮기지 않고 그대로 둡니다.
 * + 다른 이름이 같은 값을 가지면 해시 겹침이라 에러입니다.
 *
 * 사용 ::
 * + AudioClipEnumPanel 이 생성 직전에 부릅니다.
 * =========================================================
 */
#endif

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using HUtil.Editor.EnumGenerator;

namespace HAudio.Editor {
    public static class AudioClipsMerge {
        #region Const
        const string LOG_TAG = "[AudioClips]";
        const string REGION_START = "#region ";
        const string REGION_END = "#endregion";

        static readonly Regex memberPattern = new Regex(@"^\s*(?<name>[^\s=/]+)\s*=\s*(?<value>-?\d+)\s*,\s*$", RegexOptions.Compiled);
        static readonly Regex summaryPattern = new Regex(@"^\s*///\s*<summary>\s*(?<text>.*?)\s*</summary>\s*$", RegexOptions.Compiled);
        #endregion

        #region Public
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

        /// <summary> 멤버가 속한 카탈로그 region 이름. region 이 없으면 빈 문자열 (옛 멤버). </summary>
        public static string ToRegion(EnumGeneratorMember member) {
            int separator = member.Group.IndexOf(EnumGeneratorMember.GROUP_SEPARATOR);
            return separator < 0 ? member.Group : member.Group.Substring(0, separator);
        }

        /// <summary>
        /// 이동 후보를 찾는다. 남길 기존 멤버 (고르지 않은 카탈로그 region) 와 이름 (대소문자 무시) 이 같은 incoming 이다.
        /// region 이 없는 옛 멤버는 후보가 아니다. 옮길지는 사람이 정한다.
        /// </summary>
        public static List<(EnumGeneratorMember Existing, EnumGeneratorMember Incoming)> FindMoveCandidates(
            IReadOnlyList<EnumGeneratorMember> existing, ISet<string> replacedRegions, IReadOnlyList<EnumGeneratorMember> incoming) {
            var keptByName = new Dictionary<string, EnumGeneratorMember>(StringComparer.OrdinalIgnoreCase);
            foreach (EnumGeneratorMember member in existing) {
                string region = ToRegion(member);
                if (region.Length > 0 && !replacedRegions.Contains(region)) keptByName[member.RawName] = member;
            }

            var candidates = new List<(EnumGeneratorMember Existing, EnumGeneratorMember Incoming)>();
            foreach (EnumGeneratorMember member in incoming) {
                if (keptByName.TryGetValue(member.RawName, out EnumGeneratorMember kept)) candidates.Add((kept, member));
            }
            return candidates;
        }

        /// <summary>
        /// replacedRegions 의 기존 멤버와 movedNames 의 기존 멤버를 버리고 incoming 을 넣는다. 나머지 기존 멤버는 남긴다.
        /// 이름 (대소문자 무시) 이 겹치는 incoming 은 넣지 않고 skipped 에 남긴다. 다른 이름이 같은 값이면 errors 에 남긴다.
        /// </summary>
        public static void Merge(
            IReadOnlyList<EnumGeneratorMember> existing,
            ISet<string> replacedRegions,
            IReadOnlyList<EnumGeneratorMember> incoming,
            ISet<string> movedNames,
            List<EnumGeneratorMember> result,
            List<string> skipped,
            List<string> errors) {
            var nameOwners = new Dictionary<string, EnumGeneratorMember>(StringComparer.OrdinalIgnoreCase);
            var valueOwners = new Dictionary<long, EnumGeneratorMember>();
            var moved = new HashSet<string>(movedNames, StringComparer.OrdinalIgnoreCase);

            foreach (EnumGeneratorMember member in existing) {
                if (replacedRegions.Contains(ToRegion(member))) continue;
                if (moved.Contains(member.RawName)) continue;

                result.Add(member);
                nameOwners[member.RawName] = member;
                valueOwners[member.Value] = member;
            }

            foreach (EnumGeneratorMember member in incoming) {
                if (nameOwners.TryGetValue(member.RawName, out EnumGeneratorMember nameOwner)) {
                    skipped.Add(ToRegion(nameOwner).Length == 0
                        ? $"{LOG_TAG} Legacy member kept. name={member.RawName}, legacy value={nameOwner.Value}, skipped={member.Source}. It moves during the one-time migration."
                        : $"{LOG_TAG} Duplicate name skipped. name={member.RawName}, kept={nameOwner.Source}, skipped={member.Source}.");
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
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.03 region 이름 기준 병합, 옛 멤버 보호
 *
 * # 변경
 * - 카탈로그 소속을 값의 앞 6자리 대신 최상위 #region 이름 (카탈로그 이름) 으로 판단한다. ToRegion 추가.
 * - region 이 없는 옛 멤버는 이동 후보에서 빼고, 같은 이름이 오면 "Legacy member kept" 로 건너뛴다.
 * - 다른 이름이 같은 값이면 해시 겹침이라 errors 에 남긴다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-03): 이름이 UID, 값은 이름의 해시. 카탈로그 번호가 없어졌다.
 * - 옛 멤버를 옮기면 씬에 저장된 옛 값과 어긋난다 (검토 이슈 C2). 이관에서 한 번에 옮긴다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 카탈로그 사이 이동 후보
 *
 * # 변경
 * - FindMoveCandidates 추가. Merge 가 movedNames 를 받아 승인된 이름의 기존 멤버를 빼고 새 멤버를 넣는다.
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
