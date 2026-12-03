#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * AudioClipsMerge 의 EditMode 테스트입니다.
 *
 * 특징 / 지원기능 ::
 * + 생성 소스를 다시 읽기 (이름 · 값 · summary · region), 덧붙이기 (고르지 않은 카탈로그 region 유지), 고른 region 교체.
 * + 충돌 (다른 GUID = 다른 파일, 같은 GUID 다른 region = 이동), 승인 · 거절, 목록 안 같은 이름 에러, 대소문자 구분, 옛 멤버 보호, 값 겹침 에러.
 *
 * 주의사항 ::
 * + 소스는 EnumGeneratorCore.BuildEnumSource 로 만들어 실제 생성 형식과 같게 둡니다.
 * =========================================================
 */
#endif

using System.Collections.Generic;
using System.Linq;
using HUtil.Editor.EnumGenerator;
using NUnit.Framework;

namespace HAudio.Editor.Tests {
    public sealed class AudioClipsMergeTests {
        const string CATALOG_A = "AACSO";
        const string CATALOG_B = "BACSO";
        const string CATALOG_C = "CACSO";

        static readonly Dictionary<string, bool> EMPTY_APPROVALS = new Dictionary<string, bool>();
        static readonly Dictionary<string, string> EMPTY_REGIONS = new Dictionary<string, string>();
        static readonly Dictionary<string, ISet<string>> EMPTY_GUIDS = new Dictionary<string, ISet<string>>();

        List<EnumGeneratorMember> result;
        List<string> skipped;
        List<string> errors;

        [SetUp]
        public void SetUp() {
            result = new List<EnumGeneratorMember>();
            skipped = new List<string>();
            errors = new List<string>();
        }

        [Test]
        public void Parse_RestoresNameValueSummaryAndRegion() {
            EnumGeneratorMember member = AudioClipsMerge.Parse(_Build(_Member("Click", CATALOG_A, "Assets/A/Click.wav"))).Single();

            Assert.AreEqual("Click", member.RawName);
            Assert.AreEqual(AudioCatalogSearch.ToUid("Click"), member.Value);
            Assert.AreEqual("Assets/A/Click.wav", AudioClipsMerge.ToPath(member));
            Assert.AreEqual("g-Click", AudioClipsMerge.ToGuid(member));
            Assert.AreEqual(CATALOG_A, AudioClipsMerge.ToRegion(member));
        }

        [Test]
        public void Merge_KeepsCatalogsNotInTheList() {
            List<EnumGeneratorMember> existing = AudioClipsMerge.Parse(_Build(_Member("A1", CATALOG_A), _Member("B1", CATALOG_B)));

            _Merge(existing, new[] { CATALOG_B, CATALOG_C }, new[] { _Member("B1", CATALOG_B), _Member("C1", CATALOG_C) });

            CollectionAssert.AreEquivalent(new[] { "A1", "B1", "C1" }, result.Select(member => member.RawName).ToArray());
            Assert.IsEmpty(skipped);
        }

        [Test]
        public void Merge_ReplacesListedRegion_RemovedClipDisappears() {
            List<EnumGeneratorMember> existing = AudioClipsMerge.Parse(_Build(_Member("B1", CATALOG_B), _Member("B2", CATALOG_B)));

            _Merge(existing, new[] { CATALOG_B }, new[] { _Member("B1", CATALOG_B) });

            CollectionAssert.AreEqual(new[] { "B1" }, result.Select(member => member.RawName).ToArray());
        }

        [Test]
        public void Merge_SkipsDuplicateNameInAnotherRegion() {
            List<EnumGeneratorMember> existing = AudioClipsMerge.Parse(_Build(_Member("Click", CATALOG_A)));

            _Merge(existing, new[] { CATALOG_B }, new[] { _Member("Click", CATALOG_B, guid: "g-other") });

            Assert.AreEqual(CATALOG_A, AudioClipsMerge.ToRegion(result.Single()));
            StringAssert.Contains("Duplicate name", skipped.Single());
        }

