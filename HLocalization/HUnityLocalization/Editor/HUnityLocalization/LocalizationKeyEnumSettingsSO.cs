#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 로컬라이즈 키 열거형 생성 설정 에셋입니다. 에디터 전용입니다.
 *
 * 특징 / 지원기능 ::
 * + 대상 = 패키지 공유 키 데이터(SharedTableData). 출력 폴더 · 네임스페이스 · 열거형 이름.
 *
 * 주의사항 ::
 * + 프로젝트당 1개만 둡니다. 2개 이상이면 첫 번째를 씁니다.
 * + 대상은 UnityLocalizationManager.tableName 과 같은 컬렉션의 공유 키 데이터여야 합니다. 다른 컬렉션 Id 는 조회되지 않습니다.
 *
 * 사용법 ::
 * + Project 창 우클릭 -> Create -> HCUP/Localization/Localization Key Enum Settings. 또는 생성기 창의 "Create Settings Asset".
 * =========================================================
 */
#endif

#if HCUP_UNITY_LOCALIZATION
using HUtil.Editor.EnumGenerator;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace HUnityLocalization.Editor {
    [CreateAssetMenu(
        menuName = "HCUP/Localization/Localization Key Enum Settings",
        fileName = "LocalizationKeyEnumSettings")]
    public sealed class LocalizationKeyEnumSettingsSO : BaseEnumGeneratorSettingsSO<SharedTableData> {
        #region Const
        const string DEFAULT_ENUM_TYPE_NAME = "LocalizationKeys";
        const string LOG_TAG = "LocalizationKeyEnum";
        #endregion

        #region Constructors
        public LocalizationKeyEnumSettingsSO() : base(DEFAULT_ENUM_TYPE_NAME) { }
        #endregion

        #region Public - Lookup
        /// <summary> 프로젝트의 설정 에셋. 없으면 null. 2개 이상이면 경고 후 첫 번째. </summary>
        public static LocalizationKeyEnumSettingsSO Find() => FindFirst<LocalizationKeyEnumSettingsSO>(LOG_TAG);
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.03 LocalizationKeyEnumSettingsSO.cs 베이스 코드 생성
 *
 * # 목적
 * - 열거형 생성기 슈퍼클래스의 로컬라이즈 파생 설정. 오디오 AudioAuthoringSettingsSO 와 같은 형태다.
 *
 * # 설계 메모
 * - 대상 SO 를 별도 카탈로그가 아니라 패키지의 SharedTableData 로 둔다. 키와 Id 를 패키지가 이미 들고 있다.
 *
 * =============================================================================
 */
#endif
