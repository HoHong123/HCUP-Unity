#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * AudioClipsMerge 의 EditMode 테스트입니다.
 *
 * 특징 / 지원기능 ::
 * + 생성 소스를 다시 읽기 (이름 · 값 · summary · region), 덧붙이기 (고르지 않은 카탈로그 유지), 고른 카탈로그 교체.
 * + 이름 (대소문자 무시) · 값 중복 건너뛰기, 옛 6자리 값 유지, 카탈로그 사이 이동 후보와 승인된 이동.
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
        const int CATALOG_A = 111111;
        const int CATALOG_B = 222222;
        const int CATALOG_C = 333333;

        static readonly HashSet<string> NoMoves = new HashSet<string>();

        List<EnumGeneratorMember> result;
        List<string> skipped;

        [SetUp]
        public void SetUp() {
            result = new List<EnumGeneratorMember>();
            skipped = new List<string>();
        }

        [Test]
        public void Parse_RestoresNameValueSummaryAndGroup() {
            string source = _Build(_Member("Click", CATALOG_A, 1, "Assets/A/Click.wav"));

            EnumGeneratorMember member = AudioClipsMerge.Parse(source).Single();

            Assert.AreEqual("Click", member.RawName);
            Assert.AreEqual(111111001, member.Value);
            Assert.AreEqual("Assets/A/Click.wav", member.Source);
            Assert.AreEqual($"{CATALOG_A} Assets/A", member.Group);
        }

        [Test]
        public void Merge_KeepsCatalogsNotInTheList() {
            List<EnumGeneratorMember> existing = AudioClipsMerge.Parse(_Build(_Member("A1", CATALOG_A, 1), _Member("B1", CATALOG_B, 1)));

            AudioClipsMerge.Merge(existing, new HashSet<int> { CATALOG_B, CATALOG_C }, new[] { _Member("B1", CATALOG_B, 1), _Member("C1", CATALOG_C, 1) }, NoMoves, result, skipped);

            CollectionAssert.AreEquivalent(new[] { "A1", "B1", "C1" }, result.Select(member => member.RawName).ToArray());
            Assert.IsEmpty(skipped);
        }

        [Test]
        public void Merge_ReplacesListedCatalog_RemovedClipDisappears() {
            List<EnumGeneratorMember> existing = AudioClipsMerge.Parse(_Build(_Member("B1", CATALOG_B, 1), _Member("B2", CATALOG_B, 2)));

            AudioClipsMerge.Merge(existing, new HashSet<int> { CATALOG_B }, new[] { _Member("B1", CATALOG_B, 1) }, NoMoves, result, skipped);

            CollectionAssert.AreEqual(new[] { "B1" }, result.Select(member => member.RawName).ToArray());
        }

        [Test]
        public void Merge_SkipsCaseInsensitiveDuplicateName() {
            List<EnumGeneratorMember> existing = AudioClipsMerge.Parse(_Build(_Member("BGM_Lobby", CATALOG_A, 1)));

            AudioClipsMerge.Merge(existing, new HashSet<int> { CATALOG_B }, new[] { _Member("bgm_lobby", CATALOG_B, 1) }, NoMoves, result, skipped);

            Assert.AreEqual(1, result.Count);
            Assert.AreEqual(1, skipped.Count);
            StringAssert.Contains("Duplicate name", skipped[0]);
        }

        [Test]
        public void Merge_KeepsLegacySixDigitMembers() {
            var legacy = new EnumGeneratorMember("UI_Click", 600101, "600101_UI_Click");
            List<EnumGeneratorMember> existing = AudioClipsMerge.Parse(_Build(legacy));

            AudioClipsMerge.Merge(existing, new HashSet<int> { CATALOG_A }, new[] { _Member("Other", CATALOG_A, 1) }, NoMoves, result, skipped);

            CollectionAssert.AreEquivalent(new[] { "UI_Click", "Other" }, result.Select(member => member.RawName).ToArray());
        }

        [Test]
        public void FindMoveCandidates_FindsSameNameInAnotherCatalog() {
            List<EnumGeneratorMember> existing = AudioClipsMerge.Parse(_Build(_Member("Click", CATALOG_A, 1)));

            var candidates = AudioClipsMerge.FindMoveCandidates(existing, new HashSet<int> { CATALOG_B }, new[] { _Member("click", CATALOG_B, 4) });

            Assert.AreEqual(1, candidates.Count);
            Assert.AreEqual(111111001, candidates[0].Existing.Value);
        }

        [Test]
        public void FindMoveCandidates_IgnoresReplacedCatalog() {
            List<EnumGeneratorMember> existing = AudioClipsMerge.Parse(_Build(_Member("Click", CATALOG_B, 1)));

            var candidates = AudioClipsMerge.FindMoveCandidates(existing, new HashSet<int> { CATALOG_B }, new[] { _Member("Click", CATALOG_B, 1) });

            Assert.IsEmpty(candidates);
        }

        [Test]
        public void Merge_MovedName_ReplacesOldMember() {
            List<EnumGeneratorMember> existing = AudioClipsMerge.Parse(_Build(_Member("Click", CATALOG_A, 1), _Member("Back", CATALOG_A, 2)));

            AudioClipsMerge.Merge(existing, new HashSet<int> { CATALOG_B }, new[] { _Member("Click", CATALOG_B, 4) }, new HashSet<string> { "Click" }, result, skipped);

            Assert.AreEqual(222222004, result.Single(member => member.RawName == "Click").Value);
            Assert.IsTrue(result.Any(member => member.RawName == "Back"));
            Assert.IsEmpty(skipped);
        }

        #region Private
        private static EnumGeneratorMember _Member(string name, int catalogUid, int clipNumber, string source = null) =>
            new EnumGeneratorMember(
                name,
                AudioCatalogSearch.ComposeUid(catalogUid, clipNumber),
                source ?? $"Assets/{catalogUid}/{name}.wav",
                catalogUid == CATALOG_A ? $"{CATALOG_A} Assets/A" : $"{catalogUid} Assets/{catalogUid}");

        private static string _Build(params EnumGeneratorMember[] members) =>
            EnumGeneratorCore.BuildEnumSource(members.OrderBy(member => member.Value).ToList(), "JQK.RD.Audio", "AudioClips", "summary", new[] { "test" });
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.03 이동 후보 테스트
 *
 * # 변경
 * - Merge 의 movedNames 인자를 반영했다. 이동 후보 찾기 2개와 승인된 이동 1개를 추가했다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 AudioClipsMergeTests.cs 베이스 코드 생성
 *
 * # 목적
 * - 덧붙이기 생성과 중복 건너뛰기 (사용자 설계 2026-12-03) 를 Unity 없이도 반복 검증한다.
 *
 * =============================================================================
 */
#endif
