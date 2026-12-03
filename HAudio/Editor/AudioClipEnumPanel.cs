#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using HAudio.Core;
using HDiagnosis.Logger;
using HUtil.Editor.EnumGenerator;

/* =========================================================
 * @Jason - PKH
 * 카탈로그에서 게임 쪽 AudioClips enum + 정적 재생 클래스 AudioPlay 를 생성하는 탭 패널입니다.
 *
 * 주요 기능 ::
 * BaseEnumGeneratorPanel 의 오디오 파생입니다. 골조는 베이스가, 오디오 규칙은 이 클래스가 맡습니다.
 * 원소 = 카탈로그 엔트리의 (token, uid). 덧붙이기 생성: 목록에 없는 카탈로그의 기존 멤버는 남는다. 부가 파일 = AudioPlay.g.cs.
 *
 * 사용법 ::
 * SoundToolsWindow 의 "Enum" 탭으로 표시됩니다.
 * 설정 에셋이 없으면 이 패널에서 바로 만들 수 있습니다.
 *
 * 주의 ::
 * 1. 이 패널은 설정을 스스로 들고 있지 않는다. 인스펙터 클립 드롭다운이 같은 목록을 봐야
 *    enum 과 어긋나지 않으므로, 설정의 소유자는 에셋(AudioAuthoringSettingsSO)이다.
 * 2. 대상 카탈로그를 전체 스캔하지 않고 명시 목록으로 받는다. 전체 스캔은 HCUP 샘플 ·
 *    테스트 카탈로그까지 잡아 게임 enum 을 오염시킨다.
 * 3. 이름 충돌은 생성 실패로 끝낸다. 자동 개명하지 않는다.
 * 4. 생성물은 프로젝트별 산출물이다. HCUP 안에 생성하면 다른 프로젝트의 enum 을 덮어쓴다.
 * =========================================================
 */

namespace HAudio.Editor {
    [Serializable]
    public sealed class AudioClipEnumPanel : BaseEnumGeneratorPanel<AudioCatalogSO, AudioAuthoringSettingsSO> {
        #region Const
        const string SETTINGS_FILE_NAME = "AudioAuthoringSettings";
        const string AUDIO_PLAY_TYPE_NAME = "AudioPlay";
        // EnumGeneratorCore 가 쓰는 파일 확장자와 같아야 한다.
        const string GENERATED_FILE_SUFFIX = ".g.cs";
        const string CONFLICT_DIALOG_TITLE = "AudioClips - 같은 이름 확인";
        const string CATALOG_FILTER = "t:AudioCatalogSO";
        const string CATALOG_SEARCH_ROOT = "Assets";
        const int CONFLICT_LIST_LIMIT = 15;
        // DisplayDialogComplex 반환값: 0 = ok, 1 = cancel, 2 = alt.
        const int DIALOG_OK = 0;
        const int DIALOG_CANCEL = 1;

        static readonly string[] HEADER_LINES = {
            "생성기 : HAudio.Editor.AudioClipEnumPanel (HUtil.Editor.EnumGenerator)",
            "원본   : AudioAuthoringSettings 의 카탈로그 목록 (카탈로그마다 #region)",
            "UID    : 멤버 이름 = 파일명, 값 = 이름의 해시. #region = 카탈로그 이름.",
            "변경이 필요하면 카탈로그를 다시 Search 한 뒤 재생성하세요.",
        };
        #endregion

        #region Hooks - Text
        protected override string Title => "Audio Clip Enum Generator";

        protected override string HelpText =>
            "목록의 카탈로그를 enum 에 넣고 재생 클래스 AudioPlay 를 생성합니다. 목록에 없는 카탈로그의 기존 멤버는 남습니다.\n" +
            "생성물은 프로젝트별 산출물이므로 반드시 게임 어셈블리 폴더에 출력하세요. " +
            "HCUP 안에 생성하면 다른 프로젝트의 enum 을 덮어씁니다.";

        protected override string GenerateButtonLabel => "Generate Enum + AudioPlay";

        protected override string MissingSettingsMessage =>
            "저작 설정 에셋이 없습니다. 이 에셋이 enum 생성기와 인스펙터 클립 드롭다운의 " +
            "공통 원천입니다. 없으면 드롭다운도 비어 있습니다.";

