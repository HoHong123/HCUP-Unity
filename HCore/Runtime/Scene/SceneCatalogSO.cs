#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * SceneKey와 실제 Scene 이름을 매핑하는 ScriptableObject입니다.
 * 씬 이름 문자열 의존성을 제거하고 열거형 기반 씬 관리 시스템을 구성하기 위해 사용됩니다.
 *
 * 구조 ::
 * SceneKey -> SceneRef -> SceneName
 *
 * 특징 ::
 * - 프로젝트에서 사용하는 씬을 Catalog 형태로 관리
 * - SceneKey 기반 씬 로딩 지원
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
            public SceneKey Key;
            public SceneRef Scene;
        }
        #endregion

        #region Fields
        [SerializeField] 
        List<Entry> entries = new();

        Dictionary<SceneKey, string> scenes;
        Dictionary<string, SceneKey> keys;
        #endregion

        #region Public - Resolve
        public bool TryResolve(SceneKey key, out string sceneName) {
            _EnsureBuilt();
            return scenes.TryGetValue(key, out sceneName);
        }

        /// <summary> 씬 이름을 SceneKey 로 역조회합니다. 같은 이름이 여러 키에 매핑되면 앞의 키를 씁니다. </summary>
        public bool TryResolveKey(string sceneName, out SceneKey key) {
            _EnsureBuilt();
            return keys.TryGetValue(sceneName, out key);
        }
        #endregion

        #region Private - Build
        private void _EnsureBuilt() {
            if (scenes != null) return;
            scenes = new Dictionary<SceneKey, string>(entries.Count);
            keys = new Dictionary<string, SceneKey>(entries.Count, StringComparer.Ordinal);

            // 조용히 스킵하면 SceneLoader 가 "매핑되지 않음" 으로 오진한다 — 실제 원인은 깨진 SceneRef 다.
            foreach (var entry in entries) {
                if (entry.Scene == null) {
                    HLogger.Error($"[SceneCatalog] '{name}': SceneKey '{entry.Key}' has no SceneRef assigned.");
                    continue;
                }

                var sceneName = entry.Scene.SceneName;
                if (string.IsNullOrEmpty(sceneName)) {
                    HLogger.Error($"[SceneCatalog] '{name}': SceneKey '{entry.Key}' has a SceneRef with an empty scene name.");
                    continue;
                }

                // 중복 키는 last-wins 로 조용히 덮어써지고 있었다. 편집 실수를 드러낸다.
                if (scenes.ContainsKey(entry.Key)) {
                    HLogger.Error($"[SceneCatalog] '{name}': duplicate SceneKey '{entry.Key}'. The last entry wins.");
                }

                scenes[entry.Key] = sceneName;
                if (!keys.TryAdd(sceneName, entry.Key)) {
                    HLogger.Error($"[SceneCatalog] '{name}': scene '{sceneName}' is mapped by both '{keys[sceneName]}' and '{entry.Key}'. Reverse lookup uses '{keys[sceneName]}'. Map each scene to one SceneKey.");
                }
            }
        }
        #endregion

#if UNITY_EDITOR
        #region Private - Validation
        private void OnValidate() {
            foreach (var entry in entries) entry.Scene?.SyncNameFromAsset();
            scenes = null;
            keys = null;
        }
        #endregion
#endif
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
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
