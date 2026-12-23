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
 * - AddressKey : Addressable 일 때 로드에 쓰는 어드레서블 주소. 에디터에서 씬 에셋의 어드레서블 그룹 주소로 덮습니다 (읽기 전용)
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
using HDiagnosis.Logger;

namespace HCore.Scene {
    [Serializable]
    public sealed class SceneRef {
#if UNITY_EDITOR
        [SerializeField]
        UnityEditor.SceneAsset sceneAsset;
#endif

        [SerializeField]
        SceneSourceType sourceType = SceneSourceType.BuildSettings;
        [SerializeField]
        string sceneName;
        [HShowIf(nameof(sourceType), SceneSourceType.Addressable)]
        [HReadOnly]
        [SerializeField]
        string addressKey;

        public SceneSourceType SourceType => sourceType;
        public string SceneName => sceneName;
        public string AddressKey => addressKey;
        public bool IsAddressable => sourceType == SceneSourceType.Addressable;

#if UNITY_EDITOR
        /// <summary> 씬 이름은 씬 에셋에서, Addressable 항목의 주소는 어드레서블 그룹에서 다시 읽습니다. 값이 바뀌면 true 입니다. </summary>
        public bool SyncFromAsset() {
            if (sceneAsset == null) return false;

            bool isChanged = false;
            if (sceneName != sceneAsset.name) {
                sceneName = sceneAsset.name;
                isChanged = true;
            }

            return _SyncAddressKey() || isChanged;
        }

        // Addressable 항목만 그룹 주소로 덮는다. 그룹에 없으면 값을 지우지 않고 경고만 남긴다.
        // 어드레서블 패키지가 없거나 설정을 아직 읽을 수 없으면(임포트 중) 주소를 건드리지 않는다.
        private bool _SyncAddressKey() {
#if HCUP_ADDRESSABLES
            if (!IsAddressable) return false;

            UnityEditor.AddressableAssets.Settings.AddressableAssetSettings settings = UnityEditor.AddressableAssets.AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null) return false;

            string sceneGuid = UnityEditor.AssetDatabase.AssetPathToGUID(UnityEditor.AssetDatabase.GetAssetPath(sceneAsset));
            UnityEditor.AddressableAssets.Settings.AddressableAssetEntry entry = settings.FindAssetEntry(sceneGuid, true);
            string address = entry != null ? entry.address : null;
            if (string.IsNullOrEmpty(address)) {
                HLogger.Warning($"[SceneRef] Scene '{sceneAsset.name}' is set to Addressable, but the scene is not in any Addressables group. Add the scene to an Addressables group, or set the source type to BuildSettings.");
                return false;
            }
            if (addressKey == address) return false;

            addressKey = address;
            return true;
#else
            return false;
#endif
        }
#endif
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.23 어드레서블 주소 자동 동기화
 *
 * # 변경
 * - SyncNameFromAsset 을 SyncFromAsset 으로 바꿨다. Addressable 항목은 씬 에셋이 속한 어드레서블 그룹의 주소로 addressKey 를 덮는다. 바뀐 값이 있으면 true 를 돌려준다.
 * - addressKey 를 인스펙터에서 읽기 전용으로 바꿨다.
 * - Addressable 로 설정했는데 씬이 어떤 그룹에도 없으면 경고를 남기고 기존 값을 둔다.
 *
 * # 이유
 * - 그룹 주소를 바꿔도 카탈로그 값이 따라가지 않아 로드가 실패했다. 그룹을 주소의 정본으로 둔다.
 *
 * # 주의
 * - 주소 조회는 AddressableAssetSettings.FindAssetEntry(guid, true) 로 이 함수 안에서 직접 한다. 폴더째 그룹에 넣은 씬(암시 항목)도 찾는다.
 * - 그래서 HCUP.HCore.asmdef 가 Unity.Addressables.Editor 를 참조한다. 코드는 UNITY_EDITOR · HCUP_ADDRESSABLES 가드 안에만 있다.
 * - 어드레서블 설정을 아직 읽을 수 없는 시점(임포트 중)에는 주소를 건드리지 않는다.
 *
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
