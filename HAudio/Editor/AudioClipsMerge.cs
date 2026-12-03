#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * AudioClips 열거형 Generate 의 병합부입니다. 순수 C# 입니다.
 *
 * 특징 / 지원기능 ::
 * + Parse: 이미 생성된 열거형 파일에서 멤버 (이름, 값, summary, #region 묶음) 를 되살립니다.
 * + Merge: 이번에 고른 카탈로그의 멤버만 새로 넣고, 고르지 않은 카탈로그의 멤버는 그대로 둡니다.
 * + 이동 후보: 다른 카탈로그 region 에 같은 이름이 있으면 찾아 줍니다. 승인된 이름은 기존 멤버를 빼고 새로 넣습니다.
 * + 그 밖에 이름 (대소문자 무시) 이나 값이 이미 있으면 넣지 않고 skipped 에 이유를 남깁니다.
 *
 * 주의사항 ::
 * + 카탈로그 소속은 값의 앞 6자리 (UID / 1000) 로 판단합니다. 옛 6자리 값은 어느 카탈로그에도 속하지 않아 항상 남습니다.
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

        /// <summary>
        /// 이동 후보를 찾는다. 남길 기존 멤버 (고르지 않은 카탈로그 소속) 와 이름 (대소문자 무시) 이 같은 incoming 이다.
        /// 클립을 다른 카탈로그로 옮겼을 때 생긴다. 옮길지는 사람이 정한다.
        /// </summary>
        public static List<(EnumGeneratorMember Existing, EnumGeneratorMember Incoming)> FindMoveCandidates(
            IReadOnlyList<EnumGeneratorMember> existing, ISet<int> replacedCatalogUids, IReadOnlyList<EnumGeneratorMember> incoming) {
            var keptByName = new Dictionary<string, EnumGeneratorMember>(StringComparer.OrdinalIgnoreCase);
            foreach (EnumGeneratorMember member in existing) {
                if (!replacedCatalogUids.Contains(_ToCatalogUid(member.Value))) keptByName[member.RawName] = member;
            }

            var candidates = new List<(EnumGeneratorMember Existing, EnumGeneratorMember Incoming)>();
            foreach (EnumGeneratorMember member in incoming) {
                if (keptByName.TryGetValue(member.RawName, out EnumGeneratorMember kept)) candidates.Add((kept, member));
            }
            return candidates;
        }

        /// <summary>
        /// replacedCatalogUids 에 속한 기존 멤버와 movedNames 의 기존 멤버를 버리고 incoming 을 넣는다. 나머지 기존 멤버는 남긴다.
        /// 이름 (대소문자 무시) 이나 값이 겹치는 incoming 은 넣지 않고 skipped 에 남긴다.
        /// </summary>
        public static void Merge(
            IReadOnlyList<EnumGeneratorMember> existing,
            ISet<int> replacedCatalogUids,
            IReadOnlyList<EnumGeneratorMember> incoming,
            ISet<string> movedNames,
            List<EnumGeneratorMember> result,
            List<string> skipped) {
            var nameOwners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var valueOwners = new Dictionary<long, string>();
            var moved = new HashSet<string>(movedNames, StringComparer.OrdinalIgnoreCase);

            foreach (EnumGeneratorMember member in existing) {
                if (replacedCatalogUids.Contains(_ToCatalogUid(member.Value))) continue;
                if (moved.Contains(member.RawName)) continue;

                result.Add(member);
                nameOwners[member.RawName] = member.Source;
                valueOwners[member.Value] = member.Source;
            }

            foreach (EnumGeneratorMember member in incoming) {
                if (nameOwners.TryGetValue(member.RawName, out string nameOwner)) {
                    skipped.Add($"{LOG_TAG} Duplicate name skipped. name={member.RawName}, kept={nameOwner}, skipped={member.Source}. Rename one of the files to include both.");
                    continue;
                }

                if (valueOwners.TryGetValue(member.Value, out string valueOwner)) {
                    skipped.Add($"{LOG_TAG} Duplicate value skipped. value={member.Value}, kept={valueOwner}, skipped={member.Source}. Search the catalogs again.");
                    continue;
                }

                result.Add(member);
                nameOwners.Add(member.RawName, member.Source);
                valueOwners.Add(member.Value, member.Source);
            }
        }
        #endregion

        #region Private
        private static int _ToCatalogUid(long value) => (int)(value / AudioCatalogSearch.CLIP_UNIT);
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.03 카탈로그 사이 이동 후보
 *
 * # 변경
 * - FindMoveCandidates 추가. Merge 가 movedNames 를 받아 승인된 이름의 기존 멤버를 빼고 새 멤버를 넣는다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-03): 클립을 다른 카탈로그로 옮긴 것이 의도라면 열거형도 새 region · 새 번호로 옮긴다. 바꿀지는 Generate 가 묻는다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 AudioClipsMerge.cs 베이스 코드 생성
 *
 * # 목적
 * - Generate 를 덧붙이기로 만든다 (사용자 설계 2026-12-03). A, B, C 로 만든 뒤 B, C, D 로 다시 만들어도 A 는 남는다.
 *
 * # 설계 결정
 * - 기존 region 은 생성 파일을 읽어서 안다. 생성기가 쓰는 형식이라 읽기가 확실하고, 컴파일 전에도 동작한다.
 * - 고른 카탈로그는 region 을 통째로 바꾼다. 그 카탈로그에서 지운 클립은 열거형에서도 빠진다.
 * - 이름 중복은 대소문자를 무시한다 (이전 결정: 대소문자만 다른 이름은 막는다). 먼저 있던 쪽을 남긴다.
 *
 * =============================================================================
 */
#endif
