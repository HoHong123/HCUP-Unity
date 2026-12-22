#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 씬 키(int)와 실제 Scene 이름을 매핑하는 ScriptableObject입니다.
 * 씬 이름 문자열 의존성을 제거하고 열거형 기반 씬 관리 시스템을 구성하기 위해 사용됩니다.
 *
 * 구조 ::
 * 씬 키(int) -> SceneRef -> SceneName (BuildSettings) / AddressKey (Addressable)
 *
 * 특징 ::
 * - 프로젝트에서 사용하는 씬을 Catalog 형태로 관리
 * - 씬 키(int) 기반 씬 로딩 지원
 * - 항목마다 빌드 목록 씬 또는 어드레서블 씬을 선택
 * =========================================================
 */
#endif

using System;
using System.Collections.Generic;
using UnityEngine;
using HDiagnosis.Logger;

namespace HCore.Scene {
    [CreateAssetMenu(menuName = "HCUP/Scene/Scene Catalog")]
    public sealed class SceneCatalogSO : ScriptableObject {
        #region Nested
        [Serializable]
        private struct Entry {
            public int Key;
            public SceneRef Scene;
        }
        #endregion

        #region Fields
        [SerializeField] 
        List<Entry> entries = new();

        Dictionary<int, SceneRef> scenes;
        Dictionary<string, Entry> entriesByName;
        #endregion

        #region Public - Resolve
        public bool TryResolve(int key, out string sceneName) {
            sceneName = TryResolveRef(key, out SceneRef sceneRef) ? sceneRef.SceneName : null;
            return sceneName != null;
        }

        /// <summary> 씬 키의 SceneRef 를 찾습니다. 로드 경로(빌드 목록 / 어드레서블)는 SceneRef 가 가집니다. </summary>
        public bool TryResolveRef(int key, out SceneRef sceneRef) {
            _EnsureBuilt();
            return scenes.TryGetValue(key, out sceneRef);
        }

        /// <summary> 씬 이름을 씬 키로 역조회합니다. 같은 이름이 여러 키에 매핑되면 앞의 키를 씁니다. </summary>
        public bool TryResolveKey(string sceneName, out int key) {
            _EnsureBuilt();
            bool isFound = entriesByName.TryGetValue(sceneName, out Entry entry);
            key = entry.Key;
            return isFound;
        }

        /// <summary> 씬 이름으로 SceneRef 를 찾습니다. 이름 기반 로드가 어드레서블 씬을 주소로 로드할 때 씁니다. </summary>
        public bool TryResolveRefByName(string sceneName, out SceneRef sceneRef) {
            _EnsureBuilt();
            bool isFound = entriesByName.TryGetValue(sceneName, out Entry entry);
            sceneRef = entry.Scene;
            return isFound;
        }
        #endregion

        #region Private - Build
        private void _EnsureBuilt() {
            if (scenes != null) return;
            scenes = new Dictionary<int, SceneRef>(entries.Count);
            entriesByName = new Dictionary<string, Entry>(entries.Count, StringComparer.Ordinal);

            // 조용히 스킵하면 SceneLoader 가 "매핑되지 않음" 으로 오진한다 - 실제 원인은 깨진 SceneRef 다.
            foreach (var entry in entries) {
                if (entry.Scene == null) {
                    HLogger.Error($"[SceneCatalog] '{name}': Scene key '{entry.Key}' has no SceneRef assigned.");
                    continue;
                }

                var sceneName = entry.Scene.SceneName;
                if (string.IsNullOrEmpty(sceneName)) {
                    HLogger.Error($"[SceneCatalog] '{name}': Scene key '{entry.Key}' has a SceneRef with an empty scene name. Assign its SceneAsset; Addressable entries need it too, because unload and active scene lookup use the scene name.");
                    continue;
                }

                if (entry.Scene.IsAddressable && string.IsNullOrEmpty(entry.Scene.AddressKey)) {
                    HLogger.Error($"[SceneCatalog] '{name}': Scene key '{entry.Key}' is Addressable but has an empty address key. Enter the scene's address from its Addressables group.");
                    continue;
                }

                // 중복 키는 last-wins 로 조용히 덮어써지고 있었다. 편집 실수를 드러낸다.
                if (scenes.ContainsKey(entry.Key)) {
                    HLogger.Error($"[SceneCatalog] '{name}': duplicate scene key '{entry.Key}'. The last entry wins.");
                }

                scenes[entry.Key] = entry.Scene;
                if (!entriesByName.TryAdd(sceneName, entry)) {
                    int firstKey = entriesByName[sceneName].Key;
                    HLogger.Error($"[SceneCatalog] '{name}': scene '{sceneName}' is mapped by both '{firstKey}' and '{entry.Key}'. Reverse lookup uses '{firstKey}'. Map each scene to one scene key.");
                }
            }
        }
        #endregion

#if UNITY_EDITOR
        #region Private - Validation
        private void OnValidate() {
            foreach (var entry in entries) entry.Scene?.SyncNameFromAsset();
            scenes = null;
            entriesByName = null;
        }
        #endregion
#endif
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.22 int 씬 키
 *
 * # 변경
 * - Entry.Key 와 사전 키 타입을 SceneKey 에서 int 로 바꿨다.
 *
 * # 이유
 * - 씬 키 목록은 프로젝트마다 다르다. 패키지가 열거형을 가지면 프로젝트가 패키지 파일을 고쳐야 한다.
 *
 * # 주의
 * - 열거형도 정수로 직렬화됐으므로 기존 카탈로그 에셋의 값은 그대로 읽힌다. 인스펙터에는 이름 대신 정수가 보인다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 어드레서블 씬 항목 지원
 *
 * # 변경
 * - 정방향 사전 값을 씬 이름에서 SceneRef 로, 역방향 사전 값을 SceneKey 에서 Entry 로 바꿨다. 사전 개수는 그대로다.
 * - TryResolveRef (키 -> SceneRef) 와 TryResolveRefByName (이름 -> SceneRef) 을 추가했다. TryResolve 는 SceneRef 를 거쳐 이름을 돌려준다.
 * - Addressable 항목의 주소가 비어 있으면 에러 로그 후 매핑에서 뺀다.
 * - 씬 이름이 빈 항목의 에러에 "Addressable 항목도 SceneAsset 이 필요하다" 는 조치를 적었다.
 *
 * # 이유
 * - SceneLoader 가 로드 경로(빌드 목록 / 어드레서블)를 알아야 한다. 이름 기반 로드(활성 씬 재로드 등)도 같은 경로를 타야 한다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.02 씬 이름 -> SceneKey 역조회 추가
 *
 * # 변경
 * - TryResolveKey 와 역방향 사전 keys 를 추가했다. 정방향 사전과 같은 빌드 경로에서 함께 만든다.
 *
 * # 이유
 * - 씬 매니저가 활성 씬의 SceneKey 를 알아야 씬 전환 간선 (출발, 목적) 을 찾을 수 있다.
 *
 * # 주의
 * - 같은 씬 이름을 두 키가 가리키면 역조회는 앞의 키를 쓰고 에러 로그를 남긴다.
 *
 * =============================================================================
 * @Jason - PKH 2026.08.07 진단 로그를 HLogger 경유로 교정
 *
 * # 수정
 * - UnityEngine.Debug.LogError 직접 호출 3곳을 HLogger.Error 로 교체.
 *   HCore 전역에서 유일하게 Debug 를 직접 쓰던 지점이라, 인게임 콘솔(HLogConsole)에
 *   잡히지 않던 진단 누락을 해소했다.
 *
 * =============================================================================
 */
#endif
