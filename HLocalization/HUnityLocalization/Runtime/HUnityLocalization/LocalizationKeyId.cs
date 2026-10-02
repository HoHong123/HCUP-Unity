#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 로컬라이즈 키 문자열을 바뀌지 않는 int 로 바꾸는 식별자 규칙입니다.
 *
 * 특징 / 지원기능 ::
 * + 키 문자열의 FNV-1a 32비트 해시를 int 로 씁니다. 같은 키는 언제나 같은 값입니다.
 * + 생성된 키 열거형의 원소 값과 [HDropdown] int 필드 값이 이 규칙을 따릅니다.
 *
 * 주의사항 ::
 * + 키 이름을 바꾸면 값도 바뀝니다. 직렬화된 값은 새 키로 다시 골라야 합니다.
 * + 0 은 "없음" 으로 예약되어 있습니다. 해시가 0 이거나 서로 겹치는 키는 생성기와 드롭다운이 거부합니다.
 *
 * 사용법 ::
 * + 조회: UnityLocalizationManager.GetText((int)LocalizationKeys.some_key)
 * + 필드: [HDropdown(LocalizationKeyId.DROPDOWN_SOURCE_ID)] [SerializeField] int keyId;
 * =========================================================
 */
#endif

namespace HUnityLocalization {
    public static class LocalizationKeyId {
        #region Const
        /// <summary> [HDropdown] 이 로컬라이즈 키 목록을 찾는 소스 ID. </summary>
        public const string DROPDOWN_SOURCE_ID = "HUnityLocalization.Keys";

        /// <summary> 선택하지 않음. 해시가 이 값인 키는 쓰지 않는다. </summary>
        public const int NONE = 0;

        const uint FNV_OFFSET_BASIS = 2166136261;
        const uint FNV_PRIME = 16777619;
        #endregion

        #region Public - Convert
        /// <summary> 키 문자열의 FNV-1a 32비트 해시. 문자(UTF-16 코드 단위) 순서대로 계산한다. </summary>
        public static int FromKey(string key) {
            uint hash = FNV_OFFSET_BASIS;
            for (int index = 0; index < key.Length; index++) {
                hash ^= key[index];
                hash = unchecked(hash * FNV_PRIME);
            }
            return unchecked((int)hash);
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.02 LocalizationKeyId.cs 베이스 코드 생성
 *
 * # 목적
 * - 로컬라이즈 키를 오디오 클립처럼 int 로 다루기 위한 안정 값. Unity 의 키 ID(m_Id)는 int 범위를 넘고
 *   키를 지웠다 다시 넣으면 바뀌므로 쓰지 않는다.
 *
 * # 설계 메모
 * - 별도 데이터 없이 키 문자열만으로 값이 정해진다. 런타임도 테이블의 키 목록으로 역표를 만들 수 있다.
 * - 충돌 가능성은 생성기와 드롭다운 공급자가 검사해 거부한다.
 *
 * =============================================================================
 */
#endif
