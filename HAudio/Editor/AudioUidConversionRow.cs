#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * UID 변환표 한 줄입니다. 에디터 전용입니다.
 *
 * 특징 / 지원기능 ::
 * + 이전 UID, 새 UID, 파일 이름, 경로, 사유를 담습니다.
 * + 저장된 참조 (프리팹, 씬, SO) 를 새 UID 로 바꾸는 재작성 도구의 입력입니다.
 *
 * 주의사항 ::
 * + 사유 문자열은 AudioUidAllocator 의 REASON_* 상수를 씁니다.
 * =========================================================
 */
#endif

using System;
using UnityEngine;

namespace HAudio.Editor {
    [Serializable]
    public sealed class AudioUidConversionRow {
        [SerializeField]
        int oldUid;
        [SerializeField]
        int newUid;
        [SerializeField]
        string fileName;
        [SerializeField]
        string path;
        [SerializeField]
        string reason;

        public int OldUid => oldUid;
        public int NewUid => newUid;
        public string FileName => fileName;
        public string Path => path;
        public string Reason => reason;

        public AudioUidConversionRow(int oldUid, int newUid, string fileName, string path, string reason) {
            this.oldUid = oldUid;
            this.newUid = newUid;
            this.fileName = fileName;
            this.path = path;
            this.reason = reason;
        }
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.03 AudioUidConversionRow.cs 베이스 코드 생성
 *
 * # 목적
 * - UID 가 바뀌는 세 경우 (이관 legacy, 접두 변경 prefix, 다른 루트로 이동 root-changed) 를 한 형식으로 기록한다.
 *
 * =============================================================================
 */
#endif
