using System.Collections.Generic;
using UnityEngine.Assertions;
using HAudio.Core;
using HDiagnosis.Logger;

#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * AudioCatalogSO 를 uid 로 인덱싱하는 런타임 레지스트리 스크립트입니다.
 *
 * 주의사항 ::
 * 1. RegisterCatalog와 ReleaseCatalog는 짝을 맞춰 사용해야 합니다.
 * 2. 동일 uid 충돌은 같은 엔트리 의미 (uid · path · 참조 GUID) 일 때만 허용됩니다.
 * 3. uid 가 0 인 엔트리는 등록하지 않고 오류를 남깁니다. 카탈로그를 다시 Search 해야 합니다.
 * =========================================================
 */
#endif

namespace HAudio.Catalog {
    public sealed class AudioCatalogRegistry {
        #region Nested Types
        sealed class EntrySlot {
            public AudioCatalogSO.Entry Entry { get; private set; }
            public int RefCount { get; private set; }

            public EntrySlot(AudioCatalogSO.Entry entry) {
                Entry = entry;
                RefCount = 1;
            }

            public void Retain() {
                RefCount++;
            }

            public int Release() {
                if (RefCount > 0) RefCount--;
                return RefCount;
            }
        }
        #endregion

        #region Fields
        readonly Dictionary<AudioCatalogSO, int> catalogRefTable = new();
        // 재생 경로의 유일한 인덱스 (int 해시 = 항등, 할당 0).
        readonly Dictionary<int, EntrySlot> uidEntryTable = new();
        #endregion

        #region Properties
        public int CatalogCount => catalogRefTable.Count;
        public int EntryCount => uidEntryTable.Count;
        #endregion

        #region Public - Catalog
        public int RegisterCatalog(AudioCatalogSO catalog) {
            Assert.IsNotNull(catalog, "[AudioCatalogRegistry] catalog is null.");
            if (!catalog) return 0;

            if (catalogRefTable.TryGetValue(catalog, out var currentRefCount)) {
                currentRefCount++;
                catalogRefTable[catalog] = currentRefCount;
                return currentRefCount;
            }

            catalogRefTable.Add(catalog, 1);

            foreach (var entry in catalog.Entries) {
                _RegisterEntry(catalog, entry);
            }

            return 1;
        }

        public int ReleaseCatalog(
            AudioCatalogSO catalog,
            List<AudioCatalogSO.Entry> removedEntries = null) {

            Assert.IsNotNull(catalog, "[AudioCatalogRegistry] catalog is null.");
            if (!catalog) return 0;
            if (!catalogRefTable.TryGetValue(catalog, out var currentRefCount)) return 0;

            if (currentRefCount > 1) {
                currentRefCount--;
                catalogRefTable[catalog] = currentRefCount;
                return currentRefCount;
            }

            catalogRefTable.Remove(catalog);

            foreach (var entry in catalog.Entries) {
                if (_ReleaseEntry(entry)) {
                    removedEntries?.Add(entry);
                }
            }

            return 0;
        }

        public void Clear() {
            catalogRefTable.Clear();
            uidEntryTable.Clear();
        }
        #endregion

        #region Public - Lookup
        /// <summary> uid 로 조회한다. 재생 경로의 진입점 - 문자열을 만지지 않는다. </summary>
        public bool TryGetEntry(int uid, out AudioCatalogSO.Entry entry) {
            entry = null;
            if (uid == 0) return false;
            if (!uidEntryTable.TryGetValue(uid, out var slot)) return false;

            entry = slot.Entry;
            return entry != null;
        }

        public bool ContainsUid(int uid) {
            if (uid == 0) return false;
            return uidEntryTable.ContainsKey(uid);
        }
        #endregion

        #region Private - Register
        private void _RegisterEntry(AudioCatalogSO catalog, AudioCatalogSO.Entry entry) {
            Assert.IsNotNull(entry, "[AudioCatalogRegistry] entry is null.");
            if (entry == null) return;

            // uid 0 은 조회 실패 값이다. Assert 는 릴리즈에서 빠지므로 로그로 남기고 건너뛴다.
            if (entry.Uid == 0) {
                HLogger.Error(
                    $"[AudioCatalogRegistry] Entry uid is 0 and was not registered. catalog={catalog.name}. " +
                    "Search the catalog again in SoundToolsWindow > Catalog Generator.");
                return;
            }

            if (uidEntryTable.TryGetValue(entry.Uid, out var slot)) {
                Assert.IsNotNull(slot.Entry, $"[AudioCatalogRegistry] Uid collision detected. uid={entry.Uid}");
                _AssertEquivalentEntry(slot.Entry, entry);
                slot.Retain();
                return;
            }

            uidEntryTable.Add(entry.Uid, new EntrySlot(entry));
        }

