#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * -- 카탈로그 단위 BGM + sfx.* 이벤트 SFX 컨트롤러 (HCUP-2.4.0 Phase 1).
 *
 * 특징 / 지원기능 ::
 * + Bind(DialogueDirector) / Unbind() - 디렉터 이벤트 구독·해제
 * + OnCatalogStart  → AudioManager.PlayBGM(catalog.BgmUid) - BgmUid 가 0 이면 스킵
 * + OnCatalogExit   → AudioManager.StopBGM() - BGM 재생 중일 때만 정지. 페이드 시간은 AudioManager 가 정한다
 * + OnEventFired    → "sfx." 접두 키 감지 → arg 를 정수 uid 로 읽어 AudioManager.Play(uid)
 *
 * 주의사항 ::
 * sfx.* arg 는 HAudio uid (AudioClips 정수 값) 다. AudioManager 에 미리 프리웜해야 한다.
 * DialogueManager SerializeField 슬롯에 Inspector 연결 후 Bind() 호출.
 * =========================================================
 */
#endif

using System;
using System.Globalization;
using HAudio;
using HDiagnosis.Logger;
using UnityEngine;

namespace HDialogue {
    public sealed class DialogueAudioController : MonoBehaviour {
        #region Const
        const string SFX_PREFIX = "sfx.";
        #endregion

        #region Fields
        DialogueDirector director;
        bool isBgmPlaying;
        #endregion

        #region Unity Life Cycle
        private void OnDestroy() {
            Unbind();
        }
        #endregion

        #region Public
        public void Bind(DialogueDirector target) {
            if (director != null) Unbind();
            director = target;
            director.OnCatalogStart += _OnCatalogStart;
            director.OnCatalogExit += _OnCatalogExit;
            director.OnEventFired += _OnEventFired;
        }

        public void Unbind() {
            if (director == null) return;
            director.OnCatalogStart -= _OnCatalogStart;
            director.OnCatalogExit -= _OnCatalogExit;
            director.OnEventFired -= _OnEventFired;
            director = null;
        }
        #endregion

        #region Private
        private void _OnCatalogStart(DialogueCatalogSO catalog) {
            if (catalog.BgmUid == 0) return;
            if (AudioManager.Instance == null) return;
            AudioManager.Instance.PlayBGM(catalog.BgmUid);
            isBgmPlaying = true;
        }

        private void _OnCatalogExit(DialogueCatalogSO catalog, string exitKey) {
            if (!isBgmPlaying) return;
            if (AudioManager.Instance == null) return;
            AudioManager.Instance.StopBGM();
            isBgmPlaying = false;
        }

        private void _OnEventFired(string key, string arg) {
            if (!key.StartsWith(SFX_PREFIX, StringComparison.Ordinal)) return;
            if (string.IsNullOrEmpty(arg)) return;
            if (AudioManager.Instance == null) return;
            if (!int.TryParse(arg, NumberStyles.Integer, CultureInfo.InvariantCulture, out int uid)) {
                HLogger.Error($"[DialogueAudioController] Event '{key}' argument is not a uid. arg={arg}. Write the HAudio uid (AudioClips value) as an integer.");
                return;
            }

            AudioManager.Instance.Play(uid);
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.10 uid 재생으로
 *
 * # 변경
 * - OnCatalogStart 는 catalog.BgmUid 로 PlayBGM(int) 를 부른다. 0 이면 BGM 없음.
 * - sfx.* 이벤트 arg 를 정수 uid 로 읽어 Play(int) 를 부른다. 정수가 아니면 오류를 남기고 재생하지 않는다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-10): HAudio 에서 string token 재생 API 를 없앴다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.02 BGM 정지를 AudioManager.StopBGM() 하나로
 *
 * # 변경
 * - bgmFadeOut 필드를 지우고 StopBGM() 을 인자 없이 부른다.
 *
 * # 이유
 * - AudioManager.StopBGM 이 페이드 시간을 스스로 정하는 일반 함수로 바뀌었다. 외부는 정지만 요청한다.
 *
 * =============================================================================
 * @Jason - PKH 2026.05.19 DialogueAudioController 베이스 코드 생성
 *
 * # 목적
 * - 카탈로그 단위 BGM 자동 재생·정지 + sfx.* 이벤트 SFX 재생 - HCUP-2.4.0 Phase 1
 *
 * # 설계 결정
 * - Bind/Unbind 패턴: DialogueManager.Awake()에서 wire. OnDestroy Unbind로 리스너 누수 방지.
 * - isBgmPlaying 플래그: BgmKey=""인 카탈로그 Exit 시 불필요한 StopBGM 방지.
 * - bgmFadeOut SerializeField(기본 0.5s): 씬별 페이드 튜닝 가능.
 * - SFX_PREFIX const "sfx.": PortraitEventParser의 "portrait." 접두 패턴과 동일 규약.
 * - StartsWith(StringComparison.Ordinal): 문화권 무관 바이트 비교, 이벤트 키 파싱 관용구.
 *
 * =============================================================================
 */
#endif
