#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * AudioUidAllocator 의 EditMode 테스트입니다.
 *
 * 특징 / 지원기능 ::
 * + 번호 구조, 지운 번호 재사용 금지, 이름 변경 유지, 새 폴더 번호, 상한, 이름 검사를 확인합니다.
 * + 이전 uid 순서, 이동 경고, 접두 자동 배정, 접두 변경 변환도 확인합니다.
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
    public sealed class AudioUidAllocatorTests {
        const int PREFIX = 1000;
        const string ROOT_FOLDER = "f-root";

        List<string> errors;
        List<string> warnings;
        List<AudioUidConversionRow> conversions;

        [SetUp]
        public void SetUp() {
            errors = new List<string>();
            warnings = new List<string>();
            conversions = new List<AudioUidConversionRow>();
        }

        #region Tests - Structure
        [Test]
        public void DecisionExample_GivesExpectedUids() {
            var root = new AudioUidRootRecord(null, PREFIX);
            var scan = new List<AudioUidScanItem> {
                _Item("c-root", ROOT_FOLDER, "", "RootClip"),
                _Item("c-sub1", "f-sub1", "Sub1", "Sub1Clip"),
                _Item("c-sub11", "f-sub11", "Sub1/Sub1-1", "Sub11Clip"),
                _Item("c-sub12", "f-sub12", "Sub1/Sub1-2", "Sub12Clip"),
                _Item("c-sub2", "f-sub2", "Sub2", "Sub2Clip"),
            };

            Assert.IsTrue(_Allocate(root, scan), string.Join("\n", errors));

            Assert.AreEqual(10000001, _UidOf(root, "c-root"));
            Assert.AreEqual(10000101, _UidOf(root, "c-sub1"));
            Assert.AreEqual(10000201, _UidOf(root, "c-sub11"));
            Assert.AreEqual(10000301, _UidOf(root, "c-sub12"));
            Assert.AreEqual(10000401, _UidOf(root, "c-sub2"));
        }

        [Test]
        public void RemovedMaxClip_IsNotReused() {
            var root = new AudioUidRootRecord(null, PREFIX);
            Assert.IsTrue(_Allocate(root, _Clips("A", "B", "C")));
            Assert.AreEqual(10000003, _UidOf(root, "c-C"));

            Assert.IsTrue(_Allocate(root, _Clips("A", "B")));
            Assert.IsTrue(root.Clips.Single(clip => clip.ClipGuid == "c-C").IsRemoved);

            Assert.IsTrue(_Allocate(root, _Clips("A", "B", "D")));
            Assert.AreEqual(10000004, _UidOf(root, "c-D"));
        }

        [Test]
        public void Rename_KeepsUid() {
            var root = new AudioUidRootRecord(null, PREFIX);
            Assert.IsTrue(_Allocate(root, new List<AudioUidScanItem> { _Item("c-1", ROOT_FOLDER, "", "OldName") }));
            int before = _UidOf(root, "c-1");

            Assert.IsTrue(_Allocate(root, new List<AudioUidScanItem> { _Item("c-1", ROOT_FOLDER, "", "NewName") }));

            Assert.AreEqual(before, _UidOf(root, "c-1"));
            Assert.IsEmpty(conversions);
        }

        [Test]
        public void NewFolderBetweenExisting_GetsMaxPlusOne() {
            var root = new AudioUidRootRecord(null, PREFIX);
            var scan = new List<AudioUidScanItem> {
                _Item("c-a", "f-a", "A", "AClip"),
                _Item("c-c", "f-c", "C", "CClip"),
            };
            Assert.IsTrue(_Allocate(root, scan));

            scan.Add(_Item("c-b", "f-b", "B", "BClip"));
            Assert.IsTrue(_Allocate(root, scan));

            Assert.AreEqual(1, AudioUidAllocator.ToDirectoryNumber(_UidOf(root, "c-a")));
            Assert.AreEqual(2, AudioUidAllocator.ToDirectoryNumber(_UidOf(root, "c-c")));
            Assert.AreEqual(3, AudioUidAllocator.ToDirectoryNumber(_UidOf(root, "c-b")));
        }
        #endregion

        #region Tests - Limits
        [Test]
        public void HundredthDirectory_StopsWithoutChanges() {
            var root = new AudioUidRootRecord(null, PREFIX);
            var scan = Enumerable.Range(1, AudioUidAllocator.MAX_DIRECTORY_NUMBER + 1)
                .Select(k => _Item($"c-{k}", $"f-{k}", $"D{k:000}", $"Clip{k}"))
                .ToList();

            Assert.IsFalse(_Allocate(root, scan));
            Assert.IsTrue(errors.Any(error => error.Contains("Directory number exceeds")));
            Assert.IsEmpty(root.Clips);
        }

        [Test]
        public void HundredthClip_StopsWithoutChanges() {
            var root = new AudioUidRootRecord(null, PREFIX);
            var scan = Enumerable.Range(1, AudioUidAllocator.MAX_CLIP_NUMBER + 1)
                .Select(k => _Item($"c-{k}", ROOT_FOLDER, "", $"Clip{k:000}"))
                .ToList();

            Assert.IsFalse(_Allocate(root, scan));
            Assert.IsTrue(errors.Any(error => error.Contains("Clip number exceeds")));
            Assert.IsEmpty(root.Clips);
        }
        #endregion

        #region Tests - Names
        [TestCase("bgm-lobby")]
        [TestCase("bgm lobby")]
        [TestCase("1bgm")]
        [TestCase("class")]
        public void InvalidName_StopsWithPath(string name) {
            var root = new AudioUidRootRecord(null, PREFIX);

            Assert.IsFalse(_Allocate(root, new List<AudioUidScanItem> { _Item("c-1", "f-1", "Folder", name) }));

            Assert.IsTrue(errors.Any(error => error.Contains($"Folder/{name}")), string.Join("\n", errors));
            Assert.IsEmpty(root.Clips);
        }

        [Test]
        public void CaseOnlyDuplicate_Stops() {
            var root = new AudioUidRootRecord(null, PREFIX);
            var scan = new List<AudioUidScanItem> {
                _Item("c-1", ROOT_FOLDER, "", "bgm_lobby"),
                _Item("c-2", "f-x", "X", "BGM_Lobby"),
            };

            Assert.IsFalse(_Allocate(root, scan));
            Assert.IsTrue(errors.Any(error => error.Contains("Duplicate audio file name")));
        }

        [Test]
        public void KoreanName_IsAllowed() {
            var root = new AudioUidRootRecord(null, PREFIX);

            Assert.IsTrue(_Allocate(root, new List<AudioUidScanItem> { _Item("c-1", ROOT_FOLDER, "", "버튼선택") }), string.Join("\n", errors));
        }
        #endregion

        #region Tests - Ordering And Changes
        [Test]
        public void FirstIssue_OrdersByLegacyUidThenName() {
            var root = new AudioUidRootRecord(null, PREFIX);
            var scan = new List<AudioUidScanItem> {
                _Item("c-z", ROOT_FOLDER, "", "Zeta", 0),
                _Item("c-b", ROOT_FOLDER, "", "Beta", 600105),
                _Item("c-a", ROOT_FOLDER, "", "Alpha", 600111),
            };

            Assert.IsTrue(_Allocate(root, scan));

            Assert.AreEqual(1, AudioUidAllocator.ToClipNumber(_UidOf(root, "c-b")));
            Assert.AreEqual(2, AudioUidAllocator.ToClipNumber(_UidOf(root, "c-a")));
            Assert.AreEqual(3, AudioUidAllocator.ToClipNumber(_UidOf(root, "c-z")));
            Assert.AreEqual(2, conversions.Count(row => row.Reason == AudioUidAllocator.REASON_LEGACY));
        }

        [Test]
        public void MovedClip_KeepsUidAndWarns() {
            var root = new AudioUidRootRecord(null, PREFIX);
            Assert.IsTrue(_Allocate(root, new List<AudioUidScanItem> { _Item("c-1", "f-a", "A", "Clip") }));
            int before = _UidOf(root, "c-1");

            Assert.IsTrue(_Allocate(root, new List<AudioUidScanItem> { _Item("c-1", "f-b", "B", "Clip") }));

            Assert.AreEqual(before, _UidOf(root, "c-1"));
            Assert.IsTrue(warnings.Any(warning => warning.Contains("Clip moved to another directory")));
        }

        [Test]
        public void ZeroPrefix_IsDrawnInRange() {
            var root = new AudioUidRootRecord(null, 0);

            Assert.IsTrue(_Allocate(root, _Clips("A")));

            Assert.That(root.Prefix, Is.InRange(AudioUidAllocator.MIN_PREFIX, AudioUidAllocator.MAX_PREFIX));
            Assert.AreEqual(root.Prefix, AudioUidAllocator.ToPrefix(_UidOf(root, "c-A")));
        }

        [Test]
        public void PrefixChange_RewritesUidsAndRecordsConversion() {
            var root = new AudioUidRootRecord(null, PREFIX);
            Assert.IsTrue(_Allocate(root, _Clips("A")));
            int before = _UidOf(root, "c-A");

            root.Prefix = 2000;
            Assert.IsTrue(_Allocate(root, _Clips("A")));

            Assert.AreEqual(20000001, _UidOf(root, "c-A"));
            Assert.IsTrue(conversions.Any(row => row.OldUid == before && row.NewUid == 20000001 && row.Reason == AudioUidAllocator.REASON_PREFIX));
        }
        #endregion

        #region Private
        private bool _Allocate(AudioUidRootRecord root, IReadOnlyList<AudioUidScanItem> scan) =>
            AudioUidAllocator.TryAllocate(new[] { root }, new[] { scan }, errors, warnings, conversions);

        private static AudioUidScanItem _Item(string clipGuid, string folderGuid, string folderPath, string fileName, int legacyUid = 0) =>
            new AudioUidScanItem(clipGuid, folderGuid, folderPath, fileName, legacyUid);

        private static List<AudioUidScanItem> _Clips(params string[] names) =>
            names.Select(name => _Item($"c-{name}", ROOT_FOLDER, "", name)).ToList();

        private static int _UidOf(AudioUidRootRecord root, string clipGuid) =>
            root.Clips.Single(clip => clip.ClipGuid == clipGuid).Uid;
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.03 AudioUidAllocatorTests.cs 베이스 코드 생성
 *
 * # 목적
 * - 오디오 UID 개편 설계 (번호 구조, 재사용 금지, 이름 검사) 를 Unity 없이도 반복 검증한다.
 *
 * =============================================================================
 */
#endif