        private bool _ReleaseEntry(AudioCatalogSO.Entry entry) {
            Assert.IsNotNull(entry, "[AudioCatalogRegistry] entry is null.");
            if (entry == null || entry.Uid == 0) return false;
            if (!uidEntryTable.TryGetValue(entry.Uid, out var slot)) return false;
            if (slot.Release() > 0) return false;

            uidEntryTable.Remove(entry.Uid);
            return true;
        }
        #endregion

        #region Private - Compare
        // 같은 uid 는 같은 클립이어야 한다. uid · Resources 경로 · 참조 GUID 를 비교한다.
        private void _AssertEquivalentEntry(AudioCatalogSO.Entry existing, AudioCatalogSO.Entry incoming) {
            Assert.IsNotNull(existing, "[AudioCatalogRegistry] existing entry is null.");
            Assert.IsNotNull(incoming, "[AudioCatalogRegistry] incoming entry is null.");
            if (existing == null || incoming == null) return;

            bool isEquivalent =
                existing.Uid == incoming.Uid &&
                string.Equals(_NormalizePath(existing.Path), _NormalizePath(incoming.Path), System.StringComparison.Ordinal) &&
                string.Equals(_GetReferenceGuid(existing), _GetReferenceGuid(incoming), System.StringComparison.Ordinal);

            Assert.IsTrue(
                isEquivalent,
                $"[AudioCatalogRegistry] Active catalogs contain conflicting entries for uid={incoming.Uid}. Search both catalogs again.");
        }

        private static string _GetReferenceGuid(AudioCatalogSO.Entry entry) {
            if (entry.ClipReference == null || entry.ClipReference.AssetGUID == null) return string.Empty;
            return entry.ClipReference.AssetGUID;
        }
        #endregion

        #region Private - Normalize
        private static string _NormalizePath(string path) {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;
            return path.Replace("\\", "/").Trim().Trim('/');
        }
        #endregion

    }
}

#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 주요 기능 ::
 * 1. catalog ref count를 관리합니다.
 * 2. uid 기준으로 AudioCatalogSO.Entry를 조회합니다.
 * 3. 활성 catalog 집합과 uid 인덱스를 함께 유지합니다.
 *
 * 사용법 ::
 * 1. catalog preload 전에 RegisterCatalog를 호출합니다.
 * 2. catalog 사용이 끝나면 ReleaseCatalog로 참조를 줄입니다.
 * 3. uid lookup이 필요할 때 TryGetEntry를 사용합니다.
 *
 * 이벤트 ::
 * 1. catalog 등록 시 ref count가 증가합니다.
 * 2. ref count가 0이 되면 관련 entry 인덱스가 제거됩니다.
 *
 * 기타 ::
 * 1. source 로딩은 직접 수행하지 않습니다.
 * =========================================================
 * Dev Log
 * =========================================================
 * @Jason - PKH 2026.12.10 token 축 제거, uid 단일 인덱스
 *
 * # 변경
 * - tokenEntryTable, TryGetEntry(string), ContainsToken, UidEntryCount 를 지웠다. EntryCount 는 uid 인덱스 수다.
 * - token 에서 uid 를 복구하던 _TryResolveUid 를 지웠다. uid 0 엔트리는 오류를 남기고 등록하지 않는다.
 * - 같은 uid 의 동등 비교는 uid · path · 참조 GUID 다 (major · token 비교 제거).
 *
 * # 이유
 * - 사용자 결정 (2026-12-10): 카탈로그에서 token 문자열을 없애고 클립 참조 (AssetReference) 로 로드한다.
 *
 * # 주의
 * - 등록 판정은 이제 uid 축 하나라 ReleaseCatalog 의 removedEntries 도 uid 축 기준이다.
 * =========================================================
 */
#endif
