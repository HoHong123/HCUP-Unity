#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 문자열 테이블 컬렉션의 공유 키 목록을 읽는 에디터 도구입니다.
 *
 * 특징 / 지원기능 ::
 * + LocalizationEditorSettings 로 컬렉션을 찾아 SharedData 의 키를 서수 정렬로 돌려줍니다.
 *
 * 주의사항 ::
 * + 컬렉션이 없으면 false 와 원인 / 조치 문구를 돌려줍니다 (Import 를 먼저 실행).
 * =========================================================
 */
#endif

using System;
using System.Collections.Generic;
using UnityEditor.Localization;
using UnityEngine.Localization.Tables;

namespace HUnityLocalization.Editor {
    public static class LocalizationKeyReader {
        #region Public - Read
        public static bool TryReadKeys(string collectionName, out List<string> keys, out string error) {
            keys = new List<string>();
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(collectionName)) {
                error = "[LocalizationKeyReader] Table collection name is empty. Enter the collection name used by the import (default: Localization).";
                return false;
            }

            StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(collectionName);
            if (collection == null) {
                error = $"[LocalizationKeyReader] String table collection '{collectionName}' was not found. Run the localization import first or fix the collection name.";
                return false;
            }

            foreach (SharedTableData.SharedTableEntry entry in collection.SharedData.Entries) {
                if (!string.IsNullOrWhiteSpace(entry.Key)) keys.Add(entry.Key);
            }
            keys.Sort(StringComparer.Ordinal);
            return true;
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.02 LocalizationKeyReader.cs 베이스 코드 생성
 *
 * # 목적
 * - 열거형 생성기와 드롭다운 공급자가 같은 키 목록을 읽는다. 읽는 방식은 테이블 로더(HUnityLocalizationTableLoader)와 같다.
 *
 * =============================================================================
 */
#endif
