#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 프로젝트에서 사용하는 씬 관리 매니저의 베이스 클래스입니다.
 *
 * 특징 ::
 * - SingletonBehaviour 기반 씬 매니저
 * - SceneLoader 초기화 담당
 * - SceneKey 기반 씬 전환 API 제공
 * - 씬 전환 라우터가 연결되어 있으면 TransitSceneAsync 가 트랜지션과 함께 전환 (없으면 일반 로드)
 *
 * 추가 기능 ::
 * 개발 환경에서는 Dev Scene Catalog를 사용하여, 별도의 씬 레퍼런스를 사용할 수 있습니다.
 * =========================================================
 */
#endif

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.SceneManagement;
using HCore.Scene.Transition;
using HDiagnosis.Logger;
using HInspector;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace HCore.Scene {
    public class BaseSceneManager : SingletonBehaviour<BaseSceneManager>, ISceneControl {
        #region Fields
        [HTitle("Release Scene Reference")]
        [SerializeField]
        protected SceneCatalogSO releaseRef;

#if UNITY_EDITOR || DEBUG
        [HTitle("Dev Scene Reference")]
        [SerializeField]
        protected bool useDevRef;
        [HShowIf(nameof(useDevRef))]
        [SerializeField]
        protected SceneCatalogSO devRef;
#endif

        [HTitle("Scene Transition (Optional)")]
        [SerializeField]
        protected HSceneTransitionRouter transitionRouter;

        bool isTransiting;
        bool hasCachedActiveKey;
        int cachedActiveHandle;
        SceneKey cachedActiveKey;
        #endregion

        #region Properties
        public HSceneTransitionRouter TransitionRouter => transitionRouter;
        public bool IsTransiting => isTransiting;
        #endregion

        #region Protected - Unity Life Cycle
        protected override void Awake() {
            base.Awake();
            // base 가 중복 인스턴스를 Destroy 한 경우 초기화를 진행하지 않는다 (InitManager 와 동일 규약).
            if (instance != this) return;
#if UNITY_EDITOR || DEBUG
            if (useDevRef) Assert.IsNotNull(devRef, "[SceneManager] useDevRef is true but devRef is null.");
            SceneLoader.Initialize(releaseRef, useDevRef ? devRef : null);
#else
            SceneLoader.Initialize(releaseRef);
#endif
        }
        #endregion

        #region Public - Load Scene
        public virtual UniTask<bool> LoadSceneAsync(
            SceneKey key,
            LoadSceneMode mode = LoadSceneMode.Single,
            Action<float> onProgress = null,
            Action onComplete = null,
            SceneKey? loadingKey = null)
            => SceneLoader.LoadSceneAsync(key, mode, onProgress, onComplete, loadingKey);

        public virtual UniTask<bool> LoadSceneAsync(
            string sceneName,
            LoadSceneMode mode = LoadSceneMode.Single,
            Action<float> onProgress = null,
            Action onComplete = null,
            string loadingScene = null)
            => SceneLoader.LoadSceneAsync(sceneName, mode, onProgress, onComplete, loadingScene);
        #endregion

        #region Public - Reload Same Scene
        public virtual UniTask<bool> ReloadActiveSceneAsync(
            Action<float> onProgress = null,
            Action onComplete = null,
            SceneKey? loadingKey = null)
            => SceneLoader.ReloadActiveSceneAsync(onProgress, onComplete, loadingKey);

        public virtual UniTask<bool> ReloadActiveSceneAsync(
            Action<float> onProgress = null,
            Action onComplete = null,
            string loadingScene = null)
            => SceneLoader.ReloadActiveSceneAsync(onProgress, onComplete, loadingScene);
        #endregion

        #region Public - Unload Scene
        public virtual UniTask<bool> UnloadSceneAsync(
            SceneKey key,
            Action<float> onProgress = null,
            Action onComplete = null)
            => SceneLoader.UnloadSceneAsync(key, onProgress, onComplete);

        public virtual UniTask<bool> UnloadSceneAsync(
            string sceneName,
            Action<float> onProgress = null,
            Action onComplete = null)
            => SceneLoader.UnloadSceneAsync(sceneName, onProgress, onComplete);
        #endregion

        #region Public - Transit Scene
        /// <summary>
        /// 활성 씬에서 to 로 전환합니다. 라우터와 (활성 씬, to) 간선이 있으면 트랜지션 단계를 거치고, 없으면 일반 로드입니다.
        /// Additive 면 to 를 활성 씬으로 지정하고 트랜지션이 끝난 뒤 출발 씬만 언로드합니다.
        /// </summary>
        public virtual async UniTask<bool> TransitSceneAsync(SceneKey to, LoadSceneMode mode = LoadSceneMode.Single) {
            if (isTransiting) {
                HLogger.Error($"[SceneManager] TransitSceneAsync('{to}') rejected: another transit is in flight. Wait for the current transit to finish.");
                return false;
            }

            isTransiting = true;
            try {
                if (!_TryGetTransitionEdge(to, out HSceneTransitionEdge edge)) return await SceneLoader.LoadSceneAsync(to, mode);
                if (edge.UseLoadingScene) return await _TransitViaLoadingSceneAsync(edge, destroyCancellationToken);
                if (mode == LoadSceneMode.Additive) return await _TransitAdditiveAsync(edge, destroyCancellationToken);
                return await _TransitSingleAsync(edge, destroyCancellationToken);
            }
            finally {
                isTransiting = false;
            }
        }
        #endregion

        #region Private - Transit Route
        private async UniTask<bool> _TransitSingleAsync(HSceneTransitionEdge edge, CancellationToken ct) {
            await transitionRouter.RunStageAsync(edge, HSceneTransitionStageType.CoverBeforeLoad, ct);
            transitionRouter.ReportSkippedStage(edge, HSceneTransitionStageType.CoverAfterLoad, "a Single load destroys the departing scene.");
            if (!await SceneLoader.LoadSceneAsync(edge.To, LoadSceneMode.Single)) return false;

            await transitionRouter.RunStageAsync(edge, HSceneTransitionStageType.Reveal, ct);
            return true;
        }

        private async UniTask<bool> _TransitAdditiveAsync(HSceneTransitionEdge edge, CancellationToken ct) {
            UnityScene departingScene = SceneManager.GetActiveScene();
            await transitionRouter.RunStageAsync(edge, HSceneTransitionStageType.CoverBeforeLoad, ct);
            return await _LoadAdditiveAndRevealAsync(edge, departingScene, ct);
        }

        private async UniTask<bool> _TransitViaLoadingSceneAsync(HSceneTransitionEdge edge, CancellationToken ct) {
            UnityScene departingScene = SceneManager.GetActiveScene();
            await transitionRouter.RunStageAsync(edge, HSceneTransitionStageType.CoverBeforeLoad, ct);

            bool isLoadingSceneShown = transitionRouter.TryGetLoadingScene(out SceneKey loadingKey)
                && await SceneLoader.LoadSceneAsync(loadingKey, LoadSceneMode.Additive);
            if (!isLoadingSceneShown) {
                // 로더 씬 없이 출발 씬을 먼저 내리면 화면에 남는 씬이 없다. 직접 Additive 경로로 이어간다.
                HLogger.Error(
                    $"[SceneManager] Loading scene '{loadingKey}' could not be shown for ({edge.From} -> {edge.To}). " +
                    $"Falling back to a direct additive transit. Check the loading scene mapping in the catalog.");
                return await _LoadAdditiveAndRevealAsync(edge, departingScene, ct);
            }

            transitionRouter.ReportSkippedStage(edge, HSceneTransitionStageType.CoverAfterLoad, "the departing scene unloads before the destination loads on a loading scene route.");
            await SceneLoader.UnloadSceneAsync(departingScene.name);
            // 실패하면 로더 씬을 남긴다. 화면이 빈 채로 멈추는 것보다 원인 로그와 함께 로딩 화면에 머무는 편이 낫다.
            if (!await SceneLoader.LoadSceneAsync(edge.To, LoadSceneMode.Additive)) return false;

            _ActivateScene(edge.To);
            await SceneLoader.UnloadSceneAsync(loadingKey);
            await transitionRouter.RunStageAsync(edge, HSceneTransitionStageType.Reveal, ct);
            return true;
        }

        private async UniTask<bool> _LoadAdditiveAndRevealAsync(HSceneTransitionEdge edge, UnityScene departingScene, CancellationToken ct) {
            if (!await SceneLoader.LoadSceneAsync(edge.To, LoadSceneMode.Additive)) return false;

            _ActivateScene(edge.To);
            await UniTask.WhenAll(
                transitionRouter.RunStageAsync(edge, HSceneTransitionStageType.CoverAfterLoad, ct),
                transitionRouter.RunStageAsync(edge, HSceneTransitionStageType.Reveal, ct));
            return await SceneLoader.UnloadSceneAsync(departingScene.name);
        }
        #endregion

        #region Private - Transit Helper
        private bool _TryGetTransitionEdge(SceneKey to, out HSceneTransitionEdge edge) {
            edge = null;
            if (transitionRouter == null) return false;
            if (!_TryGetActiveSceneKey(out SceneKey from)) return false;

            return transitionRouter.TryGetEdge(from, to, out edge);
        }

        // 활성 씬이 바뀌지 않았으면 handle 정수 비교로 캐시를 쓴다. 바뀌었을 때만 카탈로그 역조회를 한다.
        private bool _TryGetActiveSceneKey(out SceneKey key) {
            UnityScene active = SceneManager.GetActiveScene();
            if (hasCachedActiveKey && active.handle == cachedActiveHandle) {
                key = cachedActiveKey;
                return true;
            }

            // 카탈로그에 없는 씬은 트랜지션 없이 로드하는 정상 경로라 로그를 남기지 않는다.
            if (!SceneLoader.TryResolveSceneKey(active.name, out key)) return false;

            hasCachedActiveKey = true;
            cachedActiveHandle = active.handle;
            cachedActiveKey = key;
            return true;
        }

        private void _ActivateScene(SceneKey key) {
            if (!SceneLoader.TryResolveSceneName(key, out string sceneName)) return;

            UnityScene scene = SceneManager.GetSceneByName(sceneName);
            if (scene.IsValid() && SceneManager.SetActiveScene(scene)) return;

            HLogger.Error(
                $"[SceneManager] Could not set '{sceneName}' as the active scene after an additive transit. " +
                $"Objects created from now on go to the previous active scene. Check that the scene finished loading.");
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.02 씬 전환 라우터 연결과 TransitSceneAsync 추가
 *
 * # 변경
 * - 선택 필드 transitionRouter 와 TransitSceneAsync(to, mode) 를 추가했다. 기존 Load / Reload / Unload API 는 그대로다.
 * - 경로를 Single / Additive / 로더 씬 경유 세 함수로 나눴다. 단계 실행과 대기는 라우터가, 로드 / 언로드 / 활성 씬 지정은 매니저가 맡는다.
 *
 * # 이유
 * - 트랜지션은 옵션이다. 라우터, SO, 간선, 활성 씬 키 중 하나라도 없으면 SceneLoader 일반 로드와 같다.
 * - 활성 씬 키는 Scene.handle 정수 비교로 캐시한다. 활성 씬이 바뀐 경우에만 카탈로그 역조회(문자열 키)를 한 번 한다.
 *
 * # 주의
 * - Single 로드는 출발 씬을 파괴하므로 CoverAfterLoad 단계는 요청하지 않고 경고한다. 로더 씬 경로도 같다.
 * - 로드는 SceneLoader 를 거치므로 그 전역 로드 잠금을 공유한다. 다른 로드가 진행 중이면 전환이 Cover 뒤에 실패할 수 있다.
 * - 로더 씬을 띄우지 못하면 직접 Additive 경로로 이어간다. 목적 씬 로드에 실패하면 로더 씬을 남기고 false 를 반환한다.
 *
 * =============================================================================
 */
#endif
