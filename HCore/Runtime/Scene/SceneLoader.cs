#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 유니티 씬 전환 커스텀 스크립트입니다.
 * 
 * 1. 비동기 로드/제거/재로딩 시스템 제공
 * 2. 각 씬로드/언로드 시퀀스에 초기화/소멸 단계 액션처리를 제공
 * 3. 필요에 따라, 로딩씬 호출
 * 4. 카탈로그 항목이 Addressable 이면 어드레서블 주소로 로드 (빌드 제외 / 원격 콘텐츠). 이름 기반 API 도 카탈로그를 거쳐 같은 경로를 탑니다
 *    카탈로그에 없는 씬 이름은 오류입니다. 빌드 목록으로 우회하지 않습니다
 *    Addressables 패키지가 있을 때만 컴파일됩니다 (HCUP_ADDRESSABLES). 없으면 Addressable 항목은 에러 로그 후 실패합니다
 * 5. 어드레서블 씬의 다운로드 크기 확인과 미리 받기 (GetDownloadSizeAsync / DownloadSceneAsync). 씬은 로드하지 않습니다
 * + 로딩씬 종료 여부는 목표 씬 호출 후, 해당 씬 초기화가 끝나는 시점을 개발자가 결정하여 종료해야 합니다.
 * =========================================================
 */
#endif

using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using HDiagnosis.Logger;
#if HCUP_ADDRESSABLES
using System.Collections.Generic;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;
using UnityEngine.ResourceManagement.ResourceProviders;
#endif

namespace HCore.Scene {
    public static class SceneLoader {
        #region Nested
        // 씬을 어디서 로드할지 담는다. AddressKey 가 null 이면 빌드 목록 씬이다.
        private readonly struct SceneLocation {
            public readonly string SceneName;
            public readonly string AddressKey;

            public bool IsAddressable => AddressKey != null;

            SceneLocation(string sceneName, string addressKey) {
                SceneName = sceneName;
                AddressKey = addressKey;
            }

            public static SceneLocation FromBuildSettings(string sceneName) => new(sceneName, null);

            public static SceneLocation FromRef(SceneRef sceneRef)
                => sceneRef.IsAddressable ? new(sceneRef.SceneName, sceneRef.AddressKey) : FromBuildSettings(sceneRef.SceneName);

            public bool HasSameSource(SceneLocation other) => AddressKey == other.AddressKey;
        }

        private static class SceneLoaderCore {
            public static async UniTask<bool> LoadSceneAsync(
                SceneLocation target,
                LoadSceneMode mode,
                Action<float> onProgress,
                Action onComplete,
                SceneLocation? loadingScene) {
                if (loadingScene.HasValue) {
                    if (mode != LoadSceneMode.Single) {
                        // 종전에는 조용히 무시됐다 - 호출자가 로딩 화면을 요청한 사실을 알린다.
                        HLogger.Warning($"[SceneLoader] loadingScene '{loadingScene.Value.SceneName}' ignored: supported only with LoadSceneMode.Single.");
                    }
                    else if (!await _LoadAsync(loadingScene.Value, LoadSceneMode.Single, null)) {
                        return false;
                    }
                }

                if (!await _LoadAsync(target, mode, onProgress)) return false;

                onComplete?.Invoke();
                return true;
            }

            private static UniTask<bool> _LoadAsync(SceneLocation location, LoadSceneMode mode, Action<float> onProgress) {
                if (!location.IsAddressable) return _LoadBuildSettingsSceneAsync(location.SceneName, mode, onProgress);
#if HCUP_ADDRESSABLES
                return _LoadAddressableSceneAsync(location, mode, onProgress);
#else
                _ReportAddressablesMissing(location.AddressKey);
                return UniTask.FromResult(false);
#endif
            }

            private static async UniTask<bool> _LoadBuildSettingsSceneAsync(string sceneName, LoadSceneMode mode, Action<float> onProgress) {
                // 빌드 세팅 미등록 씬이면 Unity 는 자체 오류만 남기고 null 을 반환한다.
                var asyncOp = SceneManager.LoadSceneAsync(sceneName, mode);
                if (asyncOp == null) {
                    HLogger.Error($"[SceneLoader] Scene '{sceneName}' could not be loaded. Check Build Settings.");
                    return false;
                }
                asyncOp.allowSceneActivation = false;

                // onProgress 는 사용자 코드다. 예외가 이 구간을 빠져나가면 allowSceneActivation 이
                // false 로 남아 이후 모든 씬 전환이 영구 정지한다 - finally 로 활성화를 보장한다.
                try {
                    float lastReported = PROGRESS_NOT_REPORTED;
                    while (asyncOp.progress < SCENE_ACTIVATION_READY_PROGRESS) {
                        float progress = asyncOp.progress;
                        // 0.9 스톨 구간에서 값이 변하지 않아도 매 프레임 호출되던 것을 억제한다.
                        if (progress != lastReported) {
                            lastReported = progress;
                            onProgress?.Invoke(progress);
                        }
                        await UniTask.Yield();
                    }
                    onProgress?.Invoke(PROGRESS_COMPLETE);
                }
                finally {
                    asyncOp.allowSceneActivation = true;
                }

                await asyncOp.ToUniTask();
                return true;
            }

#if HCUP_ADDRESSABLES
            // 활성화 대기 씬은 이후 비동기 로드를 모두 막는다. onProgress 예외로 빠져나가도 finally 에서 완료를 기다려 활성화한다.
            private static async UniTask<bool> _LoadAddressableSceneAsync(SceneLocation location, LoadSceneMode mode, Action<float> onProgress) {
                AsyncOperationHandle<SceneInstance> handle = Addressables.LoadSceneAsync(location.AddressKey, mode, activateOnLoad: false);
                bool isActivated;
                try {
                    await _WaitAddressableOperationAsync(handle, location.AddressKey, onProgress);
                }
                finally {
                    isActivated = await _ActivateAddressableSceneAsync(handle, location);
                }
                return isActivated;
            }

