#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * [HDropdown(LocalizationKeyId.DROPDOWN_SOURCE_ID)] int 필드에 로컬라이즈 키 목록을 공급합니다.
 *
 * 특징 / 지원기능 ::
 * + 값은 LocalizationKeyId.FromKey(키), 라벨은 "접두/키" 입니다 (예: auth/auth.checking). 접두로 접혀 보입니다.
 * + 목록을 캐시하고, .asset 이 임포트 / 삭제 / 이동되면 다음 조회에서 다시 만듭니다.
 *
 * 주의사항 ::
 * + ID 가 0 이거나 서로 겹치는 키는 목록에서 빼고 에러를 남깁니다.
 * =========================================================
 */
#endif

using System;
using System.Collections.Generic;
using UnityEditor;
using HDiagnosis.Logger;
using HInspector.Editor;

namespace HUnityLocalization.Editor {
    public static class LocalizationKeyDropdownSource {
        #region Const
        const char KEY_SEPARATOR = '.';
        const char LABEL_SEPARATOR = '/';
        #endregion

        #region Fields
        static List<HDropdownOption> cache;
        #endregion

        #region Registration
        [InitializeOnLoadMethod]
        private static void _Register() {
            HDropdownSourceRegistry.Register(LocalizationKeyId.DROPDOWN_SOURCE_ID, _GetOptions);
        }

        /// <summary> 테이블이나 설정이 바뀌면 다음 조회에서 다시 만든다. </summary>
        public static void Invalidate() => cache = null;
        #endregion

        #region Build
        private static IReadOnlyList<HDropdownOption> _GetOptions() {
            if (cache != null) return cache;

            var built = new List<HDropdownOption>();
            if (!LocalizationKeyReader.TryReadKeys(LocalizationKeyEnumSettings.CollectionName, out List<string> keys, out string error)) {
                HLogger.Error(error);
                cache = built;
                return cache;
            }

            var keyById = new Dictionary<int, string>(keys.Count);
            foreach (string key in keys) {
                int id = LocalizationKeyId.FromKey(key);
                if (id == LocalizationKeyId.NONE) {
                    HLogger.Error($"[LocalizationKeyDropdownSource] Key '{key}' hashes to 0 (none) and is excluded. Rename the key in the localization excel.");
                    continue;
                }

                if (keyById.TryGetValue(id, out string other)) {
                    HLogger.Error($"[LocalizationKeyDropdownSource] Keys '{other}' and '{key}' share key id {id}. '{key}' is excluded. Rename one of them in the localization excel.");
                    continue;
                }

                keyById.Add(id, key);
                built.Add(new HDropdownOption(id, _ToLabel(key)));
            }

            built.Sort((a, b) => string.CompareOrdinal(a.Label, b.Label));
            cache = built;
            return cache;
        }

        private static string _ToLabel(string key) {
            int separator = key.IndexOf(KEY_SEPARATOR);
            return separator <= 0 ? key : $"{key.Substring(0, separator)}{LABEL_SEPARATOR}{key}";
        }
        #endregion
    }

    /// <summary> 테이블 에셋이 바뀌면 드롭다운 캐시를 버린다. </summary>
    internal sealed class LocalizationKeyAssetWatcher : AssetPostprocessor {
        const string ASSET_EXTENSION = ".asset";

        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths) {
            // 공유 키 데이터는 .asset 이다. 파일명 규칙에 의존하지 않고 확장자로만 거른다 (오디오 공급자와 같은 기준).
            if (_HasAsset(importedAssets) || _HasAsset(deletedAssets) || _HasAsset(movedAssets)) {
                LocalizationKeyDropdownSource.Invalidate();
            }
        }

        private static bool _HasAsset(string[] paths) {
            foreach (string path in paths) {
                if (path.EndsWith(ASSET_EXTENSION, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.02 LocalizationKeyDropdownSource.cs 베이스 코드 생성
 *
 * # 목적
 * - 로컬라이즈 키를 오디오 클립처럼 검색 가능한 드롭다운으로 고른다. 필드는 int, 값 규칙은 LocalizationKeyId.
 *
 * # 설계 메모
 * - HDropdownSourceRegistry 는 캐시하지 않고 조회마다 공급자를 부른다. 그래서 공급자가 결과를 캐시한다.
 *   Odin 경로는 오브젝트 선택 시 1회, 드롭다운을 열 때 2회 조회한다.
 *
 * =============================================================================
 */
#endif
