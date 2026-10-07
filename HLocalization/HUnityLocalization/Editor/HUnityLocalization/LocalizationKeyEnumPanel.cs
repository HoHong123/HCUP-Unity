#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 로컬라이즈 키 열거형을 생성하는 패널입니다. BaseEnumGeneratorPanel 의 로컬라이즈 파생입니다.
 *
 * 특징 / 지원기능 ::
 * + 원소 = 공유 키 데이터의 (키, 패키지 Id). 이름은 키를 식별자로 바꾼 것 (auth.signup -> auth_signup).
 * + 열거형 바탕 타입 long. 값은 패키지가 발급한 Id 그대로입니다. 해시 · 역표가 없습니다.
 * + 부가 파일 LocalizationTable.g.cs : key.GetText() / key.GetText(values) 확장 메서드, 에디터 전용 key.GetPreviewText().
 *
 * 주의사항 ::
 * + 생성물은 게임 코드 폴더에 둡니다. HCUP 안이면 생성을 거부합니다.
 * + 테이블 컬렉션을 지우고 다시 만들면 Id 가 바뀝니다. 엑셀 Import 로 갱신하면 유지됩니다.
 * =========================================================
 */
#endif

#if HCUP_UNITY_LOCALIZATION
using System;
using System.Collections.Generic;
using System.Text;
using HUtil.Editor.EnumGenerator;
using UnityEngine.Localization.Tables;

namespace HUnityLocalization.Editor {
    [Serializable]
    public sealed class LocalizationKeyEnumPanel : BaseEnumGeneratorPanel<SharedTableData, LocalizationKeyEnumSettingsSO> {
        #region Const
        const string SETTINGS_FILE_NAME = "LocalizationKeyEnumSettings";
        const string TEXT_EXTENSIONS_TYPE_NAME = "LocalizationTable";
        const string UNDERLYING_TYPE = "long";
        // 패키지 SharedTableData.EmptyId 와 같은 값. 0 은 "Id 없음" 이다.
        const long EMPTY_ID = 0;

        static readonly string[] HEADER_LINES = {
            "생성기 : HUnityLocalization.Editor.LocalizationKeyEnumPanel (HUtil.Editor.EnumGenerator)",
            "원본   : 로컬라이즈 공유 키 데이터(SharedTableData). 값은 패키지가 발급한 키 Id",
            "키를 추가 / 삭제했으면 엑셀 Import 후 다시 생성하세요.",
        };
        #endregion

        #region Hooks - Text
        protected override string Title => "Localization Key Enum Generator";

        protected override string HelpText =>
            "공유 키 데이터(SharedTableData)의 키에서 열거형과 GetText 확장 메서드를 생성합니다.\n" +
            "값은 패키지가 발급한 키 Id 입니다. UnityLocalizationManager 의 tableName 과 같은 컬렉션을 넣으세요. " +
            "생성물은 게임 어셈블리 폴더에 출력하세요.";

        protected override string GenerateButtonLabel => "Generate Enum + GetText Extensions";

        protected override string MissingSettingsMessage =>
            "로컬라이즈 키 열거형 설정 에셋이 없습니다. 대상 공유 키 데이터와 출력 위치를 이 에셋에 둡니다.";

        protected override string SettingsDefaultFileName => SETTINGS_FILE_NAME;
        protected override IReadOnlyList<string> HeaderLines => HEADER_LINES;
        protected override string EnumSummary => "로컬라이즈 키. 값은 패키지가 발급한 키 Id 이며 key.GetText() 로 조회한다.";
        protected override string EnumUnderlyingType => UNDERLYING_TYPE;
        #endregion

        #region Hooks - Generate
        protected override LocalizationKeyEnumSettingsSO FindSettings() => LocalizationKeyEnumSettingsSO.Find();

        protected override void CollectSources(SharedTableData catalog, List<EnumGeneratorMember> sources, List<string> errors) {
            foreach (SharedTableData.SharedTableEntry entry in catalog.Entries) {
                if (string.IsNullOrWhiteSpace(entry.Key)) {
                    errors.Add($"[{catalog.name}] Entry id {entry.Id} has an empty key. Fix the row in the localization excel and run the import.");
                    continue;
                }

                if (entry.Id == EMPTY_ID) {
                    errors.Add($"[{catalog.name}] Key '{entry.Key}' has no id. Run the localization import again.");
                    continue;
                }

                sources.Add(new EnumGeneratorMember(entry.Key, entry.Id, entry.Key));
            }
        }

        // 키 서수 순. 같은 접두(auth., lobby.) 끼리 모인다.
        protected override int CompareMembers(EnumGeneratorMember a, EnumGeneratorMember b) => string.CompareOrdinal(a.Source, b.Source);

