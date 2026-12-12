#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * AudioManager 의 루프 재생입니다. uid 마다 전용 AudioSource 로 반복 재생합니다.
 *
 * 특징 / 지원기능 ::
 * + PlayLoop · StopLoop · StopAllLoops · IsLoopPlaying. 루프는 요청한 uid 로 구분합니다.
 * + 출력은 SFX 믹서 그룹이라 SFX 볼륨 · 음소거를 따릅니다. 루프별 크기는 volumeScale 로 줍니다.
 *
 * 주의사항 ::
 * + 같은 uid 는 한 번만 재생합니다. 두 호출자가 같은 uid 를 쓰면 한쪽의 StopLoop 가 둘 다 멈춥니다.
 * + 재생 전에 uid 를 prewarm 해야 합니다. 루프 중인 클립의 카탈로그를 release 하지 않도록 호출자가 순서를 지킵니다.
 * + 멈춘 소스는 지우지 않고 다음 루프에 다시 씁니다.
 * =========================================================
 */
#endif

using System.Collections.Generic;
using UnityEngine;

namespace HAudio {
    public partial class AudioManager {
        #region Fields - Loop
        // 재생 중인 루프. 키는 요청한 uid.
        readonly Dictionary<int, AudioSource> loopSourceTable = new Dictionary<int, AudioSource>();
        // 멈춘 루프 소스. 다음 PlayLoop 가 다시 쓴다.
        readonly Stack<AudioSource> idleLoopSources = new Stack<AudioSource>();
        #endregion

        #region Public - Loop
        /// <summary> uid 클립을 전용 AudioSource 로 반복 재생한다. 이미 재생 중이면 크기만 바꾼다. </summary>
        public void PlayLoop(int uid, float volumeScale = 1f) {
            if (!TryGetLoadedClip(uid, out var clip)) return;

            float volume = Mathf.Clamp01(volumeScale);
            if (loopSourceTable.TryGetValue(uid, out AudioSource playing)) {
                playing.volume = volume;
                return;
            }

            AudioSource source = _RentLoopSource();
            source.clip = clip;
            source.volume = volume;
            source.Play();
            loopSourceTable.Add(uid, source);
        }

        public void StopLoop(int uid) {
            if (!loopSourceTable.TryGetValue(uid, out AudioSource source)) return;

            loopSourceTable.Remove(uid);
            _ReturnLoopSource(source);
        }

        public void StopAllLoops() {
            foreach (AudioSource source in loopSourceTable.Values) _ReturnLoopSource(source);
            loopSourceTable.Clear();
        }

        public bool IsLoopPlaying(int uid) => loopSourceTable.ContainsKey(uid);
        #endregion

        #region Private - Loop
        private AudioSource _RentLoopSource() {
            if (idleLoopSources.Count > 0) return idleLoopSources.Pop();

            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.outputAudioMixerGroup = sfxAudio.outputAudioMixerGroup;
            return source;
        }

        private void _ReturnLoopSource(AudioSource source) {
            source.Stop();
            source.clip = null;
            idleLoopSources.Push(source);
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.12 AudioManager.Loop.cs 베이스 코드 생성
 *
 * # 목적
 * - 사용자 결정 (2026-12-11, 오디오 통합 설계 44 G1 · G2): 루프는 AudioManager 의 기능이다. 루프마다 전용 소스, 출력은 SFX 계열, 구분은 요청한 열거형 값 (HCUP 는 int uid).
 *
 * # 설계 메모
 * - 핸들 구조체는 만들지 않았다. 게임 코드는 생성된 AudioPlay 로 열거형을 넘기고, 이 매니저는 그 int 를 키로 저장한다.
 * - 같은 클립을 두 루프가 쓰는 경우 (예: 같은 경보음) 한 번만 재생된다. 사용자 결정으로 받아들인 동작이다.
 *
 * =============================================================================
 */
#endif
