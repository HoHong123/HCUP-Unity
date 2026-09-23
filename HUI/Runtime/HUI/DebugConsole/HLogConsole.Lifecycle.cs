#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * HLogConsole 의 수명 주기(partial). 생성 가드 · 이벤트 구독 · 프레임 갱신을 맡는다.
 *
 * 노출 범위 ::
 * 에디터와 개발 빌드(DEVELOPMENT_BUILD)에서만 동작한다.
 * + 릴리스 빌드는 runInBuild 값과 무관하게 Awake 에서 비활성화 후 파괴된다.
 * + 씬에 놓인 인스턴스는 HLogConsoleReleaseStripper 가 빌드 시점에 먼저 걷어낸다.
 *
 * 주의사항 ::
 * 파괴 경로에서는 base.Awake 를 부르지 않는다. 싱글톤 등록이 없으므로 Instance 는 null 이다.
 * =========================================================
 */
#endif

using UnityEngine;
using HDiagnosis.Logger;

namespace HUI.DebugConsole {
    public partial class HLogConsole {
        #region Protected
        protected override void Awake() {
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
            // 비활성화가 OnEnable 구독과 Instance 검색(FindFirstObjectByType)을 함께 막는다.
            gameObject.SetActive(false);
            Destroy(gameObject);
#else
#if !UNITY_EDITOR
            if (!runInBuild) {
                Destroy(gameObject);
                return;
            }
#endif
            base.Awake();
            _InitializePanelState();
            _RefreshVisibleEntries();
#endif
        }

        protected void OnEnable() {
            _BindUi();
            HLogger.OnLogPublished += _OnHLoggerLogPublished;
            Application.logMessageReceived += _OnUnityLogReceived;
        }

        protected void OnDisable() {
            HLogger.OnLogPublished -= _OnHLoggerLogPublished;
            Application.logMessageReceived -= _OnUnityLogReceived;
            _UnbindUi();
        }

        protected void Update() {
            _UpdateFps();
            _UpdateNetwork();
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.09.24 릴리스 빌드에서 콘솔 강제 파괴
 *
 * # 변경
 * - Awake 에 `!UNITY_EDITOR && !DEVELOPMENT_BUILD` 분기를 추가했다. 릴리스에서는 runInBuild 를 보지 않고
 *   SetActive(false) 후 Destroy 한다. runInBuild 는 개발 빌드 안에서만 의미를 갖는다.
 *
 * # 이유
 * - runInBuild 기본값이 true 라 [BM] Console 프리팹이 릴리스에도 떴다. 인스펙터 bool 하나에 기대면
 *   실수 한 번으로 노출된다. 컴파일 심볼은 직렬화 값이 되돌릴 수 없다.
 * - Destroy 는 프레임 끝까지 지연된다. 그 사이 OnEnable 이 정적 로그 이벤트를 구독하고
 *   Instance 가 이 오브젝트를 찾는다. 먼저 비활성화해 둘 다 막는다.
 *
 * # 주의
 * - 씬 인스턴스는 HLogConsoleReleaseStripper(에디터 어셈블리)가 빌드 시점에 제거한다.
 *   이 분기는 런타임 Instantiate 처럼 씬 밖에서 들어오는 경로를 위한 두 번째 가드다.
 *
 * =============================================================================
 */
#endif
