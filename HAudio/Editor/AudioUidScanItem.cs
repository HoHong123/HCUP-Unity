#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * UID 갱신에 넘기는 스캔 결과 한 줄입니다. 에디터 전용입니다.
 *
 * 특징 / 지원기능 ::
 * + 클립 GUID, 폴더 GUID, 루트 기준 폴더 경로, 파일 이름, 이전 uid 를 담습니다.
 *
 * 주의사항 ::
 * + FolderPath 는 루트 기준 상대 경로이고 구분자는 '/' 입니다. 루트 자신은 빈 문자열입니다.
 * + LegacyUid 는 이관 전 uid 입니다. 없으면 0 입니다.
 * =========================================================
 */
#endif

namespace HAudio.Editor {
    public readonly struct AudioUidScanItem {
        public string ClipGuid { get; }
        public string FolderGuid { get; }
        public string FolderPath { get; }
        public string FileName { get; }
        public int LegacyUid { get; }

        public AudioUidScanItem(string clipGuid, string folderGuid, string folderPath, string fileName, int legacyUid) {
            ClipGuid = clipGuid;
            FolderGuid = folderGuid;
            FolderPath = folderPath;
            FileName = fileName;
            LegacyUid = legacyUid;
        }
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.03 AudioUidScanItem.cs 베이스 코드 생성
 *
 * # 목적
 * - AudioUidAllocator 가 AssetDatabase 없이 순수 입력만으로 번호를 발급하게 한다. EditMode 테스트가 쉬워진다.
 *
 * =============================================================================
 */
#endif
