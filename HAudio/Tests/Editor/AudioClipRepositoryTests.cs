#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * AudioClipRepository 의 로드 키 해석 EditMode 테스트입니다.
 *
 * 특징 / 지원기능 ::
 * + Addressable: uid -> 엔트리 클립 참조 GUID 키. 카탈로그 프리웜 · 해제가 uid 경로와 같은 키를 쓴다.
 * + 빈 참조: 오류를 한 번만 남기고 건너뛴다 (uid 캐시).
 * + Resources: 엔트리 path 를 그대로 키로 쓴다. 주소 진입점은 카탈로그를 보지 않는다.
 *
 * 주의사항 ::
 * + 실제 에셋을 로드하지 않습니다. 가짜 IAssetSource 가 받은 키만 기록합니다. GUID 는 테스트용 가짜 값입니다.
 * =========================================================
 */
#endif

using System.Collections.Generic;
using System.Text.RegularExpressions;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using HAudio.Catalog;
using HAudio.Core;
using HAudio.Repository;
using HResource.Data;
using HResource.Provider;
using HResource.Subscription;

namespace HAudio.Editor.Tests {
    public sealed class AudioClipRepositoryTests {
        #region Const
        const string GUID_A = "0123456789abcdef0123456789abcdef";
        const string GUID_B = "fedcba9876543210fedcba9876543210";
        const string RESOURCES_PATH = "Audio/UI/Click";
        const string ADDRESS = "Audio/Custom/Address";
        const int UID_A = 101;
        const int UID_B = 202;
        #endregion

        #region Nested Types
        // 받은 키만 기록한다. 로드는 하지 않고 null 을 돌려준다.
        sealed class RecordingSource : IAssetSource<string, AudioClip> {
            public readonly List<string> LoadedKeys = new();
            public readonly List<string> ReleasedKeys = new();
            public readonly List<string> QueriedKeys = new();
            public readonly List<AssetLoadMode> LoadModes = new();

            public UniTask<AudioClip> GetAsync(Component owner, string key, AssetLoadMode loadMode, AssetFetchMode fetchMode = AssetFetchMode.CacheFirst) {
                LoadedKeys.Add(key);
                LoadModes.Add(loadMode);
                return UniTask.FromResult<AudioClip>(null);
            }

            public bool Release(Component owner, string key) {
                ReleasedKeys.Add(key);
                return true;
            }

            public int ReleaseOwner(Component owner) => 0;

            public ICSharpAssetLeash<string, AudioClip> Leash(object owner, Component anchor) =>
                throw new System.NotSupportedException("RecordingSource does not support Leash. The repository never calls it.");

            public bool TryGet(string key, out AudioClip asset) {
                QueriedKeys.Add(key);
                asset = null;
                return false;
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            public void ClearCache() { }
#endif

            public int ReclaimOrphans() => 0;
            public UniTask ClearStoreAsync() => UniTask.CompletedTask;
            public void Dispose() { }
        }
        #endregion

        #region Fields
        GameObject ownerObject;
        AudioCatalogRegistry registry;
        RecordingSource source;
        readonly List<Object> created = new();
        #endregion

        #region Setup
        [SetUp]
        public void SetUp() {
            ownerObject = new GameObject("AudioClipRepositoryTests Owner");
            registry = new AudioCatalogRegistry();
            source = new RecordingSource();
        }

        [TearDown]
        public void TearDown() {
            Object.DestroyImmediate(ownerObject);
            foreach (Object item in created) Object.DestroyImmediate(item);
            created.Clear();
        }
        #endregion

        #region Tests - Addressable
        [Test]
        public void Uid_Addressable_LoadsByReferenceGuid() {
            registry.RegisterCatalog(_CreateCatalog((UID_A, RESOURCES_PATH, GUID_A)));
            AudioClipRepository repository = _CreateRepository(AssetLoadMode.Addressable);

            repository.GetOrLoadAsync(UID_A).GetAwaiter().GetResult();
            repository.TryGet(UID_A, out _);

            CollectionAssert.AreEqual(new[] { GUID_A }, source.LoadedKeys);
            CollectionAssert.AreEqual(new[] { AssetLoadMode.Addressable }, source.LoadModes);
            CollectionAssert.AreEqual(new[] { GUID_A }, source.QueriedKeys);
        }

        [Test]
        public void PrewarmCatalog_UsesSameKeyAsUidPath() {
            AudioCatalogSO catalog = _CreateCatalog((UID_A, string.Empty, GUID_A), (UID_B, string.Empty, GUID_B));
            AudioClipRepository repository = _CreateRepository(AssetLoadMode.Addressable);

            repository.PrewarmCatalogAsync(catalog).GetAwaiter().GetResult();
            repository.Release(UID_A);

            CollectionAssert.AreEquivalent(new[] { GUID_A, GUID_B }, source.LoadedKeys);
            CollectionAssert.AreEqual(new[] { GUID_A }, source.ReleasedKeys);
        }

