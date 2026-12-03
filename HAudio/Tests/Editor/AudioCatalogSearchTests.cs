#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * AudioCatalogSearch 의 EditMode 테스트입니다.
 *
 * 특징 / 지원기능 ::
 * + 카탈로그 UID 생성 (범위 · 결정성 · 충돌 시 다음 번호), 클립 번호 (첫 발급 순서 · 유지 · 재사용 금지 · 상한).
 * + 재연결: 끊긴 참조는 같은 이름에 다시 잇고, 살아 있는 옛 클립은 잇지 않습니다.
 * + 검사: 옛 번호 카탈로그, 이름 (식별자 · 예약어 · 대소문자 중복), 범위 겹침. 다른 카탈로그 소속은 경고.
 *
 * 주의사항 ::
 * + AssetDatabase 를 쓰지 않습니다. GUID 와 경로는 테스트 안에서 만든 가짜 값입니다.
 * =========================================================
 */
#endif

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace HAudio.Editor.Tests {
    public sealed class AudioCatalogSearchTests {
        const int CATALOG_UID = 123456;
        const string FOLDER_GUID = "0123456789abcdef0123456789abcdef";

        List<string> errors;
        List<string> changes;
        List<(string ClipGuid, int Uid, string AssetPath)> result;

        [SetUp]
        public void SetUp() {
            errors = new List<string>();
            changes = new List<string>();
            result = new List<(string ClipGuid, int Uid, string AssetPath)>();
        }

        #region Tests - Catalog Uid
        [Test]
        public void CatalogUid_IsSixDigitsAndDeterministic() {
            int first = AudioCatalogSearch.CreateCatalogUid(FOLDER_GUID, new HashSet<int>());
            int second = AudioCatalogSearch.CreateCatalogUid(FOLDER_GUID, new HashSet<int>());

            Assert.That(first, Is.InRange(AudioCatalogSearch.MIN_CATALOG_UID, AudioCatalogSearch.MAX_CATALOG_UID));
            Assert.AreEqual(first, second);
        }

        [Test]
        public void CatalogUid_TakesNextFreeNumberOnCollision() {
            int taken = AudioCatalogSearch.CreateCatalogUid(FOLDER_GUID, new HashSet<int>());

            int next = AudioCatalogSearch.CreateCatalogUid(FOLDER_GUID, new HashSet<int> { taken });

            int expected = taken == AudioCatalogSearch.MAX_CATALOG_UID ? AudioCatalogSearch.MIN_CATALOG_UID : taken + 1;
            Assert.AreEqual(expected, next);
        }
        #endregion

        #region Tests - Numbering
        [Test]
        public void FirstSearch_NumbersByPathOrder() {
            Assert.IsTrue(_Number(0, _None(), _Scan("A/b", "A/a", "B/c")), string.Join("\n", errors));

            CollectionAssert.AreEqual(new[] { 123456001, 123456002, 123456003 }, result.Select(item => item.Uid).ToArray());
            CollectionAssert.AreEqual(new[] { "A/a", "A/b", "B/c" }, result.Select(item => item.AssetPath).ToArray());
        }

        [Test]
        public void Research_KeepsNumbersAndLogsMove() {
            var existing = new List<(string ClipGuid, int Uid, string AssetPath, string Token)> { ("g-a", 123456001, "A/a", "a"), ("g-b", 123456002, "A/b", "b") };
            var scanned = new List<(string ClipGuid, string AssetPath)> { ("g-b", "B/b"), ("g-a", "A/a") };

            Assert.IsTrue(_Number(2, existing, scanned));

            Assert.AreEqual(123456002, result.Single(item => item.ClipGuid == "g-b").Uid);
            Assert.IsTrue(changes.Any(change => change.Contains("Moved or renamed") && change.Contains("B/b")));
        }

        [Test]
        public void RemovedLastNumber_IsNotReused() {
            var existing = new List<(string ClipGuid, int Uid, string AssetPath, string Token)> { ("g-a", 123456001, "A/a", "a") };
            var scanned = new List<(string ClipGuid, string AssetPath)> { ("g-a", "A/a"), ("g-new", "A/z") };

            Assert.IsTrue(_Number(2, existing, scanned, out int last));

            Assert.AreEqual(123456003, result.Single(item => item.ClipGuid == "g-new").Uid);
            Assert.AreEqual(3, last);
        }

        [Test]
        public void MissingClip_IsRetired() {
            var existing = new List<(string ClipGuid, int Uid, string AssetPath, string Token)> { ("g-a", 123456001, "A/a", "a"), ("g-b", 123456002, "A/b", "b") };

            Assert.IsTrue(_Number(2, existing, new List<(string ClipGuid, string AssetPath)> { ("g-a", "A/a") }));

            Assert.AreEqual(1, result.Count);
            Assert.IsTrue(changes.Any(change => change.Contains("Retired") && change.Contains("123456002")));
        }

        [Test]
        public void BrokenReference_RelinksBySameName() {
            var existing = new List<(string ClipGuid, int Uid, string AssetPath, string Token)> { ("", 123456002, "(missing file) Click", "Click") };

            Assert.IsTrue(_Number(2, existing, new List<(string ClipGuid, string AssetPath)> { ("g-new", "B/click.wav") }, out int last));

            Assert.AreEqual(123456002, result.Single().Uid);
            Assert.AreEqual(2, last);
            Assert.IsTrue(changes.Any(change => change.Contains("Relinked")));
        }

        [Test]
        public void LiveOldClip_IsNotRelinked() {
            var existing = new List<(string ClipGuid, int Uid, string AssetPath, string Token)> { ("g-old", 123456001, "A/Click.wav", "Click") };

            Assert.IsTrue(_Number(1, existing, new List<(string ClipGuid, string AssetPath)> { ("g-new", "B/Click.wav") }));

            Assert.AreEqual(123456002, result.Single().Uid);
            Assert.IsTrue(changes.Any(change => change.Contains("Retired") && change.Contains("123456001")));
        }

        [Test]
        public void ClipNumberOverflow_StopsWithoutResult() {
            Assert.IsFalse(_Number(AudioCatalogSearch.MAX_CLIP_NUMBER, _None(), _Scan("A/a")));

            Assert.IsTrue(errors.Any(error => error.Contains("Clip number exceeds")));
            Assert.IsEmpty(result);
        }

        [Test]
        public void LegacyUids_Stop() {
            var existing = new List<(string ClipGuid, int Uid, string AssetPath, string Token)> { ("g-a", 600101, "A/a", "a") };

            Assert.IsFalse(_Number(0, existing, new List<(string ClipGuid, string AssetPath)> { ("g-a", "A/a") }));

            Assert.IsTrue(errors.Any(error => error.Contains("legacy uids")));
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
        public void CaseOnlyDuplicate_Errors_KoreanAllowed() {
            var clips = new List<(string AssetPath, string FileName)> { ("A/bgm_lobby.wav", "bgm_lobby"), ("B/BGM_Lobby.wav", "BGM_Lobby"), ("A/버튼선택.mp3", "버튼선택") };

            AudioCatalogSearch.ValidateNames(clips, errors);

            Assert.AreEqual(1, errors.Count);
            StringAssert.Contains("Duplicate audio file name", errors[0]);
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
        public void ClipInAnotherCatalog_WarnsOnly() {
            var owners = new Dictionary<string, (string CatalogName, int Uid)> { { "g-a", ("Other", 654321001) } };
            var warnings = new List<string>();

            AudioCatalogSearch.FindForeignClips(new List<(string ClipGuid, string AssetPath)> { ("g-a", "A/a") }, owners, warnings);

            Assert.AreEqual(1, warnings.Count);
            Assert.IsEmpty(errors);
        }
        #endregion

        #region Private
        private bool _Number(int last, List<(string ClipGuid, int Uid, string AssetPath, string Token)> existing, List<(string ClipGuid, string AssetPath)> scanned) =>
            _Number(last, existing, scanned, out _);

        private bool _Number(
            int last, List<(string ClipGuid, int Uid, string AssetPath, string Token)> existing, List<(string ClipGuid, string AssetPath)> scanned, out int newLast) =>
            AudioCatalogSearch.TryNumber(CATALOG_UID, last, existing, scanned, result, out newLast, errors, changes);

        private static List<(string ClipGuid, int Uid, string AssetPath, string Token)> _None() => new List<(string ClipGuid, int Uid, string AssetPath, string Token)>();

        private static List<(string ClipGuid, string AssetPath)> _Scan(params string[] paths) =>
            paths.Select(path => ($"g-{path}", path)).ToList();
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.03 재연결 · 경고 테스트
 *
 * # 변경
 * - 기존 엔트리에 Token 을 더했다. 끊긴 참조 재연결 2개를 추가하고, 다른 카탈로그 소속은 경고 테스트로 바꿨다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 AudioCatalogSearchTests.cs 베이스 코드 생성
 *
 * # 목적
 * - 카탈로그 Search 의 번호 규칙 (사용자 결정 2026-12-03) 을 Unity 없이도 반복 검증한다.
 *
 * =============================================================================
 */
#endif
