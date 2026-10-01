#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 릴리스 빌드의 씬에서 HLogConsole 오브젝트를 걷어내는 빌드 훅.
 *
 * 특징 / 지원기능 ::
 * BuildOptions.Development 가 없는 빌드에서만 동작한다. 씬 복사본에서 제거하므로 원본 씬은 그대로다.
 * + 에디터 플레이 모드와 개발 빌드에서는 아무것도 하지 않는다.
 *
 * 주의사항 ::
 * 씬 밖(런타임 Instantiate)으로 들어오는 콘솔은 HLogConsole.Awake 의 릴리스 가드가 파괴한다.
 * =========================================================
 */
#endif

using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using HUI.DebugConsole;

namespace HUI.Editor.DebugConsole {
    internal sealed class HLogConsoleReleaseStripper : IProcessSceneWithReport {
        #region Fields
        readonly List<HLogConsole> consoleBuffer = new();
        #endregion

        #region Property
        public int callbackOrder => 0;
        #endregion

        #region Public
        public void OnProcessScene(Scene scene, BuildReport report) {
            if (!_IsReleaseBuild(report)) return;

            int removedCount = _RemoveConsoles(scene);
            if (removedCount == 0) return;

            Debug.Log($"[HLogConsoleReleaseStripper] Removed {removedCount} HLogConsole object(s) from '{scene.path}' for the release build.");
        }
        #endregion

        #region Private
        // report 가 null 이면 플레이 모드 진입이다. 빌드일 때만 옵션을 본다.
        private static bool _IsReleaseBuild(BuildReport report) {
            if (report == null) return false;
            return (report.summary.options & BuildOptions.Development) == 0;
        }

        private int _RemoveConsoles(Scene scene) {
            GameObject[] roots = scene.GetRootGameObjects();
            int removedCount = 0;
            for (int k = 0; k < roots.Length; k++) {
                consoleBuffer.Clear();
                roots[k].GetComponentsInChildren(true, consoleBuffer);
                for (int n = 0; n < consoleBuffer.Count; n++) {
                    // 앞서 지운 조상과 함께 사라진 콘솔은 Unity null 로 걸러진다.
                    if (consoleBuffer[n] == null) continue;
                    Object.DestroyImmediate(consoleBuffer[n].gameObject);
                    removedCount++;
                }
            }
            consoleBuffer.Clear();
            return removedCount;
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.09.24 HLogConsoleReleaseStripper 베이스 코드 생성
 *
 * # 목적
 * - 디버그 콘솔이 릴리스 빌드에 실수로라도 실리지 않게 한다. 씬에 프리팹이 남아 있어도 빌드 산출물에는 없다.
 * - 런타임 가드(HLogConsole.Awake)와 두 겹이다. 이 훅이 씬 경로를, Awake 가 씬 밖 경로를 막는다.
 *
 * # 사용 흐름
 * - 별도 설정 없음. Unity 가 빌드 중 씬마다 OnProcessScene 을 부른다.
 * - 판정은 EditorUserBuildSettings.development 가 아니라 report.summary.options 로 한다.
 *   코드로 옵션을 넘기는 빌드(BuildPipeline.BuildPlayer)는 에디터 빌드 설정과 값이 다를 수 있다.
 *
 * =============================================================================
 */
#endif
