using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
using HDiagnosis.Logger;
using HAudio.Catalog;
using HAudio.Core;
using HResource.Data;
using HResource.Provider;

#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Audio 도메인에서 AssetProvider<string, AudioClip>를 감싸는 저장소 스크립트입니다.
 *
 * 주의사항 ::
 * 1. uid 는 카탈로그 엔트리로 키를 정합니다. Addressable 모드는 클립 참조 GUID, Resources 모드는 엔트리 path 입니다.
 * 2. uid 의 키는 처음 한 번만 해석해 캐시합니다. 참조가 비어 있으면 그때 한 번 오류를 남기고 빈 키를 캐시합니다.
 * 3. 주소 (string) 진입점은 카탈로그를 보지 않습니다. 받은 문자열을 그대로 로드 키로 씁니다.
 * =========================================================
 */
#endif

namespace HAudio.Repository {
    public sealed class AudioClipRepository : IAudioClipRepository {
        #region Fields
        readonly AudioCatalogRegistry catalogRegistry;
        readonly IAssetSource<string, AudioClip> assetProvider;
        // 이 저장소가 잡는 모든 자산의 소유자. 생성자에서 한 번만 받는다.
        // 소유자가 파괴되면 provider 의 프로브가 이 저장소 몫을 자동 회수한다.
        readonly Component owner;
        // uid → 최종 loadKey 해석 캐시. 해석 실패도 빈 문자열로 캐시해 재생마다 다시 검사하지 않는다.
        readonly Dictionary<int, string> loadKeyByUid = new();
        readonly bool ownsAssetProvider;
        bool disposed;
        #endregion

        #region Properties
        public AssetLoadMode LoadMode { get; }

        public bool IsDisposed => disposed;
        public bool OwnsAssetProvider => ownsAssetProvider;
        #endregion

        #region Public - Constructors
        public AudioClipRepository(
            AssetLoadMode loadMode,
            AudioCatalogRegistry catalogRegistry,
            Component owner,
            IAssetSource<string, AudioClip> assetProvider = null) {

            if (catalogRegistry == null) {
                HLogger.Throw(new System.ArgumentNullException(nameof(catalogRegistry), "[AudioClipRepository] catalogRegistry is null."));
            }
            if (owner == null) {
                HLogger.Throw(new System.ArgumentNullException(
                    nameof(owner),
                    "[AudioClipRepository] owner is null or destroyed. Every occupancy must be attributable to a live Component."));
            }
            if (loadMode != AssetLoadMode.Resources && loadMode != AssetLoadMode.Addressable) {
                HLogger.Throw(new System.ArgumentException($"[AudioClipRepository] Unsupported load mode. loadMode={loadMode}", nameof(loadMode)));
            }

            LoadMode = loadMode;
            this.catalogRegistry = catalogRegistry;
            this.owner = owner;
            ownsAssetProvider = assetProvider == null;
            this.assetProvider = assetProvider ?? _CreateDefaultProvider(loadMode);
        }
        #endregion

        #region Public - Get
        /// <summary> uid 로 조회한다. 재생 경로의 기본 진입점 - 캐시 히트면 문자열 정규화·할당이 없다. </summary>
        public bool TryGet(int uid, out AudioClip clip) {
            clip = null;
            if (!_TryBuildLoadKey(uid, out string loadKey)) return false;
            return assetProvider.TryGet(loadKey, out clip) && clip;
        }

        public UniTask<AudioClip> GetOrLoadAsync(
            int uid,
            AssetFetchMode fetchMode = AssetFetchMode.CacheFirst) {

            if (!_TryBuildLoadKey(uid, out string loadKey)) {
                return UniTask.FromResult<AudioClip>(null);
            }

            return assetProvider.GetAsync(owner, loadKey, LoadMode, fetchMode);
        }

        /// <summary> 주소로 조회한다. 카탈로그를 보지 않는다 (Addressable 은 주소, Resources 는 Resources 경로). </summary>
        public bool TryGetByAddress(string address, out AudioClip clip) {
            clip = null;
            if (!_TryNormalizeAddress(address, out string loadKey)) return false;
            return assetProvider.TryGet(loadKey, out clip) && clip;
        }

        public UniTask<AudioClip> GetOrLoadByAddressAsync(
            string address,
            AssetFetchMode fetchMode = AssetFetchMode.CacheFirst) {

            if (!_TryNormalizeAddress(address, out string loadKey)) {
                return UniTask.FromResult<AudioClip>(null);
            }

            return assetProvider.GetAsync(owner, loadKey, LoadMode, fetchMode);
        }
        #endregion

        #region Public - Prewarm
        public async UniTask PrewarmTokenAsync(
            int uid,
            AssetFetchMode fetchMode = AssetFetchMode.CacheFirst) {

            await GetOrLoadAsync(uid, fetchMode);
        }

        public async UniTask PrewarmAddressAsync(
            string address,
            AssetFetchMode fetchMode = AssetFetchMode.CacheFirst) {

            await GetOrLoadByAddressAsync(address, fetchMode);
        }

