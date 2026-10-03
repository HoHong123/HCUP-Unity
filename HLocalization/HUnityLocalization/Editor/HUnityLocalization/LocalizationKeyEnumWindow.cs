#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 로컬라이즈 키 열거형 생성 창입니다. 메뉴 HCUP/Localization/Key Enum Generator.
 *
 * 렌더 구성 ::
 * + LocalizationKeyEnumPanel 하나를 그립니다. 골조는 BaseEnumGeneratorPanel 입니다.
 *
 * 주의사항 ::
 * + 패널을 직렬화 필드로 들어 창을 다시 열어도 스캔 폴더 · 스크롤 상태가 남습니다.
 * =========================================================
 */
#endif

#if HCUP_UNITY_LOCALIZATION
using UnityEditor;
using UnityEngine;

namespace HUnityLocalization.Editor {
    public sealed class LocalizationKeyEnumWindow : EditorWindow {
        #region Const
        const string MENU_PATH = "HCUP/Localization/Key Enum Generator";
        const string WINDOW_TITLE = "Localization Key Enum";
        #endregion

        #region Fields
        [SerializeField]
        LocalizationKeyEnumPanel panel = new();
        #endregion

        #region Menu
        [MenuItem(MENU_PATH)]
        private static void _Open() => GetWindow<LocalizationKeyEnumWindow>(WINDOW_TITLE);
        #endregion

        #region Unity Life Cycle
        private void OnGUI() {
            panel ??= new LocalizationKeyEnumPanel();
            panel.Draw(this);
        }
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.03 LocalizationKeyEnumWindow.cs 베이스 코드 생성
 *
 * # 목적
 * - 로컬라이즈 키 열거형 패널의 호스트 창. 오디오는 SoundToolsWindow 탭이 같은 역할이다.
 *
 * # 설계 메모
 * - 같은 날 지운 LocalizationKeyEnumWindow(해시 열거형)와 이름만 같은 새 파일이다. 메뉴 경로도 Enum Generator -> Key Enum Generator 로 바꿨다.
 *
 * =============================================================================
 */
#endif
