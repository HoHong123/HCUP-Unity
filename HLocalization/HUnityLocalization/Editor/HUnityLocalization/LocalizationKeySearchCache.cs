#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * [SearchLocalization] 이 쓰는 컬렉션별 키 목록 캐시입니다. 에디터 전용입니다.
 *
 * 특징 / 지원기능 ::
 * + 컬렉션별 키 목록을 한 번 읽어 둡니다 (LocalizationKeyReader).
 * + 검색 팝업 라벨은 첫 '.' 앞을 폴더로 씁니다 (auth.tap_start -> auth/auth.tap_start).
 * + .asset 이 바뀌면 키 목록과 미리보기 테이블 캐시를 함께 버립니다.
 *
 * 주의사항 ::
 * + 읽기에 실패한 컬렉션은 캐시하지 않습니다. 다음 조회에서 다시 읽습니다.
 * =========================================================
 */
#endif

#if HCUP_UNITY_LOCALIZATION
using System;
using System.Collections.Generic;
using UnityEditor;

namespace HUnityLocalization.Editor {
    public static class LocalizationKeySearchCache {
        #region Const
        const char KEY_SEPARATOR = '.';
        const char LABEL_SEPARATOR = '/';
        #endregion

        #region Fields
        static readonly Dictionary<string, List<string>> keysByCollection = new(StringComparer.Ordinal);
        #endregion

        #region Public - Read
        /// <summary> 컬렉션의 키 목록(서수 정렬). 실패하면 error 에 원인과 조치를 담는다. </summary>
        public static bool TryGetKeys(string collectionName, out IReadOnlyList<string> keys, out string error) {
            error = string.Empty;
            if (keysByCollection.TryGetValue(collectionName ?? string.Empty, out List<string> cached)) {
                keys = cached;
                return true;
            }

            if (!LocalizationKeyReader.TryReadKeys(collectionName, out List<string> read, out error)) {
                keys = Array.Empty<string>();
                return false;
            }

            keysByCollection[collectionName] = read;
            keys = read;
            return true;
        }

        public static string ToLabel(string key) {
            int separator = key.IndexOf(KEY_SEPARATOR);
            return separator <= 0 ? key : $"{key.Substring(0, separator)}{LABEL_SEPARATOR}{key}";
        }
        #endregion

        #region Public - Invalidate
        /// <summary> 테이블이 바뀌면 다음 조회에서 다시 읽는다. </summary>
        public static void Invalidate() {
            keysByCollection.Clear();
            LocalizationKeyEditorText.Invalidate();
        }
        #endregion
    }

    /// <summary> 테이블 에셋이 바뀌면 키 목록 · 미리보기 캐시를 버린다. </summary>
    internal sealed class LocalizationKeyAssetWatcher : AssetPostprocessor {
        const string ASSET_EXTENSION = ".asset";

        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths) {
            // 공유 키 데이터와 문자열 테이블은 .asset 이다. 파일명 규칙에 의존하지 않고 확장자로만 거른다.
            if (_HasAsset(importedAssets) || _HasAsset(deletedAssets) || _HasAsset(movedAssets)) {
                LocalizationKeySearchCache.Invalidate();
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
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.03 LocalizationKeySearchCache.cs 베이스 코드 생성
 *
 * # 목적
 * - [SearchLocalization] 검색 팝업에 키 목록을 공급한다.
 *
 * # 설계 메모
 * - 삭제한 LocalizationKeyDropdownSource 의 라벨 규칙과 에셋 감시자를 옮겼다. int 키 ID 와 HDropdown 등록은 없앴다.
 * - 컬렉션 이름은 속성 인자로 받는다. 삭제한 LocalizationKeyEnumSettings 에 의존하지 않는다.
 *
 * =============================================================================
 */
#endif