        [Test]
        public void Merge_KeepsLegacyMemberWithoutRegion() {
            var legacy = new EnumGeneratorMember("BGM_Lobby", 604000, "604000_BGM_Lobby");
            List<EnumGeneratorMember> existing = AudioClipsMerge.Parse(_Build(legacy));

            _Merge(existing, new[] { CATALOG_A }, new[] { _Member("BGM_Lobby", CATALOG_A) });

            Assert.AreEqual(604000, result.Single().Value);
            StringAssert.Contains("Legacy member kept", skipped.Single());
        }

        [Test]
        public void Merge_SameValueDifferentName_Errors() {
            List<EnumGeneratorMember> existing = AudioClipsMerge.Parse(_Build(new EnumGeneratorMember("First", 77, "first", CATALOG_A)));

            _Merge(existing, new[] { CATALOG_B }, new[] { new EnumGeneratorMember("Second", 77, "second", CATALOG_B) });

            StringAssert.Contains("same value", errors.Single());
        }

        [Test]
        public void Dedupe_SameNameDifferentFiles_Errors() {
            var deduped = new List<EnumGeneratorMember>();

            AudioClipsMerge.DedupeShared(new[] { _Member("Click", CATALOG_A), _Member("Click", CATALOG_B, guid: "g-other") }, EMPTY_REGIONS, deduped, skipped, errors);

            StringAssert.Contains("different files", errors.Single());
        }

        [Test]
        public void Dedupe_SharedClip_KeepsFirstListedRegionAndWarns() {
            var deduped = new List<EnumGeneratorMember>();

            AudioClipsMerge.DedupeShared(new[] { _Member("Attack", CATALOG_A), _Member("Attack", CATALOG_B), _Member("Attack", CATALOG_C) }, EMPTY_REGIONS, deduped, skipped, errors);

            Assert.AreEqual(CATALOG_A, AudioClipsMerge.ToRegion(deduped.Single()));
            StringAssert.Contains("Shared clip", skipped.Single());
            Assert.IsEmpty(errors);
        }

        [Test]
        public void Dedupe_SharedClip_KeepsExistingRegion() {
            var deduped = new List<EnumGeneratorMember>();
            var existingRegion = new Dictionary<string, string> { { "Attack", CATALOG_B } };

            AudioClipsMerge.DedupeShared(new[] { _Member("Attack", CATALOG_A), _Member("Attack", CATALOG_B) }, existingRegion, deduped, skipped, errors);

            Assert.AreEqual(CATALOG_B, AudioClipsMerge.ToRegion(deduped.Single()));
        }

        [Test]
        public void Dedupe_CaseOnlyDifference_IsTwoMembers() {
            var deduped = new List<EnumGeneratorMember>();

            AudioClipsMerge.DedupeShared(new[] { _Member("Click", CATALOG_A), _Member("click", CATALOG_B) }, EMPTY_REGIONS, deduped, skipped, errors);

            Assert.AreEqual(2, deduped.Count);
            Assert.IsEmpty(errors);
        }

        [Test]
        public void FindConflicts_OldCatalogStillHasClip_IsSharedNotMove() {
            List<EnumGeneratorMember> existing = AudioClipsMerge.Parse(_Build(_Member("Attack", CATALOG_A)));
            var guidsByCatalog = new Dictionary<string, ISet<string>> { { CATALOG_A, new HashSet<string> { "g-Attack" } } };

            var conflicts = AudioClipsMerge.FindConflicts(existing, new[] { _Member("Attack", CATALOG_B) }, guidsByCatalog);

            Assert.IsEmpty(conflicts);
        }

        [Test]
        public void Merge_SharedClip_StaysInFirstRegion() {
            List<EnumGeneratorMember> existing = AudioClipsMerge.Parse(_Build(_Member("Attack", CATALOG_A)));

            _Merge(existing, new[] { CATALOG_B }, new[] { _Member("Attack", CATALOG_B) });

            Assert.AreEqual(CATALOG_A, AudioClipsMerge.ToRegion(result.Single()));
            StringAssert.Contains("Shared clip kept", skipped.Single());
        }

        [Test]
        public void FindConflicts_DifferentGuid_IsDifferentFile() {
            List<EnumGeneratorMember> existing = AudioClipsMerge.Parse(_Build(_Member("Click", CATALOG_A, guid: "g-old")));

            var conflicts = AudioClipsMerge.FindConflicts(existing, new[] { _Member("Click", CATALOG_A, guid: "g-new") }, EMPTY_GUIDS);

            Assert.IsTrue(conflicts.Single().IsDifferentFile);
        }

