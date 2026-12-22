#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 프로젝트에서 사용하는 씬 관리 매니저의 베이스 클래스입니다. 씬 통제(로드 · 언로드 · 전환 · 활성 씬)만 다룹니다.
 *
 * 특징 ::
 * - SingletonBehaviour 기반 씬 매니저. SceneLoader 초기화를 맡습니다.
 * - 씬 키(int) 기반 로드 · 언로드 · 전환 API. TransitSceneAsync 는 출발 씬을 내리고 성공하면 OnSceneTransited 를 발행합니다.
 * - 파생 클래스는 protected 부품(잠금, 사전 검사, 활성 씬 지정, 이벤트 발행)으로 자기 전환 경로(로더 씬 등)를 짤 수 있습니다.
 *
 * 추가 기능 ::
 * 개발 환경에서는 Dev Scene Catalog를 사용하여, 별도의 씬 레퍼런스를 사용할 수 있습니다.
 * =========================================================
 */
#endif

using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.SceneManagement;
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

        bool isChangingScene;
        bool hasCachedActiveKey;
        int cachedActiveHandle;
        int cachedCatalogVersion;
        int cachedActiveKey;
        #endregion

        #region Properties
        public bool IsChangingScene => isChangingScene;
        #endregion

        #region Events
        /// <summary> TransitSceneAsync 가 성공하면 목적 씬 키로 발행한다. 실패 · 거부된 전환에서는 발행하지 않는다. </summary>
        public event Action<int> OnSceneTransited;
        #endregion

        #region Protected - Unity Life Cycle
        protected override void Awake() {
            base.Awake();
            // base 가 중복 인스턴스를 Destroy 한 경우 초기화를 진행하지 않는다 (SceneFlowManager 와 동일 규약).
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
            int key,
            LoadSceneMode mode = LoadSceneMode.Single,
            Action<float> onProgress = null,
            Action onComplete = null,
            int? loadingKey = null)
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
            int? loadingKey = null)
            => SceneLoader.ReloadActiveSceneAsync(onProgress, onComplete, loadingKey);

        public virtual UniTask<bool> ReloadActiveSceneAsync(
            Action<float> onProgress = null,
            Action onComplete = null,
            string loadingScene = null)
            => SceneLoader.ReloadActiveSceneAsync(onProgress, onComplete, loadingScene);
        #endregion

        #region Public - Unload Scene
        public virtual UniTask<bool> UnloadSceneAsync(
            int key,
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
        /// 성공하면 OnSceneTransited 를 발행합니다. 출발 씬을 남기는 로드는 LoadSceneAsync 를 씁니다.
        /// </summary>
        public virtual async UniTask<bool> TransitSceneAsync(int to, LoadSceneMode mode = LoadSceneMode.Single) {
            if (!_TryBeginSceneChange(to)) return false;

            try {
                if (!await _CanStartTransitAsync(to)) return false;

                bool success = mode == LoadSceneMode.Additive
                    ? await _TransitAdditiveAsync(to)
                    : await SceneLoader.LoadSceneAsync(to, LoadSceneMode.Single);
                if (success) _RaiseSceneTransited(to);
                return success;
            }
            finally {
                _EndSceneChange();
            }
        }
        #endregion

        #region Protected - Transit Parts
        /// <summary> 전환 잠금을 건다. 이미 전환 중이면 거부 로그와 함께 false. 성공하면 반드시 _EndSceneChange 과 짝을 맞춘다. </summary>
        protected bool _TryBeginSceneChange(int to) {
            if (isChangingScene) {
                HLogger.Error($"[SceneManager] TransitSceneAsync('{to}') rejected: another transit is in flight. Wait for the current transit to finish.");
                return false;
            }

            // 사전 검사가 비동기라 잠금을 먼저 건다. 검사 중에 들어온 두 번째 전환도 거부된다.
            isChangingScene = true;
            return true;
        }

        protected void _EndSceneChange() => isChangingScene = false;

        /// <summary> 다른 로드가 진행 중이거나 to 를 로드할 수 없으면 false. 원인은 로그로 남긴다. </summary>
        protected async UniTask<bool> _CanStartTransitAsync(int to) {
            if (SceneLoader.IsLoading) {
                HLogger.Error($"[SceneManager] TransitSceneAsync('{to}') rejected: another scene load is in flight. Retry after it finishes.");
                return false;
            }
            // 빌드 목록 씬은 목록 포함 여부, 어드레서블 씬은 주소 등록 여부를 본다. 원인은 SceneLoader 가 남긴다.
            if (await SceneLoader.CanLoadSceneAsync(to)) return true;

            HLogger.Error($"[SceneManager] TransitSceneAsync('{to}') rejected before loading. See the previous SceneLoader error for the cause.");
            return false;
        }

        protected void _RaiseSceneTransited(int to) => OnSceneTransited?.Invoke(to);

        /// <summary> 활성 씬의 카탈로그 키를 찾는다. 카탈로그에 없는 씬이면 false. </summary>
        // 활성 씬과 카탈로그가 그대로면 정수 비교로 캐시를 쓴다. 바뀌었을 때만 카탈로그 역조회를 한다.
        protected bool _TryGetActiveSceneKey(out int key) {
            UnityScene active = SceneManager.GetActiveScene();
            if (hasCachedActiveKey && active.handle == cachedActiveHandle && SceneLoader.CatalogVersion == cachedCatalogVersion) {
                key = cachedActiveKey;
                return true;
            }

            if (!SceneLoader.TryResolveSceneKey(active.name, out key)) return false;

            hasCachedActiveKey = true;
            cachedActiveHandle = active.handle;
            cachedCatalogVersion = SceneLoader.CatalogVersion;
            cachedActiveKey = key;
            return true;
        }

        /// <summary> Additive 로 올린 key 씬을 활성 씬으로 지정한다. 실패하면 오류 로그. </summary>
        protected void _ActivateScene(int key) {
            if (!SceneLoader.TryResolveSceneName(key, out string sceneName)) return;

            UnityScene scene = SceneManager.GetSceneByName(sceneName);
            if (scene.IsValid() && SceneManager.SetActiveScene(scene)) return;

            HLogger.Error(
                $"[SceneManager] Could not set '{sceneName}' as the active scene after an additive transit. " +
                $"Objects created from now on go to the previous active scene. Check that the scene finished loading.");
        }
        #endregion

        #region Private
        private async UniTask<bool> _TransitAdditiveAsync(int to) {
            UnityScene departingScene = SceneManager.GetActiveScene();
            if (!await SceneLoader.LoadSceneAsync(to, LoadSceneMode.Additive)) return false;

            _ActivateScene(to);
            return await SceneLoader.UnloadSceneAsync(departingScene.name);
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.22 int 씬 키, 전환 잠금 이름 변경
 *
 * # 변경
 * - 키 인자 · 이벤트 · 활성 키 캐시(cachedActiveKey)를 SceneKey 에서 int 로 바꿨다. SceneKey 열거형은 패키지에서 뺐다.
 * - 전환 잠금 이름: isTransiting / IsTransiting -> isChangingScene / IsChangingScene, _TryBeginTransit / _EndTransit -> _TryBeginSceneChange / _EndSceneChange.
 *
 * # 이유
 * - 씬 키 목록은 프로젝트마다 다르다. 패키지가 열거형을 가지면 프로젝트가 패키지 파일을 고쳐야 한다.
 * - "Transit" 잠금이 "Transition"(연출)과 한 글자 차이라 헷갈렸다. 잠금은 씬 변경 중 여부라는 뜻이 드러나게 이름을 바꿨다.
 *
 * # 주의
 * - 파생 클래스는 자기 열거형을 int 로 바꿔 넘긴다. 로그의 키는 정수로 찍힌다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.22 트랜지션과 로더 경로 제거, 씬 전환 완료 이벤트
 *
 * # 변경
 * - 트랜지션 라우터 필드 · 간선 탐색 · 단계 실행 · DDOL 검사(_ValidateTransitionSetup)를 지웠다. HCore.Scene.Transition 참조가 없다.
 * - 로더 씬 경로(_TryGetLoadingScene, _WaitDestinationReadyAsync, _TransitViaLoadingSceneAsync, _LoadAdditiveAndRevealAsync)를 지웠다. 로더는 파생 씬 매니저가 짠다.
 * - OnSceneTransited 이벤트를 추가했다. TransitSceneAsync 가 성공하면 목적 씬 키로 발행한다.
 * - 파생 클래스가 자기 전환 경로를 짤 수 있도록 잠금(_TryBeginTransit / _EndTransit), 사전 검사(_CanStartTransitAsync), 활성 씬 조회 · 지정, 이벤트 발행(_RaiseSceneTransited)을 protected 로 열었다.
 *
 * # 이유
 * - 트랜지션은 씬 통제가 아니라 씬 전환에 붙는 부가 기능이다. 없어도 씬 전환이 돌아야 하므로 이 클래스에 두지 않는다.
 * - 로더 진입 대기 · 준비 대기 · 퇴장 연출은 프로젝트마다 다르다. 순서를 파생 클래스가 소유한다.
 *
 * # 주의
 * - 이벤트는 전환이 끝난 뒤 발행된다. 목적 씬 오브젝트는 Awake 에서 구독해야 놓치지 않는다.
 * - 파생 클래스가 자기 경로를 짤 때도 _TryBeginTransit / _EndTransit 짝을 지켜야 IsTransiting 이 정확하다.
 *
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
