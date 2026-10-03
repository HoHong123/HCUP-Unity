#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * SceneRef 가 씬을 어디서 로드할지 정하는 열거형입니다.
 *
 * 구성 ::
 * - BuildSettings : 빌드 목록(Build Profile Scene List)에 포함된 씬을 이름으로 로드
 * - Addressable : 어드레서블 주소(문자열 토큰)로 로드. 빌드에서 제외하고 원격(CDN)으로 받을 수 있음
 *
 * 주의사항 ::
 * - 직렬화 값이므로 기존 항목의 순서를 바꾸지 않습니다. 0 = BuildSettings 가 기존 에셋의 기본값입니다.
 * =========================================================
 */
#endif

namespace HCore.Scene {
    public enum SceneSourceType : int {
        BuildSettings = 0,
        Addressable = 1,
    }
}