        [Test]
        public void FindConflicts_SameGuidOtherRegion_IsMove_IgnoresLegacy() {
            var legacy = new EnumGeneratorMember("Back", 600103, "600103_UI_Back");
            List<EnumGeneratorMember> existing = AudioClipsMerge.Parse(_Build(legacy, _Member("Click", CATALOG_A)));

            var conflicts = AudioClipsMerge.FindConflicts(existing, new[] { _Member("Click", CATALOG_B), _Member("Back", CATALOG_B) }, EMPTY_GUIDS);

            Assert.AreEqual("Click", conflicts.Single().Existing.RawName);
            Assert.IsFalse(conflicts.Single().IsDifferentFile);
        }

        [Test]
        public void FindConflicts_SameGuidSameRegion_IsNone() {
            List<EnumGeneratorMember> existing = AudioClipsMerge.Parse(_Build(_Member("Click", CATALOG_A)));

            Assert.IsEmpty(AudioClipsMerge.FindConflicts(existing, new[] { _Member("Click", CATALOG_A) }, EMPTY_GUIDS));
        }

        [Test]
        public void Merge_Approved_TakesNewMemberWithSameValue() {
            List<EnumGeneratorMember> existing = AudioClipsMerge.Parse(_Build(_Member("Click", CATALOG_A, guid: "g-old"), _Member("Back", CATALOG_A)));

            AudioClipsMerge.Merge(existing, new HashSet<string> { CATALOG_B }, new[] { _Member("Click", CATALOG_B, guid: "g-new") },
                new Dictionary<string, bool> { { "Click", true } }, result, skipped, errors);

            EnumGeneratorMember updated = result.Single(member => member.RawName == "Click");
            Assert.AreEqual(CATALOG_B, AudioClipsMerge.ToRegion(updated));
            Assert.AreEqual("g-new", AudioClipsMerge.ToGuid(updated));
            Assert.AreEqual(AudioCatalogSearch.ToUid("Click"), updated.Value);
            Assert.IsTrue(result.Any(member => member.RawName == "Back"));
            Assert.IsEmpty(skipped);
            Assert.IsEmpty(errors);
        }

        [Test]
        public void Merge_DeclinedInSameRegion_KeepsExistingMember() {
            List<EnumGeneratorMember> existing = AudioClipsMerge.Parse(_Build(_Member("Click", CATALOG_A, guid: "g-old")));

            AudioClipsMerge.Merge(existing, new HashSet<string> { CATALOG_A }, new[] { _Member("Click", CATALOG_A, guid: "g-new") },
                new Dictionary<string, bool> { { "Click", false } }, result, skipped, errors);

            Assert.AreEqual("g-old", AudioClipsMerge.ToGuid(result.Single()));
            StringAssert.Contains("declined", skipped.Single());
        }

        [Test]
        public void FindConflicts_MoveBetweenListedCatalogs_IsAsked() {
            List<EnumGeneratorMember> existing = AudioClipsMerge.Parse(_Build(_Member("Click", CATALOG_A)));
            var guidsByCatalog = new Dictionary<string, ISet<string>> { { CATALOG_A, new HashSet<string>() } };

            var conflicts = AudioClipsMerge.FindConflicts(existing, new[] { _Member("Click", CATALOG_B) }, guidsByCatalog);

            Assert.IsFalse(conflicts.Single().IsDifferentFile);
        }

        [Test]
        public void CompareForOutput_OpensEachRegionOnce() {
            var members = new List<EnumGeneratorMember> {
                _Member("Zeta", CATALOG_B), _Member("Alpha", CATALOG_A), _Member("Beta", CATALOG_B), _Member("Gamma", CATALOG_A),
                new EnumGeneratorMember("UI_Click", 600101, "600101_UI_Click"),
            };
            members.Sort(AudioClipsMerge.CompareForOutput);

            string source = EnumGeneratorCore.BuildEnumSource(members, "JQK.RD.Audio", "AudioClips", "summary", new[] { "test" });

            Assert.AreEqual(1, _CountLines(source, "#region " + CATALOG_A));
            Assert.AreEqual(1, _CountLines(source, "#region " + CATALOG_B));
            Assert.AreEqual(string.Empty, AudioClipsMerge.ToRegion(members[0]));
        }

