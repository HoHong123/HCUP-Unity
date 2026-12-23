#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 씬 키(int)와 실제 Scene 이름을 매핑하는 카탈로그의 추상 베이스입니다.
 * 항목 저장과 인스펙터 표기는 파생 클래스(EnumSceneCatalogSO<TKey>)가 맡고, 이 클래스는 조회 사전과 int 조회 API 를 가집니다.
 *
 * 구조 ::
 * 씬 키(int) -> SceneRef -> SceneName (BuildSettings) / AddressKey (Addressable)
 * 씬 이름 -> 씬 키(int) -> SceneRef (이름 사전은 키만 가리키는 색인)
 *
 * 특징 ::
 * - 프로젝트에서 사용하는 씬을 Catalog 형태로 관리
 * - 씬 키(int) 기반 씬 로딩 지원
 * - 항목마다 빌드 목록 씬 또는 어드레서블 씬을 선택
 *
 * 사용 ::
 * - 프로젝트가 씬 키 열거형으로 EnumSceneCatalogSO<TKey> 를 상속한 클래스를 만들고 그 에셋을 씬 매니저에 연결합니다.
 * - SceneLoader · 씬 매니저는 이 베이스 타입만 압니다.
 * =========================================================
 */
#endif

using System;
using System.Collections.Generic;
using UnityEngine;
using HDiagnosis.Logger;

namespace HCore.Scene {
    public abstract class SceneCatalogSO : ScriptableObject {
        #region Fields
        Dictionary<int, SceneRef> scenes;
        Dictionary<string, int> keysByName;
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
            return keysByName.TryGetValue(sceneName, out key);
        }

        /// <summary> 씬 이름으로 SceneRef 를 찾습니다. 이름 기반 로드가 어드레서블 씬을 주소로 로드할 때 씁니다. </summary>
        public bool TryResolveRefByName(string sceneName, out SceneRef sceneRef) {
            sceneRef = null;
            return TryResolveKey(sceneName, out int key) && scenes.TryGetValue(key, out sceneRef);
        }
        #endregion

        #region Protected - Entries
        /// <summary> 직렬화된 항목을 (씬 키, SceneRef) 쌍으로 돌려줍니다. 사전을 만들 때와 인스펙터 검증 때만 돕니다. </summary>
        protected abstract IEnumerable<KeyValuePair<int, SceneRef>> EnumerateEntries();
        #endregion

        #region Private - Build
        private void _EnsureBuilt() {
            if (scenes != null) return;
            scenes = new Dictionary<int, SceneRef>();
            keysByName = new Dictionary<string, int>(StringComparer.Ordinal);

            foreach (KeyValuePair<int, SceneRef> entry in EnumerateEntries()) {
                int key = entry.Key;
                SceneRef scene = entry.Value;

                if (scene == null) {
                    HLogger.Error($"[SceneCatalog] '{name}': Scene key '{key}' has no SceneRef assigned.");
                    continue;
                }

                var sceneName = scene.SceneName;
                if (string.IsNullOrEmpty(sceneName)) {
                    HLogger.Error($"[SceneCatalog] '{name}': Scene key '{key}' has a SceneRef with an empty scene name. Assign its SceneAsset; Addressable entries need it too, because unload and active scene lookup use the scene name.");
                    continue;
                }

                if (scene.IsAddressable && string.IsNullOrEmpty(scene.AddressKey)) {
                    HLogger.Error($"[SceneCatalog] '{name}': Scene key '{key}' is Addressable but has an empty address key. Enter the scene's address from its Addressables group.");
                    continue;
                }

                // 중복 키는 앞 항목을 쓴다. 정본에 못 들어간 항목은 이름 색인에도 넣지 않아 두 사전을 맞춘다.
                if (!scenes.TryAdd(key, scene)) {
                    HLogger.Error($"[SceneCatalog] '{name}': duplicate scene key '{key}'. The first entry wins. Give each catalog entry its own scene key.");
                    continue;
                }

                if (!keysByName.TryAdd(sceneName, key)) {
                    int firstKey = keysByName[sceneName];
                    HLogger.Error($"[SceneCatalog] '{name}': scene '{sceneName}' is mapped by both '{firstKey}' and '{key}'. Reverse lookup uses '{firstKey}'. Map each scene to one scene key.");
                }
            }
        }
        #endregion

#if UNITY_EDITOR
        #region Protected - Validation
        protected virtual void OnValidate() => SyncSceneRefs();

        /// <summary> 모든 항목을 씬 에셋 · 어드레서블 그룹에 맞추고 바뀐 항목 수를 돌려줍니다. 조회 사전은 다시 만들게 비웁니다. </summary>
        protected int SyncSceneRefs() {
            int changedCount = 0;
            foreach (KeyValuePair<int, SceneRef> entry in EnumerateEntries()) {
                if (entry.Value != null && entry.Value.SyncFromAsset()) changedCount++;
            }
            scenes = null;
            keysByName = null;
            return changedCount;
        }
        #endregion
#endif
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.23 SceneRef 동기화 함수 분리
 *
 * # 변경
 * - OnValidate 본문을 SyncSceneRefs 로 옮겼다. 바뀐 항목 수를 돌려주고, 파생 클래스의 강제 동기화 버튼이 같은 함수를 부른다.
 *
 * # 이유
 * - OnValidate 는 인스펙터에서 값을 고칠 때만 돈다. 어드레서블 그룹 주소만 바뀐 경우를 버튼으로 맞추게 한다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.23 추상 베이스로 분리
 *
 * # 변경
 * - 클래스를 abstract 로 바꾸고 entries 필드 · Entry 구조체 · CreateAssetMenu 를 EnumSceneCatalogSO<TKey> 로 옮겼다.
 * - 사전 빌드와 OnValidate 는 파생 클래스의 EnumerateEntries 로 항목을 받는다. OnValidate 는 protected virtual 이 됐다.
 *
 * # 이유
 * - 인스펙터에 씬 키를 정수 대신 프로젝트 열거형 이름으로 보이게 한다. Unity 는 열린 제네릭 타입 필드를 받지 못해 SceneLoader · 씬 매니저가 참조할 비제네릭 베이스가 필요하다.
 *
 * # 주의
 * - 베이스는 에셋으로 만들 수 없다. 기존 에셋은 파생 클래스 스크립트로 다시 연결해야 한다 (열거형도 정수로 저장돼 항목 값은 그대로 읽힌다).
 *
 * =============================================================================
 * @Jason - PKH 2026.12.23 이름 사전을 키 색인으로
 *
 * # 변경
 * - 이름 사전 값을 Entry 에서 씬 키(int)로 바꿨다. 이름 조회는 키를 얻은 뒤 키 사전에서 SceneRef 를 찾는다.
 * - 중복 키는 뒤 항목 대신 앞 항목을 쓰고, 정본에 못 들어간 항목은 이름 색인에서도 뺀다.
 *
 * # 이유
 * - SceneRef 를 가진 곳을 키 사전 하나로 둔다. 두 사전이 같은 값을 따로 들면 중복 처리 규칙이 어긋나도 드러나지 않는다 (키는 뒤 항목, 이름은 앞 항목이 이기고 있었다).
 *
 * # 주의
 * - 키가 겹치면 이기는 항목이 뒤에서 앞으로 바뀌었다. 겹치는 키는 에러 로그가 남는 편집 실수다.
 *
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
