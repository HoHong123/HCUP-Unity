#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 열거형 원소 하나의 원본입니다. 파생 패널이 대상 SO 에서 꺼내 넘깁니다.
 *
 * 특징 / 지원기능 ::
 * + RawName 은 사람이 붙인 이름 (식별자 변환 전). 원소 이름은 EnumGeneratorCore 가 만듭니다.
 * + Source 는 원소 주석이자 "같은 원본인가" 판정 기준입니다.
 * + Group 은 #region 라벨입니다. GROUP_SEPARATOR 로 나누면 중첩 region 이 됩니다. 비어 있으면 region 없이 씁니다.
 *
 * 주의사항 ::
 * + 값은 파생이 정합니다 (예: 오디오 토큰 접두 uid). 생성기는 계산하지 않습니다.
 * =========================================================
 */
#endif

namespace HUtil.Editor.EnumGenerator {
    public readonly struct EnumGeneratorMember {
        #region Const
        /// <summary> Group 안에서 region 단계를 나누는 문자. </summary>
        public const char GROUP_SEPARATOR = '|';
        #endregion

        #region Properties
        public string RawName { get; }
        public long Value { get; }
        public string Source { get; }
        public string Group { get; }
        #endregion

        #region Constructors
        public EnumGeneratorMember(string rawName, long value, string source) : this(rawName, value, source, string.Empty) { }

        public EnumGeneratorMember(string rawName, long value, string source, string group) {
            RawName = rawName;
            Value = value;
            Source = source;
            Group = group ?? string.Empty;
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.03 region 그룹 추가
 *
 * # 변경
 * - Group 속성과 GROUP_SEPARATOR 상수, 4인자 생성자를 추가했다. 3인자 생성자는 Group 을 빈 문자열로 둔다.
 *
 * # 이유
 * - 원소가 많은 열거형을 디렉토리 같은 단위로 #region 묶어 읽게 한다. 기존 파생은 그대로 평평하게 생성된다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 값 타입을 long 으로 확장
 *
 * # 변경
 * - 원소 값을 int 에서 long 으로 넓혔다.
 *
 * # 이유
 * - 로컬라이즈 파생은 패키지가 발급한 키 Id(long)를 열거형 값으로 쓴다. 실제 키 608개 모두 int 범위를 넘는다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 EnumGeneratorMember.cs 베이스 코드 생성
 *
 * # 목적
 * - 열거형 생성기 슈퍼클래스(BaseEnumGeneratorPanel)와 파생 패널 사이의 값 묶음.
 *
 * =============================================================================
 */
#endif
