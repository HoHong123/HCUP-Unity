#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * AudioCatalogSearch 의 EditMode 테스트입니다.
 *
 * 특징 / 지원기능 ::
 * + UID: 이름의 해시 (결정성 · 양수 · 대소문자 구분), 해시 겹침과 0 검사.
 * + 검사: 이름 (식별자 · 예약어 · 같은 이름, 대소문자 구분), 범위 겹침. 다른 카탈로그 소속은 경고.
 * + 변경 로그: 추가 · 제거 · 경로 변경.
 *
 * 주의사항 ::
 * + AssetDatabase 를 쓰지 않습니다. 경로는 테스트 안에서 만든 가짜 값입니다.
 * =========================================================
 */
#endif

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace HAudio.Editor.Tests {
    public sealed class AudioCatalogSearchTests {
        List<string> errors;

        [SetUp]
        public void SetUp() {
            errors = new List<string>();
        }

        #region Tests - Uid
        [Test]
        public void Uid_IsDeterministicAndPositive() {
            int first = AudioCatalogSearch.ToUid("BGM_Lobby");

            Assert.AreEqual(first, AudioCatalogSearch.ToUid("BGM_Lobby"));
            Assert.That(first, Is.GreaterThan(0));
        }

        // 해시 함수가 바뀌면 저장된 모든 값이 바뀐다. 고정값으로 함수를 묶어 둔다.
        [TestCase("BGM_Lobby", 1822645690)]
        [TestCase("Click", 37362191)]
        [TestCase("버튼선택", 421613326)]
        public void Uid_MatchesGoldenValue(string name, int expected) {
            Assert.AreEqual(expected, AudioCatalogSearch.ToUid(name));
        }

        [Test]
        public void Uid_DiffersByCase() {
            Assert.AreNotEqual(AudioCatalogSearch.ToUid("BGM_Lobby"), AudioCatalogSearch.ToUid("bgm_lobby"));
        }

        [Test]
        public void SameUidForDifferentNames_Errors() {
            AudioCatalogSearch.ValidateUids(new List<(string Name, int Uid)> { ("A", 7), ("B", 7) }, errors);

            Assert.AreEqual(1, errors.Count);
            StringAssert.Contains("same uid", errors[0]);
        }

        [Test]
        public void ZeroUid_Errors() {
            AudioCatalogSearch.ValidateUids(new List<(string Name, int Uid)> { ("A", 0) }, errors);

            Assert.AreEqual(1, errors.Count);
        }
        #endregion

        #region Tests - Validate
        [TestCase("bgm-lobby")]
        [TestCase("1bgm")]
        [TestCase("class")]
        public void InvalidName_Errors(string name) {
            AudioCatalogSearch.ValidateNames(new List<(string AssetPath, string FileName)> { ($"A/{name}.wav", name) }, errors);

            Assert.AreEqual(1, errors.Count);
        }

        [Test]
        public void CaseOnlyDifference_IsAllowed_KoreanAllowed() {
            var clips = new List<(string AssetPath, string FileName)> { ("A/bgm_lobby.wav", "bgm_lobby"), ("B/BGM_Lobby.wav", "BGM_Lobby"), ("A/버튼선택.mp3", "버튼선택") };

            AudioCatalogSearch.ValidateNames(clips, errors);

            Assert.IsEmpty(errors);
        }

        [Test]
        public void SameNameInTwoSubfolders_Errors() {
            var clips = new List<(string AssetPath, string FileName)> { ("A/Click.wav", "Click"), ("B/Click.wav", "Click") };

            AudioCatalogSearch.ValidateNames(clips, errors);

            StringAssert.Contains("Duplicate audio file name", errors.Single());
        }

        [TestCase("Assets/Audio", "Assets/Audio/SFX")]
        [TestCase("Assets/Audio/SFX", "Assets/Audio")]
        [TestCase("Assets/Audio", "Assets/Audio")]
        public void OverlappingFolders_Error(string folder, string other) {
            AudioCatalogSearch.ValidateOverlap(folder, new List<(string CatalogName, string FolderPath)> { ("Other", other) }, errors);

            Assert.AreEqual(1, errors.Count);
        }

        [Test]
        public void SiblingWithSamePrefix_DoesNotOverlap() {
            AudioCatalogSearch.ValidateOverlap("Assets/Audio", new List<(string CatalogName, string FolderPath)> { ("Other", "Assets/AudioExtra") }, errors);

            Assert.IsEmpty(errors);
        }

        [Test]
        public void NameInAnotherCatalog_WarnsOnly() {
            var warnings = new List<string>();

            AudioCatalogSearch.FindForeignNames(
                new List<(string Name, string AssetPath)> { ("Click", "A/Click.wav") }, new Dictionary<string, string> { { "Click", "OtherACSO" } }, warnings);

            Assert.AreEqual(1, warnings.Count);
            Assert.IsEmpty(errors);
        }
        #endregion

        #region Tests - Diff
        [Test]
        public void Diff_LogsAddedRemovedAndMoved() {
            var previous = new List<(string Name, string AssetPath)> { ("Keep", "A/Keep.wav"), ("Gone", "A/Gone.wav"), ("Move", "A/Move.wav") };
            var current = new List<(string Name, string AssetPath)> { ("Keep", "A/Keep.wav"), ("New", "A/New.wav"), ("Move", "B/Move.wav") };
            var changes = new List<string>();

            AudioCatalogSearch.Diff(previous, current, changes);

            Assert.AreEqual(3, changes.Count);
            Assert.IsTrue(changes.Exists(change => change.Contains("Added :: New")));
            Assert.IsTrue(changes.Exists(change => change.Contains("Removed :: Gone")));
            Assert.IsTrue(changes.Exists(change => change.Contains("Moved :: Move")));
        }

        [Test]
        public void FindRemovedNames_ListsOnlyMissingNames() {
            var previous = new List<(string Name, string AssetPath)> { ("Keep", "A/Keep.wav"), ("Gone", "A/Gone.wav") };
            var current = new List<(string Name, string AssetPath)> { ("Keep", "B/Keep.wav"), ("New", "A/New.wav") };

            CollectionAssert.AreEqual(new[] { "Gone" }, AudioCatalogSearch.FindRemovedNames(previous, current));
        }

        [Test]
        public void Diff_NoChanges_IsEmpty() {
            var same = new List<(string Name, string AssetPath)> { ("Keep", "A/Keep.wav") };
            var changes = new List<string>();

            AudioCatalogSearch.Diff(same, same, changes);

            Assert.IsEmpty(changes);
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.04 해시 고정값 · 빠질 이름 테스트
 *
 * # 변경
 * - ToUid 고정값 3개 (리뷰 V7), FindRemovedNames 테스트를 더했다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 대소문자 구분
 *
 * # 변경
 * - 대소문자만 다른 이름은 허용, 정확히 같은 이름은 에러로 테스트를 바꿨다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 이름 해시 UID 로 다시 씀
 *
 * # 변경
 * - 카탈로그 UID · 클립 번호 · 재연결 테스트를 지우고 해시 (결정성 · 양수 · 대소문자) · 겹침 · Diff 테스트로 바꿨다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-03): 이름이 UID, 값은 이름의 해시.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 AudioCatalogSearchTests.cs 베이스 코드 생성
 *
 * # 목적
 * - 카탈로그 Search 의 규칙을 Unity 없이도 반복 검증한다.
 *
 * =============================================================================
 */
#endif
