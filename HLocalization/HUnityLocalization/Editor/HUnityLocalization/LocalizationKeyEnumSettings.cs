#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 로컬라이즈 키 열거형 생성 설정입니다. 에디터 전용 값이며 EditorPrefs 에 저장합니다.
 *
 * 특징 / 지원기능 ::
 * + 테이블 컬렉션 이름, 출력 폴더, 네임스페이스, 열거형 이름을 보관합니다.
 * + 키에 프로젝트 GUID 를 붙여 같은 PC 의 다른 프로젝트와 값이 섞이지 않게 합니다.
 *
 * 주의사항 ::
 * + PC 마다 따로 저장됩니다. 팀이 같은 값을 써야 하면 생성 결과 파일을 기준으로 맞춥니다.
 * =========================================================
 */
#endif

using UnityEditor;

namespace HUnityLocalization.Editor {
    public static class LocalizationKeyEnumSettings {
        #region Const
        const string PREFS_PREFIX = "HCUP.HUnityLocalization.KeyEnum.";
        const string DEFAULT_COLLECTION_NAME = "Localization";
        const string DEFAULT_ENUM_TYPE_NAME = "LocalizationKeys";
        #endregion

        #region Properties
        public static string CollectionName {
            get => EditorPrefs.GetString(_Key(nameof(CollectionName)), DEFAULT_COLLECTION_NAME);
            set => EditorPrefs.SetString(_Key(nameof(CollectionName)), value);
        }

        /// <summary> 프로젝트 기준 경로 (Assets/...). HCUP 패키지 안은 허용하지 않는다. </summary>
        public static string OutputFolder {
            get => EditorPrefs.GetString(_Key(nameof(OutputFolder)), string.Empty);
            set => EditorPrefs.SetString(_Key(nameof(OutputFolder)), value);
        }

        public static string NamespaceName {
            get => EditorPrefs.GetString(_Key(nameof(NamespaceName)), string.Empty);
            set => EditorPrefs.SetString(_Key(nameof(NamespaceName)), value);
        }

        public static string EnumTypeName {
            get => EditorPrefs.GetString(_Key(nameof(EnumTypeName)), DEFAULT_ENUM_TYPE_NAME);
            set => EditorPrefs.SetString(_Key(nameof(EnumTypeName)), value);
        }
        #endregion

        #region Private
        private static string _Key(string name) => $"{PREFS_PREFIX}{PlayerSettings.productGUID:N}.{name}";
        #endregion
    }
}

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.02 LocalizationKeyEnumSettings.cs 베이스 코드 생성
 *
 * # 목적
 * - 생성 창과 드롭다운 공급자가 같은 컬렉션 이름과 출력 설정을 읽는다.
 *
 * # 설계 메모
 * - 설정 에셋(SO)을 두지 않고 EditorPrefs 를 쓴다. 값 4개뿐이고 생성 결과 파일이 실제 기준이다.
 *
 * =============================================================================
 */
#endif
