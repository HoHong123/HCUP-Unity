#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 에디터에서 키 ID 가 가져올 문자열을 미리 보여주는 도우미입니다. 파일 전체가 에디터 전용입니다.
 *
 * 특징 / 지원기능 ::
 * + 문자열 테이블 에셋을 직접 찾아 키 ID -> 키 -> 값을 돌려줍니다. 매니저와 Play 가 필요 없습니다.
 * + 프로젝트 기본 언어(Project Locale)의 테이블을 우선 쓰고, 없으면 처음 찾은 테이블을 씁니다.
 *
 * 주의사항 ::
 * + 인스펙터 미리보기 전용입니다. 런타임 조회는 UnityLocalizationManager.GetText(int) 를 씁니다.
 * + 호출마다 테이블 에셋을 찾습니다. OnValidate 처럼 값이 바뀔 때만 부릅니다.
 *
 * 사용법 ::
 * + OnValidate 에서 preview = LocalizationKeyEditorText.GetPreviewText(keyId);
 * =========================================================
 */

using UnityEditor;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace HUnityLocalization {
    public static class LocalizationKeyEditorText {
        #region Const
        const string DEFAULT_COLLECTION_NAME = "Localization";
        const string STRING_TABLE_FILTER = "t:StringTable";
        #endregion

        #region Public - Preview
        public static string GetPreviewText(int keyId) => GetPreviewText(keyId, DEFAULT_COLLECTION_NAME);

        /// <summary> "[언어코드] 값" 을 돌려준다. 찾지 못하면 이유를 괄호 문구로 돌려준다. </summary>
        public static string GetPreviewText(int keyId, string collectionName) {
            if (keyId == LocalizationKeyId.NONE) return "(None)";

            StringTable table = _FindTable(collectionName);
            if (table == null) return $"(Table collection '{collectionName}' not found. Run the localization import.)";

            string key = _FindKey(table.SharedData, keyId);
            if (key == null) return $"(Key id {keyId} not found. The key may have been renamed or removed. Pick it again.)";

            StringTableEntry entry = table.GetEntry(key);
            string value = entry == null ? string.Empty : entry.LocalizedValue;
            if (string.IsNullOrEmpty(value)) return $"[{table.LocaleIdentifier.Code}] (empty value for '{key}')";

            return $"[{table.LocaleIdentifier.Code}] {value}";
        }
        #endregion

        #region Private - Find
        private static StringTable _FindTable(string collectionName) {
            Locale projectLocale = LocalizationSettings.ProjectLocale;
            string preferredCode = projectLocale == null ? null : projectLocale.Identifier.Code;

            StringTable fallback = null;
            foreach (string guid in AssetDatabase.FindAssets(STRING_TABLE_FILTER)) {
                var table = AssetDatabase.LoadAssetAtPath<StringTable>(AssetDatabase.GUIDToAssetPath(guid));
                if (table == null || table.TableCollectionName != collectionName) continue;
                if (table.LocaleIdentifier.Code == preferredCode) return table;
                if (fallback == null) fallback = table;
            }
            return fallback;
        }

        private static string _FindKey(SharedTableData sharedData, int keyId) {
            foreach (SharedTableData.SharedTableEntry entry in sharedData.Entries) {
                if (LocalizationKeyId.FromKey(entry.Key) == keyId) return entry.Key;
            }
            return null;
        }
        #endregion
    }
}

/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.02 LocalizationKeyEditorText.cs 베이스 코드 생성
 *
 * # 목적
 * - [HDropdown] 으로 고른 키가 실제로 어떤 문자열을 가져오는지 인스펙터에서 확인한다 (사용자 요청).
 *
 * # 설계 메모
 * - 런타임 어셈블리에 두되 파일 전체를 에디터 전용으로 감싼다. 게임 코드의 OnValidate 가 호출할 수 있어야 하고,
 *   런타임 어셈블리는 Localization 에디터 어셈블리를 참조하지 않으므로 AssetDatabase 와 런타임 테이블 타입만 쓴다.
 *
 * =============================================================================
 */
#endif
