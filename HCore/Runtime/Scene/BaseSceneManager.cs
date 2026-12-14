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
        #region Const
        const string DONT_DESTROY_ON_LOAD_SCENE_NAME = "DontDestroyOnLoad";
        #endregion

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
        int cachedCatalogVersion;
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
            _ValidateTransitionSetup();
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
        /// 활성 씬에서 to 로 전환합니다. 전환이 끝나면 출발 씬은 내려갑니다 (Single 은 Unity 가, Additive 는 이 매니저가).
        /// 라우터와 (활성 씬, to) 간선이 있으면 트랜지션 단계를 거치고, 없어도 같은 결과로 로드합니다.
        /// _TryGetLoadingScene 이 로더 씬을 고르면 mode 와 무관하게 로더 씬 경로(Additive 약속)로 갑니다. 출발 씬을 남기는 로드는 LoadSceneAsync 를 씁니다.
        /// </summary>
        public virtual async UniTask<bool> TransitSceneAsync(SceneKey to, LoadSceneMode mode = LoadSceneMode.Single) {
            if (isTransiting) {
                HLogger.Error($"[SceneManager] TransitSceneAsync('{to}') rejected: another transit is in flight. Wait for the current transit to finish.");
                return false;
            }

            // 사전 검사가 비동기라 잠금을 먼저 건다. 검사 중에 들어온 두 번째 전환도 거부된다.
            isTransiting = true;
            try {
                if (!await _CanStartTransitAsync(to)) return false;

                HSceneTransitionEdge edge = _FindTransitionEdge(to);
                if (edge != null) transitionRouter.BeginPendingReveal(edge);
                if (_TryGetLoadingScene(to, edge, out SceneKey loadingKey)) return await _TransitViaLoadingSceneAsync(to, edge, loadingKey, destroyCancellationToken);
                if (mode == LoadSceneMode.Additive) return await _TransitAdditiveAsync(to, edge, destroyCancellationToken);
                return await _TransitSingleAsync(to, edge, destroyCancellationToken);
            }
            finally {
                isTransiting = false;
                if (transitionRouter != null) transitionRouter.EndPendingReveal();
            }
        }
        #endregion

        #region Protected - Loading Scene Hook
        /// <summary> 이 전환에 쓸 로더 씬을 고른다. false 면 로더 없이 전환한다. 기본: 간선의 useLoadingScene 과 전환 데이터의 전역 로더 키. </summary>
        protected virtual bool _TryGetLoadingScene(SceneKey to, HSceneTransitionEdge edge, out SceneKey loadingKey) {
            loadingKey = default;
            return edge != null && edge.UseLoadingScene && transitionRouter.TryGetLoadingScene(out loadingKey);
        }

        /// <summary> 로더 경로에서 목적 씬을 활성화한 뒤, 로더 씬을 내리기 전에 기다린다. 기본: 기다리지 않는다. </summary>
        protected virtual UniTask _WaitDestinationReadyAsync(SceneKey to, CancellationToken ct) => UniTask.CompletedTask;
        #endregion

        #region Private - Transit Route
        // edge 가 null 이면 트랜지션 없는 전환이다. 단계만 비고 로드 / 언로드 결과는 같다.
        private async UniTask<bool> _TransitSingleAsync(SceneKey to, HSceneTransitionEdge edge, CancellationToken ct) {
            await _RunStageAsync(edge, HSceneTransitionStageType.CoverBeforeLoad, ct);
            _ReportSkippedStage(edge, HSceneTransitionStageType.CoverAfterLoad, "a Single load destroys the departing scene.");
            if (!await SceneLoader.LoadSceneAsync(to, LoadSceneMode.Single)) return false;

            await _RunStageAsync(edge, HSceneTransitionStageType.Reveal, ct);
            return true;
        }

        private async UniTask<bool> _TransitAdditiveAsync(SceneKey to, HSceneTransitionEdge edge, CancellationToken ct) {
            UnityScene departingScene = SceneManager.GetActiveScene();
            await _RunStageAsync(edge, HSceneTransitionStageType.CoverBeforeLoad, ct);
            return await _LoadAdditiveAndRevealAsync(to, edge, departingScene, ct);
        }

        private async UniTask<bool> _TransitViaLoadingSceneAsync(SceneKey to, HSceneTransitionEdge edge, SceneKey loadingKey, CancellationToken ct) {
            UnityScene departingScene = SceneManager.GetActiveScene();
            await _RunStageAsync(edge, HSceneTransitionStageType.CoverBeforeLoad, ct);

            if (!await SceneLoader.LoadSceneAsync(loadingKey, LoadSceneMode.Additive)) {
                // 로더 씬 없이 출발 씬을 먼저 내리면 화면에 남는 씬이 없다. 직접 Additive 경로로 이어간다.
                HLogger.Error(
                    $"[SceneManager] Loading scene '{loadingKey}' could not be shown for ({departingScene.name} -> {to}). " +
                    $"Falling back to a direct additive transit. Check the loading scene mapping in the catalog.");
                return await _LoadAdditiveAndRevealAsync(to, edge, departingScene, ct);
            }

            _ReportSkippedStage(edge, HSceneTransitionStageType.CoverAfterLoad, "the departing scene unloads before the destination loads on a loading scene route.");
            await SceneLoader.UnloadSceneAsync(departingScene.name);
            // 실패하면 로더 씬을 남긴다. 화면이 빈 채로 멈추는 것보다 원인 로그와 함께 로딩 화면에 머무는 편이 낫다.
            if (!await SceneLoader.LoadSceneAsync(to, LoadSceneMode.Additive)) return false;

            _ActivateScene(to);
            await _WaitDestinationReadyAsync(to, ct);
            await SceneLoader.UnloadSceneAsync(loadingKey);
            await _RunStageAsync(edge, HSceneTransitionStageType.Reveal, ct);
            return true;
        }

        private async UniTask<bool> _LoadAdditiveAndRevealAsync(SceneKey to, HSceneTransitionEdge edge, UnityScene departingScene, CancellationToken ct) {
            if (!await SceneLoader.LoadSceneAsync(to, LoadSceneMode.Additive)) return false;

            _ActivateScene(to);
            await UniTask.WhenAll(
                _RunStageAsync(edge, HSceneTransitionStageType.CoverAfterLoad, ct),
                _RunStageAsync(edge, HSceneTransitionStageType.Reveal, ct));
            return await SceneLoader.UnloadSceneAsync(departingScene.name);
        }
        #endregion

        #region Private - Transit Helper
        // Cover 를 재생한 뒤 로드가 거부되면 화면이 덮인 채 멈춘다. 되돌릴 수 없는 연출 전에 로드 가능 여부를 먼저 본다.
        private async UniTask<bool> _CanStartTransitAsync(SceneKey to) {
            if (SceneLoader.IsLoading) {
                HLogger.Error($"[SceneManager] TransitSceneAsync('{to}') rejected: another scene load is in flight. Retry after it finishes.");
                return false;
            }
            // 빌드 목록 씬은 목록 포함 여부, 어드레서블 씬은 주소 등록 여부를 본다. 원인은 SceneLoader 가 남긴다.
            if (await SceneLoader.CanLoadSceneAsync(to)) return true;

            HLogger.Error($"[SceneManager] TransitSceneAsync('{to}') rejected before the cover stage. See the previous SceneLoader error for the cause.");
            return false;
        }

        private HSceneTransitionEdge _FindTransitionEdge(SceneKey to) {
            if (transitionRouter == null) return null;
            if (!_TryGetActiveSceneKey(out SceneKey from)) return null;

            return transitionRouter.TryGetEdge(from, to, out HSceneTransitionEdge edge) ? edge : null;
        }

        private UniTask _RunStageAsync(HSceneTransitionEdge edge, HSceneTransitionStageType stage, CancellationToken ct)
            => edge == null ? UniTask.CompletedTask : transitionRouter.RunStageAsync(edge, stage, ct);

        private void _ReportSkippedStage(HSceneTransitionEdge edge, HSceneTransitionStageType stage, string reason) {
            if (edge == null) return;

            transitionRouter.ReportSkippedStage(edge, stage, reason);
        }

        // 활성 씬과 카탈로그가 그대로면 정수 비교로 캐시를 쓴다. 바뀌었을 때만 카탈로그 역조회를 한다.
        private bool _TryGetActiveSceneKey(out SceneKey key) {
            UnityScene active = SceneManager.GetActiveScene();
            if (hasCachedActiveKey && active.handle == cachedActiveHandle && SceneLoader.CatalogVersion == cachedCatalogVersion) {
                key = cachedActiveKey;
                return true;
            }

            // 카탈로그에 없는 씬은 트랜지션 없이 로드하는 정상 경로라 로그를 남기지 않는다.
            if (!SceneLoader.TryResolveSceneKey(active.name, out key)) return false;

            hasCachedActiveKey = true;
            cachedActiveHandle = active.handle;
            cachedCatalogVersion = SceneLoader.CatalogVersion;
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

        // 라우터를 쓰는 매니저가 DDOL 이 아니면 Single 전환 중에 매니저와 라우터가 함께 파괴된다.
        private void _ValidateTransitionSetup() {
            if (transitionRouter == null || gameObject.scene.name == DONT_DESTROY_ON_LOAD_SCENE_NAME) return;

            HLogger.Error(
                $"[SceneManager] '{name}' has a transition router but is not DontDestroyOnLoad. " +
                $"A Single transit would destroy the manager mid-transit. Enable dontDestroyOnLoad on the scene manager.");
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.14 로더 씬 훅 2개
 *
 * # 변경
 * - protected virtual _TryGetLoadingScene (로더 씬 고르기) 와 _WaitDestinationReadyAsync (로더를 내리기 전 대기) 를 추가했다.
 * - 로더 경로가 간선 없이도 돌도록 목적 씬 키를 인자로 받는다. 기본 동작은 이전과 같다 (간선의 useLoadingScene, 대기 없음).
 *
 * # 이유
 * - 사용자 결정 (2026-12-14): 로딩 씬은 화면 전환 이펙트가 아니라 경로 문제다. 로더 선택과 대기는 파생 씬 매니저가 정한다. 전환 흐름 · 시작 검사 · IsTransiting 은 이 클래스 것을 그대로 쓴다.
 *
 * # 주의
 * - 대기 중에도 IsTransiting 은 true 다. 목적 씬이 준비 신호를 못 보내면 파생 클래스의 대기 상한까지 로더가 남는다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 전환 사전 검사를 SceneLoader.CanLoadSceneAsync 로 이관
 *
 * # 변경
 * - _CanStartTransit 을 _CanStartTransitAsync 로 바꿨다. 빌드 목록 / 어드레서블 주소 검사는 SceneLoader 가 한다.
 * - isTransiting 잠금을 사전 검사보다 먼저 건다.
 *
 * # 이유
 * - 바로 아래 항목은 어드레서블 씬의 검사를 통째로 건너뛰어 주소 오류가 Cover 뒤에 드러났다. 주소 등록 여부는 비동기로만 알 수 있다.
 * - 검사가 await 를 거치므로 잠금이 뒤에 있으면 검사 중 두 번째 전환이 들어올 수 있다.
 *
 * # 주의
 * - 주소가 등록돼 있어도 원격 다운로드 실패는 Cover 뒤 로드 시점에 드러난다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 어드레서블 씬 전환 사전 검사
 *
 * # 변경
 * - 카탈로그 항목이 Addressable 이면 빌드 목록 검사(CanStreamedLevelBeLoaded) 를 건너뛴다.
 *
 * # 이유
 * - 어드레서블 씬은 빌드 목록에 없어 검사가 항상 실패한다. 그대로 두면 어드레서블 씬으로는 전환할 수 없다.
 *
 * # 주의
 * - 주소 오류나 원격 콘텐츠 실패는 Cover 뒤 로드 시점에 드러난다. 화면이 덮인 채 false 가 반환될 수 있다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.02 Reveal 예정 기록 연결
 *
 * # 변경
 * - 간선을 찾으면 라우터에 Reveal 예정을 기록하고, 전환이 끝나면(성공 / 실패 / 취소) 지운다.
 *
 * # 이유
 * - 목적 씬 컨트롤러가 Awake 에서 예정 여부를 보고 덮인 시작 상태를 적용한다. 예정이 없으면 씬은 저작한 그대로 보인다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.02 전환 점검 반영 (결과 일관성, 사전 검사, 캐시 무효화)
 *
 * # 수정
 * - 간선이 없어도 같은 경로 함수를 탄다. 종전에는 간선이 없으면 일반 로드로 빠져, Additive 에서 출발 씬이
 *   데이터 유무에 따라 남거나 내려갔다. 트랜지션은 연출 옵션이므로 결과 씬 상태를 바꾸면 안 된다.
 * - Cover 전에 로드 진행 중 / 매핑 / 빌드 목록을 검사한다. Cover 뒤 로드 거부로 화면이 덮인 채 멈추던 경로를 막는다.
 * - 활성 씬 키 캐시에 SceneLoader.CatalogVersion 을 포함한다. 카탈로그 교체 뒤 옛 키를 쓰지 않는다.
 * - 라우터가 있는데 매니저가 DDOL 이 아니면 Awake 에서 에러 로그.
 *
 * # 주의
 * - 로더 씬 간선은 mode 보다 우선한다 (로더 씬은 Additive 약속). Single 로 요청해도 상주 씬은 남는다.
 * - 사전 검사 뒤 Cover 재생 중에 다른 코드가 로드를 시작하면 여전히 로드가 거부될 수 있다. SceneLoader 가 원인을 로그로 남긴다.
 *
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