        protected override string SettingsDefaultFileName => SETTINGS_FILE_NAME;
        protected override IReadOnlyList<string> HeaderLines => HEADER_LINES;
        protected override string EnumSummary => "오디오 클립 UID. 값은 원장에 저장된 값이며 파일명에서 계산하지 않는다.";
        #endregion

        #region Hooks - Generate
        protected override AudioAuthoringSettingsSO FindSettings() => AudioAuthoringSettingsSO.Find();

        protected override void CollectSources(AudioCatalogSO catalog, List<EnumGeneratorMember> sources, List<string> errors) {
            foreach (AudioCatalogSO.Entry entry in catalog.Entries) {
                if (entry == null || entry.Uid == AudioCatalogSearch.ToUid(entry.Token)) continue;

                errors.Add($"[AudioClips] Catalog uid is not the name hash. catalog={catalog.name}, token={entry.Token}, stored={entry.Uid}, expected={AudioCatalogSearch.ToUid(entry.Token)}. " +
                           "Search this catalog again in the Catalog Generator tab.");
                return;
            }

            AudioClipEnumGenerator.CollectSources(catalog, sources);
        }

        // 출력 순서: 카탈로그 region 이름 다음 값. 값 (해시) 순만으로는 region 이 조각난다.
        protected override int CompareMembers(EnumGeneratorMember a, EnumGeneratorMember b) => AudioClipsMerge.CompareForOutput(a, b);

        // 덧붙이기 생성: 목록에 없는 카탈로그의 기존 멤버는 남기고, 목록의 카탈로그만 새로 넣는다.
        protected override void CollectAllSources(AudioAuthoringSettingsSO settings, List<EnumGeneratorMember> sources, List<string> errors) {
            Dictionary<string, ISet<string>> clipGuidsByCatalog = _LoadClipGuidsByCatalog(settings.Catalogs, errors);
            if (errors.Count > 0) return;

            var incoming = new List<EnumGeneratorMember>();
            base.CollectAllSources(settings, incoming, errors);
            if (errors.Count > 0) return;

            var replacedRegions = new HashSet<string>(StringComparer.Ordinal);
            foreach (AudioCatalogSO catalog in settings.Catalogs) {
                if (catalog) replacedRegions.Add(catalog.name);
            }

            List<EnumGeneratorMember> existing = _ReadExistingMembers(settings);
            var deduped = new List<EnumGeneratorMember>();
            var sharedWarnings = new List<string>();
            AudioClipsMerge.DedupeShared(incoming, _ToRegionByName(existing), deduped, sharedWarnings, errors);
            if (errors.Count > 0) return;

            foreach (string message in sharedWarnings) HLogger.Warning(message);
            var conflicts = AudioClipsMerge.FindConflicts(existing, deduped, clipGuidsByCatalog);
            if (!_TryConfirmConflicts(conflicts, out Dictionary<string, bool> approvalByName)) {
                errors.Add("[AudioClips] Generation cancelled. Nothing was written.");
                return;
            }

            var skipped = new List<string>();
            AudioClipsMerge.Merge(existing, replacedRegions, deduped, approvalByName, sources, skipped, errors);
            foreach (string message in skipped) HLogger.Warning(message);
            foreach (KeyValuePair<string, bool> decision in approvalByName) {
                if (decision.Value) HLogger.Log($"[AudioClips] Updated to the new file or catalog (same value) :: {decision.Key}");
            }
        }

        protected override void AddExtraFiles(string namespaceName, string enumTypeName, List<EnumGeneratorFile> files) {
            files.Add(new EnumGeneratorFile(
                AUDIO_PLAY_TYPE_NAME,
                AudioClipEnumGenerator.BuildAudioPlay(namespaceName, enumTypeName, AUDIO_PLAY_TYPE_NAME, HEADER_LINES)));
        }

        // 카탈로그가 바뀌지 않았어도 목록 캐시를 버린다. 생성 직후 드롭다운이 옛 목록을 보이면 방금 만든 항목을 못 고른다.
        protected override void OnSettingsChanged() => AudioClipDropdownSource.Invalidate();
        protected override void OnGenerated() => AudioClipDropdownSource.Invalidate();
        #endregion

