#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 열거형 원소 하나의 원본입니다. 파생 패널이 대상 SO 에서 꺼내 넘깁니다.
 *
 * 특징 / 지원기능 ::
 * + RawName 은 사람이 붙인 이름 (식별자 변환 전). 원소 이름은 EnumGeneratorCore 가 만듭니다.
 * + Source 는 원소 주석이자 "같은 원본인가" 판정 기준입니다.
 *
 * 주의사항 ::
 * + 값은 파생이 정합니다 (예: 오디오 토큰 접두 uid). 생성기는 계산하지 않습니다.
 * =========================================================
 */
#endif

namespace HUtil.Editor.EnumGenerator {
    public readonly struct EnumGeneratorMember {
        #region Properties
        public string RawName { get; }
        public long Value { get; }
        public string Source { get; }
        #endregion

        #region Constructors
        public EnumGeneratorMember(string rawName, long value, string source) {
            RawName = rawName;
            Value = value;
            Source = source;
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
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
