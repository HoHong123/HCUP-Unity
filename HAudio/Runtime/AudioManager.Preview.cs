#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using HAudio.Core;

/* =========================================================
 * @Jason - PKH
 * AudioManager의 에디터 preview partial 스크립트입니다.
 *
 * 주의사항 ::
 * 1. 에디터에서만 사용되는 디버그 보조 코드입니다.
 * 2. 실제 로딩 결과를 가공해 보여주지만 로딩 정책 자체를 바꾸지는 않습니다.
 * 3. 로드 여부는 재생과 같은 uid 경로로 확인합니다. 이름은 클립 참조가 가리키는 파일 이름입니다.
 * =========================================================
 */

namespace HAudio {
    public partial class AudioManager {
        readonly Dictionary<AudioCatalogSO, int> previewCatalogRefs = new Dictionary<AudioCatalogSO, int>();
        readonly HashSet<int> previewUids = new HashSet<int>();

        #region Public - Preview
        public AudioClipManagerSnapshot CreateSnapshot() {
            var snapshot = new AudioClipManagerSnapshot {
                ManagerName = GetType().Name,
                UidCount = previewUids.Count,
                EntryCount = previewUids.Count,
            };

            var uidToCatalogs = new Dictionary<int, List<string>>();
            var uidToName = new Dictionary<int, string>();

            foreach (var pair in previewCatalogRefs) {
                AudioCatalogSO catalog = pair.Key;
                if (!catalog) continue;

                int loadedCount = 0;
                int entryCount = catalog.Entries?.Count ?? 0;
                if (catalog.Entries != null) {
                    foreach (var entry in catalog.Entries) {
                        if (entry == null || entry.Uid == 0) continue;

                        _TrackCatalogName(uidToCatalogs, entry.Uid, catalog.name);
                        uidToName.TryAdd(entry.Uid, entry.EditorClipName);

                        if (_IsPreviewLoaded(entry.Uid, out _)) loadedCount++;
                    }
                }

                snapshot.Catalogs.Add(new AudioClipManagerSnapshot.CatalogGroup {
                    Name = catalog.name,
                    RefCount = pair.Value,
                    EntryCount = entryCount,
                    LoadedCount = loadedCount,
                });
            }

            List<int> orderedUids = new List<int>(previewUids);
            orderedUids.Sort();

            foreach (int uid in orderedUids) {
                bool isLoaded = _IsPreviewLoaded(uid, out AudioClip clip);
                if (isLoaded) snapshot.LoadedCount++;

                uidToCatalogs.TryGetValue(uid, out var catalogNames);
                uidToName.TryGetValue(uid, out string clipName);
                snapshot.Entries.Add(new AudioClipManagerSnapshot.Entry {
                    Uid = uid,
                    Name = string.IsNullOrEmpty(clipName) ? $"uid {uid}" : clipName,
                    IsLoaded = isLoaded,
                    Clip = clip,
                    ClipName = clip ? clip.name : string.Empty,
                    ClipLength = clip ? clip.length : 0f,
                    CatalogNames = catalogNames ?? new List<string>(),
                });
            }

            return snapshot;
        }
        #endregion

        #region Private - Preview
        private bool _IsPreviewLoaded(int uid, out AudioClip clip) {
            clip = null;
            return clipRepository != null && clipRepository.TryGet(uid, out clip) && clip;
        }

        private void _TrackPreviewUid(int uid) {
            if (uid == 0) return;
            previewUids.Add(uid);
        }

        private void _TrackPreviewCatalog(AudioCatalogSO catalog) {
            if (!catalog) return;

            if (previewCatalogRefs.TryGetValue(catalog, out int refCount)) {
                previewCatalogRefs[catalog] = refCount + 1;
            }
            else {
                previewCatalogRefs.Add(catalog, 1);
            }

            if (catalog.Entries == null) return;
            foreach (var entry in catalog.Entries) {
                if (entry == null) continue;
                _TrackPreviewUid(entry.Uid);
            }
        }

        private void _ReleasePreviewCatalog(AudioCatalogSO catalog) {
            if (!catalog) return;
            if (!previewCatalogRefs.TryGetValue(catalog, out int refCount)) return;

            if (refCount > 1) {
                previewCatalogRefs[catalog] = refCount - 1;
                return;
            }

            previewCatalogRefs.Remove(catalog);
        }

        private void _TrackCatalogName(
            Dictionary<int, List<string>> uidToCatalogs,
            int uid,
            string catalogName) {

            if (!uidToCatalogs.TryGetValue(uid, out var catalogNames)) {
                catalogNames = new List<string>();
                uidToCatalogs.Add(uid, catalogNames);
            }

            if (!catalogNames.Contains(catalogName)) {
                catalogNames.Add(catalogName);
            }
        }
        #endregion
    }
}

/* =========================================================
 * @Jason - PKH
 * 주요 기능 ::
 * 1. preview 대상 catalog와 uid를 추적합니다.
 * 2. 현재 상태를 AudioClipManagerSnapshot으로 변환합니다.
 *
 * 사용법 ::
 * 1. AudioManager 인스펙터 preview 확인 용도로 사용합니다.
 * 2. CreateSnapshot 호출 시 현재 추적 상태를 정리합니다.
 *
 * 이벤트 ::
 * 1. preview 추적 목록이 바뀌면 다음 스냅샷 내용이 갱신됩니다.
 * 2. 별도의 런타임 이벤트는 발생시키지 않습니다.
 *
 * 기타 ::
 * 1. 디버그용 HashSet과 Dictionary를 내부에서 유지합니다.
 * 2. 재생 로직과 해제 로직은 본체 AudioManager에 있습니다.
 * =========================================================
 * Dev Log
 * =========================================================
 * @Jason - PKH 2026.12.10 token 추적을 uid 추적으로
 *
 * # 변경
 * - previewTokens (string) 를 previewUids (int) 로 바꿨다. 로드 여부는 clipRepository.TryGet(uid) 로 본다.
 * - 스냅샷 엔트리 이름은 카탈로그 엔트리 참조의 파일 이름 (EditorClipName) 이다. 카탈로그 밖 uid 는 "uid {값}" 으로 표시한다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-10): 카탈로그 token 문자열을 없앴다. 재생 경로와 같은 uid 키로 확인해야 로드 상태가 맞다.
 * =========================================================
 */
#endif
