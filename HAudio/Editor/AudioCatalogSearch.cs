#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 카탈로그 Search 의 계산부입니다. AssetDatabase 를 쓰지 않는 순수 C# 입니다.
 *
 * 특징 / 지원기능 ::
 * + UID: 파일 이름의 해시입니다. 같은 이름이면 언제나 같은 값이라 저장할 번호가 없습니다.
 * + 검사: 파일 이름 (식별자 · 예약어 · 같은 이름, 대소문자 구분), 해시 겹침, 디렉토리 범위 겹침. 다른 카탈로그 소속은 경고만 합니다.
 * + 변경 로그: 이전 엔트리와 비교해 추가 · 제거 · 경로 변경을 남깁니다.
 *
 * 주의사항 ::
 * + 이름이 곧 식별자입니다. 이름을 바꾸면 다른 클립이 되어 저장된 값 (씬 · 프리팹) 이 끊깁니다.
 * + 해시는 FNV-1a 32비트의 양수 부분입니다. 값을 바꾸면 이미 저장된 모든 값이 바뀌므로 함수를 고치지 않습니다.
 *
 * 사용 ::
 * + AudioCatalogGeneratorPanel 이 스캔 결과와 기존 카탈로그 정보를 넘겨 부릅니다.
 * =========================================================
 */
#endif

using System;
using System.Collections.Generic;
using System.Linq;
using HUtil.Editor.EnumGenerator;

namespace HAudio.Editor {
    public static class AudioCatalogSearch {
        #region Const
        const uint FNV_OFFSET_BASIS = 2166136261;
        const uint FNV_PRIME = 16777619;
        const uint POSITIVE_MASK = 0x7FFFFFFF;
        const char PATH_SEPARATOR = '/';
        const string LOG_TAG = "[AudioCatalog]";
        #endregion

        #region Public - Uid
        /// <summary> 파일 이름 (확장자 제외) 의 UID. FNV-1a 32비트를 양수로 자른 값이다. 0 은 조회 실패 값이라 Search 가 막는다. </summary>
        public static int ToUid(string name) {
            uint hash = FNV_OFFSET_BASIS;
            foreach (char character in name) {
                hash ^= character;
                hash *= FNV_PRIME;
            }
            return (int)(hash & POSITIVE_MASK);
        }

        /// <summary> 서로 다른 이름이 같은 UID 를 받으면 에러. UID 0 도 에러. </summary>
        public static void ValidateUids(IReadOnlyList<(string Name, int Uid)> items, List<string> errors) {
            var firstNameByUid = new Dictionary<int, string>();
            foreach ((string name, int uid) in items) {
                if (uid == 0) {
                    errors.Add($"{LOG_TAG} Uid of the name is 0, which means 'not found' at runtime. name={name}. Rename the file.");
                    continue;
                }

                if (firstNameByUid.TryGetValue(uid, out string firstName)) {
                    if (firstName != name) errors.Add($"{LOG_TAG} Two names have the same uid. uid={uid}, first={firstName}, second={name}. Rename one of the files.");
                    continue;
                }

                firstNameByUid.Add(uid, name);
            }
        }
        #endregion

        #region Public - Validate
        /// <summary> 파일 이름이 열거형 멤버가 될 수 있는지 본다. 식별자 · 예약어 · 같은 이름 (대소문자 구분). </summary>
        public static void ValidateNames(IReadOnlyList<(string AssetPath, string FileName)> clips, List<string> errors) {
            var firstPathByName = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach ((string assetPath, string fileName) in clips) {
                if (!EnumGeneratorCore.IsValidIdentifier(fileName)) {
                    errors.Add($"{LOG_TAG} File name is not a valid C# identifier. path={assetPath}, name={fileName}. " +
                               $"Rename the file so it starts with a letter or '_' and uses only letters, digits and '_' (for example {EnumGeneratorCore.ToIdentifier(fileName)}).");
                    continue;
                }

                if (EnumGeneratorCore.IsCSharpKeyword(fileName)) {
                    errors.Add($"{LOG_TAG} File name is a C# keyword. path={assetPath}, name={fileName}. Rename the file (for example {fileName}_sfx).");
                    continue;
                }

                if (firstPathByName.TryGetValue(fileName, out string firstPath)) {
                    errors.Add($"{LOG_TAG} Duplicate audio file name in the catalog folder. name={fileName}, first={firstPath}, second={assetPath}. Rename one of the files.");
                    continue;
                }

                firstPathByName.Add(fileName, assetPath);
            }
        }

        /// <summary> 다른 카탈로그의 디렉토리가 이 디렉토리의 조상 · 자손 · 같은 폴더면 에러. </summary>
        public static void ValidateOverlap(
            string folderPath, IReadOnlyList<(string CatalogName, string FolderPath)> otherFolders, List<string> errors) {
            foreach ((string catalogName, string otherPath) in otherFolders) {
                if (!_IsWithin(folderPath, otherPath) && !_IsWithin(otherPath, folderPath)) continue;

                errors.Add($"{LOG_TAG} Catalog folders overlap. folder={folderPath}, other={otherPath} ({catalogName}). " +
                           "A catalog collects its folder and every subfolder, so one clip would be listed twice. Pick folders that do not contain each other.");
            }
        }