        [Test]
        public void ReleaseCatalog_ReleasesPrewarmedKeys() {
            AudioCatalogSO catalog = _CreateCatalog((UID_A, string.Empty, GUID_A), (UID_B, string.Empty, GUID_B));
            AudioClipRepository repository = _CreateRepository(AssetLoadMode.Addressable);

            repository.PrewarmCatalogAsync(catalog).GetAwaiter().GetResult();
            repository.ReleaseCatalog(catalog);

            CollectionAssert.AreEquivalent(source.LoadedKeys, source.ReleasedKeys);
            Assert.IsFalse(registry.ContainsUid(UID_A));
        }

        [Test]
        public void EmptyReference_LogsErrorOnceAndSkips() {
            AudioCatalogSO catalog = _CreateCatalog((UID_A, string.Empty, string.Empty), (UID_B, string.Empty, GUID_B));
            AudioClipRepository repository = _CreateRepository(AssetLoadMode.Addressable);

            LogAssert.Expect(LogType.Error, new Regex("Clip reference is empty or invalid.*uid=" + UID_A));
            repository.PrewarmCatalogAsync(catalog).GetAwaiter().GetResult();
            bool found = repository.TryGet(UID_A, out _);

            Assert.IsFalse(found);
            CollectionAssert.AreEqual(new[] { GUID_B }, source.LoadedKeys);
            CollectionAssert.IsEmpty(source.QueriedKeys);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void InvalidReferenceGuid_LogsErrorAndSkips() {
            registry.RegisterCatalog(_CreateCatalog((UID_A, string.Empty, "not-a-guid")));
            AudioClipRepository repository = _CreateRepository(AssetLoadMode.Addressable);

            LogAssert.Expect(LogType.Error, new Regex("Clip reference is empty or invalid"));
            AudioClip clip = repository.GetOrLoadAsync(UID_A).GetAwaiter().GetResult();

            Assert.IsNull(clip);
            CollectionAssert.IsEmpty(source.LoadedKeys);
        }

        [Test]
        public void UnregisteredUid_ReturnsFalseWithoutLoading() {
            AudioClipRepository repository = _CreateRepository(AssetLoadMode.Addressable);

            Assert.IsFalse(repository.TryGet(UID_A, out _));
            CollectionAssert.IsEmpty(source.QueriedKeys);
        }
        #endregion

        #region Tests - Resources
        [Test]
        public void Uid_Resources_LoadsByStoredPath() {
            registry.RegisterCatalog(_CreateCatalog((UID_A, RESOURCES_PATH, GUID_A)));
            AudioClipRepository repository = _CreateRepository(AssetLoadMode.Resources);

            repository.GetOrLoadAsync(UID_A).GetAwaiter().GetResult();

            CollectionAssert.AreEqual(new[] { RESOURCES_PATH }, source.LoadedKeys);
            CollectionAssert.AreEqual(new[] { AssetLoadMode.Resources }, source.LoadModes);
        }

        [Test]
        public void Resources_EmptyPath_LogsError() {
            registry.RegisterCatalog(_CreateCatalog((UID_A, string.Empty, GUID_A)));
            AudioClipRepository repository = _CreateRepository(AssetLoadMode.Resources);

            LogAssert.Expect(LogType.Error, new Regex("Resources path is empty"));
            Assert.IsFalse(repository.TryGet(UID_A, out _));
            CollectionAssert.IsEmpty(source.QueriedKeys);
        }
        #endregion

        #region Tests - Address
        [Test]
        public void Address_PassesRawKeyWithoutCatalog() {
            AudioClipRepository repository = _CreateRepository(AssetLoadMode.Addressable);

            repository.GetOrLoadByAddressAsync(" " + ADDRESS + " ").GetAwaiter().GetResult();
            repository.ReleaseByAddress(ADDRESS);

            CollectionAssert.AreEqual(new[] { ADDRESS }, source.LoadedKeys);
            CollectionAssert.AreEqual(new[] { ADDRESS }, source.ReleasedKeys);
        }

        [Test]
        public void Address_Empty_LogsError() {
            AudioClipRepository repository = _CreateRepository(AssetLoadMode.Addressable);

            LogAssert.Expect(LogType.Error, new Regex("Address is empty"));
            Assert.IsFalse(repository.TryGetByAddress(string.Empty, out _));
        }
        #endregion

        #region Private - Helpers
        private AudioClipRepository _CreateRepository(AssetLoadMode loadMode) =>
            new AudioClipRepository(loadMode, registry, ownerObject.transform, source);

        private AudioCatalogSO _CreateCatalog(params (int Uid, string Path, string Guid)[] entries) {
            var catalog = ScriptableObject.CreateInstance<AudioCatalogSO>();
            created.Add(catalog);
            foreach ((int uid, string path, string guid) in entries) {
                catalog.EditorAddEntry(AudioMajorCategory.SFX, path, guid, uid);
            }
            return catalog;
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.10 최초 설계
 *
 * # 변경
 * - uid -> 참조 GUID 키, 카탈로그 프리웜 · 해제 키 일치, 빈 · 잘못된 참조 오류, Resources path 키, 주소 진입점을 검사한다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-10): 카탈로그가 AssetReference 로 로드하고 token 을 없앤다. 키 해석이 바뀌어 회귀 검사가 필요하다.
 * =============================================================================
 */
#endif