        #region Private
        // 같은 이름의 다른 파일 (GUID 다름) 과 카탈로그 이동을 한 창에서 묻는다. 취소하면 false.
        private static bool _TryConfirmConflicts(
            List<(EnumGeneratorMember Existing, EnumGeneratorMember Incoming, bool IsDifferentFile)> conflicts,
            out Dictionary<string, bool> approvalByName) {
            approvalByName = new Dictionary<string, bool>(StringComparer.Ordinal);
            if (conflicts.Count == 0) return true;

            var message = new StringBuilder();
            message.AppendLine($"기존 열거형에 같은 이름이 있습니다 ({conflicts.Count}개). 값 (이름의 해시) 은 어느 쪽이든 같아 저장된 참조는 유지됩니다.");
            message.AppendLine("[다른 파일] GUID 가 다릅니다. 다른 파일이거나 .meta 가 새로 생긴 경우입니다. 적용하면 새 파일로 갱신합니다.");
            message.AppendLine("[이동] 같은 파일이 다른 카탈로그로 옮겨졌습니다. 적용하면 새 카탈로그 region 으로 옮깁니다.");
            message.AppendLine();
            foreach (var (existing, incoming, isDifferentFile) in conflicts.Take(CONFLICT_LIST_LIMIT)) {
                message.AppendLine(isDifferentFile
                    ? $"[다른 파일] {existing.RawName} : {AudioClipsMerge.ToPath(existing)} -> {AudioClipsMerge.ToPath(incoming)}"
                    : $"[이동] {existing.RawName} : {AudioClipsMerge.ToRegion(existing)} -> {AudioClipsMerge.ToRegion(incoming)}");
            }
            if (conflicts.Count > CONFLICT_LIST_LIMIT) message.AppendLine($"... 외 {conflicts.Count - CONFLICT_LIST_LIMIT}개");

            int choice = EditorUtility.DisplayDialogComplex(CONFLICT_DIALOG_TITLE, message.ToString(), "모두 적용", "생성 취소", "모두 건너뜀");
            if (choice == DIALOG_CANCEL) return false;

            bool isApproved = choice == DIALOG_OK;
            foreach (var (existing, _, _) in conflicts) approvalByName[existing.RawName] = isApproved;
            return true;
        }

        // 기존 열거형 멤버 이름 -> region. 옛 멤버 (region 없음) 는 뺀다.
        private static Dictionary<string, string> _ToRegionByName(IReadOnlyList<EnumGeneratorMember> existing) {
            var regionByName = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (EnumGeneratorMember member in existing) {
                string region = AudioClipsMerge.ToRegion(member);
                if (region.Length > 0) regionByName[member.RawName] = region;
            }
            return regionByName;
        }

        // 프로젝트의 모든 카탈로그 이름 -> 클립 GUID. 옛 region 의 카탈로그가 아직 그 클립을 가지는지 (공유) 본다.
        // 카탈로그 이름은 #region 키라 유일해야 한다. 목록의 카탈로그 이름이 겹치거나 앞뒤 공백 · '|' 가 있으면 에러.
        private static Dictionary<string, ISet<string>> _LoadClipGuidsByCatalog(IReadOnlyList<AudioCatalogSO> listed, List<string> errors) {
            var guidsByCatalog = new Dictionary<string, ISet<string>>(StringComparer.Ordinal);
            var pathByName = new Dictionary<string, string>(StringComparer.Ordinal);
            var duplicatedNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (string catalogGuid in AssetDatabase.FindAssets(CATALOG_FILTER, new[] { CATALOG_SEARCH_ROOT })) {
                string catalogPath = AssetDatabase.GUIDToAssetPath(catalogGuid);
                var catalog = AssetDatabase.LoadAssetAtPath<AudioCatalogSO>(catalogPath);
                if (catalog == null) continue;

                if (!pathByName.TryAdd(catalog.name, catalogPath)) duplicatedNames.Add(catalog.name);
                var clipGuids = new HashSet<string>(StringComparer.Ordinal);
                foreach (AudioCatalogSO.Entry entry in catalog.Entries) {
                    if (entry != null && entry.EditorClip) clipGuids.Add(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(entry.EditorClip)));
                }
                guidsByCatalog[catalog.name] = clipGuids;
            }

            foreach (AudioCatalogSO catalog in listed) {
                if (!catalog) continue;

                if (duplicatedNames.Contains(catalog.name)) {
                    errors.Add($"[AudioClips] Catalog name is used by more than one catalog. name={catalog.name}. The name is the enum #region key; rename one of the catalog assets.");
                }
                if (catalog.name != catalog.name.Trim() || catalog.name.IndexOf(EnumGeneratorMember.GROUP_SEPARATOR) >= 0) {
                    errors.Add($"[AudioClips] Catalog name has leading or trailing spaces or '{EnumGeneratorMember.GROUP_SEPARATOR}'. name=\"{catalog.name}\". Rename the catalog asset.");
                }
            }
            return guidsByCatalog;
        }

