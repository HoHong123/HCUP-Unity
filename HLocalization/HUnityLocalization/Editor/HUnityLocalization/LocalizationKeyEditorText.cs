#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 에디터에서 로컬라이즈 키가 가져올 영어 문자열을 미리 보여주는 도우미입니다. 파일 전체가 에디터 전용입니다.
 *
 * 특징 / 지원기능 ::
 * + 컬렉션의 영어(en) 문자열 테이블 에셋을 찾아 키 -> 값을 돌려줍니다. 매니저와 Play 가 필요 없습니다.
 * + 테이블 참조는 컬렉션별로 캐시하고, 테이블 에셋이 바뀌면 LocalizationKeySearchCache 가 비웁니다.
 *
 * 주의사항 ::
 * + 인스펙터 미리보기 전용입니다. 런타임 조회는 UnityLocalizationManager.GetText(string) 를 씁니다.
 * + 키가 비었거나 테이블에 없으면 빈 문자열입니다. 영어 테이블이 없을 때만 이유를 괄호 문구로 돌려줍니다.
 *
 * 사용법 ::
 * + LocalizationKeyEditorText.GetPreviewText(key, collectionName) / GetPreviewText(keyId, collectionName)
 * =========================================================
 */
#endif

#if HCUP_UNITY_LOCALIZATION
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine.Localization.Tables;

namespace HUnityLocalization.Editor {
    public static class LocalizationKeyEditorText {
        #region Const
        const string PREVIEW_LOCALE_CODE = "en";
        const string STRING_TABLE_FILTER = "t:StringTable";
        #endregion

        #region Fields
        static readonly Dictionary<string, StringTable> tableByCollection = new(StringComparer.Ordinal);
        #endregion

        #region Public - Preview
        /// <summary> 키의 영어 문자열. 키가 비었거나 없으면 빈 문자열. </summary>
        public static string GetPreviewText(string key, string collectionName) {
            if (string.IsNullOrEmpty(key)) return string.Empty;

            if (!_TryGetTable(collectionName, out StringTable table)) {
                return $"(No '{PREVIEW_LOCALE_CODE}' table in collection '{collectionName}'. Run the localization import.)";
            }

            return _ValueOrEmpty(table.GetEntry(key));
        }

        /// <summary> 패키지 키 Id 의 영어 문자열. Id 가 0 이거나 없으면 빈 문자열. </summary>
        public static string GetPreviewText(long keyId, string collectionName) {
            if (keyId == 0) return string.Empty;

            if (!_TryGetTable(collectionName, out StringTable table)) {
                return $"(No '{PREVIEW_LOCALE_CODE}' table in collection '{collectionName}'. Run the localization import.)";
            }

            return _ValueOrEmpty(table.GetEntry(keyId));
        }

        public static void Invalidate() => tableByCollection.Clear();
        #endregion

        #region Private - Find
        private static string _ValueOrEmpty(StringTableEntry entry) => entry == null ? string.Empty : entry.LocalizedValue ?? string.Empty;

        private static bool _TryGetTable(string collectionName, out StringTable table) {
            table = null;
            if (string.IsNullOrWhiteSpace(collectionName)) return false;

            // 지운 에셋은 캐시에 남아 있어도 == null 이 된다.
            if (tableByCollection.TryGetValue(collectionName, out table) && table != null) return true;

            table = _FindTable(collectionName);
            if (table == null) return false;

            tableByCollection[collectionName] = table;
            return true;
        }

        private static StringTable _FindTable(string collectionName) {
            foreach (string guid in AssetDatabase.FindAssets(STRING_TABLE_FILTER)) {
                var candidate = AssetDatabase.LoadAssetAtPath<StringTable>(AssetDatabase.GUIDToAssetPath(guid));
                if (candidate == null || candidate.TableCollectionName != collectionName) continue;
                if (candidate.LocaleIdentifier.Code == PREVIEW_LOCALE_CODE) return candidate;
            }
            return null;
        }
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.03 패키지 키 Id 미리보기 추가
 *
 * # 변경
 * - GetPreviewText(long keyId, collectionName) 를 추가했다. en 테이블의 Id 표(GetEntry(long))로 찾는다.
 *
 * # 이유
 * - [SearchLocalization] long 필드 지원 (사용자 결정 A).
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 string 키 · 영어 고정 미리보기로 전환
 *
 * # 변경
 * - 입력을 int 키 ID 에서 string 키로 바꿨다. 키 ID 역탐색(_FindKey)을 없앴다.
 * - 표시 언어를 Project Locale 우선에서 영어(en) 고정으로 바꿨다. "[en]" 접두를 빼고 값만 돌려준다.
 * - 키가 비었거나 없으면 빈 문자열을 돌려준다. 컬렉션별 테이블 참조를 캐시한다 (OnGUI 마다 FindAssets 를 피함).
 * - 파일 전체를 HCUP_UNITY_LOCALIZATION 으로 감쌌다.
 *
 * # 이유
 * - 로컬라이즈 열거형 시스템 제거, [SearchLocalization] 미리보기 규격 (사용자 결정: 기본 영어, 토큰이 없으면 빈칸).
 *
 * =============================================================================
 * @Jason - PKH 2026.10.02 LocalizationKeyEditorText.cs 베이스 코드 생성
 *
 * # 목적
 * - [HDropdown] 으로 고른 키가 실제로 어떤 문자열을 가져오는지 인스펙터에서 확인한다 (사용자 요청).
 *
 * =============================================================================
 */
#endif