        /// <summary> 카탈로그를 등록한 뒤 엔트리마다 uid 재생 경로와 같은 키로 로드한다. 키가 없는 엔트리는 오류를 남기고 건너뛴다. </summary>
        public async UniTask PrewarmCatalogAsync(
            AudioCatalogSO catalog,
            AssetFetchMode fetchMode = AssetFetchMode.CacheFirst) {

            if (!catalog) return;   // null/파괴 가드. Assert 는 릴리즈에서 제거되므로 런타임 가드만 유지

            catalogRegistry.RegisterCatalog(catalog);

            List<UniTask> tasks = new List<UniTask>(catalog.Entries.Count);
            foreach (var entry in catalog.Entries) {
                if (entry == null) continue;

                string loadKey = _GetOrCacheLoadKey(entry);
                if (string.IsNullOrWhiteSpace(loadKey)) continue;

                tasks.Add(assetProvider.GetAsync(owner, loadKey, LoadMode, fetchMode));
            }

            await UniTask.WhenAll(tasks);
        }
        #endregion

        #region Public - Release
        public bool Release(int uid) {
            if (!_TryBuildLoadKey(uid, out string loadKey)) return false;
            return assetProvider.Release(owner, loadKey);
        }

        public bool ReleaseByAddress(string address) {
            if (!_TryNormalizeAddress(address, out string loadKey)) return false;
            return assetProvider.Release(owner, loadKey);
        }

        public void ReleaseCatalog(AudioCatalogSO catalog) {
            if (!catalog) return;

            List<AudioCatalogSO.Entry> removedEntries = new List<AudioCatalogSO.Entry>();
            int refCount = catalogRegistry.ReleaseCatalog(catalog, removedEntries);
            if (refCount > 0) return;

            foreach (var entry in removedEntries) {
                if (entry == null) continue;

                // 프리웜과 같은 키를 쓰려고 캐시를 먼저 읽고 지운다. 남겨 두면 다른 참조로 재등록한 uid 가 옛 키를 찾는다.
                string loadKey = _GetOrCacheLoadKey(entry);
                loadKeyByUid.Remove(entry.Uid);
                if (string.IsNullOrWhiteSpace(loadKey)) continue;

                assetProvider.Release(owner, loadKey);
            }
        }

        /// <summary> 이 저장소 소유자의 점유를 전부 반납한다. 다른 소유자의 점유는 건드리지 않는다. </summary>
        public void ReleaseAll() {
            loadKeyByUid.Clear();
            assetProvider.ReleaseOwner(owner);
        }

        /// <summary>
        /// 저장소 폐기. 기본 provider 를 이 저장소가 만들었을 때만 provider 까지 함께 폐기한다.
        /// 주입받은 provider 는 수명 소유자가 따로 있으므로 아무것도 하지 않는다.
        /// </summary>
        public void Dispose() {
            if (disposed) return;
            disposed = true;

            loadKeyByUid.Clear();

            // 이제 이 저장소는 자기 몫을 소유자로 식별할 수 있다.
            // 주입받은 provider 라도 자기 점유만 정확히 내려놓을 수 있으므로 그냥 두지 않는다 (케이스 리포트 07 COR-1 해소).
            assetProvider.ReleaseOwner(owner);
            if (!ownsAssetProvider) return;

            assetProvider.Dispose();
        }
        #endregion

        #region Private - Resolve
        private bool _TryBuildLoadKey(int uid, out string loadKey) {
            // 히트하면 여기서 끝난다 - int 해시 1회, 할당 0.
            if (loadKeyByUid.TryGetValue(uid, out loadKey)) {
                return !string.IsNullOrWhiteSpace(loadKey);
            }

            if (!catalogRegistry.TryGetEntry(uid, out AudioCatalogSO.Entry entry)) {
                loadKey = string.Empty;
                return false;
            }

            loadKey = _ResolveLoadKey(entry);
            loadKeyByUid[uid] = loadKey;
            return !string.IsNullOrWhiteSpace(loadKey);
        }

        // 카탈로그 프리웜 · 해제용. uid 재생 경로와 같은 캐시를 읽고 채워 점유 키가 어긋나지 않게 한다.
        private string _GetOrCacheLoadKey(AudioCatalogSO.Entry entry) {
            if (loadKeyByUid.TryGetValue(entry.Uid, out string cached)) return cached;

            string loadKey = _ResolveLoadKey(entry);
            if (entry.Uid != 0) loadKeyByUid[entry.Uid] = loadKey;
            return loadKey;
        }

        private string _ResolveLoadKey(AudioCatalogSO.Entry entry) {
            return LoadMode switch {
                AssetLoadMode.Resources => _ResolveResourcesLoadKey(entry),
                AssetLoadMode.Addressable => _ResolveReferenceLoadKey(entry),
                _ => string.Empty
            };
        }

        private string _ResolveResourcesLoadKey(AudioCatalogSO.Entry entry) {
            string path = string.IsNullOrWhiteSpace(entry.Path) ? string.Empty : entry.Path.Trim();
            if (path.Length > 0) return path;

            HLogger.Error(
                $"[AudioClipRepository] Resources path is empty. uid={entry.Uid}. " +
                "Move the clip under Assets/Resources and search the catalog again, or use Addressable load mode.");
            return string.Empty;
        }

