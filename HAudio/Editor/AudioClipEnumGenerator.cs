#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using HAudio.Core;
using HUtil.Editor.EnumGenerator;

/* =========================================================
 * @Jason - PKH
 * 오디오 열거형 생성의 오디오 규칙입니다. 공통 규칙은 HUtil.Editor 의 EnumGeneratorCore 가 맡습니다.
 *
 * 주요 기능 ::
 * CollectSources(catalog, sources) - 카탈로그 엔트리에서 (이름, uid, 경로, 카탈로그 이름 region) 원본을 만든다. 이름은 클립 참조가 가리키는 파일 이름이다.
 * BuildAudioPlay(ns, enumTypeName, typeName, headerLines) - AudioManager.Instance 호출을 한곳에 모은 정적 재생 클래스 파일.
 *
 * 사용법 ::
 * AudioClipEnumPanel(BaseEnumGeneratorPanel 파생)이 호출합니다.
 *
 * 주의 ::
 * 1. 카탈로그를 그대로 읽는다. 번호는 카탈로그 Search 가 정한다.
 * 2. 재생 클래스는 enum 과 같은 생성 호출에서 나오므로 시그니처가 어긋날 수 없습니다.
 * 3. 생성 코드는 매니저를 global::HAudio.AudioManager 로 적는다. 게임이 같은 이름의 파생 클래스를 같은 네임스페이스에 두어도 모호해지지 않는다.
 * =========================================================
 */

namespace HAudio.Editor {
    public static class AudioClipEnumGenerator {
        #region Const
        /// <summary> 생성하는 열거형 이름. 인스펙터 드롭다운도 이 이름으로 열거형을 찾는다. </summary>
        public const string ENUM_TYPE_NAME = "AudioClips";
        const string MANAGER_TYPE = "global::HAudio.AudioManager";
        #endregion

        #region Public - Collect
        /// <summary>
        /// 카탈로그 엔트리마다 원본 하나. 이름은 참조가 가리키는 파일 이름 (생성 시점에 읽음), 값은 그 이름의 해시,
        /// 그룹 (#region) 은 카탈로그 이름, summary 는 "경로 | guid=". 참조가 빈 엔트리는 패널이 먼저 막는다.
        /// </summary>
        public static void CollectSources(AudioCatalogSO catalog, List<EnumGeneratorMember> sources) {
            foreach (AudioCatalogSO.Entry entry in catalog.Entries) {
                if (entry == null) continue;

                string name = entry.EditorClipName;
                string source = AudioClipsMerge.FormatSource(entry.EditorClipAssetPath, entry.EditorClipGuid);
                sources.Add(new EnumGeneratorMember(name, AudioCatalogSearch.ToUid(name), source, catalog.name));
            }
        }
        #endregion

