#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 오디오 클립 목록 카탈로그입니다. 엔트리마다 token (파일 이름), uid (이름의 해시), 로드 주소, 미리듣기 클립을 가집니다.
 *
 * 특징 / 지원기능 ::
 * + uid 는 token 의 해시이며 카탈로그 Search 가 채웁니다. 게임 쪽 AudioClips enum 의 원소 값과 같습니다.
 * + 에디터 전용 Source Folders · Extra Clips 가 Search 의 입력입니다. 빌드에는 들어가지 않습니다.
 *
 * 사용법 ::
 * + SoundToolsWindow 의 "Catalog Generator" 탭에서 Search 로 만들고 고칩니다. 런타임 조회는 AudioCatalogRegistry 가 맡습니다.
 *
 * 주의사항 ::
 * + 엔트리를 손으로 고치지 않습니다. uid 가 이름의 해시와 다르면 Enum Generate 가 거부합니다.
 * + TryParseUid / TryParseName 은 이전 token 규약 "{uid}_{이름}" 전용입니다.
 * =========================================================
 */
#endif

using System;
using System.Collections.Generic;
using UnityEngine;
using HInspector;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace HAudio.Core {
    [CreateAssetMenu(
        fileName = "SoundCatalog",
        menuName = "HCUP/Sound/Sound Catalog")]
    public sealed class AudioCatalogSO : ScriptableObject {
        #region Public - Const
        // 인스펙터 클립 드롭다운([HDropdown])이 항목 공급자를 찾는 키.
        // 런타임 속성 인자와 에디터 등록부가 같은 상수를 봐야 오타로 어긋나지 않는다.
        public const string DROPDOWN_SOURCE_ID = "HAudio.Clips";
        #endregion

        #region Private - Const
        const string RESOURCE_ROOT = "Assets/Resources/";
        #endregion

        #region Public - Nested Types
        [Serializable]
        public sealed class Entry {
            #region Private - Serialized Fields
            // 분류용 enum. 개발자가 카탈로그를 읽을 때의 라벨이며 로드 키가 아니다.
            [SerializeField]
            AudioMajorCategory major;

            // 런타임 신원. token 의 해시이며 카탈로그 Search 가 채운다. 재생마다 문자열을 다루지 않으려고 따로 둔다.
            // 이 값이 게임 쪽 AudioClips enum 의 원소 값이 된다.
            [HTitle("Identity")]
            [SerializeField]
            int uid;

            [HTitle("Load Token")]
            [SerializeField]
            string token;

            [SerializeField]
            string path;

#if UNITY_EDITOR
            [HTitle("Editor Preview")]
            [SerializeField]
            AudioClip editorClip;
#endif
            #endregion

            #region Public - Properties
            public AudioMajorCategory Major => major;
            public int Uid => uid;
            public string Token => token;
            public string Path => path;
#if UNITY_EDITOR
            public AudioClip EditorClip => editorClip;
#endif
            #endregion

#if UNITY_EDITOR
            #region Public - Editor
            public void EditorSetMajor(AudioMajorCategory value) => major = value;
            public void EditorSetUid(int value) => uid = value;
            public void EditorSetToken(string value) => token = value;
            public void EditorSetPath(string value) => path = value;
            public void EditorSetClip(AudioClip value) => editorClip = value;
            #endregion
#endif
        }
        #endregion

        #region Private - Fields
        [SerializeField]
        List<Entry> entries = new();
#if UNITY_EDITOR
        // 이 카탈로그가 모으는 디렉토리 목록 (각각 하위 포함). 비어 있어도 된다. 에디터 전용.
        [SerializeField]
        List<DefaultAsset> sourceFolders = new();
        // 디렉토리 밖에서 더하는 클립. 여러 카탈로그가 같은 클립을 함께 쓸 수 있다. 에디터 전용.
        [SerializeField]
        List<AudioClip> extraClips = new();
#endif

        Dictionary<string, Entry> entryMap;
        #endregion

        #region Public - Properties
        public IReadOnlyList<Entry> Entries => entries;
#if UNITY_EDITOR
        public IReadOnlyList<DefaultAsset> SourceFolders => sourceFolders;
        public IReadOnlyList<AudioClip> ExtraClips => extraClips;
#endif
        #endregion

        #region Public - Cache
        public void BuildCache() {
            entryMap = new Dictionary<string, Entry>(entries.Count, StringComparer.Ordinal);

            for (int k = 0; k < entries.Count; k++) {
                Entry entry = entries[k];
                // Assert 는 릴리즈에서 제거된다 - 유효하지 않은 행은 런타임에도 건너뛴다.
                if (entry == null) {
                    Debug.LogError($"[AudioCatalogSO] Entry is null. index={k}", this);
                    continue;
                }
                string token = _NormalizeRuntimeToken(entry.Token);
                if (string.IsNullOrWhiteSpace(token)) {
                    Debug.LogError($"[AudioCatalogSO] Token is empty. index={k}", this);
                    continue;
                }
                if (entryMap.ContainsKey(token)) {
                    Debug.LogError($"[AudioCatalogSO] Duplicated token detected. token={token}, index={k}", this);
                    continue;
                }
                entryMap.Add(token, entry);
            }
        }

        public bool TryGet(string token, out Entry entry) {
            if (entryMap == null) BuildCache();
            return entryMap.TryGetValue(_NormalizeRuntimeToken(token), out entry);
        }

        // 에디터의 _NormalizeToken 은 확장자 제거까지 수행하는 저작용이라 런타임에서 쓸 수 없다
        // (#if UNITY_EDITOR 안에 있다). 런타임 정규화는 registry/repository 와 동일하게 Trim 만 한다.
        private static string _NormalizeRuntimeToken(string token) {
            if (string.IsNullOrWhiteSpace(token)) return string.Empty;
            return token.Trim();
        }
        #endregion

        #region Public - Token Identity
        // 이전 token 규약 "{uid}_{이름}" (예: "600003_Click") 해석. uid 필드가 비어 있던 옛 카탈로그 복구용이다.
        // 새 token 은 파일 이름 (C# 식별자) 이라 숫자로 시작하지 않으므로 TryParseUid 는 항상 false 다.

        /// <summary> token 접두의 uid 를 뽑는다. 규약을 어긴 token 이면 false. </summary>
        public static bool TryParseUid(string token, out int uid) {
            uid = 0;
            if (string.IsNullOrWhiteSpace(token)) return false;

            string trimmed = token.Trim();
            int separator = trimmed.IndexOf('_');
            // 구분자가 없거나, 맨 앞이거나, 숫자부가 없으면 규약 위반이다.
            if (separator < 1) return false;

            for (int k = 0; k < separator; k++) {
                if (!char.IsDigit(trimmed[k])) return false;
            }

            // int.Parse 대신 TryParse - 자릿수가 int 범위를 넘는 token 도 조용히 통과시키지 않는다.
            return int.TryParse(
                trimmed.Substring(0, separator),
                System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture,
                out uid);
        }

        /// <summary> 이전 규약 token 의 uid 접두를 뺀 이름부를 뽑는다. </summary>
        public static bool TryParseName(string token, out string name) {
            name = string.Empty;
            if (string.IsNullOrWhiteSpace(token)) return false;

            string trimmed = token.Trim();
            int separator = trimmed.IndexOf('_');
            if (separator < 1 || separator + 1 >= trimmed.Length) return false;

            name = trimmed.Substring(separator + 1);
            return !string.IsNullOrWhiteSpace(name);
        }
        #endregion

        #region Public - Load Key Builder
        public static string BuildResourcesLoadKey(string path, string token) {
            if (string.IsNullOrWhiteSpace(token)) return string.Empty;
            if (string.IsNullOrWhiteSpace(path)) return token;
            return $"{path.Trim('/')}/{token}";
        }

        public static string BuildAddressableLoadKey(string token) {
            return string.IsNullOrWhiteSpace(token) ? string.Empty : token;
        }
        #endregion

#if UNITY_EDITOR
        #region Public - Editor
        [ContextMenu("Editor/Clear Entries")]
        // 저장은 호출하는 쪽이 이 에셋만 한다 (SaveAssetIfDirty). 프로젝트 전체 저장을 하지 않는다.
        public void EditorClearEntries() {
            entries.Clear();
            EditorUtility.SetDirty(this);
        }

        public void EditorAddEntry(
            AudioMajorCategory major,
            string token,
            string path,
            AudioClip clip,
            int uid) {
            Entry entry = new Entry();
            entry.EditorSetMajor(major);
            entry.EditorSetToken(_NormalizeToken(token));
            entry.EditorSetPath(_NormalizeFolderPath(path));
            entry.EditorSetClip(clip);
            entry.EditorSetUid(uid);
            entries.Add(entry);
        }

        /// <summary> 이 카탈로그가 모으는 디렉토리 목록을 기록한다. 빈 칸은 뺀다. </summary>
        public void EditorSetSourceFolders(IEnumerable<DefaultAsset> folders) {
            sourceFolders.Clear();
            foreach (DefaultAsset folder in folders) {
                if (folder) sourceFolders.Add(folder);
            }
        }

        /// <summary> 디렉토리 밖에서 더하는 클립 목록을 기록한다. 빈 칸은 뺀다. </summary>
        public void EditorSetExtraClips(IEnumerable<AudioClip> clips) {
            extraClips.Clear();
            foreach (AudioClip clip in clips) {
                if (clip) extraClips.Add(clip);
            }
        }

        [ContextMenu("Editor/Update Token And Path From Clips")]
        public void EditorUpdateTokenAndPathFromClips() {
            bool changed = false;

            foreach (Entry entry in entries) {
                if (entry == null || entry.EditorClip == null) continue;

                string assetPath = AssetDatabase.GetAssetPath(entry.EditorClip);
                if (!_TryParseResourcesAsset(assetPath, out string folderPath, out string token))
                    continue;

                string normalizedToken = _NormalizeToken(token);
                string normalizedPath = _NormalizeFolderPath(folderPath);

                if (!string.Equals(entry.Token, normalizedToken, StringComparison.Ordinal)) {
                    entry.EditorSetToken(normalizedToken);
                    changed = true;
                }

                if (!string.Equals(entry.Path, normalizedPath, StringComparison.Ordinal)) {
                    entry.EditorSetPath(normalizedPath);
                    changed = true;
                }
            }

            if (!changed) return;

            EditorUtility.SetDirty(this);
            AssetDatabase.SaveAssets();
        }

        [ContextMenu("Editor/Resolve Clips From Token And Path")]
        public void EditorResolveClipsFromTokenAndPath() {
            bool changed = false;

            foreach (Entry entry in entries) {
                if (entry == null) continue;
                if (entry.EditorClip != null) continue;
                if (string.IsNullOrWhiteSpace(entry.Token)) continue;

                string resourcesLoadKey = BuildResourcesLoadKey(entry.Path, entry.Token);
                AudioClip clip = _TryLoadClipFromResourcesLoadKey(resourcesLoadKey);
                if (clip == null) continue;

                entry.EditorSetClip(clip);
                changed = true;
            }

            if (!changed) return;

            EditorUtility.SetDirty(this);
            AssetDatabase.SaveAssets();
        }
        #endregion

        #region Private - Editor Parse
        private static bool _TryParseResourcesAsset(
            string assetPath,
            out string folderPath,
            out string token) {
            folderPath = string.Empty;
            token = string.Empty;

            if (string.IsNullOrWhiteSpace(assetPath))
                return false;

            string normalizedAssetPath = assetPath.Replace("\\", "/");
            if (!normalizedAssetPath.StartsWith(RESOURCE_ROOT, StringComparison.OrdinalIgnoreCase))
                return false;

            string relativePath = normalizedAssetPath.Substring(RESOURCE_ROOT.Length);
            string pathWithoutExtension = System.IO.Path.ChangeExtension(relativePath, null)?.Replace("\\", "/");
            if (string.IsNullOrWhiteSpace(pathWithoutExtension))
                return false;

            token = System.IO.Path.GetFileName(pathWithoutExtension);
            folderPath = System.IO.Path.GetDirectoryName(pathWithoutExtension)?.Replace("\\", "/") ?? string.Empty;

            token = _NormalizeToken(token);
            folderPath = _NormalizeFolderPath(folderPath);
            return !string.IsNullOrWhiteSpace(token);
        }

        private static AudioClip _TryLoadClipFromResourcesLoadKey(string resourcesLoadKey) {
            if (string.IsNullOrWhiteSpace(resourcesLoadKey)) return null;

            string targetKey = resourcesLoadKey.Replace("\\", "/").Trim('/');
            string fileName = System.IO.Path.GetFileName(targetKey);
            if (string.IsNullOrWhiteSpace(fileName)) return null;

            string[] guids = AssetDatabase.FindAssets($"t:AudioClip {fileName}");
            foreach (string guid in guids) {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid).Replace("\\", "/");
                if (!_TryParseResourcesAsset(assetPath, out string folderPath, out string token)) continue;

                string candidateKey = BuildResourcesLoadKey(folderPath, token);
                if (!string.Equals(candidateKey, targetKey, StringComparison.Ordinal)) continue;

                return AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
            }

            return null;
        }

        private static string _NormalizeToken(string token) {
            if (string.IsNullOrWhiteSpace(token)) return string.Empty;
            return System.IO.Path.ChangeExtension(token.Trim(), null)?.Trim() ?? string.Empty;
        }

        private static string _NormalizeFolderPath(string path) {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;

            string normalized = path.Replace("\\", "/").Trim();

            if (normalized.StartsWith(RESOURCE_ROOT, StringComparison.OrdinalIgnoreCase)) {
                normalized = normalized.Substring(RESOURCE_ROOT.Length);
            }

            normalized = normalized.Trim('/');

            string fileName = System.IO.Path.GetFileName(normalized);
            string extension = System.IO.Path.GetExtension(fileName);

            if (!string.IsNullOrWhiteSpace(extension)) {
                normalized = System.IO.Path.GetDirectoryName(normalized)?.Replace("\\", "/")?.Trim('/') ?? string.Empty;
            }

            return normalized;
        }
        #endregion
#endif
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.04 EditorClearEntries 의 전체 저장 제거
 *
 * # 변경
 * - EditorClearEntries 가 AssetDatabase.SaveAssets 를 부르지 않는다. 유일한 호출부 (카탈로그 Search) 가 이 에셋만 저장한다.
 *
 * # 이유
 * - 리뷰 V6 (2026-12-04): 사용자가 저장하지 않은 다른 에셋까지 저장했다. 비운 뒤 예외가 나면 빈 카탈로그가 디스크에 남을 수 있었다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 디렉토리를 목록으로
 *
 * # 변경
 * - sourceFolder (하나) 를 sourceFolders (목록) 로 바꿨다. SourceFolders, EditorSetSourceFolders.
 *
 * # 이유
 * - 사용자 결정 (2026-12-03): 기존 카탈로그에 폴더를 더 추가할 수 있어야 한다. 이 필드로 저장된 데이터는 아직 없다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 Extra Clips 추가
 *
 * # 변경
 * - 에디터 전용 extraClips (디렉토리 밖 클립 목록) 와 ExtraClips, EditorSetExtraClips 를 추가했다. sourceFolder 는 없어도 된다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-03): 여러 카탈로그가 같은 클립을 쓸 수 있다 (몬스터 공통 공격음). 폴더 전체가 아닌 특정 파일만 필요할 수 있다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 카탈로그 UID 제거, uid 는 token 해시
 *
 * # 변경
 * - catalogUid, lastClipNumber, EditorSetIdentity 를 지우고 EditorSetSourceFolder 만 남겼다.
 * - 엔트리 uid 는 token 의 해시 (AudioCatalogSearch.ToUid) 다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-03): 열거형 이름이 UID 다. 카탈로그 SO 의 신원은 token 이 맡는다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 카탈로그 신원 추가
 *
 * # 변경
 * - catalogUid (6자리), lastClipNumber (마지막으로 준 클립 번호), 에디터 전용 sourceFolder 를 추가했다. EditorSetIdentity 로 기록한다.
 * - EditorAddEntry 가 uid 를 인자로 받는다. token 접두 "{uid}_" 파싱을 지웠다.
 *
 * # 이유
 * - 사용자 설계 (2026-12-03): 디렉토리 = 카탈로그, 카탈로그 SO 가 UID 의 정본이다. 파일 이름에는 번호가 없다.
 *
 * # 주의
 * - sourceFolder 는 기존 editorClip 과 같은 #if UNITY_EDITOR 직렬화 필드다.
 *
 * =============================================================================
 */
#endif