            private static async UniTask<bool> _ActivateAddressableSceneAsync(AsyncOperationHandle<SceneInstance> handle, SceneLocation location) {
                while (!handle.IsDone) await UniTask.Yield();

                if (handle.Status != AsyncOperationStatus.Succeeded) {
                    HLogger.Error(
                        $"[SceneLoader] Addressable scene '{location.AddressKey}' could not be loaded: {_DescribeException(handle.OperationException)}. " +
                        $"Check the address in the scene catalog and that the scene's Addressables content is built and reachable.");
                    Addressables.Release(handle);
                    return false;
                }

                await handle.Result.ActivateAsync();
                _ValidateLoadedSceneName(handle.Result.Scene.name, location);
                return true;
            }

            // 활성 씬 지정 / 언로드 / 전환 간선 조회는 카탈로그 이름을 쓴다. 주소가 다른 씬을 가리키면 그 경로가 모두 실패한다.
            private static void _ValidateLoadedSceneName(string loadedSceneName, SceneLocation location) {
                if (loadedSceneName == location.SceneName) return;

                HLogger.Error(
                    $"[SceneLoader] Address '{location.AddressKey}' loaded scene '{loadedSceneName}', but the catalog expects '{location.SceneName}'. " +
                    $"Active scene selection, unload and active scene key lookup use the catalog name and will fail. Point the address and the SceneAsset at the same scene.");
            }
#endif

            public static async UniTask<bool> UnloadSceneAsync(
                string sceneName,
                Action<float> onProgress,
                Action onComplete) {
                // 어드레서블 씬도 이름으로 내린다. 기본 해제 모드의 핸들은 Addressables 가 sceneUnloaded 에서 해제한다.
                if (!SceneManager.GetSceneByName(sceneName).isLoaded) {
                    HLogger.Error($"[SceneLoader] Scene '{sceneName}' is not loaded.");
                    return false;
                }

                var unloadOp = SceneManager.UnloadSceneAsync(sceneName);
                if (unloadOp == null) {
                    HLogger.Error($"[SceneLoader] Scene '{sceneName}' could not be unloaded (last remaining scene?).");
                    return false;
                }

                while (!unloadOp.isDone) {
                    onProgress?.Invoke(unloadOp.progress);
                    await UniTask.Yield();
                }

                onComplete?.Invoke();
                return true;
            }
        }
        #endregion

        #region Const
        const float PROGRESS_NOT_REPORTED = -1f;
        const float PROGRESS_COMPLETE = 1f;
        const long NO_DOWNLOAD_BYTES = 0;
        // Unity 씬 로드는 allowSceneActivation 이 false 면 이 값에서 멈춘다.
        const float SCENE_ACTIVATION_READY_PROGRESS = 0.9f;
#if HCUP_ADDRESSABLES
        const float ADDRESSABLE_STALL_WARNING_SECONDS = 10f;
#endif
        #endregion

        #region Fields
        #region Scene Catalog
        static bool isInitialized;
        static SceneCatalogSO baseCatalog;
        static SceneCatalogSO overrideCatalog;

        public static bool IsInitialized => isInitialized;
        public static SceneCatalogSO BaseCatalog => baseCatalog;
        public static SceneCatalogSO OverrideCatalog => overrideCatalog;

        // 카탈로그가 초기화되거나 교체될 때마다 오른다. 씬 이름 -> 키 캐시를 무효화하는 기준이다.
        static int catalogVersion;
        public static int CatalogVersion => catalogVersion;
        #endregion

        #region Clean Up Events
        public static event Action OnSceneLoaded;
        public static event Action OnSceneUnloaded;
        #endregion

        #region Loading Progress
        public static float LoadProgress { get; private set; }
        #endregion

        #region In-Flight Guard
        // 정적 LoadProgress 와 Unity 의 씬 활성화는 동시 로드를 표현할 수 없다.
        // 두 번째 요청을 거부해 두 로드가 겹치는 것을 막는다 (재진입 포함).
        static bool isLoading;
        public static bool IsLoading => isLoading;
        #endregion
        #endregion