        #region Public - AudioPlay
        /// <summary> AudioManager.Instance 호출을 한곳에 모은 정적 재생 클래스 본문. 매니저 이름은 완전한 이름으로 쓴다. </summary>
        public static string BuildAudioPlay(string namespaceName, string enumTypeName, string typeName, IReadOnlyList<string> headerLines) {
            var sb = new StringBuilder(2048);
            EnumGeneratorCore.AppendHeader(sb, typeName, headerLines);
            sb.AppendLine("using Cysharp.Threading.Tasks;");
            sb.AppendLine("using UnityEngine;");
            sb.AppendLine();

            bool hasNamespace = !string.IsNullOrWhiteSpace(namespaceName);
            string indent = hasNamespace ? "    " : string.Empty;
            if (hasNamespace) sb.AppendLine($"namespace {namespaceName} {{");

            sb.AppendLine($"{indent}/// <summary>");
            sb.AppendLine($"{indent}/// AudioManager.Instance 호출을 이 클래스 한곳에 모으고 {enumTypeName} 로 짧게 재생한다.");
            sb.AppendLine($"{indent}/// 사용 : if ({typeName}.HasInstance) {typeName}.PlayUI({enumTypeName}.X);");
            sb.AppendLine($"{indent}/// 매개변수를 {enumTypeName} 로 고정해 다른 열거형이나 숫자를 넘기지 못하게 한다. (int) 캐스팅은 런타임 비용이 0 이다.");
            sb.AppendLine($"{indent}/// </summary>");
            sb.AppendLine($"{indent}public static class {typeName} {{");
            sb.AppendLine($"{indent}    public static bool HasInstance => {MANAGER_TYPE}.HasInstance;");
            sb.AppendLine();

            void Method(string signature, string call) {
                sb.AppendLine($"{indent}    public static {signature} => {MANAGER_TYPE}.{call};");
            }

            Method($"void Play({enumTypeName} id)", "Instance.Play((int)id)");
            Method($"void Play({enumTypeName} id, float maxSeconds)", "Instance.Play((int)id, maxSeconds)");
            Method("void PlayClick()", "Instance.PlayClick()");
            Method($"void PlayUI({enumTypeName} id)", "Instance.PlayUI((int)id)");
            Method($"void PlayVoice({enumTypeName} id, bool stopPrevious = true)", "Instance.PlayVoice((int)id, stopPrevious)");
            Method($"void Play3D({enumTypeName} id, Transform parent)", "Instance.Play3D((int)id, parent)");
            Method($"void Play3D({enumTypeName} id, Vector3 worldPos)", "Instance.Play3D((int)id, worldPos)");
            Method($"void PlayBGM({enumTypeName} id, bool ignoreSameClip = true)", "Instance.PlayBGM((int)id, ignoreSameClip)");
            Method($"void PlayBGM({enumTypeName} id, float fadeInSeconds, bool ignoreSameClip = true)", "Instance.PlayBGM((int)id, fadeInSeconds, ignoreSameClip)");
            Method("void StopBGM()", "Instance.StopBGM()");
            Method("void StopBGM(float fadeOutSeconds)", "Instance.StopBGM(fadeOutSeconds)");
            Method("void FadeBgmVolume(float target01, float seconds)", "Instance.FadeBgmVolume(target01, seconds)");
            Method($"void PlayLoop({enumTypeName} id, float volumeScale = 1f)", "Instance.PlayLoop((int)id, volumeScale)");
            Method($"void StopLoop({enumTypeName} id)", "Instance.StopLoop((int)id)");
            Method("void StopAllLoops()", "Instance.StopAllLoops()");
            Method($"bool IsLoopPlaying({enumTypeName} id)", "Instance.IsLoopPlaying((int)id)");
            Method($"UniTask PrewarmToken({enumTypeName} id)", "Instance.PrewarmToken((int)id)");
            Method($"bool ReleaseToken({enumTypeName} id)", "Instance.ReleaseToken((int)id)");
            // 전역 기본 클릭음도 uid 축이다. 여기에 없으면 게임 코드가 다시 숫자를 쓰게 된다.
            Method($"void SetGlobalClick({enumTypeName} id)", "SetGlobalClickUid((int)id)");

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
 * @Jason - PKH 2026.12.14 AudioPlay 에 Play(id, maxSeconds) · PlayClick 래퍼
 *
 * # 변경
 * - AudioManager 의 앞부분 재생 오버로드와 기본 클릭음 재생을 감싸는 래퍼 2개를 생성한다.
 *
 * # 이유
 * - 게임 코드가 AudioManager 를 직접 부르지 않고 AudioPlay 로 같은 기능을 쓴다. PlayClick 은 virtual 이라 파생 매니저의 고르기 방식을 탄다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.12 AudioPlay 에 페이드 · 덕킹 · 루프 · 대사 중첩 래퍼
 *
 * # 변경
 * - PlayBGM(id, fadeInSeconds), StopBGM(), StopBGM(fadeOutSeconds), FadeBgmVolume, PlayLoop, StopLoop, StopAllLoops, IsLoopPlaying 을 생성하고 PlayVoice 에 stopPrevious 를 넘긴다.
 *
 * # 이유
 * - AudioManager API 추가 (2026-12-12). 게임 코드는 열거형으로만 부른다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.10 이름을 클립 참조의 파일 이름에서
 *
 * # 변경
 * - 멤버 이름을 entry.Token 대신 참조가 가리키는 파일 이름 (EditorClipName) 에서 생성 시점에 읽는다. 값은 그대로 ToUid(이름) 다.
 * - summary 의 경로 · GUID 를 참조 GUID 에서 얻는다 (클립 로드 없음).
 *
 * # 이유
 * - 사용자 결정 (2026-12-10): 카탈로그 token 필드를 없앴다. 이름과 uid 규칙은 바꾸지 않아 생성된 AudioClips 값이 같다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.04 값은 이름 해시로 계산
 *
 * # 변경
 * - 멤버 값을 저장된 entry.Uid 대신 AudioCatalogSearch.ToUid(token) 로 계산한다. 저장값과 다르면 패널이 먼저 에러를 낸다.
 *
 * # 이유
 * - 리뷰 V3 (2026-12-04): Search 를 다시 하지 않은 옛 카탈로그의 0 이나 옛 값이 열거형에 들어갈 수 있었다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 summary 에 클립 GUID 기록
 *
 * # 변경
 * - summary 를 "경로 | guid=클립GUID" 로 쓴다 (AudioClipsMerge.FormatSource). 다음 Generate 가 같은 이름의 다른 파일을 GUID 로 판별한다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-03): 숫자는 이름의 해시, GUID 는 판별용.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 region 을 카탈로그 이름으로
 *
 * # 변경
 * - 그룹을 "{카탈로그 UID} {디렉토리}" 에서 카탈로그 이름으로 바꿨다. 값은 엔트리 uid (token 해시).
 *
 * # 이유
 * - 사용자 결정 (2026-12-03): 이름이 UID 이고 카탈로그 번호는 없다. region 은 카탈로그별 묶음일 뿐이다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 원본을 카탈로그로 전환
 *
 * # 변경
 * - CollectSources 가 UID 원장 대신 카탈로그 하나를 읽는다. 그룹은 카탈로그마다 하나 ("{카탈로그 UID} {디렉토리}").
 *
 * # 이유
 * - 사용자 설계 (2026-12-03): 카탈로그 SO 가 UID 의 정본이다. 원장과 디렉토리 번호표를 없앴다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 AudioPlay 의 Manager 프로퍼티 제거
 *
 * # 변경
 * - 생성 코드의 private Manager 프로퍼티를 지우고 각 함수가 global::HAudio.AudioManager.Instance 를 직접 부른다.
 *
 * # 이유
 * - 사용자 결정. 실행 비용은 같고 (둘 다 호출마다 Instance 를 한 번 읽음) 중간 단계가 없어 읽기 쉽다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 재생 확장 메서드를 정적 재생 클래스로 변경
 *
 * # 변경
 * - BuildPlayExtensions 를 BuildAudioPlay 로 바꿨다. 확장 메서드 대신 AudioPlay.PlayUI(AudioClips.X) 형태의 정적 함수를 만든다.
 * - HasInstance 와 PlayVoice 를 더했다. 매니저는 global::HAudio.AudioManager 로 적는다.
 *
 * # 이유
 * - 사용자 지시: AudioManager.Instance 사용을 한곳으로 모으고 호출 코드를 줄인다.
 * - 게임 쪽 파생 AudioManager 가 JQK.RD.Audio 에 있어, using 으로 이름을 가져오면 HAudio.AudioManager 와 모호해진다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 원본을 UID 원장으로 전환
 *
 * # 변경
 * - CollectSources 가 카탈로그 token 파싱 대신 AudioAuthoringSettingsSO 의 UID 원장을 읽는다.
 * - 원소마다 루트와 디렉토리 그룹을 붙여 #region 으로 묶는다. summary 는 클립 전체 경로다.
 *
 * # 이유
 * - 파일 이름에서 번호를 뗀다 (오디오 UID 개편). 값은 원장에 저장된 UID 이고 파일 이름에서 계산하지 않는다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 공통 규칙을 EnumGeneratorCore 로 이관
 *
 * # 변경
 * - Generate · 출력 검증 · 충돌 판정 · 식별자 · enum 본문 · BOM 저장을 HUtil.Editor 의 EnumGeneratorCore / BaseEnumGeneratorPanel 로 옮겼다.
 * - 남은 것: 엔트리 -> 원본 수집(CollectSources), PlayExtensions 본문(BuildPlayExtensions).
 *
 * # 이유
 * - 열거형 생성기 슈퍼클래스 도입 (사용자 결정). 오디오가 첫 파생 예제다.
 *
 * =============================================================================
 */
#endif
