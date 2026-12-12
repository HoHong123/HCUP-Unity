#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 오디오 카탈로그 필드에 붙여, 인스펙터에서 그 카탈로그의 클립 목록을 접힌 목록으로 보여줍니다.
 *
 * 특징 / 지원기능 ::
 * + AudioCatalogSO 필드와 AssetReferenceT<AudioCatalogSO> 필드 모두 지원합니다. 배열 · 목록이면 원소마다 그립니다.
 * + 목록은 읽기 전용입니다 (항목마다 uid + 클립). 클립을 누르면 Project 창에서 위치를 보여줍니다.
 *
 * 주의사항 ::
 * + 적용부는 [Conditional] 로 빌드에서 제거됩니다. 클래스 정의는 런타임 어셈블리에 남습니다 (런타임 필드에 붙이기 위해).
 *
 * 사용 예 ::
 * + [AudioCatalogPreview] [SerializeField] AudioCatalogSO catalog;
 * =========================================================
 */
#endif

using UnityEngine;

namespace HAudio.Core {
    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    [System.AttributeUsage(System.AttributeTargets.Field, AllowMultiple = false, Inherited = true)]
    public sealed class AudioCatalogPreviewAttribute : PropertyAttribute { }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.12 AudioCatalogPreviewAttribute.cs 베이스 코드 생성
 *
 * # 목적
 * - 사용자 요청 (2026-12-11): 오디오 카탈로그를 직렬화로 받는 객체에서 그 카탈로그의 클립 목록을 바로 본다. 기본은 접힌 상태.
 *
 * # 설계 메모
 * - HSpritePreviewAttribute 와 같은 형태 (PropertyAttribute + 에디터 드로어). Odin 환경에서도 Unity 속성 드로어가 불린다.
 *
 * =============================================================================
 */
#endif
