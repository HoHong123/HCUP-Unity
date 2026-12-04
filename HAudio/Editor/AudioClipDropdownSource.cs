#if UNITY_EDITOR
/* =========================================================
 * @Jason - PKH
 * 오디오 클립 목록을 HInspector 드롭다운 등록소에 공급합니다.
 *
 * 주요 기능 ::
 * 이름이 AudioClips 인 생성 열거형을 찾아 {uid, "UI/UI_Click"} 항목으로 만든다. 열거형이 아직 없으면 빈 목록이다.
 * 등록 ID 는 AudioCatalogSO.DROPDOWN_SOURCE_ID - 런타임 쪽 [HDropdown] 이 같은 상수를 쓴다.
 *
 * 사용법 ::
 * 직접 호출할 일이 없다. [InitializeOnLoadMethod] 로 에디터 시작·도메인 리로드마다 등록된다.
 *
 * 주의 ::
 * 1. 등록소는 정적이라 도메인 리로드마다 비워진다 - 그래서 등록이 InitializeOnLoadMethod 다.
 * 2. 항목은 캐시한다. 인스펙터는 리페인트마다 목록을 물어보므로 매번 카탈로그를 훑으면
 *    에디터가 눈에 띄게 느려진다. 무효화는 에셋 임포트 후크가 담당한다.
 * 3. 열거형이 없으면 빈 목록을 준다. 드로어가 "Missing (값)" 으로 붉게 표시하므로
 *    조용히 넘어가지 않는다.
 * =========================================================
 */

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using HInspector.Editor;
using HAudio.Core;
using HDiagnosis.Logger;

namespace HAudio.Editor {
    public static class AudioClipDropdownSource {
        #region Fields
        const char GROUP_SEPARATOR = '_';
        const string LOG_TAG = "[AudioClipDropdownSource]";

        static List<HDropdownOption> cache;
        #endregion

        #region Registration
        [InitializeOnLoadMethod]
        private static void _Register() {
            HDropdownSourceRegistry.Register(AudioCatalogSO.DROPDOWN_SOURCE_ID, _GetOptions);
        }

        /// <summary> 카탈로그가 바뀌거나 열거형을 다시 생성하면 다음 조회에서 다시 만든다. </summary>
        public static void Invalidate() {
            cache = null;
        }
        #endregion

        #region Build
        private static IReadOnlyList<HDropdownOption> _GetOptions() {
            if (cache != null) return cache;

            Type enumType = _FindEnumType();
            cache = enumType != null ? _BuildFromEnum(enumType) : new List<HDropdownOption>();
            return cache;
        }

        // 생성된 열거형은 컴파일 결과라, 다시 생성 · 컴파일된 뒤에 찾힌다. 이름 (AudioClips) 으로 찾는다.
        // 둘 이상이면 (예: HCUP 샘플을 프로젝트로 복사) 경고하고 첫 번째를 쓴다.
        private static Type _FindEnumType() {
            var found = new List<Type>();
            foreach (System.Reflection.Assembly assembly in AppDomain.CurrentDomain.GetAssemblies()) {
                foreach (Type type in _GetLoadableTypes(assembly)) {
                    if (type.IsEnum && type.Name == AudioClipEnumGenerator.ENUM_TYPE_NAME) found.Add(type);
                }
            }

            if (found.Count > 1) {
                HLogger.Warning($"{LOG_TAG} More than one enum is named {AudioClipEnumGenerator.ENUM_TYPE_NAME}: {string.Join(", ", found.Select(type => type.FullName))}. " +
                                $"The dropdown uses {found[0].FullName}. Remove or rename the others.");
            }
            return found.Count > 0 ? found[0] : null;
        }

        // 일부 타입을 읽지 못하는 어셈블리도 읽을 수 있는 타입은 돌려준다.
        private static IEnumerable<Type> _GetLoadableTypes(System.Reflection.Assembly assembly) {
            try {
                return assembly.GetTypes();
            }
            catch (System.Reflection.ReflectionTypeLoadException exception) {
                return exception.Types.Where(type => type != null);
            }
        }

