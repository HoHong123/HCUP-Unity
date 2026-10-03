#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 로컬라이즈 키 필드에 키 검색과 영어 미리보기를 붙이는 에디터 전용 속성입니다. string(키) 또는 long(패키지 키 Id) 필드에 붙입니다.
 *
 * 특징 / 지원기능 ::
 * + 필드 옆 검색 버튼으로 테이블 컬렉션의 키를 검색해 고릅니다. 직접 입력도 됩니다.
 * + 필드 바로 아래 읽기 전용 줄에 현재 키의 영어 문자열을 보입니다. 키가 비었거나 없으면 빈칸입니다.
 *
 * 주의사항 ::
 * + Unity Localization 패키지가 있을 때만 존재합니다 (HCUP_UNITY_LOCALIZATION).
 * + [Conditional("UNITY_EDITOR")] 라 빌드에서는 붙인 자리의 메타데이터가 사라집니다. 런타임 동작은 없습니다.
 * + string 은 키 문자열, long 은 패키지 키 Id 를 저장합니다. long 값은 생성 열거형(LocalizationKeys)으로 캐스팅해 씁니다.
 * + 생성 열거형 타입의 필드는 쓰지 않습니다. 바탕 타입이 long 이라 Unity 가 직렬화하지 않습니다.
 *
 * 사용법 ::
 * + [HSearchLocalization] [SerializeField] string toolTipKey;  ->  UnityLocalizationManager.GetText(toolTipKey)
 * + [HSearchLocalization] [SerializeField] long toolTipId;  ->  ((LocalizationKeys)toolTipId).GetText()
 * =========================================================
 */
#endif

#if HCUP_UNITY_LOCALIZATION
using System;
using System.Diagnostics;
using UnityEngine;

namespace HUnityLocalization {
    [Conditional("UNITY_EDITOR")]
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = true)]
    public sealed class HSearchLocalizationAttribute : PropertyAttribute {
        #region Const
        public const string DEFAULT_COLLECTION_NAME = "Localization";
        #endregion

        #region Properties
        /// <summary> 키를 찾을 문자열 테이블 컬렉션 이름. </summary>
        public string CollectionName { get; }
        #endregion

        #region Constructors
        public HSearchLocalizationAttribute(string collectionName = DEFAULT_COLLECTION_NAME) {
            CollectionName = collectionName;
        }
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.03 HSearchLocalization 으로 이름 변경
 *
 * # 변경
 * - SearchLocalizationAttribute 를 HSearchLocalizationAttribute 로 바꿨다. 사용처 표기는 [HSearchLocalization] 이다.
 *
 * # 이유
 * - HCUP 속성 접두 H 와 "드로어 이름 = 속성 이름" 관례(HSpritePreviewAttribute / HSpritePreviewDrawer)를 맞췄다 (사용자 지시).
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 long 필드 지원 문서화
 *
 * # 변경
 * - 헤더에 long(패키지 키 Id) 필드 사용법과, 생성 열거형 필드를 쓰지 않는 이유를 적었다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 SearchLocalizationAttribute.cs 베이스 코드 생성
 *
 * # 목적
 * - 로컬라이즈 열거형 시스템을 걷어내고 키는 string 으로 받는다. 키를 고르고 확인하는 편의만 에디터에 둔다 (사용자 결정).
 *
 * # 설계 메모
 * - 필드에 붙이려면 타입이 런타임 어셈블리에 있어야 한다. Conditional 로 빌드의 사용처 메타데이터를 지운다.
 * - 파일 전체를 HCUP_UNITY_LOCALIZATION 으로 감싼다. 심볼은 이 asmdef 의 versionDefines (com.unity.localization) 가 정의한다.
 *
 * =============================================================================
 */
#endif