        /// <summary> 스캔한 이름이 다른 카탈로그에도 있으면 경고한다. 의도한 이동인지는 Generate 가 사람에게 묻는다. </summary>
        public static void FindForeignNames(
            IReadOnlyList<(string Name, string AssetPath)> clips,
            IReadOnlyDictionary<string, string> otherCatalogByName,
            List<string> warnings) {
            foreach ((string name, string assetPath) in clips) {
                if (!otherCatalogByName.TryGetValue(name, out string catalogName)) continue;

                warnings.Add($"{LOG_TAG} Name is also listed in another catalog. name={name}, path={assetPath}, catalog={catalogName}. " +
                             "A shared clip (same file) is fine. A different file or a move is checked when you Generate.");
            }
        }
        #endregion

        #region Public - Diff
        /// <summary> 이전 엔트리와 새 스캔을 이름으로 비교해 추가 · 제거 · 경로 변경을 changes 에 남긴다. </summary>
        public static void Diff(
            IReadOnlyList<(string Name, string AssetPath)> previous,
            IReadOnlyList<(string Name, string AssetPath)> current,
            List<string> changes) {
            var previousPathByName = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach ((string name, string assetPath) in previous) previousPathByName[name] = assetPath;
            var currentNames = new HashSet<string>(current.Select(item => item.Name), StringComparer.Ordinal);

            foreach ((string name, string assetPath) in current.OrderBy(item => item.Name, StringComparer.Ordinal)) {
                if (!previousPathByName.TryGetValue(name, out string previousPath)) {
                    changes.Add($"{LOG_TAG} Added :: {name} uid={ToUid(name)}, {assetPath}");
                    continue;
                }

                if (previousPath != assetPath) changes.Add($"{LOG_TAG} Moved :: {name}, {previousPath} -> {assetPath}");
            }

            foreach ((string name, string assetPath) in previous.OrderBy(item => item.Name, StringComparer.Ordinal)) {
                if (!currentNames.Contains(name)) changes.Add($"{LOG_TAG} Removed :: {name} uid={ToUid(name)}, {assetPath}");
            }
        }

        /// <summary> 이전 엔트리 가운데 새 스캔에 없는 이름. 덮어쓰기 전에 사람에게 보여 준다. </summary>
        public static List<string> FindRemovedNames(
            IReadOnlyList<(string Name, string AssetPath)> previous, IReadOnlyList<(string Name, string AssetPath)> current) {
            var currentNames = new HashSet<string>(current.Select(item => item.Name), StringComparer.Ordinal);
            return previous.Select(item => item.Name).Where(name => !currentNames.Contains(name)).Distinct(StringComparer.Ordinal).ToList();
        }
        #endregion

        #region Private
        private static bool _IsWithin(string path, string container) =>
            path == container || path.StartsWith(container + PATH_SEPARATOR, StringComparison.Ordinal);
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.10 ToUid 인자 이름
 *
 * # 변경
 * - ToUid 의 인자 이름을 token 에서 name 으로 바꿨다. 계산은 그대로라 생성된 AudioClips 값이 바뀌지 않는다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-10): 카탈로그 token 필드를 없앴다. 이름은 클립 참조가 가리키는 파일 이름이다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.04 FindRemovedNames
 *
 * # 변경
 * - FindRemovedNames 추가: 이전 엔트리 중 새 스캔에 없는 이름. Search 가 덮어쓰기 전에 확인 창에 쓴다.
 *
 * # 이유
 * - 리뷰 V4 (2026-12-04): 패널의 오래된 목록으로 Search 하면 엔트리가 확인 없이 빠졌다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 이름 대소문자 구분
 *
 * # 변경
 * - 같은 이름 검사를 대소문자 구분 (Ordinal) 으로 바꿨다. Click 과 click 은 다른 키다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-03): 대소문자가 다르면 다른 키. 해시 값도 대소문자에 따라 다르다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 UID 를 이름의 해시로 변경
 *
 * # 변경
 * - 카탈로그 UID (6자리) 와 클립 번호, 번호 매기기 (TryNumber), 끊긴 참조 재연결, 옛 번호 검사를 지웠다.
 * - ToUid (token 의 FNV-1a 해시), ValidateUids (해시 겹침 · 0), Diff (이름 기준 변경 로그) 를 추가했다.
 * - FindForeignClips 를 FindForeignNames 로 바꿨다. GUID 가 아니라 이름으로 다른 카탈로그 소속을 찾는다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-03): 열거형 이름이 곧 UID 다. GUID 와 번호표가 필요 없다.
 * - Unity 는 열거형 필드를 숫자로 저장한다 (씬 bgmClip: 604000). 숫자를 이름에서 계산하면 정렬 · 이동에도 저장된 값이 그대로다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 끊긴 참조 재연결, 다른 카탈로그 소속은 경고로
 *
 * # 변경
 * - 참조가 끊긴 엔트리와 같은 이름의 새 클립은 번호를 유지했다. 다른 카탈로그 소속은 경고로 바꿨다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 AudioCatalogSearch.cs 베이스 코드 생성
 *
 * # 목적
 * - 오디오 UID 를 원장 없이 카탈로그 SO 가 직접 가지게 한다 (사용자 설계 2026-12-03). 이 클래스는 Search 의 계산부다.
 *
 * =============================================================================
 */
#endif
