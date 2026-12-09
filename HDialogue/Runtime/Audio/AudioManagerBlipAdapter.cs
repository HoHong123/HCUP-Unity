#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * -- IBlipSfxService → AudioManager 연결 어댑터 (HDialogue 패키지).
 *
 * 특징 / 지원기능 ::
 * + IBlipSfxService 구현 - PlayBlip(int uid) → AudioManager.Instance.Play(uid). uid 0 은 무음
 * + HUI 패키지가 HAudio를 모른 채 블립 재생 가능하도록 의존성 역전
 *
 * 주의사항 ::
 * 재생 전 해당 uid 를 AudioManager.PrewarmToken(uid) 또는 카탈로그 프리웜으로 미리 로드해야 한다.
 * DialogueBlipSfxAgent.blipServiceSource 슬롯에 Inspector 연결 필요.
 * HDialogue 는 게임 코드 (AudioClips enum) 를 모른다. uid 는 int 로만 다룬다.
 * =========================================================
 */
#endif

using HAudio;
using UnityEngine;

namespace HDialogue {
    public sealed class AudioManagerBlipAdapter : MonoBehaviour, IBlipSfxService {
        #region Public
        public void PlayBlip(int uid) {
            if (uid == 0) return;
            if (AudioManager.Instance == null) return;
            AudioManager.Instance.Play(uid);
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.10 (수정) :: PlayBlip 을 uid 재생으로
 *
 * # 변경
 * - PlayBlip(string token) 을 PlayBlip(int uid) 로 바꾸고 AudioManager.Instance.Play(uid) 를 부른다. uid 0 은 무음.
 *
 * # 이유
 * - 사용자 결정 (2026-12-10): HAudio 에서 string token 재생 API 를 없앴다.
 *
 * =============================================================================
 * @Jason - PKH 2026.05.19 (수정) :: PlayBlip(AudioClips) 오버로드 제거 롤백
 *
 * # 변경
 * - PlayBlip(AudioClips audioClips) 오버로드 제거.
 * - PlayBlip(string token) 단일 구현 복원.
 *
 * # 이유
 * - AudioManager.Instance.Play는 string 토큰만 수락. AudioClips enum 불필요.
 *
 * =============================================================================
 * @Jason - PKH 2026.05.17 (수정) :: PlayBlip - AudioManager.Instance null guard 추가
 *
 * # 변경
 * - `if (AudioManager.Instance == null) return;` 추가.
 *
 * # 이유
 * - 씬 전환 중이거나 싱글톤 미초기화 시 NullReferenceException 방지.
 *
 * =============================================================================
 * @Jason - PKH 2026.05.15 AudioManagerBlipAdapter HDialogue 패키지 이관
 *
 * # 변경
 * - 05_Study/Dialogue/Dialogue_Scripts/ → HDialogue/Runtime/Audio/ 이관
 * - namespace SWU.Dialogue → HDialogue
 *
 * # 이유
 * - AudioManagerBlipAdapter는 HUI(IBlipSfxService) + HAudio(AudioManager) 양쪽을
 *   모두 참조하므로 05_Study 학습 계층이 아닌 전용 브릿지 패키지(HDialogue)에 배치.
 * - HDialogue asmdef가 HCUP.HUI + HCUP.HAudio 둘 다 참조 → 순환 참조 없이 연결.
 *
 * # 사용 흐름
 * - DialogueBlipSfxAgent.blipServiceSource 슬롯에 Inspector 연결.
 * - PlayBlip(token) → AudioManager.Instance.Play(token).
 * - 씬 시작 시 AudioManager.PrewarmToken(token) 선행 호출 필요.
 *
 * =============================================================================
 */
#endif
