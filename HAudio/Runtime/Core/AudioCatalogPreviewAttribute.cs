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
 * + Odin 환경의 AssetReference 필드는 [DrawWithUnity] 를 함께 붙여야 보입니다. Odin 의 AssetReference 드로어가 먼저 그리고 이 드로어를 부르지 않습니다.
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
 * @Jason - PKH 2026.12.14 Odin AssetReference 필드 주의 추가
 *
 * # 변경
 * - 헤더 주의사항에 Odin 환경 AssetReference 필드는 [DrawWithUnity] 가 필요하다는 줄을 넣었다.
 *
 * # 이유
 * - 실측 (2026-12-14): Odin 드로어 체인에서 Odin AssetReferenceDrawer 가 이 속성의 Unity 드로어 래퍼보다 앞에 온다. [DrawWithUnity] 를 붙이면 그 자리를 DrawWithUnityAttributeDrawer 가 맡고, Unity 체인 (이 드로어 다음 AssetReferenceDrawer) 으로 그린다.
 * - 오브젝트 참조 필드는 해당 없음 (Odin 에 앞서는 값 드로어가 없음).
 *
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
