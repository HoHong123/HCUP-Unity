#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 프로젝트에 1개만 두는 에디터 설정 에셋을 찾는 도우미입니다. 에디터 전용입니다.
 *
 * 특징 / 지원기능 ::
 * + 타입 이름으로 에셋을 찾아 첫 번째를 돌려줍니다. 없으면 null 입니다.
 *
 * 주의사항 ::
 * + 2개 이상이면 어느 쪽이 정본인지 알 수 없어 경고하고 첫 번째를 씁니다.
 *
 * 사용법 ::
 * + public static AddressComposerSettingsSO Find() => EditorAssetFinder.FindFirst<AddressComposerSettingsSO>(LOG_TAG);
 * =========================================================
 */
#endif

using UnityEditor;
using HDiagnosis.Logger;

namespace HUtil.Editor.Util {
    public static class EditorAssetFinder {
        #region Public
        /// <summary> 프로젝트에서 T 에셋을 찾는다. 없으면 null. 2개 이상이면 경고하고 첫 번째를 쓴다. </summary>
        public static T FindFirst<T>(string logTag) where T : UnityEngine.Object {
            string[] guids = AssetDatabase.FindAssets($"t:{typeof(T).Name}");
            if (guids == null || guids.Length < 1) return null;

            string path = AssetDatabase.GUIDToAssetPath(guids[0]);
            if (guids.Length > 1) {
                HLogger.Warning(
                    $"[{logTag}] Found {guids.Length} {typeof(T).Name} assets. Using '{path}'. " +
                    "Keep exactly one per project so every tool reads the same settings.");
            }

            return AssetDatabase.LoadAssetAtPath<T>(path);
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.03 EditorAssetFinder.cs 베이스 코드 생성
 *
 * # 목적
 * - BaseEnumGeneratorSettingsSO.FindFirst 를 열거형 생성기 밖(Address Composer 설정)에서도 쓰도록 추출했다.
 *
 * # 설계 메모
 * - 원래 함수는 TCatalog 제네릭 베이스의 protected 멤버라 다른 설정 타입이 부를 수 없었다.
 *
 * =============================================================================
 */
#endif