        [Test]
        public void Parse_RoundTripsMixedRegionsKoreanAndLegacy() {
            var members = new List<EnumGeneratorMember> {
                new EnumGeneratorMember("UI_Click", 600101, "600101_UI_Click"),
                _Member("버튼선택", CATALOG_A), _Member("Attack", CATALOG_B), _Member("Click", CATALOG_A),
            };
            members.Sort(AudioClipsMerge.CompareForOutput);

            List<EnumGeneratorMember> parsed = AudioClipsMerge.Parse(EnumGeneratorCore.BuildEnumSource(members, "JQK.RD.Audio", "AudioClips", "summary", new[] { "test" }));

            CollectionAssert.AreEqual(members.Select(member => (member.RawName, member.Value, AudioClipsMerge.ToRegion(member))).ToList(),
                parsed.Select(member => (member.RawName, member.Value, AudioClipsMerge.ToRegion(member))).ToList());
        }

        [Test]
        public void FormatSource_EscapesAmpersand_ToPathUnescapes() {
            string source = AudioClipsMerge.FormatSource("Assets/A&B/Click.wav", "g-1");
            var member = new EnumGeneratorMember("Click", 1, source, CATALOG_A);

            StringAssert.Contains("&amp;", source);
            Assert.AreEqual("Assets/A&B/Click.wav", AudioClipsMerge.ToPath(member));
            Assert.AreEqual("g-1", AudioClipsMerge.ToGuid(member));
        }

        #region Private
        private static int _CountLines(string source, string trimmedLine) =>
            source.Split('\n').Count(line => line.Trim() == trimmedLine);

        private void _Merge(IReadOnlyList<EnumGeneratorMember> existing, string[] regions, IReadOnlyList<EnumGeneratorMember> incoming) =>
            AudioClipsMerge.Merge(existing, new HashSet<string>(regions), incoming, EMPTY_APPROVALS, result, skipped, errors);

        private static EnumGeneratorMember _Member(string name, string catalog, string path = null, string guid = null) =>
            new EnumGeneratorMember(
                name,
                AudioCatalogSearch.ToUid(name),
                AudioClipsMerge.FormatSource(path ?? $"Assets/{catalog}/{name}.wav", guid ?? $"g-{name}"),
                catalog);

        private static string _Build(params EnumGeneratorMember[] members) =>
            EnumGeneratorCore.BuildEnumSource(members.OrderBy(member => member.Group).ThenBy(member => member.Value).ToList(), "JQK.RD.Audio", "AudioClips", "summary", new[] { "test" });
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.04 검증 반영 테스트
 *
 * # 변경
 * - FindConflicts · Merge 시그니처 변경 반영, private 정적 필드를 EMPTY_* 로 (컨벤션).
 * - 목록 안 카탈로그 사이 이동, 출력 순서 (region 한 번), 섞인 region · 한글 · 옛 멤버 왕복, & 이스케이프 테스트를 더했다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 공유 클립 테스트
 *
 * # 변경
 * - ValidateIncomingNames 테스트를 DedupeShared (공유 = 경고 + 하나, 다른 파일 = 에러, 기존 region 우선, 대소문자 구분) 로 바꿨다.
 * - 옛 카탈로그가 아직 클립을 가지면 이동이 아니라 공유인지, 공유 클립이 첫 region 에 남는지 확인한다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 GUID 판별 테스트
 *
 * # 변경
 * - summary 에 GUID 를 넣고, 다른 파일 · 이동 충돌, 승인 · 거절, 목록 안 같은 이름 에러, 대소문자 구분 테스트로 바꿨다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 region 이름 기준으로 다시 씀
 *
 * # 변경
 * - 카탈로그 판단을 region 이름으로 바꿨다. 옛 멤버 보호, 값 겹침 에러, 이동 시 값 유지 테스트를 더했다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-03): 이름이 UID, 값은 이름의 해시, region 은 카탈로그 이름.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 AudioClipsMergeTests.cs 베이스 코드 생성
 *
 * # 목적
 * - 덧붙이기 생성과 중복 처리 (사용자 설계 2026-12-03) 를 Unity 없이도 반복 검증한다.
 *
 * =============================================================================
 */
#endif
