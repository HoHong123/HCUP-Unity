#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 씬 제어 기능을 정의하는 인터페이스입니다.
 *
 * 제공 API ::
 * 1. 씬 키(int) 기반 씬 로드 / 언로드 / 재로드
 * 2. SceneName 기반 씬 로드 / 언로드 / 재로드
 *
 * 반환 규약 ::
 * 모든 API 는 UniTask<bool> 을 반환한다. false = 요청이 수행되지 않음
 * (씬 키 매핑 실패 / 씬 미등록 / 이미 로드 진행 중 / 언로드 대상 부재).
 * =========================================================
 */
#endif

using System;
using Cysharp.Threading.Tasks;
using UnityEngine.SceneManagement;

namespace HCore.Scene {
    public interface ISceneControl {
        #region Scene Key API
        UniTask<bool> LoadSceneAsync(
            int key,
            LoadSceneMode mode = LoadSceneMode.Single,
            Action<float> onProgress = null,
            Action onComplete = null,
            int? loadingKey = null);

        UniTask<bool> UnloadSceneAsync(
            int key,
            Action<float> onProgress = null,
            Action onComplete = null);

        UniTask<bool> ReloadActiveSceneAsync(
            Action<float> onProgress = null,
            Action onComplete = null,
            int? loadingKey = null);

        // 출발 씬을 내리는 전환. 연출(트랜지션)은 이 계약에 없다.
        UniTask<bool> TransitSceneAsync(int to, LoadSceneMode mode = LoadSceneMode.Single);
        #endregion

        #region String API
        UniTask<bool> LoadSceneAsync(
            string sceneName,
            LoadSceneMode mode = LoadSceneMode.Single,
            Action<float> onProgress = null,
            Action onComplete = null,
            string loadingScene = null);

        UniTask<bool> UnloadSceneAsync(
            string sceneName,
            Action<float> onProgress = null,
            Action onComplete = null);

        UniTask<bool> ReloadActiveSceneAsync(
            Action<float> onProgress = null,
            Action onComplete = null,
            string loadingScene = null);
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
 * - 키 계약의 키 타입을 SceneKey 에서 int 로 바꿨다.
 *
 * # 이유
 * - 씬 키 목록은 프로젝트마다 다르다. 패키지가 열거형을 가지면 프로젝트가 패키지 파일을 고쳐야 한다.
 *
 * =============================================================================
 */
#endif
