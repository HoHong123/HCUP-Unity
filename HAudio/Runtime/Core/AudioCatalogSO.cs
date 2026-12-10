#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 오디오 클립 목록 카탈로그입니다. 엔트리마다 uid (파일 이름의 해시), Resources 경로, 클립 참조 (AssetReference) 를 가집니다.
 *
 * 특징 / 지원기능 ::
 * + uid 는 파일 이름의 해시이며 카탈로그 Search 가 채웁니다. 게임 쪽 AudioClips enum 의 원소 값과 같습니다.
 * + Addressable 모드는 클립 참조의 GUID 로, Resources 모드는 path 로 로드합니다. 이름 문자열은 저장하지 않습니다.
 * + 에디터 전용 Source Folders · Extra Clips 가 Search 의 입력입니다. 빌드에는 들어가지 않습니다.
 *
 * 사용법 ::
 * + SoundToolsWindow 의 "Catalog Generator" 탭에서 Search 로 만들고 고칩니다. 런타임 조회는 AudioCatalogRegistry 가 맡습니다.
 *
 * 주의사항 ::
 * + 엔트리를 손으로 고치지 않습니다. uid 가 파일 이름의 해시와 다르면 Enum Generate 가 거부합니다.
 * + 에디터 표시 이름은 참조가 가리키는 파일 이름입니다 (EditorClipName). 파일 이름을 바꾸면 다시 Search 해야 uid 가 맞습니다.
 * =========================================================
 */
#endif

using System;
using System.Collections.Generic;
using UnityEngine;
using HInspector;
using HResource.Provider;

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

#if UNITY_EDITOR
        #region Private - Const
        const string RESOURCE_ROOT = "Assets/Resources/";
        const string AUDIO_CLIP_FILTER = "t:AudioClip";
        #endregion
#endif

        #region Public - Nested Types
        [Serializable]
        public sealed class Entry {
            #region Private - Serialized Fields
#if UNITY_EDITOR
            // 에디터 표시 전용 분류 라벨 (정렬 · 검색). 로드 · 재생에 쓰이지 않아 빌드에서 빠진다.
            [SerializeField]
            AudioMajorCategory major;
#endif

            // 런타임 신원. 파일 이름의 해시이며 카탈로그 Search 가 채운다. 이 값이 게임 쪽 AudioClips enum 의 원소 값이 된다.
            [HTitle("Identity")]
            [SerializeField]
            int uid;

            // Resources 모드 전용 로드 경로 (Resources 기준, 확장자 없음). Resources 밖 클립은 빈 문자열이다.
            [HTitle("Load")]
            [SerializeField]
            string path;

            // Addressable 모드의 로드 참조. 키는 이 참조의 GUID 다. 에디터 미리듣기 · 표시 이름도 이 참조에서 얻는다.
            [SerializeField]
            AssetReferenceAudioClip clipReference;
            #endregion

            #region Public - Properties
            public int Uid => uid;
            public string Path => path;
            public AssetReferenceAudioClip ClipReference => clipReference;
#if UNITY_EDITOR
            /// <summary> 에디터 표시 전용 분류 라벨. 빌드에는 없다. </summary>
            public AudioMajorCategory EditorMajor => major;

            /// <summary> 참조의 GUID. 참조가 비어 있으면 빈 문자열. </summary>
            public string EditorClipGuid => clipReference != null && clipReference.AssetGUID != null ? clipReference.AssetGUID : string.Empty;

            /// <summary> 참조가 가리키는 에셋 경로. 참조가 비었거나 에셋이 없으면 빈 문자열. </summary>
            public string EditorClipAssetPath => EditorClipGuid.Length > 0 ? AssetDatabase.GUIDToAssetPath(EditorClipGuid) : string.Empty;

            /// <summary> 표시 · 검색 · 열거형 이름. 참조가 가리키는 파일 이름 (확장자 제외). 저장하지 않는다. </summary>
            public string EditorClipName => System.IO.Path.GetFileNameWithoutExtension(EditorClipAssetPath);

            /// <summary> 미리듣기 · 표시용 클립. 참조 GUID 로 찾는다. </summary>
            public AudioClip EditorClip {
                get {
                    string assetPath = EditorClipAssetPath;
                    return assetPath.Length > 0 ? AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath) : null;
                }
            }
#endif
            #endregion

#if UNITY_EDITOR
            #region Public - Editor
            public void EditorSetMajor(AudioMajorCategory value) => major = value;
            public void EditorSetUid(int value) => uid = value;
            public void EditorSetPath(string value) => path = value;
            public void EditorSetClipGuid(string value) => clipReference = new AssetReferenceAudioClip(value ?? string.Empty);

            public void EditorSetClip(AudioClip value) {
                string guid = value ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(value)) : string.Empty;
                EditorSetClipGuid(guid);
            }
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
        #endregion

        #region Public - Properties
        public IReadOnlyList<Entry> Entries => entries;
#if UNITY_EDITOR
        public IReadOnlyList<DefaultAsset> SourceFolders => sourceFolders;
        public IReadOnlyList<AudioClip> ExtraClips => extraClips;