        private static List<HDropdownOption> _BuildFromEnum(Type enumType) {
            var built = new List<HDropdownOption>();
            foreach (object value in Enum.GetValues(enumType)) {
                string label = value.ToString();
                int separator = label.IndexOf(GROUP_SEPARATOR);
                string group = separator > 0 ? label.Substring(0, separator) : label;
                built.Add(new HDropdownOption(Convert.ToInt32(value), $"{group}/{label}"));
            }

            return built;
        }

        #endregion
    }

    /// <summary> 카탈로그 에셋이 바뀌면 드롭다운 캐시를 버린다. </summary>
    internal sealed class AudioAuthoringAssetWatcher : AssetPostprocessor {
        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths) {

            // 카탈로그는 .asset 이다. 확장자로만 거른다 - 파일명 규칙에 의존하면
            // 저작자가 이름을 바꿨을 때 조용히 갱신되지 않는다.
            if (_HasAsset(importedAssets) || _HasAsset(deletedAssets) || _HasAsset(movedAssets)) {
                AudioClipDropdownSource.Invalidate();
            }
        }

        private static bool _HasAsset(string[] paths) {
            if (paths == null) return false;

            for (int k = 0; k < paths.Length; k++) {
                if (paths[k] != null && paths[k].EndsWith(".asset", System.StringComparison.OrdinalIgnoreCase)) return true;
            }

            return false;
        }
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.04 설정 에셋 없이 이름으로 열거형 찾기
 *
 * # 변경
 * - TargetEnumName (설정 에셋의 네임스페이스 · 열거형 이름) 을 지우고, 로드된 어셈블리에서 이름이 AudioClips 인 열거형을 찾는다. 둘 이상이면 경고.
 * - 설정 에셋의 카탈로그 목록으로 만들던 대체 목록 (_BuildFromCatalogs) 을 지웠다. 열거형이 없으면 빈 목록.
 *
 * # 이유
 * - 사용자 결정 (2026-12-04): AudioAuthoringSettings 를 없앤다. 생성 파일이 정본이고 열거형 이름은 AudioClips 로 고정한다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.05 대상 열거형 기준 목록
 *
 * # 변경
 * - TargetEnumName 정적 프로퍼티를 추가했다. 설정의 네임스페이스 · 열거형 이름으로 대상 열거형 전체 이름을 돌려준다.
 * - 목록은 그 열거형의 원소로 만든다 (라벨: 첫 '_' 앞을 그룹으로). 열거형이 아직 없으면 카탈로그로 만든다.
 *
 * # 이유
 * - 프로젝트마다 생성 열거형의 네임스페이스가 다르다. 등록 ID 는 패키지 상수 그대로 두고, 무엇을 보여 줄지는 프로젝트 설정이 정한다.
 * - [HDropdown] 인자는 컴파일 타임 상수라 프로젝트가 바꿀 수 없다. 프로젝트별 값은 설정 에셋에서 읽는다.
 *
 * # 주의
 * - 네임스페이스 · 열거형 이름을 바꾸면 열거형을 다시 생성하고 컴파일한 뒤에 목록이 바뀐다.
 *
 * =============================================================================
 * @Jason - PKH 2026.08.06 신규 생성
 *
 * # 설계 결정
 * - 라벨에 Major 를 앞세워 "UI/600003_Click" 형태로 보낸다. HDropdownField 가 '/' 를
 *   하위 메뉴로 접으므로 별도 API 없이 분류가 생긴다.
 * - uid 오름차순 정렬. uid 는 엑셀 넘버링과 같은 축이라 저작자가 기억하는 순서다.
 * - uid 중복은 먼저 만난 쪽만 남긴다. enum 생성기의 이름 충돌 정책(실패)과 다른 이유는,
 *   여기는 저작 UI 라 목록이 비는 것보다 일부라도 보이는 편이 낫기 때문이다.
 *   중복 자체는 enum 생성 시점에 걸린다.
 *
 * =============================================================================
 */
#endif
