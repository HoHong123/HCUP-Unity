#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 오디오 UID 루트 하나의 기록입니다. 에디터 전용입니다.
 *
 * 특징 / 지원기능 ::
 * + 루트 폴더, UID 앞 4자리 접두, 그 루트 아래 클립 발급 기록을 묶습니다.
 * + 접두는 처음 등록 때 AudioUidAllocator 가 무작위로 정하고, 이후 Inspector 에서 고칠 수 있습니다.
 *
 * 주의사항 ::
 * + 접두를 고치면 다음 UID 갱신에서 그 루트의 UID 가 모두 바뀌고 변환표에 기록됩니다.
 * =========================================================
 */
#endif

using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HAudio.Editor {
    [Serializable]
    public sealed class AudioUidRootRecord {
        [SerializeField]
        DefaultAsset folder;
        [SerializeField]
        int prefix;
        [SerializeField]
        List<AudioUidClipRecord> clips = new List<AudioUidClipRecord>();

        public DefaultAsset Folder => folder;
        public int Prefix { get => prefix; set => prefix = value; }
        public List<AudioUidClipRecord> Clips => clips;

        public AudioUidRootRecord(DefaultAsset folder, int prefix) {
            this.folder = folder;
            this.prefix = prefix;
        }
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.03 AudioUidRootRecord.cs 베이스 코드 생성
 *
 * # 목적
 * - 오디오 UID 8자리 [루트 4][디렉토리 2][클립 2] 의 루트 4자리와 클립 기록을 저장한다.
 *
 * # 설계 결정
 * - 디렉토리 기록 클래스는 두지 않는다. 디렉토리 번호는 클립 기록의 UID 에서 계산한다.
 * - 저장 위치는 AudioAuthoringSettingsSO.uidRoots 다.
 *
 * =============================================================================
 */
#endif
