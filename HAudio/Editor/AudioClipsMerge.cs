#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * AudioClips 열거형 Generate 의 병합부입니다. 순수 C# 입니다.
 *
 * 특징 / 지원기능 ::
 * + Parse: 이미 생성된 열거형 파일에서 멤버 (이름, 값, summary, #region) 를 되살립니다. summary 에 클립 GUID 가 있습니다.
 * + 공유: 여러 카탈로그가 같은 클립 (같은 GUID) 을 가지면 멤버 하나만 두고 경고합니다. 처음 들어간 region 을 유지합니다.
 * + 충돌 찾기: 기존 열거형에 같은 이름이 있을 때 GUID 가 다르면 "다른 파일", GUID 가 같고 옛 카탈로그에서 빠졌으면 "이동" 입니다.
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
using System.Security;
using System.Text.RegularExpressions;
using HUtil.Editor.EnumGenerator;

namespace HAudio.Editor {
    public static class AudioClipsMerge {
        #region Const
        const string LOG_TAG = "[AudioClips]";
        const string REGION_START = "#region ";
        const string REGION_END = "#endregion";
        const string GUID_SEPARATOR = " | guid=";

        static readonly Regex MEMBER_PATTERN = new Regex(@"^\s*(?<name>[^\s=/]+)\s*=\s*(?<value>-?\d+)\s*,\s*$", RegexOptions.Compiled);
        static readonly Regex SUMMARY_PATTERN = new Regex(@"^\s*///\s*<summary>\s*(?<text>.*?)\s*</summary>\s*$", RegexOptions.Compiled);
        #endregion

        #region Public - Source Format
        /// <summary> 생성 파일 summary 문구. "경로 | guid=클립GUID". XML 주석이라 경로의 &amp; &lt; &gt; 를 이스케이프한다. </summary>
        public static string FormatSource(string assetPath, string clipGuid) => SecurityElement.Escape(assetPath) + GUID_SEPARATOR + clipGuid;

        /// <summary> summary 의 클립 GUID. 없으면 빈 문자열 (옛 형식). </summary>
        public static string ToGuid(EnumGeneratorMember member) {
            int separator = member.Source.LastIndexOf(GUID_SEPARATOR, StringComparison.Ordinal);
            return separator < 0 ? string.Empty : member.Source.Substring(separator + GUID_SEPARATOR.Length);
        }

        /// <summary> summary 의 경로 부분 (이스케이프를 푼 값). GUID 가 없으면 summary 전체. </summary>
        public static string ToPath(EnumGeneratorMember member) {
            int separator = member.Source.LastIndexOf(GUID_SEPARATOR, StringComparison.Ordinal);
            string escaped = separator < 0 ? member.Source : member.Source.Substring(0, separator);
            return escaped.Replace("&lt;", "<").Replace("&gt;", ">").Replace("&quot;", "\"").Replace("&apos;", "'").Replace("&amp;", "&");
        }

        /// <summary> 생성 파일 순서. 카탈로그 region 이름 (옛 멤버 먼저) 다음 값. 한 region 이 한 번만 열린다. </summary>
        public static int CompareForOutput(EnumGeneratorMember left, EnumGeneratorMember right) {
            int byRegion = string.CompareOrdinal(ToRegion(left), ToRegion(right));
            return byRegion != 0 ? byRegion : left.Value.CompareTo(right.Value);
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

                Match summary = SUMMARY_PATTERN.Match(line);
                if (summary.Success) {
                    pendingSummary = summary.Groups["text"].Value;
                    continue;
                }

                Match member = MEMBER_PATTERN.Match(line);
                if (!member.Success) continue;

                string group = string.Join(EnumGeneratorMember.GROUP_SEPARATOR.ToString(), openGroups);
                members.Add(new EnumGeneratorMember(member.Groups["name"].Value, long.Parse(member.Groups["value"].Value), pendingSummary, group));
                pendingSummary = string.Empty;
            }

            return members;
        }
        #endregion

        #region Public - Shared
        /// <summary>
        /// 고른 카탈로그들의 원본에서 같은 이름을 하나로 줄인다. 같은 GUID 면 공유라 경고 후 하나만 남기고, 다른 GUID 면 에러다.
        /// 남길 region: 기존 열거형의 region 이 후보 안에 있으면 그것, 없으면 목록 순서상 첫 카탈로그.
        /// </summary>
        public static void DedupeShared(
            IReadOnlyList<EnumGeneratorMember> incoming,
            IReadOnlyDictionary<string, string> existingRegionByName,
            List<EnumGeneratorMember> deduped,
            List<string> warnings,
            List<string> errors) {
            foreach (IGrouping<string, EnumGeneratorMember> group in incoming.GroupBy(member => member.RawName, StringComparer.Ordinal)) {
                List<EnumGeneratorMember> members = group.ToList();
                if (members.Count == 1) {
                    deduped.Add(members[0]);
                    continue;
                }

                string places = string.Join(", ", members.Select(member => $"{ToRegion(member)}:{ToPath(member)}"));
                if (members.Select(ToGuid).Distinct(StringComparer.Ordinal).Count() > 1) {
                    errors.Add($"{LOG_TAG} Same name, different files in the listed catalogs. name={group.Key}, places={places}. Rename one of the files.");
                    continue;
                }

                existingRegionByName.TryGetValue(group.Key, out string existingRegion);
                int keptIndex = members.FindIndex(member => ToRegion(member) == existingRegion);
                EnumGeneratorMember kept = members[keptIndex < 0 ? 0 : keptIndex];
                deduped.Add(kept);
                warnings.Add($"{LOG_TAG} Shared clip. name={group.Key}, region={ToRegion(kept)}, catalogs={string.Join(", ", members.Select(ToRegion))}.");
            }
        }
        #endregion

        #region Public - Conflict
        /// <summary>
        /// 기존 열거형에 같은 이름 (대소문자 구분) 이 있는 incoming 을 찾는다. 옛 멤버 (region 없음) 는 제외한다.
        /// IsDifferentFile = GUID 가 다름 (다른 파일 또는 GUID 재발급). 아니면 GUID 같고 옛 카탈로그에서 빠짐 (이동).
        /// 옛 카탈로그가 아직 같은 GUID 를 가지고 있으면 공유라 충돌이 아니다. clipGuidsByCatalog = 프로젝트의 카탈로그 이름 -> 클립 GUID.
        /// </summary>
        public static List<(EnumGeneratorMember Existing, EnumGeneratorMember Incoming, bool IsDifferentFile)> FindConflicts(
            IReadOnlyList<EnumGeneratorMember> existing,
            IReadOnlyList<EnumGeneratorMember> incoming,
            IReadOnlyDictionary<string, ISet<string>> clipGuidsByCatalog) {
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
                if (oldRegion == ToRegion(member)) continue;

                bool isShared = clipGuidsByCatalog.TryGetValue(oldRegion, out ISet<string> guids) && guids.Contains(ToGuid(member));
                if (!isShared) conflicts.Add((old, member, false));
            }
            return conflicts;
        }
        #endregion

        #region Public - Merge
        /// <summary>
        /// 고른 region 의 기존 멤버를 버리고 incoming 을 넣는다. approvalByName: true = 새 멤버로, false = 기존 멤버 유지 (고른 region 이어도).
        /// 그 밖에 이름이 겹치는 incoming 은 skipped 에, 다른 이름이 같은 값이면 errors 에 남긴다.
        /// </summary>
        public static void Merge(
            IReadOnlyList<EnumGeneratorMember> existing,
            ISet<string> replacedRegions,
            IReadOnlyList<EnumGeneratorMember> incoming,
            IReadOnlyDictionary<string, bool> approvalByName,
            List<EnumGeneratorMember> result,
            List<string> skipped,
            List<string> errors) {
            var nameOwners = new Dictionary<string, EnumGeneratorMember>(StringComparer.Ordinal);
            var valueOwners = new Dictionary<long, EnumGeneratorMember>();

            foreach (EnumGeneratorMember member in existing) {
                bool hasDecision = approvalByName.TryGetValue(member.RawName, out bool isApproved);
                if (hasDecision && isApproved) continue;
                if (!hasDecision && replacedRegions.Contains(ToRegion(member))) continue;

                result.Add(member);
                nameOwners[member.RawName] = member;
                valueOwners[member.Value] = member;
            }

            foreach (EnumGeneratorMember member in incoming) {
                if (nameOwners.TryGetValue(member.RawName, out EnumGeneratorMember nameOwner)) {
                    bool isDeclined = approvalByName.TryGetValue(member.RawName, out bool isApproved) && !isApproved;
                    skipped.Add(isDeclined ? _ToDeclinedMessage(member, nameOwner) : _ToDuplicateMessage(member, nameOwner));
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
        private static string _ToDeclinedMessage(EnumGeneratorMember incoming, EnumGeneratorMember kept) =>
            $"{LOG_TAG} Kept the existing member (declined). name={incoming.RawName}, kept={kept.Source}, skipped={incoming.Source}.";

        // 남은 기존 멤버의 종류 (공유 / 옛 멤버 / 그 밖) 에 따라 문구를 고른다.
        private static string _ToDuplicateMessage(EnumGeneratorMember incoming, EnumGeneratorMember kept) {
            if (ToRegion(kept).Length == 0) return $"{LOG_TAG} Legacy member kept. name={incoming.RawName}, legacy value={kept.Value}, skipped={incoming.Source}. It changes during the one-time migration.";
            if (ToGuid(kept) == ToGuid(incoming)) return $"{LOG_TAG} Shared clip kept in its first region. name={incoming.RawName}, region={ToRegion(kept)}, also in={ToRegion(incoming)}.";
            return $"{LOG_TAG} Duplicate name skipped. name={incoming.RawName}, kept={kept.Source}, skipped={incoming.Source}.";
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.04 검증 반영
 *
 * # 변경
 * - CompareForOutput 추가: region 이름 다음 값 순. 값 (해시) 순만으로는 카탈로그가 섞여 #region 이 조각났다.
 * - FindConflicts 에서 replacedRegions 인자를 뺐다. 목록 안 두 카탈로그 사이 이동도 묻는다 (옛 카탈로그가 아직 가지면 공유).
 * - Merge 의 승인 · 거절 목록 둘을 approvalByName 사전 하나로 합쳤다 (매개변수 상한 7). 건너뜀 문구 함수를 flag 없이 둘로 나눴다.
 * - FormatSource 가 경로의 & < > 를 이스케이프한다 (XML 주석 경고 CS1570). ToPath 는 풀어서 돌려준다.
 *
 * # 이유
 * - 리뷰어 3명 검증 (2026-12-04) 과 컨벤션 검사 결과. 사용자 승인.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 여러 카탈로그의 같은 클립 (공유)
 *
 * # 변경
 * - ValidateIncomingNames 를 DedupeShared 로 바꿨다. 같은 이름 · 같은 GUID 는 공유 경고 후 하나만 남기고 (기존 region 우선, 없으면 목록 순서), 다른 GUID 는 에러.
 * - FindConflicts 가 프로젝트 카탈로그의 GUID 를 받아, 옛 카탈로그가 아직 그 클립을 가지면 이동이 아니라 공유로 본다.
 * - 공유로 건너뛴 원본은 "Shared clip kept in its first region" 으로 남긴다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-03): 여러 카탈로그가 같은 클립을 쓰는 것은 정상이다 (몬스터 공통 공격음). 오류가 아니라 경고. 처음 들어간 region 을 유지한다.
 *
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
