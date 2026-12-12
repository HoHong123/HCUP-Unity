using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR && ODIN_INSPECTOR
using Sirenix.OdinInspector;
#endif
using HAudio.Core;

namespace HAudio.AddOn {
    [Serializable]
    public sealed class SfxView {
        #region IMGUI Fields
#if UNITY_EDITOR && ODIN_INSPECTOR
        [Title("Catalogs")]
        [ListDrawerSettings]
#endif
        [AudioCatalogPreview]
        [SerializeField]
        List<AudioCatalogSO> catalogs = new();

        public IReadOnlyList<AudioCatalogSO> Catalogs => catalogs;
        #endregion

        #region ======== Editor Only ========
#if UNITY_EDITOR
#if ODIN_INSPECTOR
        [Title("Preview (Editor Only)")]
        [ReadOnly]
        [ListDrawerSettings(IsReadOnly = true)]
#endif
        [SerializeField]
        List<string> previews = new();

        public void EditorRebuildPreview() {
            previews ??= new List<string>();
            previews.Clear();

            if (catalogs == null || catalogs.Count < 1) return;
            HashSet<int> usedUids = new();

            for (int k = 0; k < catalogs.Count; k++) {
                var catalog = catalogs[k];
                if (!catalog)
                    continue;

                var entries = catalog.Entries;
                if (entries == null)
                    continue;

                for (int j = 0; j < entries.Count; j++) {
                    var entry = entries[j];
                    if (entry == null)
                        continue;

                    // 표시 이름은 클립 참조가 가리키는 파일 이름이다. 같은 uid 는 한 번만 보인다.
                    if (!usedUids.Add(entry.Uid)) continue;

                    string clipName = entry.EditorClipName;
                    previews.Add(string.IsNullOrEmpty(clipName) ? $"(empty reference) uid {entry.Uid}" : clipName);
                }
            }

            previews.Sort(System.StringComparer.Ordinal);
        }
#endif
#endregion
    }
}