        // RuntimeKeyIsValid 는 호출마다 Guid 를 파싱하므로 uid 당 한 번만 부른다 (결과는 loadKeyByUid 캐시).
        private string _ResolveReferenceLoadKey(AudioCatalogSO.Entry entry) {
            string loadKey = entry.ClipReference != null ? entry.ClipReference.ToAssetKey() : string.Empty;
            if (loadKey.Length > 0) return loadKey;

            HLogger.Error(
                $"[AudioClipRepository] Clip reference is empty or invalid, so the entry is skipped. uid={entry.Uid}. " +
                "Search the catalog again in SoundToolsWindow > Catalog Generator to refill the reference.");
            return string.Empty;
        }

        private bool _TryNormalizeAddress(string address, out string loadKey) {
            loadKey = string.IsNullOrWhiteSpace(address) ? string.Empty : address.Trim();
            if (loadKey.Length > 0) return true;

            HLogger.Error("[AudioClipRepository] Address is empty. Pass the Addressables address (or the Resources path in Resources mode).");
            return false;
        }

        private IAssetSource<string, AudioClip> _CreateDefaultProvider(AssetLoadMode loadMode) {
            return loadMode switch {
                AssetLoadMode.Resources => AssetProviderFactory.CreateResources<AudioClip>(string.Empty),
                AssetLoadMode.Addressable => AssetProviderFactory.CreateAddressable<AudioClip>(),
                _ => null
            };
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =========================================================
 *  Dev Log
 * =========================================================
 * @Jason - PKH
 * 주요 기능 ::
 * 1. uid 와 catalog 를 실제 load key 로 해석합니다.
 * 2. catalog 단위 preload와 release를 제공합니다.
 * 3. owner 기준 release를 provider에 위임합니다.
 *
 * 사용법 ::
 * 1. loadMode와 catalogRegistry를 넘겨 생성합니다.
 * 2. 사용 전 PrewarmTokenAsync(uid) 또는 PrewarmCatalogAsync를 호출합니다.
 * 3. 해제는 Release, ReleaseCatalog, ReleaseAll로 수행합니다.
 *
 * 이벤트 ::
 * 1. catalog preload 시 registry 등록이 함께 일어납니다.
 * 2. release 시 provider와 cache에 정리 요청을 전달합니다.
 *
 * 기타 ::
 * 1. 주소 (string) 진입점은 카탈로그와 무관한 일반 이름 로드 경로입니다.
 * 2. 실제 source 호출은 AssetProvider가 담당합니다.
 * =========================================================
 * @Jason - PKH 2026.12.10 클립 참조 GUID 로 로드, token 해석 제거
 *
 * # 변경
 * - Addressable 모드 uid 키는 엔트리 클립 참조의 GUID (ToAssetKey) 다. Resources 모드 키는 엔트리 path 그대로다.
 * - uid 키는 처음 해석할 때 한 번만 검사해 loadKeyByUid 에 캐시한다. 참조가 비었으면 오류를 한 번 남기고 빈 키를 캐시한다.
 * - PrewarmCatalogAsync 는 등록 뒤 엔트리마다 같은 캐시로 키를 얻어 로드한다. ReleaseCatalog 도 같은 캐시로 키를 얻는다.
 * - token 진입점 (TryGet · GetOrLoadAsync · PrewarmTokenAsync · Release 의 string 오버로드) 과 token -> 카탈로그 해석을 지웠다.
 * - 카탈로그와 무관한 주소 진입점 TryGetByAddress · GetOrLoadByAddressAsync · PrewarmAddressAsync · ReleaseByAddress 를 두었다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-10): 카탈로그는 AssetReference 로 클립을 가리키고 token 문자열은 없앤다. 이름 (주소) 로드는 일반 경로로 남긴다.
 * - 재생마다 Guid 파싱을 하지 않도록 검증을 캐시 생성 시점 한 번으로 모았다.
 *
 * # 주의
 * - 같은 클립을 uid 와 주소로 각각 부르면 서로 다른 키 (GUID / 주소) 로 점유된다.
 * - 빈 키 캐시는 ReleaseCatalog · ReleaseAll 때 지워진다. 그 전에는 같은 uid 를 다시 검사하지 않는다.
 *
 * =========================================================
 * @Jason - PKH 2026.08.07 IsDisposed/OwnsAssetProvider 진단 프로퍼티 추가 (케이스 리포트 07 TST-2)
 *
 * # 변경
 * - `disposed` / `ownsAssetProvider` 필드를 읽기 전용으로 노출하는
 *   `public bool IsDisposed` / `public bool OwnsAssetProvider` 프로퍼티 신설
 *
 * # 이유
 * - COR-1(주입받은 공유 provider 에 `ReleaseAll`)의 분기(`ownsAssetProvider`)를 테스트가
 *   생성자 인자로만 추론해야 했다. 둘 다 private 이라 관측 수단이 없었다
 * - 상태를 바꾸지 않는 읽기 전용이라 `Dispose()` 의 기존 분기 로직에는 영향이 없다
 * =========================================================
 */
#endif
