#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * -- HCUP-2.2.0 글자 효과음 에이전트 (Phase 4).
 *
 * 특징 / 지원기능 ::
 * + PlayBlip()              : currentBlipUid → IBlipSfxService.PlayBlip 위임
 * + SetVoice(int uid)       : VoiceSet 태그 수신 → 현재 uid 교체
 * + ResetVoice(int uid)     : PlayLine 시 라인 오버라이드 (0 이 아니면) 또는 기본 uid 로 리셋
 *
 * 주의사항 ::
 * blipServiceSource는 IBlipSfxService를 구현한 MonoBehaviour를 Inspector에서 연결.
 * defaultBlipUid 미설정(0) 시 무음으로 동작. 인스펙터는 HAudio uid 드롭다운. AudioClip 직접 참조 없음.
 * DialogueTextController와 동일 GameObject에 부착.
 * =========================================================
 */
#endif

using UnityEngine;
using HInspector;
using HDiagnosis.Logger;
using HAudio.Core;

namespace HDialogue {
    public sealed class DialogueBlipSfxAgent : MonoBehaviour {
        #region 변수
        // 0 = 무음. 값은 HAudio 카탈로그 uid (AudioClips enum 값).
        [HTitle("Blip")]
        [HDropdown(AudioCatalogSO.DROPDOWN_SOURCE_ID)]
        [SerializeField]
        int defaultBlipUid;
        [SerializeField]
        MonoBehaviour blipServiceSource;

        IBlipSfxService blipService;
        int currentBlipUid;

        // Fast 속도 + 홀드 가속이 겹치면 글자당 지연이 초당 130회 이상 호출을 만든다 - 재생
        // 자체에 최소 간격을 둬 오디오 파이프라인 스팸을 막는다(타이핑 속도 자체는 바꾸지 않는다).
        const float MIN_BLIP_INTERVAL_SECONDS = 0.03f;
        float lastBlipTime = float.NegativeInfinity;
        #endregion

        #region Unity Life Cycle
        private void Awake() {
            blipService = blipServiceSource as IBlipSfxService;
            if (blipService == null && blipServiceSource != null)
                HLogger.Error("[DialogueBlipSfxAgent] blipServiceSource does not implement IBlipSfxService.");
            currentBlipUid = defaultBlipUid;
        }
        #endregion

        #region Public
        public void ResetVoice(int lineOverrideUid) {
            currentBlipUid = lineOverrideUid == 0 ? defaultBlipUid : lineOverrideUid;
        }

        public void SetVoice(int uid) {
            currentBlipUid = uid;
        }

        public void PlayBlip() {
            float now = Time.unscaledTime;
            if (now - lastBlipTime < MIN_BLIP_INTERVAL_SECONDS) return;
            lastBlipTime = now;
            blipService?.PlayBlip(currentBlipUid);
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.10 (수정) :: 블립 token 을 uid 로
 *
 * # 변경
 * - defaultBlipToken (string) → defaultBlipUid (int, [HDropdown] HAudio uid 선택). currentBlipToken → currentBlipUid.
 * - ResetVoice(int) · SetVoice(int) 로 바꿨다. 라인 오버라이드 0 은 기본 uid.
 *
 * # 이유
 * - 사용자 결정 (2026-12-10): HAudio 카탈로그 token 을 없앴다. ButtonSfxAddon 과 같은 uid 선택기를 쓴다.
 *
 * # 주의
 * - 옛 defaultBlipToken 직렬화 값은 옮겨지지 않는다 (2026-12-10 기준 이 컴포넌트를 쓰는 씬 · 프리팹 0개).
 *
 * =============================================================================
 * @Jason - PKH 2026.08.07 (수정) :: PlayBlip 최소 재생 간격 방어 추가
 *
 * # 변경
 * - `lastBlipTime` 필드 + `MIN_BLIP_INTERVAL_SECONDS`(0.03s) 상수 추가.
 * - `PlayBlip()`: 마지막 재생 후 최소 간격 미만이면 무시.
 *
 * # 이유
 * - `DialogueTextController` 가 글자마다 `PlayBlip()` 을 호출한다. Fast 속도 + 홀드 가속
 *   조합에서 글자당 지연이 초당 130회 이상까지 내려가는데 재생 자체에는 상한이 없었다.
 *
 * =============================================================================
 * @Jason - PKH 2026.05.19 (수정) :: AudioClips 필드·메서드 전면 string 토큰 롤백
 *
 * # 변경
 * - using HAudio 제거.
 * - AudioClips defaultBlipToken → string defaultBlipToken.
 * - AudioClips currentBlipToken → string currentBlipToken.
 * - SetVoice(AudioClips) 오버로드 제거. SetVoice(string token) 단일 메서드로 복원.
 * - ResetVoice: AudioClips 기반 오버로드 제거 → ResetVoice(string lineOverrideToken) 로 통합.
 *
 * # 이유
 * - AudioClips enum은 레거시 SoundManager 전용. IBlipSfxService.PlayBlip(string)과 계약 일치.
 *
 * =============================================================================
 * @Jason - PKH 2026.05.15 Debug.LogError → HLogger.Error 교체
 *
 * # 변경
 * - using HDiagnosis.Logger 추가
 * - Awake(): Debug.LogError → HLogger.Error (IBlipSfxService 캐스팅 실패 경고)
 *
 * =============================================================================
 * @Jason - PKH 2026.05.15 HUI.TextUI → HDialogue 패키지 이관
 *
 * # 변경
 * - namespace HUI.TextUI → HDialogue
 * - HUI/Runtime/HUI/Text/Dialogue/ → HDialogue/Runtime/ 이관
 *
 * =============================================================================
 * @Jason - PKH 2026.05.15 DialogueBlipSfxAgent Phase 4 B안 - DI 래퍼 구현
 *
 * # 변경
 * - AudioSource 풀(POOL_SIZE 3) 전면 제거
 * - IBlipSfxService DI 래퍼로 교체: blipServiceSource(Inspector) + blipService(캐스팅)
 * - PlayBlip(AudioClip) → PlayBlip() (token 내부 관리, clip 참조 없음)
 * - LookupVoice(key) 제거 → SetVoice(token) / ResetVoice(token) 으로 대체
 *
 * # 이유
 * - HUI → HAudio 직접 참조 불가(패키지 경계). token 문자열로 AudioManager 파이프라인 위임.
 *
 * =============================================================================
 */
#endif