#endif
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
            string path,
            string clipGuid,
            int uid) {
            Entry entry = new Entry();
            entry.EditorSetMajor(major);
            entry.EditorSetPath(_NormalizeResourcesPath(path));
            entry.EditorSetClipGuid(clipGuid);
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

        [ContextMenu("Editor/Update Paths From Clips")]
        public void EditorUpdatePathsFromClips() {
            bool changed = false;

            foreach (Entry entry in entries) {
                if (entry == null) continue;
                if (!_TryParseResourcesAsset(entry.EditorClipAssetPath, out string loadPath)) continue;
                if (string.Equals(entry.Path, loadPath, StringComparison.Ordinal)) continue;

                entry.EditorSetPath(loadPath);
                changed = true;
            }

            if (!changed) return;

            EditorUtility.SetDirty(this);
            AssetDatabase.SaveAssets();
        }

        [ContextMenu("Editor/Resolve Clips From Paths")]
        public void EditorResolveClipsFromPaths() {
            bool changed = false;

            foreach (Entry entry in entries) {
                if (entry == null) continue;
                if (entry.EditorClip != null) continue;
                if (string.IsNullOrWhiteSpace(entry.Path)) continue;

                string clipGuid = _FindClipGuidAtResourcesPath(entry.Path);
                if (clipGuid.Length == 0) continue;

                entry.EditorSetClipGuid(clipGuid);
                changed = true;
            }

            if (!changed) return;

            EditorUtility.SetDirty(this);
            AssetDatabase.SaveAssets();
        }
        #endregion

        #region Private - Editor Parse
        // "Assets/Resources/A/B.wav" -> "A/B". Resources 밖이면 false.
        private static bool _TryParseResourcesAsset(string assetPath, out string loadPath) {
            loadPath = string.Empty;
            if (string.IsNullOrWhiteSpace(assetPath)) return false;

            string normalizedAssetPath = assetPath.Replace("\\", "/");
            if (!normalizedAssetPath.StartsWith(RESOURCE_ROOT, StringComparison.OrdinalIgnoreCase)) return false;

            loadPath = _NormalizeResourcesPath(normalizedAssetPath);
            return loadPath.Length > 0;
        }

        private static string _FindClipGuidAtResourcesPath(string resourcesPath) {
            string targetPath = _NormalizeResourcesPath(resourcesPath);
            string fileName = System.IO.Path.GetFileName(targetPath);
            if (string.IsNullOrWhiteSpace(fileName)) return string.Empty;

            foreach (string guid in AssetDatabase.FindAssets($"{AUDIO_CLIP_FILTER} {fileName}")) {
                if (!_TryParseResourcesAsset(AssetDatabase.GUIDToAssetPath(guid), out string candidate)) continue;
                if (string.Equals(candidate, targetPath, StringComparison.Ordinal)) return guid;
            }

            return string.Empty;
        }

        // Resources 로드 경로 정규화: 구분자 '/', "Assets/Resources/" 접두 · 확장자 · 앞뒤 '/' 제거.
        private static string _NormalizeResourcesPath(string path) {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;

            string normalized = path.Replace("\\", "/").Trim();
            if (normalized.StartsWith(RESOURCE_ROOT, StringComparison.OrdinalIgnoreCase)) {
                normalized = normalized.Substring(RESOURCE_ROOT.Length);
            }

            if (System.IO.Path.HasExtension(normalized)) {
                normalized = System.IO.Path.ChangeExtension(normalized, null)?.Replace("\\", "/") ?? string.Empty;
            }

            return normalized.Trim('/');
        }
        #endregion
#endif
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.10 major 를 에디터 전용으로
 *
 * # 변경
 * - Entry.major 필드를 #if UNITY_EDITOR 안으로 옮기고 속성 Major 를 에디터 전용 EditorMajor 로 바꿨다.
 *
 * # 이유
 * - 사용자 지시 (2026-12-10): major 는 에디터 카탈로그 화면의 표시 · 정렬 · 검색에만 쓰이고 런타임 참조가 0 이다 (코드 확인).
 *
 * # 주의
 * - Entry 는 에디터 전용 필드와 AssetReferenceAudioClip (제네릭 AssetReferenceT 파생) 을 함께 가진다. Unity 2022~2023 에 이 조합의
 *   IL2CPP 빌드 직렬화 오류 보고가 있다 (issuetracker 21719). 플레이어 빌드에서 카탈로그 로드를 한 번 확인해야 한다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.10 token 제거, 클립 참조 (AssetReference) 로 로드
 *
 * # 변경
 * - Entry 의 token 과 에디터 전용 editorClip 을 지우고 AssetReferenceAudioClip clipReference 를 넣었다. Addressable 모드 키는 이 참조의 GUID 다.
 * - path 는 Resources 모드 전용 전체 로드 경로 (Resources 기준, 확장자 없음) 다. token 과 합치지 않는다.
 * - token 캐시 (BuildCache · TryGet), TryParseUid · TryParseName, BuildResourcesLoadKey · BuildAddressableLoadKey 를 지웠다.
 * - 에디터 표시 이름은 참조가 가리키는 파일 이름 (EditorClipName) 이다. EditorClip 은 참조 GUID 로 찾는다.
 * - EditorAddEntry 가 token · AudioClip 대신 path 와 클립 GUID 를 받는다. 메뉴는 Update Paths From Clips · Resolve Clips From Paths 로 바꿨다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-10): 카탈로그는 AssetReference 로 클립을 가리키고, Addressables 주소를 파일 이름과 맞출 필요를 없앤다. token 문자열은 쓰지 않는다.
 *
 * # 주의
 * - 기존 카탈로그 에셋의 token · editorClip 값은 다음 저장 때 사라진다. 참조가 비어 있으므로 Catalog Generator 에서 다시 Search 해야 한다.
 * - path 의 의미가 폴더에서 전체 경로로 바뀌었다. 옛 카탈로그의 path 는 Search 로 다시 써야 Resources 모드에서 로드된다.
 *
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