        private static List<EnumGeneratorMember> _ReadExistingMembers(AudioAuthoringSettingsSO settings) {
            string path = Path.Combine(settings.OutputFolderPath, settings.EnumTypeName + GENERATED_FILE_SUFFIX);
            return File.Exists(path) ? AudioClipsMerge.Parse(File.ReadAllText(path)) : new List<EnumGeneratorMember>();
        }
        #endregion
    }
}
#endif

#if UNITY_EDITOR
/* =============================================================================
 *  Dev Log
 * =============================================================================
 * @Jason - PKH 2026.12.04 검증 반영
 *
 * # 변경
 * - CompareMembers 재정의: 카탈로그 region 이름 다음 값 순 (AudioClipsMerge.CompareForOutput). region 이 한 번만 열린다.
 * - 저장된 엔트리 uid 가 이름 해시와 다르면 생성 에러 (Search 를 다시 하라는 안내). 값은 이름에서 계산한 값과 같아야 한다.
 * - 카탈로그 이름이 프로젝트에서 겹치거나 앞뒤 공백 · '|' 가 있으면 생성 에러. 이름이 #region 키다.
 * - 이동 판정에 목록 안 카탈로그도 포함 (FindConflicts 시그니처 변경). 승인 · 거절은 approvalByName 사전 하나로.
 *
 * # 이유
 * - 리뷰어 3명 검증 (2026-12-04) 의 V1 · V2 · V3 · V5 와 컨벤션 (매개변수 상한). 사용자 승인.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 여러 카탈로그의 같은 클립 (공유)
 *
 * # 변경
 * - 목록 안 같은 이름은 AudioClipsMerge.DedupeShared 로 줄인다. 같은 GUID 는 공유 경고, 다른 GUID 는 에러.
 * - 프로젝트의 모든 카탈로그 GUID 를 읽어, 옛 region 카탈로그가 아직 클립을 가지면 이동을 묻지 않는다 (공유).
 *
 * # 이유
 * - 사용자 결정 (2026-12-03): 여러 카탈로그가 같은 클립을 쓰는 것은 정상, 경고로 끝낸다. 처음 들어간 region 을 유지한다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 같은 이름 다른 파일 확인
 *
 * # 변경
 * - 고른 카탈로그들 안에 같은 이름이 2개 이상이면 생성 에러 (AudioClipsMerge.ValidateIncomingNames).
 * - 기존 열거형의 같은 이름과 GUID 가 다르면 [다른 파일], GUID 같고 region 이 다르면 [이동] 으로 한 창에서 묻는다.
 *   모두 적용 = 새 멤버로, 모두 건너뜀 = 기존 멤버 유지 (같은 region 안이어도), 생성 취소 = 아무것도 쓰지 않음.
 *
 * # 이유
 * - 사용자 결정 (2026-12-03): 이름이 같은데 GUID 가 다르면 다른 파일로 보고 갱신할지 묻는다. 숫자는 이름의 해시라 어느 쪽이든 같다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 region 이름 기준 덧붙이기
 *
 * # 변경
 * - 카탈로그 UID 검사를 지웠다. 덧붙이기 교체 대상은 카탈로그 이름 region 이다. 해시 겹침은 생성 에러다.
 * - 이동 확인 창은 region 이동만 보여 준다. 값이 이름의 해시라 옮겨도 저장된 참조는 그대로다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-03): 이름이 UID, 값은 이름의 해시.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 카탈로그 사이 이동 확인
 *
 * # 변경
 * - Generate 전에 AudioClipsMerge.FindMoveCandidates 로 다른 region 의 같은 이름을 찾고, 있으면 묻는다 (모두 옮김 / 생성 취소 / 모두 건너뜀).
 * - 옮김은 기존 멤버를 빼고 새 region · 새 번호로 넣는다. 취소면 아무것도 쓰지 않는다.
 *
 * # 이유
 * - 사용자 결정 (2026-12-03): GUID 는 절대 번호가 아니다. 의도한 이동이면 사람이 승인해 기존 데이터를 바꾼다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 카탈로그 기반 덧붙이기 생성
 *
 * # 변경
 * - 원장 갱신 (AudioUidUpdater) 호출을 지우고, 카탈로그마다 CollectSources 로 원본을 모은다. 카탈로그 UID 가 없으면 에러.
 * - CollectAllSources 는 기존 생성 파일을 읽어 AudioClipsMerge 로 덧붙인다. 이름 · 값 중복은 콘솔 경고 후 건너뛴다.
 *
 * # 이유
 * - 사용자 설계 (2026-12-03): 목록에 없는 카탈로그를 지우지 않는다. 중복은 알리고 저장하지 않는다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 AudioPlay 를 정적 재생 클래스로 생성
 *
 * # 변경
 * - 부가 파일 AudioPlay 가 확장 메서드 대신 정적 재생 클래스가 됐다 (AudioClipEnumGenerator.BuildAudioPlay). 버튼 · 안내 문구를 맞췄다.
 *
 * # 이유
 * - 사용자 지시: 호출 코드가 AudioManager.Instance 를 거치지 않고 AudioPlay.Play(AudioClips.X) 로 짧게 부른다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 재생 확장 클래스 이름을 AudioPlay 로 고정
 *
 * # 변경
 * - 부가 파일 이름을 {열거형 이름}PlayExtensions 에서 고정 이름 AudioPlay 로 바꿨다 (사용자 지시).
 *
 * # 이유
 * - AudioClipsPlayExtensions 는 너무 길다. 확장 메서드라 호출 코드에는 이름이 나오지 않는다.
 *
 * # 주의
 * - 이미 생성된 {Enum}PlayExtensions.g.cs 가 출력 폴더에 남아 있으면 같은 확장 메서드가 두 벌이 된다. 옛 파일을 지우거나 이름을 바꾼다.
 *
 * =============================================================================
 * @Jason - PKH 2026.12.03 원본을 UID 원장으로 전환
 *
 * # 변경
 * - CollectAllSources 를 재정의해 AudioUidUpdater.TryUpdate 뒤 원장에서 원소를 모은다. 경고는 콘솔로 낸다.
 * - 카탈로그 단위 CollectSources 는 부르지 않으므로 NotSupportedException 을 던진다.
 * - 헤더 문구와 enum summary 를 원장 기준으로 바꿨다.
 *
 * # 이유
 * - 오디오 UID 개편 2단계. 생성 직전에 원장을 갱신해야 새 파일이 바로 enum 에 들어간다.
 *
 * =============================================================================
 * @Jason - PKH 2026.10.03 열거형 생성기 슈퍼클래스 파생으로 전환
 *
 * # 변경
 * - 골조(설정 슬롯 · 대상 목록 · 폴더 스캔 · 출력 · Generate · 로그)를 HUtil.Editor 의 BaseEnumGeneratorPanel 로 올렸다.
 * - 이 클래스는 오디오 훅만 남는다: 문구, 설정 찾기, 원소 수집, PlayExtensions, 드롭다운 무효화.
 *
 * # 이유
 * - 열거형 생성기 슈퍼클래스를 만들고 오디오를 첫 예제로 적용한다 (사용자 결정).
 *
 * # 주의
 * - scanFolder 직렬화 필드는 베이스로 옮겼다. 필드 이름이 같아 SoundToolsWindow 의 패널 상태가 유지된다.
 *
 * =============================================================================
 * @Jason - PKH 2026.08.06 설정 소유권을 AudioAuthoringSettingsSO 로 이관
 *
 * # 변경
 * - sourceCatalogs / outputFolder / namespaceName / enumTypeName 직렬화 필드 제거.
 *   전부 설정 에셋에서 읽고 쓴다. 창에는 scanFolder(조작 편의값)만 남는다.
 * - 설정 에셋이 없을 때 패널에서 바로 만드는 경로 추가.
 * - 설정·생성 후 AudioClipDropdownSource.Invalidate 호출.
 *
 * # 이유
 * - 인스펙터 클립 드롭다운이라는 두 번째 소비자가 생겼다. 두 소비자가 같은 목록을 봐야
 *   enum 과 드롭다운이 어긋나지 않으므로, 설정의 소유자가 창일 수 없다.
 * - 창 상태는 저장소에 남지 않아 다른 PC 에서 enum 재생성 결과가 달라진다.
 *   enum 은 게임의 공개 API 표면이라 재현 가능해야 한다.
 *
 * =============================================================================
 */
#endif