        #region Init
        public static void Initialize(SceneCatalogSO baseRef, SceneCatalogSO overrideRef = null) {
            // Assert 는 릴리즈 빌드에서 통째로 제거된다 - 방어는 런타임 검사로 유지한다.
            // 씬 재로드로 매니저가 교체되면 새 카탈로그로 재초기화되어야 한다.
            // 종전에는 첫 호출만 살아남아 새 씬의 카탈로그가 조용히 무시됐다.
            if (isInitialized && !ReferenceEquals(baseCatalog, baseRef)) {
                HLogger.Warning(
                    $"[SceneLoader] Re-initializing with a different base catalog "
                    + $"('{(baseCatalog == null ? "null" : baseCatalog.name)}' -> '{(baseRef == null ? "null" : baseRef.name)}').");
            }
            if (baseRef == null) {
                HLogger.Throw(new ArgumentNullException(nameof(baseRef), "[SceneLoader] baseRef must not be null."));
                return;
            }
            baseCatalog = baseRef;
            overrideCatalog = overrideRef;
            isInitialized = true;
            catalogVersion++;
        }

        public static void SetOverrideCatalog(SceneCatalogSO overrideRef) {
            if (!isInitialized) {
                HLogger.Error("[SceneLoader] SetOverrideCatalog() called before Initialize(). Ignored.");
                return;
            }
            overrideCatalog = overrideRef;
            catalogVersion++;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void _ResetStatics() {
            baseCatalog = null;
            overrideCatalog = null;
            isInitialized = false;
            catalogVersion = 0;
            OnSceneLoaded = null;      // Domain Reload 비활성 시 이전 플레이의 구독 잔존 방지
            OnSceneUnloaded = null;
            LoadProgress = 0f;
            isLoading = false;
        }
        #endregion

        #region Scene Key API
        // 반환 bool = "요청이 실제로 수행되었는가". 종전에는 매핑 실패가 CompletedTask 로
        // 위장되어 호출자가 성공과 실패를 구분할 수 없었다.
        public static UniTask<bool> LoadSceneAsync(
            int key,
            LoadSceneMode mode = LoadSceneMode.Single,
            Action<float> onProgress = null,
            Action onComplete = null,
            int? loadingKey = null) {
            var sceneRef = _ResolveSceneRef(key);
            if (sceneRef == null) return UniTask.FromResult(false);   // 매핑 실패가 LoadSceneAsync(null) 로 진행되지 않도록 차단
            return _LoadSceneAsync(SceneLocation.FromRef(sceneRef), mode, onProgress, onComplete, _ResolveLoadingLocation(loadingKey));
        }

        public static UniTask<bool> UnloadSceneAsync(
            int key,
            Action<float> onProgress = null,
            Action onComplete = null) {
            var sceneRef = _ResolveSceneRef(key);
            if (sceneRef == null) return UniTask.FromResult(false);
            return UnloadSceneAsync(sceneRef.SceneName, onProgress, onComplete);
        }

        public static UniTask<bool> ReloadActiveSceneAsync(
            Action<float> onProgress = null,
            Action onComplete = null,
            int? loadingKey = null)
            => _ReloadActiveSceneAsync(onProgress, onComplete, _ResolveLoadingLocation(loadingKey));
        #endregion

        #region String API
        /// <summary> 씬 이름으로 로드합니다. 카탈로그 항목의 위치(빌드 목록 / 어드레서블 주소)로 로드하고, 카탈로그에 없는 이름은 오류 후 false 입니다. </summary>
        public static UniTask<bool> LoadSceneAsync(
            string sceneName,
            LoadSceneMode mode = LoadSceneMode.Single,
            Action<float> onProgress = null,
            Action onComplete = null,
            string loadingScene = null) {
            SceneLocation? target = _LocateByName(sceneName);
            if (!target.HasValue) return UniTask.FromResult(false);
            if (!_TryLocateLoadingByName(loadingScene, out SceneLocation? loading)) return UniTask.FromResult(false);

            return _LoadSceneAsync(target.Value, mode, onProgress, onComplete, loading);
        }

        /// <summary> 씬 이름으로 언로드합니다. 카탈로그에 없는 이름은 오류 후 false 입니다. </summary>
        public static async UniTask<bool> UnloadSceneAsync(
            string sceneName,
            Action<float> onProgress = null,
            Action onComplete = null) {
            if (!_LocateByName(sceneName).HasValue) return false;

            var success = await SceneLoaderCore.UnloadSceneAsync(sceneName, onProgress, onComplete);
            if (success) _InvokeSafely(OnSceneUnloaded, nameof(OnSceneUnloaded));
            return success;
        }

        public static UniTask<bool> ReloadActiveSceneAsync(
            Action<float> onProgress = null,
            Action onComplete = null,
            string loadingScene = null) {
            if (!_TryLocateLoadingByName(loadingScene, out SceneLocation? loading)) return UniTask.FromResult(false);

            return _ReloadActiveSceneAsync(onProgress, onComplete, loading);
        }
        #endregion

        #region Scene Key Resolve
        /// <summary> 씬 키를 씬 이름으로 바꿉니다 (Override -> Base). 실패 원인은 로그로 남깁니다. </summary>
        public static bool TryResolveSceneName(int key, out string sceneName) {
            sceneName = _ResolveSceneRef(key)?.SceneName;
            return sceneName != null;
        }

        /// <summary> 씬 키를 SceneRef 로 바꿉니다 (Override -> Base). 로드 경로 확인용입니다. 실패 원인은 로그로 남깁니다. </summary>
        public static bool TryResolveSceneRef(int key, out SceneRef sceneRef) {
            sceneRef = _ResolveSceneRef(key);
            return sceneRef != null;
        }

        /// <summary>
        /// 씬 키의 씬을 지금 로드할 수 있는지 확인합니다. 빌드 목록 씬은 목록 포함 여부, 어드레서블 씬은 주소 등록 여부를 봅니다.
        /// 전환 잠금을 건 뒤 로드 전에 부르는 사전 검사용입니다. 실패 원인은 로그로 남깁니다.
        /// </summary>
        public static UniTask<bool> CanLoadSceneAsync(int key) {
            var sceneRef = _ResolveSceneRef(key);
            if (sceneRef == null) return UniTask.FromResult(false);
            if (sceneRef.IsAddressable) return _HasAddressableSceneAsync(sceneRef.AddressKey);
            if (Application.CanStreamedLevelBeLoaded(sceneRef.SceneName)) return UniTask.FromResult(true);

            HLogger.Error($"[SceneLoader] Scene '{sceneRef.SceneName}' ({key}) is not in the build settings. Add it to the build profile scene list, or set the catalog entry to Addressable.");
            return UniTask.FromResult(false);
        }

        /// <summary> 씬 이름을 씬 키로 바꿉니다 (Override -> Base). 카탈로그에 없는 씬은 false 이며 로그를 남기지 않습니다. </summary>
        public static bool TryResolveSceneKey(string sceneName, out int key) {
            key = default;
            if (BaseCatalog == null) return false;
            if (OverrideCatalog != null && OverrideCatalog.TryResolveKey(sceneName, out key)) return true;

            return BaseCatalog.TryResolveKey(sceneName, out key);
        }
        #endregion

        #region Download API
        /// <summary>
        /// 씬 키의 씬을 로드하기 전에 받아야 할 바이트 수를 돌려줍니다. 빌드 목록 씬과 이미 캐시된 번들은 0 입니다.
        /// 확인에 실패하면 null 이며 원인은 로그로 남깁니다.
        /// </summary>
        public static UniTask<long?> GetDownloadSizeAsync(int key) {
            var sceneRef = _ResolveSceneRef(key);
            if (sceneRef == null) return UniTask.FromResult<long?>(null);
            if (!sceneRef.IsAddressable) return UniTask.FromResult<long?>(NO_DOWNLOAD_BYTES);

            return _GetAddressableDownloadSizeAsync(sceneRef.AddressKey);
        }

        /// <summary>
        /// 씬 키의 씬이 쓰는 번들을 미리 받아 캐시에 둡니다. 씬은 로드하지 않고, 받은 번들은 메모리에서 해제합니다.
        /// 씬 로드 잠금을 쓰지 않으므로 다른 씬에 머무는 동안 받을 수 있습니다. 빌드 목록 씬은 받을 것이 없어 바로 true 입니다.
        /// </summary>
        public static UniTask<bool> DownloadSceneAsync(int key, Action<float> onProgress = null) {
            var sceneRef = _ResolveSceneRef(key);
            if (sceneRef == null) return UniTask.FromResult(false);
            if (!sceneRef.IsAddressable) {
                onProgress?.Invoke(PROGRESS_COMPLETE);
                return UniTask.FromResult(true);
            }

            return _DownloadAddressableSceneAsync(sceneRef.AddressKey, onProgress);
        }
        #endregion

        #region Private - Load
        private static UniTask<bool> _ReloadActiveSceneAsync(
            Action<float> onProgress,
            Action onComplete,
            SceneLocation? loadingScene) {
            // in-flight 가드보다 timeScale 보정이 먼저 실행되면, 거부될 요청도 배속을 초기화해 버린다.
            // LoadSceneAsync 내부의 isLoading 검사와 별개로 여기서도 먼저 확인한다.
            if (isLoading) {
                HLogger.Error("[SceneLoader] ReloadActiveSceneAsync() rejected: another load is already in flight.");
                return UniTask.FromResult(false);
            }

            SceneLocation? active = _LocateByName(SceneManager.GetActiveScene().name);
            if (!active.HasValue) return UniTask.FromResult(false);

            // 종전에는 1 미만만 보정해 배속(>1) 상태가 새 씬으로 이월됐다. 재로드는 항상 등속에서 시작한다.
            Time.timeScale = 1f;
            return _LoadSceneAsync(active.Value, LoadSceneMode.Single, onProgress, onComplete, loadingScene);
        }

        private static async UniTask<bool> _LoadSceneAsync(
            SceneLocation target,
            LoadSceneMode mode,
            Action<float> onProgress,
            Action onComplete,
            SceneLocation? loadingScene) {
            if (isLoading) {
                HLogger.Error($"[SceneLoader] LoadSceneAsync('{target.SceneName}') rejected: another load is already in flight.");
                return false;
            }
            isLoading = true;

            bool success;
            try {
                success = await SceneLoaderCore.LoadSceneAsync(
                    target,
                    mode,
                    progress => {
                        LoadProgress = progress;
                        onProgress?.Invoke(progress);
                    },
                    onComplete,
                    loadingScene);
            }
            finally {
                // 완료 후에도 1f 로 고착되던 것을 유휴 상태로 되돌린다.
                LoadProgress = 0f;
                isLoading = false;
            }

            if (success) _InvokeSafely(OnSceneLoaded, nameof(OnSceneLoaded));
            return success;
        }
        #endregion

        #region Private
        // 멀티캐스트 델리게이트는 구독자 하나가 던지면 뒤 구독자를 호출하지 않는다.
        // 정리(clean-up) 성격의 이벤트에서 "일부만 정리되고 중단" 은 최악의 반쪽 상태다.
        private static void _InvokeSafely(Action handlers, string eventName) {
            if (handlers == null) return;
            foreach (Action handler in handlers.GetInvocationList()) {
                try {
                    handler();
                }
                catch (Exception e) {
                    HLogger.Error($"[SceneLoader] {eventName} subscriber threw: {e}");
                }
            }
        }

        // 카탈로그에 없는 이름은 오류다. 빌드 목록으로 우회하면 카탈로그 등록 누락이 조용히 숨는다.
        private static SceneLocation? _LocateByName(string sceneName) {
            if (BaseCatalog == null) {
                HLogger.Error($"[SceneLoader] BaseCatalog must be assigned before using scene '{sceneName}'. Call SceneLoader.Initialize with the scene catalog first.");
                return null;
            }

            bool hasBase = BaseCatalog.TryResolveRefByName(sceneName, out SceneRef baseRef);
            if (OverrideCatalog != null && OverrideCatalog.TryResolveRefByName(sceneName, out SceneRef overrideRef)) {
                SceneLocation overrideLocation = SceneLocation.FromRef(overrideRef);
                if (hasBase) _ReportLocationConflict(sceneName, overrideLocation, SceneLocation.FromRef(baseRef));
                return overrideLocation;
            }
            if (hasBase) return SceneLocation.FromRef(baseRef);

            HLogger.Error($"[SceneLoader] Scene '{sceneName}' is not registered in the scene catalogs. Register it in the catalog before using it by name.");
            return null;
        }

        // 로딩씬 이름이 없으면 로딩씬 없이 진행한다. 이름이 있는데 카탈로그에 없으면 요청 전체를 실패시킨다.
        private static bool _TryLocateLoadingByName(string loadingScene, out SceneLocation? location) {
            location = null;
            if (string.IsNullOrEmpty(loadingScene)) return true;

            location = _LocateByName(loadingScene);
            return location.HasValue;
        }

        // 키 경로는 Override 에 키가 없으면 Base 를 쓰고, 이름 경로는 Override 에 이름이 있으면 Override 를 쓴다.
        // 두 카탈로그가 같은 씬을 다른 경로로 적으면 두 경로의 선택이 갈릴 수 있어 알린다.
        private static void _ReportLocationConflict(string sceneName, SceneLocation overrideLocation, SceneLocation baseLocation) {
            if (overrideLocation.HasSameSource(baseLocation)) return;

            HLogger.Error(
                $"[SceneLoader] Scene '{sceneName}' has different sources in the override and base catalogs " +
                $"(override: '{overrideLocation.AddressKey ?? "BuildSettings"}', base: '{baseLocation.AddressKey ?? "BuildSettings"}'). " +
                $"Name based loads use the override entry. Give the scene the same source in both catalogs.");
        }

        // 로딩씬 해석 실패를 무시하고 진행하면 로딩 화면 없이 전환되어 원인 추적이 어렵다. 경고 후 로딩씬 없이 진행한다.
        private static SceneLocation? _ResolveLoadingLocation(int? loadingKey) {
            if (!loadingKey.HasValue) return null;

            var loadingRef = _ResolveSceneRef(loadingKey.Value);
            if (loadingRef != null) return SceneLocation.FromRef(loadingRef);

            HLogger.Warning($"[SceneLoader] loadingKey '{loadingKey.Value}' is not mapped. Proceeding without a loading scene.");
            return null;
        }

        private static SceneRef _ResolveSceneRef(int key) {
            // 프로젝트 표준 API(씬 키)를 쓰려면, BaseCatalog는 "반드시" 있어야 정상 플로우가 성립함.
            if (BaseCatalog == null) {
                HLogger.Error("[SceneLoader] BaseCatalog must be assigned before using scene key APIs.");
                return null;
            }

            if (OverrideCatalog != null && OverrideCatalog.TryResolveRef(key, out var overrideRef))
                return overrideRef;

            if (BaseCatalog.TryResolveRef(key, out var baseRef))
                return baseRef;

            HLogger.Error($"[SceneLoader] Scene key '{key}' is not mapped in catalogs.");
            return null;
        }
#if HCUP_ADDRESSABLES
        // 주소가 없으면 실패가 아니라 빈 목록으로 성공한다. 목록 개수로 판정한다.
        private static async UniTask<bool> _HasAddressableSceneAsync(string addressKey) {
            AsyncOperationHandle<IList<IResourceLocation>> handle = Addressables.LoadResourceLocationsAsync(addressKey, typeof(SceneInstance));
            while (!handle.IsDone) await UniTask.Yield();

            bool isSucceeded = handle.Status == AsyncOperationStatus.Succeeded;
            bool hasLocation = isSucceeded && handle.Result.Count > 0;
            if (!isSucceeded) {
                HLogger.Error(
                    $"[SceneLoader] Addressable scene '{addressKey}' could not be checked: {_DescribeException(handle.OperationException)}. " +
                    $"Check that Addressables can initialize and its content catalog is reachable.");
            }
            else if (!hasLocation) {
                HLogger.Error($"[SceneLoader] No Addressable scene is registered at address '{addressKey}'. Check the address in the scene catalog against the scene's Addressables group entry.");
            }
            Addressables.Release(handle);
            return hasLocation;
        }

        private static async UniTask<long?> _GetAddressableDownloadSizeAsync(string addressKey) {
            AsyncOperationHandle<long> handle = Addressables.GetDownloadSizeAsync(addressKey);
            while (!handle.IsDone) await UniTask.Yield();

            long? downloadBytes = handle.Status == AsyncOperationStatus.Succeeded ? handle.Result : null;
            if (downloadBytes == null) {
                HLogger.Error(
                    $"[SceneLoader] Download size of Addressable scene '{addressKey}' could not be checked: {_DescribeException(handle.OperationException)}. " +
                    $"Check the address in the scene catalog and that the Addressables content catalog is reachable.");
            }
            Addressables.Release(handle);
            return downloadBytes;
        }

        // autoReleaseHandle 를 끄고 상태를 읽은 뒤 직접 해제한다. 원격 번들 캐시(기본 켜짐) 가 있으면 해제해도 받은 번들은 디스크에 남는다.
        // onProgress 예외로 빠져나가도 진행 중인 핸들을 해제하지 않도록 finally 에서 완료를 기다린다.
        private static async UniTask<bool> _DownloadAddressableSceneAsync(string addressKey, Action<float> onProgress) {
            AsyncOperationHandle handle = Addressables.DownloadDependenciesAsync(addressKey, autoReleaseHandle: false);
            bool isSucceeded;
            try {
                await _WaitAddressableOperationAsync(handle, addressKey, onProgress);
            }
            finally {
                while (!handle.IsDone) await UniTask.Yield();

                isSucceeded = handle.Status == AsyncOperationStatus.Succeeded;
                if (!isSucceeded) {
                    HLogger.Error(
                        $"[SceneLoader] Download of Addressable scene '{addressKey}' failed: {_DescribeException(handle.OperationException)}. " +
                        $"Check the network, the remote load path of the scene's Addressables group, and that the content is built and uploaded.");
                }
                Addressables.Release(handle);
            }
            return isSucceeded;
        }

        // 진행률은 원격 번들 다운로드를 포함한다. Addressables 작업은 취소할 수 없어 멈춤은 경고만 반복한다.
        // 중도 포기하면 늦게 끝난 씬 로드가 활성화 대기로 남아 이후 로드를 막거나 Single 이면 현재 씬을 파괴한다.
        private static async UniTask _WaitAddressableOperationAsync(AsyncOperationHandle handle, string addressKey, Action<float> onProgress) {
            float lastReported = PROGRESS_NOT_REPORTED;
            float lastProgressTime = Time.realtimeSinceStartup;
            while (!handle.IsDone) {
                float progress = handle.PercentComplete;
                float now = Time.realtimeSinceStartup;
                if (progress != lastReported) {
                    lastReported = progress;
                    lastProgressTime = now;
                    onProgress?.Invoke(progress);
                }
                else if (now - lastProgressTime >= ADDRESSABLE_STALL_WARNING_SECONDS) {
                    lastProgressTime = now;
                    HLogger.Warning(
                        $"[SceneLoader] Addressable operation for '{addressKey}' has made no progress for {ADDRESSABLE_STALL_WARNING_SECONDS}s at {progress:P0}. " +
                        $"It cannot be cancelled and ends only when Addressables completes or fails the request. Set Request Timeout on the scene's Addressables group (0 means no timeout) so stalled downloads fail.");
                }
                await UniTask.Yield();
            }
            if (handle.Status == AsyncOperationStatus.Succeeded) onProgress?.Invoke(PROGRESS_COMPLETE);
        }

        // 초기화 전 체인 로드는 래퍼 예외 메시지만 남긴다. 가장 안쪽 원인을 함께 적는다.
        private static string _DescribeException(Exception exception) {
            if (exception == null) return "no exception was reported";

            Exception rootCause = exception.GetBaseException();
            return ReferenceEquals(rootCause, exception) ? exception.Message : $"{exception.Message} (cause: {rootCause.Message})";
        }
#else
        private static UniTask<bool> _HasAddressableSceneAsync(string addressKey) {
            _ReportAddressablesMissing(addressKey);
            return UniTask.FromResult(false);
        }

        private static UniTask<long?> _GetAddressableDownloadSizeAsync(string addressKey) {
            _ReportAddressablesMissing(addressKey);
            return UniTask.FromResult<long?>(null);
        }

        private static UniTask<bool> _DownloadAddressableSceneAsync(string addressKey, Action<float> onProgress) {
            _ReportAddressablesMissing(addressKey);
            return UniTask.FromResult(false);
        }

        private static void _ReportAddressablesMissing(string addressKey) {
            HLogger.Error(
                $"[SceneLoader] Scene address '{addressKey}' is Addressable, but the Addressables package (com.unity.addressables) is not installed. " +
                $"Install the package or set the catalog entry to BuildSettings.");
        }
#endif
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.22 int 씬 키
 *
 * # 변경
 * - 키 API(로드 · 언로드 · 재로드 · 해석 · 다운로드)의 키 타입을 SceneKey 에서 int 로 바꿨다. 로그 문구의 SceneKey 를 scene key 로 바꿨다.
 *
 * # 이유
 * - 씬 키 목록은 프로젝트마다 다르다. 패키지가 열거형을 가지면 프로젝트가 패키지 파일을 고쳐야 한다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.22 옛 트랜지션 문구 정리
 *
 * # 변경
 * - 어드레서블 씬 이름 불일치 오류 문구의 "transition lookup" 을 "active scene key lookup" 으로, CanLoadSceneAsync summary 의 "연출 전" 을 "로드 전" 으로 바꿨다.
 *
 * # 이유
 * - 씬 전환 트랜지션 체계를 지웠다. 남은 문구가 없는 기능을 가리켰다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.22 카탈로그 밖 씬 이름의 빌드 목록 우회 제거
 *
 * # 변경
 * - _LocateByName 이 카탈로그가 없거나 이름이 카탈로그에 없으면 빌드 목록 씬으로 보던 두 분기를 오류 로그 + null 로 바꿨다.
 * - 이름 기반 LoadSceneAsync · ReloadActiveSceneAsync · UnloadSceneAsync 가 카탈로그에 없는 이름에서 false 를 돌려준다. 로딩씬 이름도 같다.
 * - 카탈로그에 빌드 목록 씬(BuildSettings)으로 등록된 항목은 그대로 빌드 목록에서 로드한다.
 *
 * # 이유
 * - 카탈로그에 없는 씬에 접근하는 것 자체가 오류다. 자동으로 우회하면 등록 누락이 숨어 이후 개발자를 헷갈리게 한다.
 *
 * # 주의
 * - 카탈로그에 없는 씬을 이름으로 다시 로드하거나 언로드하던 코드는 이제 실패한다. 오류 문구에 씬 이름이 남는다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 어드레서블 씬 미리 받기
 *
 * # 변경
 * - GetDownloadSizeAsync (남은 다운로드 바이트, 실패 시 null) 와 DownloadSceneAsync (의존 번들을 받아 캐시에 두고 해제) 를 추가했다.
 * - 멈춤 경고 루프를 _WaitAddressableOperationAsync 로 일반화해 씬 로드와 다운로드가 함께 쓴다.
 *
 * # 이유
 * - 원격 씬을 로드 시점에 처음 받으면 전환이 다운로드 시간만큼 늦어진다. 앞 씬에 머무는 동안 받아 둘 수 있어야 한다.
 *
 * # 주의
 * - 다운로드는 씬 로드 잠금(isLoading) 을 쓰지 않는다. 같은 번들을 받는 중에 씬을 로드하면 Addressables 가 같은 작업을 공유한다.
 * - 받은 번들이 디스크에 남는 것은 그룹의 원격 번들 캐시(UseAssetBundleCache, 기본 true) 가 켜져 있을 때다.
 * - 원격 카탈로그 갱신(CheckForCatalogUpdates / UpdateCatalogs) 은 이 클래스가 하지 않는다. 앱 시작 흐름에서 먼저 처리한다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 어드레서블 경로 점검 반영 (선택 의존, 사전 검사, 진단)
 *
 * # 변경
 * - 어드레서블 코드를 HCUP_ADDRESSABLES 로 감쌌다. 패키지가 없으면 Addressable 항목은 에러 로그 후 false 다.
 * - CanLoadSceneAsync 를 추가했다. 빌드 목록 포함 여부와 어드레서블 주소 등록 여부(LoadResourceLocationsAsync) 를 본다.
 * - 어드레서블 로드가 ADDRESSABLE_STALL_WARNING_SECONDS 동안 진행이 없으면 경고를 반복한다.
 * - 로드된 씬 이름이 카탈로그 이름과 다르면 에러를 남긴다. 실패 로그는 예외의 가장 안쪽 원인까지 적는다.
 * - 이름 조회에서 Override 와 Base 가 같은 씬을 다른 경로로 적으면 에러를 남긴다. 로딩 키는 이름을 거치지 않고 바로 경로로 바꾼다.
 * - 진행률 리터럴(-1, 0.9, 1) 을 상수로 뺐다.
 *
 * # 이유
 * - HCore 는 2026.08.07 에 Addressables 의존을 뺐다. 선택 기능 때문에 HCore 소비 어셈블리 전체가 패키지를 요구하면 안 된다.
 * - 사전 검사 없이 주소 오류가 Cover 뒤에 드러나면 화면이 덮인 채 멈춘다.
 * - 로딩 키를 이름으로 바꿨다가 다시 찾으면 다른 카탈로그 항목을 고를 수 있었다.
 *
 * # 주의
 * - 멈춘 로드를 코드에서 끊지 않는다. Addressables 로드는 취소 API 가 없고, 포기한 로드가 늦게 끝나면 활성화 대기로 남아 이후 로드를 막는다.
 *   중단은 어드레서블 그룹의 Request Timeout(기본 0 = 없음) 으로 실패시키는 것이 정본이다.
 * - 이름 충돌 검사는 이름 기반 로드 때마다 조회 두 번으로 한다. 일괄 검사는 하지 않는다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 어드레서블 씬 로드 경로 추가
 *
 * # 변경
 * - 로드 코어를 빌드 목록 로드와 어드레서블 로드 두 함수로 나눴다. 경로는 SceneLocation(이름 + 주소) 으로 정한다.
 * - 키 API 는 카탈로그 SceneRef 로, 이름 API 는 카탈로그 이름 조회로 경로를 정한다. 카탈로그에 없는 이름은 빌드 목록 씬이다.
 * - TryResolveSceneRef 를 추가했다. 씬 매니저의 사전 검사가 어드레서블 씬을 빌드 목록 검사에서 뺄 때 쓴다.
 *
 * # 이유
 * - 씬을 빌드에서 제외하고 원격(CDN) 콘텐츠로 받는 선택지가 필요하다. 재로드처럼 이름으로 들어오는 요청도 같은 경로를 타야 한다.
 *
 * # 주의
 * - 어드레서블 로드는 activateOnLoad false 로 0.9 에서 멈춘 뒤 ActivateAsync 로 활성화한다. 빌드 목록 경로의 allowSceneActivation 보장과 같은 규칙이다.
 * - 언로드는 이름으로 한다. 기본 해제 모드(ReleaseSceneWhenSceneUnloaded) 에서는 Addressables 가 sceneUnloaded 에서 핸들을 해제한다.
 * - 로드 실패 시 핸들을 Release 하고 false 를 반환한다. 원인은 OperationException 메시지로 남긴다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.02 CatalogVersion 추가
 *
 * # 변경
 * - Initialize / SetOverrideCatalog 마다 오르는 CatalogVersion 을 추가했다. 정적 리셋에서 0 으로 돌린다.
 *
 * # 이유
 * - 씬 매니저가 활성 씬 키를 캐시한다. 카탈로그가 바뀐 뒤 옛 키로 전환 간선을 찾지 않도록 캐시 기준에 넣는다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.02 SceneKey 해석 API 공개
 *
 * # 변경
 * - TryResolveSceneName (기존 _ResolveSceneName 래핑) 과 TryResolveSceneKey (카탈로그 역조회) 를 추가했다.
 *
 * # 이유
 * - 씬 매니저의 전환 경로가 활성 씬 키를 얻고, Additive 로드한 목적 씬을 활성 씬으로 지정하려면 이름 해석이 필요하다.
 *
 * # 주의
 * - TryResolveSceneKey 는 매핑되지 않은 씬에 로그를 남기지 않는다. 키를 모르는 씬은 트랜지션 없이 로드하는 정상 경로다.
 *
 * =============================================================================
 * @Jason - PKH 2026.08.07 ReloadActiveSceneAsync in-flight 순서 결함 수정
 *
 * # 수정
 * - ReloadActiveSceneAsync 가 in-flight 가드보다 먼저 Time.timeScale = 1f 를 실행해,
 *   요청이 거부되는 경우에도 배속이 초기화되던 결함을 수정. isLoading 검사를
 *   timeScale 보정보다 앞에 배치했다.
 *
 * =============================================================================
 */
#endif
