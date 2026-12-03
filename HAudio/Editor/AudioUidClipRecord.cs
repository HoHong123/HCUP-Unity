#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 오디오 클립 하나의 UID 발급 기록입니다. 에디터 전용입니다.
 *
 * 특징 / 지원기능 ::
 * + 클립 GUID 로 신원을 잡아 파일 이름이 바뀌어도 UID 를 유지합니다.
 * + 발급 당시 폴더를 남겨 이동 경고와 디렉토리 번호 계산에 씁니다.
 *
 * 주의사항 ::
 * + 스캔에서 사라진 클립도 지우지 않고 삭제 표시만 합니다. 지운 번호를 다시 쓰지 않기 위해서입니다.
 * =========================================================
 */
#endif

using System;
using UnityEngine;

namespace HAudio.Editor {
    [Serializable]
    public sealed class AudioUidClipRecord {
        [SerializeField]
        string clipGuid;
        [SerializeField]
        int uid;
        [SerializeField]
        string issuedFolderGuid;
        [SerializeField]
        bool isRemoved;

        public string ClipGuid => clipGuid;
        public int Uid { get => uid; set => uid = value; }
        public string IssuedFolderGuid => issuedFolderGuid;
        public bool IsRemoved { get => isRemoved; set => isRemoved = value; }

        public AudioUidClipRecord(string clipGuid, int uid, string issuedFolderGuid) {
            this.clipGuid = clipGuid;
            this.uid = uid;
            this.issuedFolderGuid = issuedFolderGuid;
        }

        public AudioUidClipRecord Clone() {
            var copy = new AudioUidClipRecord(clipGuid, uid, issuedFolderGuid);
            copy.isRemoved = isRemoved;
            return copy;
        }
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.03 AudioUidClipRecord.cs 베이스 코드 생성
 *
 * # 목적
 * - 오디오 파일 이름에서 번호를 떼고, UID 를 클립 GUID 기준 기록으로 유지한다.
 *
 * # 설계 결정
 * - 디렉토리 번호와 클립 번호는 따로 저장하지 않는다. UID 자릿수에서 계산한다 (AudioUidAllocator).
 * - 이전 uid 는 기록에 두지 않는다. 이관 한 번에만 필요하므로 변환표 (AudioUidConversionRow) 에만 남긴다.
 *
 * =============================================================================
 */
#endif