        protected override void AddExtraFiles(string namespaceName, string enumTypeName, List<EnumGeneratorFile> files) {
            files.Add(new EnumGeneratorFile(TEXT_EXTENSIONS_TYPE_NAME, _BuildTextExtensions(namespaceName, enumTypeName, TEXT_EXTENSIONS_TYPE_NAME)));
        }
        #endregion

        #region Private - Source
        private static string _BuildTextExtensions(string namespaceName, string enumTypeName, string typeName) {
            var sb = new StringBuilder(1024);
            EnumGeneratorCore.AppendHeader(sb, typeName, HEADER_LINES);
            sb.AppendLine("using HUnityLocalization;");
            sb.AppendLine();

            bool hasNamespace = !string.IsNullOrWhiteSpace(namespaceName);
            string indent = hasNamespace ? "    " : string.Empty;
            if (hasNamespace) sb.AppendLine($"namespace {namespaceName} {{");

            sb.AppendLine($"{indent}/// <summary>");
            sb.AppendLine($"{indent}/// {enumTypeName} 를 UnityLocalizationManager 의 키 Id 조회로 잇는다.");
            sb.AppendLine($"{indent}/// (long) 캐스팅은 런타임 비용이 0 이고, 조회는 패키지의 Id 표를 그대로 쓴다 (키 문자열 해시 없음).");
            sb.AppendLine($"{indent}/// </summary>");
            sb.AppendLine($"{indent}public static class {typeName} {{");
            sb.AppendLine($"{indent}    public static string GetText(this {enumTypeName} key) => UnityLocalizationManager.GetText((long)key);");
            sb.AppendLine($"{indent}    public static string GetText(this {enumTypeName} key, params (string name, object value)[] values) => UnityLocalizationManager.GetText((long)key, values);");
            sb.AppendLine("#if UNITY_EDITOR");
            sb.AppendLine($"{indent}    // 에디터 전용 미리보기. 빌드에 들어가지 않는다.");
            sb.AppendLine($"{indent}    public static string GetPreviewText(this {enumTypeName} key) => UnityLocalizationManager.GetPreviewText((long)key);");
            sb.AppendLine("#endif");
            sb.AppendLine($"{indent}}}");
            if (hasNamespace) sb.AppendLine("}");
            return sb.ToString();
        }
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.10.08 에디터 전용 GetPreviewText 확장 생성
 *
 * # 변경
 * - 부가 파일에 #if UNITY_EDITOR 로 감싼 key.GetPreviewText() 를 함께 쓴다. UnityLocalizationManager.GetPreviewText 로 위임한다.
 *
 * # 이유
 * - 데이터 에셋 인스펙터에서 열거형 키의 실제 문장을 보여 주기 위해서다. 빌드에는 들어가지 않는다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.04 GetText 확장 클래스 이름을 LocalizationTable 로 고정
 *
 * # 변경
 * - 부가 파일의 클래스 · 파일 이름을 {열거형 이름}Text 에서 LocalizationTable 로 바꿨다.
 *
 * # 이유
 * - 사용자가 생성물의 클래스 이름을 LocalizationTable 로 정했다. 다시 생성해도 그 이름이 유지되어야 한다.
 *
 * # 주의
 * - Unity Localization 에도 UnityEngine.Localization.Tables.LocalizationTable 이 있다. 생성 클래스는 게임 네임스페이스에 있고
 *   key.GetText() 확장으로만 쓰므로 충돌하지 않는다. 두 네임스페이스를 함께 using 하고 타입 이름을 직접 쓰면 모호해진다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 LocalizationKeyEnumPanel.cs 베이스 코드 생성
 *
 * # 목적
 * - 오디오처럼 등록(문자열 테이블)과 사용(string / 열거형 / 숫자)을 나눈다 (사용자 결정). 열거형 생성기 슈퍼클래스의 두 번째 파생.
 *
 * # 설계 메모
 * - 값 = 패키지 키 Id. 패키지가 Id -> 번역 표(StringTable.m_TableEntries)를 테이블 로드 때 이미 만든다. 그래서 역표 · 해시 · 추가 SO 가 없다.
 * - 같은 날 지운 해시 열거형과 다르다. 그쪽은 값이 해시라 키로 되돌리는 런타임 역표가 필요했다.
 * - 벤치마크 (실제 키 608개, Unity Mono): 문자열 조회 27.8 ns, enum.ToString 276.7 ns + 할당. 열거형 -> 숫자 캐스팅은 0.
 *
 * =============================================================================
 */
#endif
