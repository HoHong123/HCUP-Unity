#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 열거형 생성기가 쓰는 파일 하나입니다. 파일 이름(확장자 제외)과 내용을 묶습니다.
 *
 * 주의사항 ::
 * + 확장자는 EnumGeneratorCore 가 ".g.cs" 로 붙입니다.
 * =========================================================
 */
#endif

namespace HUtil.Editor.EnumGenerator {
    public readonly struct EnumGeneratorFile {
        #region Properties
        public string FileStem { get; }
        public string Content { get; }
        #endregion

        #region Constructors
        public EnumGeneratorFile(string fileStem, string content) {
            FileStem = fileStem;
            Content = content;
        }
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.03 EnumGeneratorFile.cs 베이스 코드 생성
 *
 * # 목적
 * - 열거형 본문과 파생의 부가 파일(예: 오디오 PlayExtensions)을 같은 쓰기 경로로 보낸다.
 *
 * =============================================================================
 */
#endif
