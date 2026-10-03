#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * Scene Catalog에서 사용하는 씬 레퍼런스 데이터 클래스입니다.
 * SceneAsset을 이용한 안전한 씬 참조와 런타임에서의 문자열 기반 씬 로딩을 동시에 지원합니다.
 * Editor 환경에서 SceneAsset을 기반으로 SceneName을 자동 동기화합니다.
 *
 * 구성 ::
 * - SourceType : 로드 경로 (BuildSettings / Addressable)
 * - SceneName : 실제 씬 이름. 활성 씬 역조회와 언로드 기준이므로 Addressable 에서도 필요
 * - AddressKey : Addressable 일 때 로드에 쓰는 어드레서블 주소 (문자열 토큰)
 * - SceneAsset : 에디터에서 사용하는 SceneAsset 참조 (빌드에 포함되지 않음)
 *
 * 주의사항 ::
 * - Addressable 씬은 빌드 목록에서 빼야 합니다. 둘 다 넣으면 씬이 플레이어와 번들에 중복으로 들어갑니다.
 * =========================================================
 */
#endif

using System;
using UnityEngine;
using HInspector;

namespace HCore.Scene {
    [Serializable]
    public sealed class SceneRef {
        [SerializeField]
        SceneSourceType sourceType = SceneSourceType.BuildSettings;
        [SerializeField]
        string sceneName;
        [HShowIf(nameof(sourceType), SceneSourceType.Addressable)]
        [SerializeField]
        string addressKey;
#if UNITY_EDITOR
        [SerializeField]
        UnityEditor.SceneAsset sceneAsset;
#endif

        public SceneSourceType SourceType => sourceType;
        public string SceneName => sceneName;
        public string AddressKey => addressKey;
        public bool IsAddressable => sourceType == SceneSourceType.Addressable;

#if UNITY_EDITOR
        public void SyncNameFromAsset() {
            if (sceneAsset == null) return;
            sceneName = sceneAsset.name;
        }
#endif
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.03 어드레서블 씬 소스 추가
 *
 * # 변경
 * - sourceType 과 addressKey 필드를 추가했다. Addressable 이면 SceneLoader 가 주소로 로드한다.
 *
 * # 이유
 * - 씬을 빌드에서 제외하고 원격(CDN) 콘텐츠로 받을 수 있어야 한다. 런타임은 문자열 토큰만 들고 있다가 로드한다.
 *
 * # 주의
 * - sourceType 기본값 0 은 BuildSettings 다. 필드가 없던 기존 에셋은 종전과 같이 동작한다.
 * - addressKey 는 직접 입력한다. 어드레서블 그룹의 주소를 바꾸면 카탈로그 값도 함께 바꿔야 한다.
 *
 * =============================================================================
 */
#endif
